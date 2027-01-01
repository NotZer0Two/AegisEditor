using AegisEditor.API.Enum;
using AegisEditor.API.Extensions;
using AegisEditor.Editor.Extensions;
using UnityEditor;

namespace AegisEditor.Editor.Menu;

/// <summary>
/// Door Menu.
/// </summary>
public static class DoorMenu
{
    private const string Path = "/Doors";

    [MenuItem(Editor.Path + Path + "/Light Containment")]
    private static void OnAddDoorLightContainment() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.LightContainment);

    [MenuItem(Editor.Path + Path + "/Heavy Containment")]
    private static void OnAddDoorHeavyContainment() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.HeavyContainment);

    [MenuItem(Editor.Path + Path + "/Bulk Door")]
    private static void OnAddDoorBulkDoor() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.BulkDoor);

    [MenuItem(Editor.Path + Path + "/Entrance")]
    private static void OnAddDoorEntrance() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.Entrance);

    [MenuItem(Editor.Path + Path + "/914 Door")]
    private static void OnAddDoor914() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.Door914);

    [MenuItem(Editor.Path + Path + "/Garage Door White")]
    private static void OnAddGarageDoorWhite() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.GarageDoorWhite);

    [MenuItem(Editor.Path + Path + "/Garage Door White Tall")]
    private static void OnAddGarageDoorWhiteTall() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.GarageDoorWhiteTall);

    [MenuItem(Editor.Path + Path + "/Garage Door Yellow")]
    private static void OnAddGarageDoorYellow() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.GarageDoorYellow);

    [MenuItem(Editor.Path + Path + "/Keycard Pryable Gate Door")]
    private static void OnAddGateDoor() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.GateDoor);

    [MenuItem(Editor.Path + Path + "/SZ Exterior Double Door")]
    private static void OnAddSZExteriorDouble() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.SZ_Exterior_Double);

    [MenuItem(Editor.Path + Path + "/SZ Exterior Single Door")]
    private static void OnAddSZExteriorSingle() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.SZ_Exterior_Single);

    [MenuItem(Editor.Path + Path + "/SZ Interior Single Door")]
    private static void OnAddSZInteriorSingle() => BundleExtensions.GetBundle()?.AddDoor(Selection.activeTransform, SpawnableDoorType.SZ_Interior_Single);
}