using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AegisEditor.API.Enum;
using AegisEditor.API.Features.Spawnable;
using AegisEditor.API.Struct;
using UnityEngine;

namespace AegisEditor.LiveImporter.MER.Data;

/// <summary>
/// Turns MER map objects and schematics into AegisEditor objects. Used by both the editor and the server.
/// </summary>
public static class MerBuilder
{
    private const byte Smoothing = 60;

    /// <summary>
    /// Sections of a map file.
    /// </summary>
    public static readonly string[] Sections =
    {
        "primitives", "lights", "doors", "workstations", "item_spawnpoints", "player_spawnpoints", "capybaras",
        "texts", "interactables", "schematics", "scp079_cameras", "shooting_targets", "teleports", "lockers",
        "waypoints",
    };

    private static readonly Dictionary<string, SpawnableDoorType> Doors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Lcz"] = SpawnableDoorType.LightContainment,
        ["LightContainmentDoor"] = SpawnableDoorType.LightContainment,
        ["Hcz"] = SpawnableDoorType.HeavyContainment,
        ["HeavyContainmentDoor"] = SpawnableDoorType.HeavyContainment,
        ["Ez"] = SpawnableDoorType.Entrance,
        ["EntranceDoor"] = SpawnableDoorType.Entrance,
        ["Bulkdoor"] = SpawnableDoorType.BulkDoor,
        ["HeavyBulkDoor"] = SpawnableDoorType.BulkDoor,
        ["Gate"] = SpawnableDoorType.GateDoor,
    };

    private static readonly Dictionary<string, SpawnableLockerType> Lockers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Pedestal"] = SpawnableLockerType.Scp500Pedestal,
        ["PedestalScp500"] = SpawnableLockerType.Scp500Pedestal,
        ["LargeGun"] = SpawnableLockerType.LargeGunLocker,
        ["RifleRack"] = SpawnableLockerType.RifleRack,
        ["Misc"] = SpawnableLockerType.MiscLocker,
        ["Medkit"] = SpawnableLockerType.RegularMedkit,
        ["Adrenaline"] = SpawnableLockerType.AdrenalineMedkit,
        ["PedestalScp018"] = SpawnableLockerType.Scp018Pedestal,
        ["PedestalScp207"] = SpawnableLockerType.Scp207Pedestal,
        ["PedestalScp244"] = SpawnableLockerType.Scp244Pedestal,
        ["PedestalScp268"] = SpawnableLockerType.Scp268Pedestal,
        ["PedestalScp1853"] = SpawnableLockerType.Scp1853Pedestal,
        ["PedestalScp2176"] = SpawnableLockerType.Scp2176Pedestal,
        ["PedestalScpScp1576"] = SpawnableLockerType.Scp1576Pedestal,
        ["PedestalAntiScp207"] = SpawnableLockerType.AntiScp207Pedestal,
        ["PedestalScp1344"] = SpawnableLockerType.Scp1344Pedestal,
        ["ExperimentalWeapon"] = SpawnableLockerType.ExperimentalLocker,
    };

    /// <summary>
    /// Builds one object of a map section below the parent.
    /// </summary>
    /// <param name="section">The section name.</param>
    /// <param name="id">The object id.</param>
    /// <param name="data">The object data.</param>
    /// <param name="parent">The parent, positions are local to it.</param>
    /// <param name="schematicsDirectory">The MER schematics folder.</param>
    public static void Build(string section, string id, MerMap data, Transform parent, string schematicsDirectory)
    {
        if (section == "schematics")
        {
            string name = data.Text("schematic_name");
            Transform root = Create(id, data, parent);
            BuildSchematic(Path.Combine(schematicsDirectory, name), name, root);
            return;
        }

        Transform target = Create(id, data, parent);
        GameObject go = target.gameObject;

        switch (section)
        {
            case "primitives":
                Primitive(go, data, data.Enum("primitive_flags", AegisPrimitiveFlags.Collidable | AegisPrimitiveFlags.Visible));
                break;
            case "lights":
                target.localScale = Vector3.one;
                Light(go, data);
                break;
            case "doors":
                AegisDoor door = Add<AegisDoor>(go);
                door.doorType = Doors.TryGetValue(data.Text("door_type", "Lcz"), out SpawnableDoorType type)
                    ? type
                    : SpawnableDoorType.LightContainment;
                door.isOpened = data.Bool("is_open");
                door.RequireAllPermissions = data.Bool("require_all", true);
                door.Permissions = data.Enum("required_permissions", DoorPermissionFlags.None);
                door.Lock = data.Bool("is_locked") ? DoorLockReasonEditor.SpecialDoorFeature : DoorLockReasonEditor.None;
                break;
            case "workstations":
                Add<AegisAssets>(go).Assets = SpawnableAssetType.Workstation;
                break;
            case "shooting_targets":
                Add<AegisAssets>(go).Assets = data.Text("target_type", "ClassD") switch
                {
                    "Binary" => SpawnableAssetType.TargetBinaryObject,
                    "Sport" => SpawnableAssetType.TargetSportObject,
                    _ => SpawnableAssetType.TargetDBoyObject,
                };
                break;
            case "item_spawnpoints":
                target.localScale = Vector3.one;
                for (int i = 0; i < data.Int("number_of_items", 1); i++)
                {
                    Transform item = Create($"{id}-{i}", new MerMap(), target);
                    item.localScale = data.Vector("scale", Vector3.one);
                    Add<AegisItemSpawner>(item.gameObject).Item = data.Enum("item_type", SpawnableItemType.Lantern);
                }

                break;
            case "player_spawnpoints":
                AegisSpawnPoint spawn = Add<AegisSpawnPoint>(go);
                spawn.chance = 100f;
                spawn.Role = data.List("roles").OfType<string>()
                    .Select(r => System.Enum.TryParse(r, true, out SelectableRoles role) ? role : SelectableRoles.None)
                    .Where(r => r != SelectableRoles.None)
                    .ToArray();
                break;
            case "capybaras":
                Add<AegisCapybara>(go).isCollidable = true;
                break;
            case "texts":
                AegisText text = Add<AegisText>(go);
                text.text = data.Text("text", "Custom Text");
                text.displaySize = data.Vector("display_size", text.displaySize);
                break;
            case "interactables":
                Interactable(go, data, "collider_shape");
                break;
            case "scp079_cameras":
                AegisCamera camera = Add<AegisCamera>(go);
                camera.cameraType = data.Text("camera_type", "Lcz") switch
                {
                    "Hcz" => SpawnableCamera.HeavyContainment,
                    "Ez" => SpawnableCamera.Entrance,
                    "EzArm" => SpawnableCamera.EntranceArm,
                    "Sz" => SpawnableCamera.Surface,
                    _ => SpawnableCamera.LightContainment,
                };
                camera.label = data.Text("label", "CustomCamera");
                camera.horizontalConstraint = new Vector2(-90f, 90f);
                camera.verticalConstraint = new Vector2(-60f, 60f);
                camera.zoomConstraint = new Vector2(0f, 1f);
                break;
            case "teleports":
                AegisTriggerTeleport teleport = Teleport(go, data.Vector("scale", Vector3.one));
                target.localScale = Vector3.one;
                teleport.id = id;
                teleport.destinationId = data.List("targets").OfType<string>().FirstOrDefault();
                break;
            case "lockers":
                Locker(go, data);
                break;
            case "waypoints":
                target.localScale = Vector3.one;
                Add<AegisWaypoint>(go).boundsSize = data.Vector("scale", Vector3.one);
                break;
        }
    }

    /// <summary>
    /// Builds a schematic folder below the root.
    /// </summary>
    /// <param name="directory">The folder of the schematic.</param>
    /// <param name="name">The schematic name.</param>
    /// <param name="root">The object receiving the blocks.</param>
    public static void BuildSchematic(string directory, string name, Transform root)
    {
        if (MerDocument.Load(Path.Combine(directory, name + ".json")) is not MerMap data)
            throw new InvalidDataException($"Schematic {name} is not a valid file.");

        Dictionary<int, Transform> objects = new() { [data.Int("RootObjectId")] = root };
        ILookup<int, MerMap> blocks = data.Maps("Blocks").ToLookup(b => b.Int("ParentId"));

        Children(data.Int("RootObjectId"), blocks, objects, directory);
        Teleports(Path.Combine(directory, name + "-Teleports.json"), root, objects);
    }

    private static void Children(int parentId, ILookup<int, MerMap> blocks, Dictionary<int, Transform> objects, string directory)
    {
        foreach (MerMap block in blocks[parentId])
        {
            int id = block.Int("ObjectId");

            if (objects.ContainsKey(id))
                continue;

            Transform created = Create(block.Text("Name", "Block"), block, objects[parentId]);
            objects[id] = created;

            try
            {
                Block(created, block, directory);
            }
            catch (Exception e)
            {
                Debug.LogError($"[MER] Block '{created.name}' (ID={id}) failed: {e}");
            }

            Children(id, blocks, objects, directory);
        }
    }

    private static void Block(Transform target, MerMap block, string directory)
    {
        GameObject go = target.gameObject;
        MerMap properties = block.Map("Properties");

        switch (block.Int("BlockType"))
        {
            case 0:
                if (block.Vector("Scale") == Vector3.zero)
                    target.localScale = Vector3.one;
                break;
            case 1:
                AegisPrimitiveFlags legacy = AegisPrimitiveFlags.Visible;

                if (block.Vector("Scale").x >= 0f)
                    legacy |= AegisPrimitiveFlags.Collidable;

                Primitive(go, properties, properties.Enum("PrimitiveFlags", legacy));
                break;
            case 2:
                target.localScale = Vector3.one;
                Light(go, properties);
                break;
            case 3:
                if (Application.isPlaying && UnityEngine.Random.Range(0, 101) > properties.Float("Chance", 100f))
                    return;

                Add<AegisItemSpawner>(go).Item = properties.Enum("ItemType", SpawnableItemType.Coin);
                break;
            case 4:
                Add<AegisAssets>(go).Assets = SpawnableAssetType.Workstation;
                break;
            case 6:
                AegisTriggerTeleport teleport = Teleport(go, Vector3.one);
                teleport.id = properties.Text("Id", block.Text("ObjectId"));
                teleport.destinationId = properties.List("Targets").OfType<string>().FirstOrDefault();
                break;
            case 7:
                target.localScale = Vector3.one;
                Locker(go, properties);
                break;
            case 8:
                AegisText text = Add<AegisText>(go);
                text.text = properties.Text("Text");

                if (properties.Has("DisplaySize"))
                    text.displaySize = (Vector2)properties.Vector("DisplaySize") * 20f;

                break;
            case 9:
                Interactable(go, properties, "Shape");
                break;
            case 10:
                target.localScale = Vector3.one;
                AegisWaypoint waypoint = Add<AegisWaypoint>(go);
                waypoint.boundsSize = block.Vector("Scale", Vector3.one);
                waypoint.waypointPriority = byte.MaxValue;
                break;
        }

        string animator = block.Text("AnimatorName");

        if (!string.IsNullOrEmpty(animator))
            Animate(go, Path.Combine(directory, animator), animator);
    }

    private static Transform Create(string name, MerMap data, Transform parent)
    {
        Transform target = new GameObject(name).transform;
        Vector3 scale = data.Vector("Scale", Vector3.one);

        target.SetParent(parent, false);
        target.localPosition = data.Vector("Position");
        target.localEulerAngles = data.Vector("Rotation");
        target.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        return target;
    }

    private static T Add<T>(GameObject target) where T : AegisSpawnable
    {
        T spawnable = target.AddComponent<T>();
        spawnable.movementSmoothing = Smoothing;
        return spawnable;
    }

    private static void Primitive(GameObject target, MerMap data, AegisPrimitiveFlags flags)
    {
        AegisPrimitive primitive = Add<AegisPrimitive>(target);
        primitive.PrimitiveType = data.Enum("PrimitiveType", SpawnablePrimitive.Cube);
        primitive.Color = ParseColor(data.Text("Color", "#FF0000"));
        primitive.IsCollidable = (flags & AegisPrimitiveFlags.Collidable) != 0;
        primitive.IsVisible = (flags & AegisPrimitiveFlags.Visible) != 0;
    }

    private static void Light(GameObject target, MerMap data)
    {
        AegisLight light = Add<AegisLight>(target);
        LightType type = data.Enum("LightType", LightType.Point);

        light.LightType = System.Enum.TryParse(type.ToString(), out SpawnableLightType parsed) ? parsed : SpawnableLightType.Point;
        light.Color = ParseColor(data.Text("Color", "white"));
        light.Intensity = data.Float("Intensity", 1f);
        light.Range = data.Float("Range", 1f);
        light.Shape = (LightShapeType)(byte)data.Enum("Shape", LightShape.Cone);
        light.SpotAngle = data.Float("SpotAngle", 30f);
        light.InnerSpotAngle = data.Float("InnerSpotAngle");
        light.ShadowStrength = data.Float("ShadowStrength", data.Float("Strength"));

        if (bool.TryParse(data.Text("Shadows"), out bool shadows))
            light.ShadowType = shadows ? LightShadowType.Soft : LightShadowType.None;
        else
            light.ShadowType = (LightShadowType)(byte)data.Enum("ShadowType", data.Enum("Shadows", LightShadows.Hard));
    }

    private static void Interactable(GameObject target, MerMap data, string shapeKey)
    {
        AegisInteractable interactable = Add<AegisInteractable>(target);
        interactable.Shape = data.Enum(shapeKey, AegisInteractableShape.Box);
        interactable.InteractionDuration = data.Float("InteractionDuration");
        interactable.IsLocked = data.Bool("IsLocked");
    }

    private static AegisTriggerTeleport Teleport(GameObject target, Vector3 size)
    {
        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        collider.size = size;
        return target.AddComponent<AegisTriggerTeleport>();
    }

    private static void Teleports(string path, Transform root, Dictionary<int, Transform> objects)
    {
        if (!File.Exists(path) || MerDocument.Load(path) is not List<object> list)
            return;

        List<(AegisTriggerTeleport Teleport, MerMap Data)> created = new();

        foreach (MerMap data in list.OfType<MerMap>())
        {
            Transform parent = objects.TryGetValue(data.Int("ParentId"), out Transform found) ? found : root;
            Transform target = Create(data.Text("Name", "Teleport"), data, parent);
            AegisTriggerTeleport teleport = Teleport(target.gameObject, Vector3.one);

            foreach (string role in data.List("AllowedRoles").OfType<string>())
            {
                if (System.Enum.TryParse(role, out SelectableRoles parsed))
                    teleport.allowedRoles.Add(parsed);
            }

            objects[data.Int("ObjectId")] = target;
            created.Add((teleport, data));
        }

        foreach ((AegisTriggerTeleport teleport, MerMap data) in created)
        {
            MerMap first = data.Maps("TargetTeleporters").FirstOrDefault();

            if (first != null && objects.TryGetValue(first.Int("Id"), out Transform destination))
                teleport.destination = destination.gameObject;
        }
    }

    private static void Locker(GameObject target, MerMap data)
    {
        AegisLocker locker = Add<AegisLocker>(target);
        locker.lockerType = Lockers.TryGetValue(data.Text("LockerType", "PedestalScp500"), out SpawnableLockerType type)
            ? type
            : SpawnableLockerType.MiscLocker;

        locker.LootPool = data.Maps("Loot").Select(l => new LockerLoot
        {
            ItemType = l.Enum("TargetItem", SpawnableItemType.Coin),
            MinSpawn = l.Int("MinPerChamber", 1),
            MaxSpawn = l.Int("MaxPerChamber", 1),
            Weight = l.Int("ProbabilityPoints", 1),
            MaxLootRepeats = l.Int("RemainingUses", 1),
        }).ToList();

        List<MerMap> chambers = data.Maps("Chambers").ToList();

        locker.Slots = LockerLayouts.Get(locker.lockerType).Slots
            .Where(def => def.Chambers[0] < chambers.Count)
            .Select(def =>
            {
                LockerSlot slot = LockerSlot.From(def);
                MerMap chamber = chambers[def.Chambers[0]];

                slot.Data.keycardPermissions = chamber.Enum("RequiredPermissions", DoorPermissionFlags.None);
                slot.Data.validItemTypes = chamber.List("AcceptableItems").OfType<string>()
                    .Select(i => System.Enum.TryParse(i, true, out SpawnableItemType item) ? item : SpawnableItemType.None)
                    .Where(i => i != SpawnableItemType.None)
                    .ToList();
                return slot;
            })
            .ToList();
    }

    private static void Animate(GameObject target, string path, string name)
    {
        AssetBundle bundle = AssetBundle.GetAllLoadedAssetBundles().FirstOrDefault(b => b.name == name);

        if (bundle == null && File.Exists(path))
            bundle = AssetBundle.LoadFromFile(path);

        RuntimeAnimatorController controller = bundle == null
            ? null
            : bundle.LoadAllAssets<RuntimeAnimatorController>().FirstOrDefault();

        if (controller != null)
            target.AddComponent<Animator>().runtimeAnimatorController = controller;
    }

    private static Color ParseColor(string text)
    {
        Color fallback = Color.magenta * 3f;
        string[] parts = text.Split(':');

        if (parts.Length >= 4)
        {
            float[] values = new float[4];

            for (int i = 0; i < 4; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                    return fallback;
            }

            return new Color(values[0] / 255f, values[1] / 255f, values[2] / 255f, values[3]);
        }

        if (text.Length is 6 or 8 && text[0] != '#' && text.All(Uri.IsHexDigit))
            text = "#" + text;

        return ColorUtility.TryParseHtmlString(text, out Color color) ? color : fallback;
    }
}
