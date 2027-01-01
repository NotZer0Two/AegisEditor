using System;
using System.Collections.Generic;
using System.IO;
using AegisEditor.API.Features.Importers;
using AegisEditor.API.Features.Spawnable;
using AegisEditor.Editor.API.Features;
using UnityEditor;
using UnityEngine;

namespace AegisEditor.Editor.Importer.Glb;

/// <summary>
/// Options of the GLB import.
/// </summary>
[Serializable]
public sealed class GlbSettings
{
    private const string Key = "AegisEditor.GlbSettings.2";

    /// <summary>
    /// Multiplier applied to the model size.
    /// </summary>
    public float Scale = 1f;

    /// <summary>
    /// Primitive budget, larger models are reduced to fit.
    /// </summary>
    public int MaxPrimitives = 1500;

    /// <summary>
    /// How many times a triangle can be split to keep texture detail.
    /// </summary>
    public int TextureDetail;

    /// <summary>
    /// Color difference that causes a split.
    /// </summary>
    public float DetailThreshold = 0.12f;

    /// <summary>
    /// Colors closer than this become one.
    /// </summary>
    public float ColorMerge = 0.08f;

    /// <summary>
    /// Allowed shape error, in percent of the model size.
    /// </summary>
    public float Simplify = 1f;

    /// <summary>
    /// Whether the primitives have colliders.
    /// </summary>
    public bool Collidable;

    /// <summary>
    /// Duplicates every face, doubling the cost.
    /// </summary>
    public bool DoubleSided;

    /// <summary>
    /// Adds a culling parent around the model.
    /// </summary>
    public bool Culling = true;

    /// <summary>
    /// Loads the saved options.
    /// </summary>
    public static GlbSettings Load() =>
        JsonUtility.FromJson<GlbSettings>(EditorPrefs.GetString(Key, "{}")) ?? new GlbSettings();

    /// <summary>
    /// Saves the options.
    /// </summary>
    public void Save() => EditorPrefs.SetString(Key, JsonUtility.ToJson(this));
}

/// <summary>
/// Imports a GLB model as colored primitives.
/// </summary>
internal sealed class GlbImporter : Importer<List<GlbShape>>
{
    /// <inheritdoc />
    public override string Name => "GLB";

    private GlbSettings _settings;

    /// <inheritdoc />
    public override bool CanImport(string path) =>
        File.Exists(path) && path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    protected override string GetBundleName(string path) => Path.GetFileNameWithoutExtension(path);

    /// <inheritdoc />
    protected override List<GlbShape> Parse(string path)
    {
        _settings = GlbSettings.Load();
        if (!GlbSettingsWindow.Prompt(_settings))
            return null;

        GlbReader reader = GlbReader.Read(path);

        try
        {
            EditorUtility.DisplayProgressBar("GLB", "Converting", 0.3f);

            List<GlbFace> faces = GlbBaker.Bake(reader.Triangles, _settings.TextureDetail,
                _settings.DetailThreshold, _settings.ColorMerge);

            if (faces.Count == 0)
                throw new InvalidDataException("The model has no visible triangles.");

            Bounds bounds = new(faces[0].A, Vector3.zero);
            foreach (GlbFace face in faces)
            {
                bounds.Encapsulate(face.A);
                bounds.Encapsulate(face.B);
                bounds.Encapsulate(face.C);
            }

            Vector3 pivot = new(bounds.center.x, bounds.min.y, bounds.center.z);

            for (int i = 0; i < faces.Count; i++)
            {
                GlbFace face = faces[i];
                face.A = (face.A - pivot) * _settings.Scale;
                face.B = (face.B - pivot) * _settings.Scale;
                face.C = (face.C - pivot) * _settings.Scale;
                faces[i] = face;
            }

            float weld = Mathf.Max(bounds.size.magnitude * _settings.Scale * 0.00001f, 0.000001f);
            GlbReducer reducer = new(faces, weld);
            GlbFitter fitter = new();
            List<GlbShape> shapes = fitter.Fit(new List<GlbFace>(reducer.Faces()), _settings.DoubleSided);
            int budget = Mathf.Max(4, _settings.MaxPrimitives);

            if (_settings.Simplify > 0f)
            {
                double tolerance = bounds.size.magnitude * _settings.Scale * _settings.Simplify * 0.01f;
                reducer.Reduce(4, tolerance * tolerance);

                List<GlbShape> simplified = fitter.Fit(new List<GlbFace>(reducer.Faces()), _settings.DoubleSided);
                if (simplified.Count < shapes.Count)
                    shapes = simplified;
            }

            while (shapes.Count > budget && reducer.Count > 4)
            {
                EditorUtility.DisplayProgressBar("GLB", $"Reducing {shapes.Count} primitives", 0.6f);

                int before = reducer.Count;
                reducer.Reduce(Mathf.Max(4, (int)(before * (float)budget / shapes.Count * 0.98f)));

                if (reducer.Count == before)
                    break;

                shapes = fitter.Fit(new List<GlbFace>(reducer.Faces()), _settings.DoubleSided);
            }

            Debug.Log($"[GLB] {reader.Triangles.Count} triangles -> {shapes.Count} primitives.");
            return shapes;
        }
        finally
        {
            reader.DestroyTextures();
            EditorUtility.ClearProgressBar();
        }
    }

    /// <inheritdoc />
    protected override void Build(List<GlbShape> data, ImportContext context)
    {
        GameObject root = new(Path.GetFileNameWithoutExtension(context.SourcePath));
        root.transform.SetParent(context.Bundle.transform, false);
        Undo.RegisterCreatedObjectUndo(root, "Import GLB");

        Bounds bounds = new();
        for (int i = 0; i < data.Count; i++)
        {
            GlbShape shape = data[i];

            if (i == 0)
                bounds = new Bounds(shape.Position, Vector3.zero);
            else
                bounds.Encapsulate(shape.Position);

            bounds.Encapsulate(shape.Position + Vector3.one * (shape.Scale.magnitude * 0.5f));
            bounds.Encapsulate(shape.Position - Vector3.one * (shape.Scale.magnitude * 0.5f));
        }

        Vector3 offset = _settings.Culling ? bounds.center : Vector3.zero;
        root.transform.localPosition = offset;

        if (_settings.Culling)
        {
            AegisCullingParent culling = root.AddComponent<AegisCullingParent>();
            culling.InitializeInEditor();
            culling.boundsCollider.size = bounds.size;
        }

        try
        {
            for (int i = 0; i < data.Count; i++)
            {
                if (i % 50 == 0)
                    EditorUtility.DisplayProgressBar("GLB", "Creating primitives", (float)i / data.Count);

                Create(data[i], root.transform, offset);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private void Create(GlbShape shape, Transform parent, Vector3 offset)
    {
        GameObject created = new(shape.Type.ToString());
        created.transform.SetParent(parent, false);
        created.transform.localPosition = shape.Position - offset;
        created.transform.localRotation = shape.Rotation;
        created.transform.localScale = shape.Scale;

        AegisPrimitive primitive = created.AddComponent<AegisPrimitive>();
        primitive.PrimitiveType = shape.Type;
        primitive.Color = shape.Color;
        primitive.IsCollidable = _settings.Collidable;
        primitive.InitializeInEditor();
    }
}