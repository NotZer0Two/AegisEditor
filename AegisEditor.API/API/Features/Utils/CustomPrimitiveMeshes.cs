using System;
using AegisEditor.API.Enum;
using UnityEditor;
using UnityEngine;

namespace AegisEditor.API.Features.Utils;

/// <summary>
/// Mesh loading and helpers for custom <see cref="SpawnablePrimitive"/> types.
/// </summary>
public static class CustomPrimitiveMeshes
{
    private const string MeshFolder = "Packages/it.pyyra.aegiseditor/Assets/Mesh/Primitives/";

    /// <summary>
    /// If the primitive has no Unity built-in equivalent.
    /// </summary>
    public static bool IsCustom(this SpawnablePrimitive primitive) => primitive >= SpawnablePrimitive.Cone;

    /// <summary>
    /// If the primitive mesh is a single sided flat surface.
    /// </summary>
    public static bool IsFlat(this SpawnablePrimitive primitive) =>
        primitive is SpawnablePrimitive.Plane or SpawnablePrimitive.Quad or SpawnablePrimitive.Triangle or SpawnablePrimitive.Triangle90;

    /// <summary>
    /// Loads the mesh asset for a custom primitive.
    /// </summary>
    public static Mesh Load(SpawnablePrimitive primitive)
    {
        string file = primitive switch
        {
            SpawnablePrimitive.Cone => "Cone.fbx",
            SpawnablePrimitive.Triangle => "Triangle.fbx",
            SpawnablePrimitive.TriangleSolid => "TriangleSolid.fbx",
            SpawnablePrimitive.Triangle90 => "Triangle90.fbx",
            SpawnablePrimitive.Triangle90Solid => "Triangle90Solid.fbx",
            _ => throw new ArgumentOutOfRangeException(nameof(primitive), primitive, null),
        };

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}{file}");

        if (mesh == null)
            throw new InvalidOperationException($"Failed to load mesh: {MeshFolder}{file}");

        return mesh;
    }
}