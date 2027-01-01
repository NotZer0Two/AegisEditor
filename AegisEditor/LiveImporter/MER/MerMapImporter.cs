using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AegisEditor.API.Features.Importers;
using AegisEditor.LiveImporter.MER.Data;
using Interactables.Interobjects.DoorUtils;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Paths;
using MapGeneration;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace AegisEditor.LiveImporter.MER;

/// <summary>
/// MER importer
/// </summary>
public sealed class MerMapImporter : LiveImporter<MerMap>
{
    /// <summary>
    /// The MER folder.
    /// </summary>
    public static string Root => Path.Combine(PathManager.Configs.FullName, "MER");

    /// <summary>
    /// The maps folder.
    /// </summary>
    public static string MapsDirectory => Path.Combine(Root, "Maps");

    /// <summary>
    /// The schematics folder.
    /// </summary>
    public static string SchematicsDirectory => Path.Combine(Root, "Schematics");
    
    /// <inheritdoc />
    public override string Name => "MER map";

    /// <inheritdoc />
    public override bool CanImport(string path) =>
        File.Exists(path) && path.EndsWith(".yml", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    protected override MerMap Parse(string path) => MerDocument.Load(path) as MerMap;

    /// <inheritdoc />
    protected override void Build(MerMap map, LiveImportContext context)
    {
        context.Watch(context.SourcePath);

        string mapName = Path.GetFileNameWithoutExtension(context.SourcePath);
        Dictionary<string, Transform> roots = new();

        foreach (string section in MerBuilder.Sections)
        {
            foreach (KeyValuePair<string, object> pair in map.Map(section))
            {
                if (pair.Value is not MerMap data || (section == "doors" && TrySetupVanillaDoor(pair.Key, data)))
                    continue;

                try
                {
                    foreach (Room room in Rooms(data))
                    {
                        if (section == "schematics")
                            SpawnSchematic(data, room, context);
                        else
                            MerBuilder.Build(section, pair.Key, data, GetRoot(mapName, room, roots, context),
                                SchematicsDirectory);
                    }
                }
                catch (Exception e)
                {
                    Logger.Error($"[{Name}] \"{mapName}\" {section}/{pair.Key}: {e.Message}");
                }
            }
        }
    }

    private static void SpawnSchematic(MerMap data, Room room, LiveImportContext context)
    {
        Vector3 position = data.Vector("position");
        Quaternion rotation = Quaternion.Euler(data.Vector("rotation"));

        if (room != null)
        {
            position = room.Transform.TransformPoint(position);
            rotation = room.Transform.rotation * rotation;
        }

        context.Import(Path.Combine(SchematicsDirectory, data.Text("schematic_name")),
            position, rotation, data.Vector("scale", Vector3.one));
    }

    private static Transform GetRoot(string mapName, Room room, Dictionary<string, Transform> roots, LiveImportContext context)
    {
        string key = room == null ? mapName : $"{mapName}-{room.Name}-{room.Base.GetInstanceID()}";

        if (!roots.TryGetValue(key, out Transform root))
        {
            roots[key] = root = room == null
                ? context.Create(key, Vector3.zero, Quaternion.identity, Vector3.one)
                : context.Create(key, room.Transform.position, room.Transform.rotation, Vector3.one);
        }

        return root;
    }

    private static IEnumerable<Room> Rooms(MerMap data)
    {
        string[] split = data.Text("room", "Unknown").Split('_');

        if (split.Length != 3
            || !Enum.TryParse(split[0], true, out FacilityZone zone)
            || !Enum.TryParse(split[1], true, out RoomShape shape)
            || !Enum.TryParse(split[2], true, out RoomName roomName)
            || roomName == RoomName.SzExterior)
            return new Room[] { null };

        List<Room> rooms = Room.List.Where(r => r.Base != null && r.Zone == zone && r.Shape == shape && r.Name == roomName).ToList();
        int index = data.Int("index", -1);

        return index < 0 ? rooms : rooms.Skip(index).Take(1);
    }

    private static bool TrySetupVanillaDoor(string id, MerMap data)
    {
        Door door = Door.Get(id);

        if (door == null)
            return false;

        door.Base.NetworkTargetState = data.Bool("is_open");
        door.Base.ServerChangeLock(DoorLockReason.SpecialDoorFeature, data.Bool("is_locked"));
        door.Base.RequiredPermissions = new DoorPermissionsPolicy(
            data.Enum("required_permissions", DoorPermissionFlags.None), data.Bool("require_all", true));
        return true;
    }
}
