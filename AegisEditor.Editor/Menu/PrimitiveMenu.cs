using AegisEditor.API.Enum;
using AegisEditor.API.Extensions;
using AegisEditor.Editor.Extensions;
using UnityEditor;

namespace AegisEditor.Editor.Menu;

/// <summary>
/// Primitive Menu.
/// </summary>
public static class PrimitiveMenu
{
    private const string Path = "/Primitives";
    
    [MenuItem(Editor.Path + Path + "/Quad")]
    private static void OnCreateQuadPrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Quad);

    [MenuItem(Editor.Path + Path + "/Cube")]
    private static void OnCreateCubePrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Cube);

    [MenuItem(Editor.Path + Path + "/Plane")]
    private static void OnCreatePlanePrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Plane);

    [MenuItem(Editor.Path + Path + "/Sphere")]
    private static void OnCreateSpherePrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Sphere);

    [MenuItem(Editor.Path + Path + "/Capsule")]
    private static void OnCreateCapsulePrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Capsule);

    [MenuItem(Editor.Path + Path + "/Cylinder")]
    private static void OnCreateCylinderPrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Cylinder);

    [MenuItem(Editor.Path + Path + "/Cone")]
    private static void OnCreateConePrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Cone);

    [MenuItem(Editor.Path + Path + "/Triangle")]
    private static void OnCreateTrianglePrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Triangle);

    [MenuItem(Editor.Path + Path + "/Triangle Solid")]
    private static void OnCreateTriangleSolidPrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.TriangleSolid);

    [MenuItem(Editor.Path + Path + "/Triangle 90")]
    private static void OnCreateTriangle90Primitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Triangle90);

    [MenuItem(Editor.Path + Path + "/Triangle 90 Solid")]
    private static void OnCreateTriangle90SolidPrimitive() => BundleExtensions.GetBundle()?.AddPrimitive(Selection.activeTransform, SpawnablePrimitive.Triangle90Solid);
}