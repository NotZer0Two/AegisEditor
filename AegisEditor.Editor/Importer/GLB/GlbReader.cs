using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AegisEditor.Editor.Importer.Glb;

internal sealed class GlbMaterial
{
    public Color Factor = Color.white;
    public Texture2D Texture;
    public int WrapS = 10497;
    public int WrapT = 10497;
    public Vector2 Offset = Vector2.zero;
    public Vector2 Scale = Vector2.one;
    public string AlphaMode = "OPAQUE";
    public float Cutoff = 0.5f;
}

internal struct GlbVertex
{
    public Vector3 Position;
    public Vector2 Uv;
    public Color Color;

    public static GlbVertex Middle(GlbVertex a, GlbVertex b) => new()
    {
        Position = (a.Position + b.Position) * 0.5f,
        Uv = (a.Uv + b.Uv) * 0.5f,
        Color = (a.Color + b.Color) * 0.5f,
    };
}

internal struct GlbTriangle
{
    public GlbVertex A, B, C;
    public GlbMaterial Material;
}

/// <summary>
/// Reads the triangles of a GLB file in Unity space.
/// </summary>
internal sealed class GlbReader
{
    private readonly List<GlbTriangle> _triangles = new();
    private readonly List<GlbMaterial> _materials = new();
    private JObject _json;
    private byte[] _binary;
    private string _directory;

    public List<GlbTriangle> Triangles => _triangles;

    public static GlbReader Read(string path)
    {
        GlbReader reader = new() { _directory = Path.GetDirectoryName(path) };
        reader.ReadChunks(File.ReadAllBytes(path));

        string[] unsupported = { "KHR_draco_mesh_compression", "EXT_meshopt_compression" };
        if (reader.Array("extensionsRequired").Any(e => unsupported.Contains((string)e)))
            throw new NotSupportedException("Compressed GLB, export it without Draco/meshopt.");

        reader.ReadMaterials();

        JArray scenes = reader.Array("scenes");
        if (scenes.Count == 0)
            throw new InvalidDataException("The file has no scene.");

        foreach (JToken node in scenes[(int?)reader._json["scene"] ?? 0]["nodes"] ?? new JArray())
            reader.ReadNode((int)node, Matrix4x4.identity);

        return reader;
    }

    public void DestroyTextures()
    {
        foreach (GlbMaterial material in _materials)
        {
            if (material.Texture != null)
                UnityEngine.Object.DestroyImmediate(material.Texture);
        }
    }

    private JArray Array(string name) => _json[name] as JArray ?? new JArray();

    private void ReadChunks(byte[] file)
    {
        if (file.Length < 20 || BitConverter.ToUInt32(file, 0) != 0x46546C67 || BitConverter.ToUInt32(file, 4) != 2)
            throw new InvalidDataException("Not a glTF 2.0 binary file.");

        for (int offset = 12; offset + 8 <= file.Length;)
        {
            int length = BitConverter.ToInt32(file, offset);
            uint type = BitConverter.ToUInt32(file, offset + 4);
            byte[] chunk = new byte[length];
            Buffer.BlockCopy(file, offset + 8, chunk, 0, length);

            if (type == 0x4E4F534A)
                _json = JObject.Parse(System.Text.Encoding.UTF8.GetString(chunk));
            else if (type == 0x004E4942)
                _binary = chunk;

            offset += 8 + length;
        }

        if (_json == null)
            throw new InvalidDataException("Missing JSON chunk.");
    }

    private void ReadMaterials()
    {
        Dictionary<int, Texture2D> images = new();

        foreach (JToken token in Array("materials"))
        {
            GlbMaterial material = new()
            {
                AlphaMode = (string)token["alphaMode"] ?? "OPAQUE",
                Cutoff = (float?)token["alphaCutoff"] ?? 0.5f,
            };
            _materials.Add(material);

            JToken pbr = token["pbrMetallicRoughness"];
            if (pbr == null)
                continue;

            if (pbr["baseColorFactor"] is JArray f)
                material.Factor = new Color((float)f[0], (float)f[1], (float)f[2], (float)f[3]);

            JToken info = pbr["baseColorTexture"];
            if (info == null)
                continue;

            JToken texture = Array("textures")[(int)info["index"]];

            if (info["extensions"]?["KHR_texture_transform"] is JToken transform)
            {
                if (transform["offset"] is JArray o)
                    material.Offset = new Vector2((float)o[0], (float)o[1]);

                if (transform["scale"] is JArray s)
                    material.Scale = new Vector2((float)s[0], (float)s[1]);
            }

            if ((int?)texture["sampler"] is int sampler)
            {
                material.WrapS = (int?)Array("samplers")[sampler]["wrapS"] ?? 10497;
                material.WrapT = (int?)Array("samplers")[sampler]["wrapT"] ?? 10497;
            }

            if ((int?)texture["source"] is not int source)
                continue;

            if (!images.TryGetValue(source, out Texture2D image))
                images[source] = image = LoadImage(Array("images")[source]);

            material.Texture = image;
        }
    }

    private Texture2D LoadImage(JToken image)
    {
        byte[] data;

        if ((int?)image["bufferView"] is int index)
        {
            JToken view = Array("bufferViews")[index];
            data = new byte[(int)view["byteLength"]];
            Buffer.BlockCopy(_binary, (int?)view["byteOffset"] ?? 0, data, 0, data.Length);
        }
        else
        {
            string uri = (string)image["uri"];
            data = uri.StartsWith("data:")
                ? Convert.FromBase64String(uri.Substring(uri.IndexOf(',') + 1))
                : File.ReadAllBytes(Path.Combine(_directory, Uri.UnescapeDataString(uri)));
        }

        Texture2D texture = new(2, 2);
        if (texture.LoadImage(data))
            return texture;

        UnityEngine.Object.DestroyImmediate(texture);
        Debug.LogWarning("[GLB] Unsupported image format, only PNG and JPG are read.");
        return null;
    }

    private void ReadNode(int index, Matrix4x4 parent)
    {
        JToken node = Array("nodes")[index];
        Matrix4x4 world = parent * LocalMatrix(node);

        if ((int?)node["mesh"] is int mesh)
        {
            Matrix4x4 matrix = node["skin"] == null ? world : Matrix4x4.identity;

            foreach (JToken primitive in Array("meshes")[mesh]["primitives"])
                ReadPrimitive(primitive, matrix);
        }

        foreach (JToken child in node["children"] ?? new JArray())
            ReadNode((int)child, world);
    }

    private static Matrix4x4 LocalMatrix(JToken node)
    {
        if (node["matrix"] is JArray m)
        {
            Matrix4x4 matrix = new();
            for (int i = 0; i < 16; i++)
                matrix[i] = (float)m[i];

            return matrix;
        }

        JToken t = node["translation"];
        JToken r = node["rotation"];
        JToken s = node["scale"];

        return Matrix4x4.TRS(
            t == null ? Vector3.zero : new Vector3((float)t[0], (float)t[1], (float)t[2]),
            r == null ? Quaternion.identity : new Quaternion((float)r[0], (float)r[1], (float)r[2], (float)r[3]),
            s == null ? Vector3.one : new Vector3((float)s[0], (float)s[1], (float)s[2]));
    }

    private void ReadPrimitive(JToken primitive, Matrix4x4 matrix)
    {
        int mode = (int?)primitive["mode"] ?? 4;
        JToken attributes = primitive["attributes"];

        if (mode < 4 || (int?)attributes["POSITION"] is not int positionIndex)
            return;

        GlbMaterial material = (int?)primitive["material"] is int m ? _materials[m] : new GlbMaterial();
        double[][] positions = ReadAccessor(positionIndex);
        double[][] uvs = (int?)attributes["TEXCOORD_0"] is int uv ? ReadAccessor(uv) : null;
        double[][] colors = (int?)attributes["COLOR_0"] is int color ? ReadAccessor(color) : null;

        int[] indices = (int?)primitive["indices"] is int i
            ? ReadAccessor(i).Select(x => (int)x[0]).ToArray()
            : Enumerable.Range(0, positions.Length).ToArray();

        bool mirrored = matrix.determinant < 0f;
        int count = mode == 4 ? indices.Length / 3 : indices.Length - 2;

        for (int t = 0; t < count; t++)
        {
            int a, b, c;

            if (mode == 4)
                (a, b, c) = (indices[t * 3], indices[t * 3 + 1], indices[t * 3 + 2]);
            else if (mode == 5)
                (a, b, c) = (indices[t], indices[t + 1 + t % 2], indices[t + 2 - t % 2]);
            else
                (a, b, c) = (indices[0], indices[t + 1], indices[t + 2]);

            if (!mirrored)
                (b, c) = (c, b);

            _triangles.Add(new GlbTriangle { A = Vertex(a), B = Vertex(b), C = Vertex(c), Material = material });
        }

        return;

        GlbVertex Vertex(int index)
        {
            double[] p = positions[index];
            Vector3 world = matrix.MultiplyPoint3x4(new Vector3((float)p[0], (float)p[1], (float)p[2]));

            return new GlbVertex
            {
                Position = new Vector3(-world.x, world.y, world.z),
                Uv = uvs == null ? Vector2.zero : new Vector2((float)uvs[index][0], (float)uvs[index][1]),
                Color = colors == null
                    ? Color.white
                    : new Color((float)colors[index][0], (float)colors[index][1], (float)colors[index][2],
                        colors[index].Length > 3 ? (float)colors[index][3] : 1f),
            };
        }
    }

    private double[][] ReadAccessor(int index)
    {
        JToken accessor = Array("accessors")[index];

        if (accessor["sparse"] != null || accessor["bufferView"] == null)
            throw new NotSupportedException("Sparse accessors are not supported.");

        int type = (int)accessor["componentType"];
        int count = (int)accessor["count"];
        bool normalized = (bool?)accessor["normalized"] ?? false;
        int size = (string)accessor["type"] switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, _ => 4 };
        int width = type is 5120 or 5121 ? 1 : type is 5122 or 5123 ? 2 : 4;

        JToken view = Array("bufferViews")[(int)accessor["bufferView"]];
        int offset = ((int?)view["byteOffset"] ?? 0) + ((int?)accessor["byteOffset"] ?? 0);
        int stride = (int?)view["byteStride"] ?? width * size;
        double[][] result = new double[count][];

        for (int i = 0; i < count; i++)
        {
            result[i] = new double[size];

            for (int c = 0; c < size; c++)
            {
                int at = offset + i * stride + c * width;
                result[i][c] = type switch
                {
                    5120 => normalized ? Math.Max((sbyte)_binary[at] / 127.0, -1) : (sbyte)_binary[at],
                    5121 => normalized ? _binary[at] / 255.0 : _binary[at],
                    5122 => normalized ? Math.Max(BitConverter.ToInt16(_binary, at) / 32767.0, -1) : BitConverter.ToInt16(_binary, at),
                    5123 => normalized ? BitConverter.ToUInt16(_binary, at) / 65535.0 : BitConverter.ToUInt16(_binary, at),
                    5125 => BitConverter.ToUInt32(_binary, at),
                    _ => BitConverter.ToSingle(_binary, at),
                };
            }
        }

        return result;
    }
}