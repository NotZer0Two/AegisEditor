using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AegisEditor.Editor.Importer.Glb;

internal struct GlbFace
{
    public Vector3 A, B, C;
    public Color32 Color;
}

/// <summary>
/// Turns textured triangles into flat colored faces, splitting the ones with visible detail.
/// </summary>
internal static class GlbBaker
{
    private const int Samples = 4;
    private const int MaxFaces = 200000;

    public static List<GlbFace> Bake(List<GlbTriangle> triangles, int detail, float threshold, float merge)
    {
        List<GlbFace> faces = new();

        foreach (GlbTriangle triangle in triangles)
            Bake(triangle, detail, threshold, faces);

        Merge(faces, merge);
        return faces;
    }

    private static void Bake(GlbTriangle triangle, int depth, float threshold, List<GlbFace> faces)
    {
        List<Color> colors = new();
        int total = 0;

        for (int i = 0; i < Samples; i++)
        {
            for (int j = 0; j < Samples - i; j++)
            {
                float u = (i + 1f / 3f) / Samples;
                float v = (j + 1f / 3f) / Samples;
                total++;

                Color color = Sample(triangle, u, v);
                if (triangle.Material.AlphaMode != "MASK" || color.a >= triangle.Material.Cutoff)
                    colors.Add(color);
            }
        }

        if (colors.Count == 0)
            return;

        Color mean = Color.clear;
        foreach (Color color in colors)
            mean += color;

        mean /= colors.Count;

        int outliers = total - colors.Count;
        foreach (Color color in colors)
        {
            if (Difference(color, mean) > threshold)
                outliers++;
        }

        if (depth > 0 && outliers >= total / 5 && faces.Count < MaxFaces)
        {
            GlbVertex ab = GlbVertex.Middle(triangle.A, triangle.B);
            GlbVertex bc = GlbVertex.Middle(triangle.B, triangle.C);
            GlbVertex ca = GlbVertex.Middle(triangle.C, triangle.A);

            foreach ((GlbVertex a, GlbVertex b, GlbVertex c) in new[]
                     {
                         (triangle.A, ab, ca), (ab, triangle.B, bc), (ca, bc, triangle.C), (ab, bc, ca),
                     })
            {
                Bake(new GlbTriangle { A = a, B = b, C = c, Material = triangle.Material },
                    depth - 1, threshold, faces);
            }

            return;
        }

        if (colors.Count * 2 < total)
            return;

        if (triangle.Material.AlphaMode != "BLEND")
            mean.a = 1f;

        faces.Add(new GlbFace
        {
            A = triangle.A.Position,
            B = triangle.B.Position,
            C = triangle.C.Position,
            Color = mean,
        });
    }

    private static Color Sample(GlbTriangle triangle, float u, float v)
    {
        GlbMaterial material = triangle.Material;
        float w = 1f - u - v;

        Color vertex = triangle.A.Color * w + triangle.B.Color * u + triangle.C.Color * v;
        Color color = (material.Factor * vertex).gamma;

        if (material.Texture == null)
            return color;

        Vector2 uv = triangle.A.Uv * w + triangle.B.Uv * u + triangle.C.Uv * v;
        uv = material.Offset + Vector2.Scale(uv, material.Scale);

        return color * material.Texture.GetPixelBilinear(Wrap(uv.x, material.WrapS), 1f - Wrap(uv.y, material.WrapT));
    }

    private static float Wrap(float value, int mode) => mode switch
    {
        33071 => Mathf.Clamp01(value),
        33648 => Mathf.PingPong(value, 1f),
        _ => Mathf.Repeat(value, 1f),
    };

    private static float Difference(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a));

    private static void Merge(List<GlbFace> faces, float merge)
    {
        List<Color> palette = new();

        foreach (int i in Enumerable.Range(0, faces.Count).OrderByDescending(i => Area(faces[i])))
        {
            GlbFace face = faces[i];
            Color color = face.Color;
            int match = palette.FindIndex(p => Difference(p, color) <= merge);

            if (match < 0)
                palette.Add(color);
            else
                face.Color = palette[match];

            faces[i] = face;
        }
    }

    private static float Area(GlbFace face) => Vector3.Cross(face.B - face.A, face.C - face.A).magnitude;
}