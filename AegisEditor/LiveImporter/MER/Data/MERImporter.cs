using System;
using System.IO;
using System.Linq;
using AegisEditor.API.Enum.Map;
using AegisEditor.API.Features.Importers;
using AegisEditor.API.Features.ScriptableObjects;
using AegisEditor.API.Features.ServerSided.Editor;
using AegisEditor.API.Features.Spawnable;
using UnityEngine;

namespace AegisEditor.LiveImporter.MER.Data;

/// <summary>
/// Imports MER schematic folders, map files and folders of map files.
/// A map creates one prefab per room, each with its spawn location.
/// </summary>
public sealed class MERImporter : Importer<string>
{
    /// <inheritdoc />
    public override string Name => "MER";

    /// <inheritdoc />
    public override bool CanImport(string path) =>
        IsSchematic(path) || IsMap(path) || (Directory.Exists(path) && Directory.GetFiles(path, "*.yml").Length > 0);

    /// <inheritdoc />
    protected override string Parse(string path) => path;

    /// <inheritdoc />
    protected override string GetBundleName(string path) => Path.GetFileNameWithoutExtension(FirstFile(path));

    /// <inheritdoc />
    protected override void Build(string path, ImportContext context)
    {
        if (IsSchematic(path))
        {
            MerBuilder.BuildSchematic(path, Path.GetFileName(path), context.Bundle.transform);
            Initialize(context);
            return;
        }

        string[] files = IsMap(path) ? new[] { path } : Directory.GetFiles(path, "*.yml");

        for (int i = 0; i < files.Length; i++)
            BuildMap(files[i], i == 0 ? context : null);
    }

    private static bool IsSchematic(string path) =>
        Directory.Exists(path) && File.Exists(Path.Combine(path, Path.GetFileName(path) + ".json"));

    private static bool IsMap(string path) =>
        File.Exists(path) && path.EndsWith(".yml", StringComparison.OrdinalIgnoreCase);

    private static string FirstFile(string path) =>
        Directory.Exists(path) && !IsSchematic(path) ? Directory.GetFiles(path, "*.yml")[0] : path;

    private void BuildMap(string file, ImportContext first)
    {
        if (MerDocument.Load(file) is not MerMap map)
            throw new InvalidDataException($"{file} is not a map file.");

        string mapName = Path.GetFileNameWithoutExtension(file);
        string schematics = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(file)))!, "Schematics");

        var groups = MerBuilder.Sections
            .SelectMany(section => map.Map(section)
                .Where(pair => pair.Value is MerMap)
                .Where(pair => section != "doors" || IsGeneratedId(pair.Key))
                .Select(pair => (Section: section, Id: pair.Key, Data: (MerMap)pair.Value)))
            .GroupBy(entry => GetRoomType(entry.Data.Text("room", "Unknown")));

        foreach (var group in groups)
        {
            string name = group.Key == RoomType.Unknown ? mapName : $"{mapName}_{group.Key}";
            ImportContext context = first ?? ImportContext.Create(file, name, false);
            first = null;

            foreach ((string section, string id, MerMap data) in group)
            {
                try
                {
                    MerBuilder.Build(section, id, data, context.Bundle.transform, schematics);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[{Name}] {mapName} {section}/{id}: {e.Message}");
                }
            }

            Initialize(context);

            SchematicData location = new() { Room = group.Key.ToString() };
            location.SetTransform(Vector3.zero, Vector3.zero, Vector3.one);
            
            RoomType room = location.GetRoom();
            SchematicSpawnpoint spawnpoint;

            if (room == RoomType.Unknown)
            {
                FixedSpawnpointLocation fixedLocation = ScriptableObject.CreateInstance<FixedSpawnpointLocation>();
                fixedLocation.Position = location.GetPosition();
                fixedLocation.Rotation = location.GetRotation();
                spawnpoint = fixedLocation;
            }
            else
            {
                RoomSpawnpointLocation roomLocation = ScriptableObject.CreateInstance<RoomSpawnpointLocation>();
                roomLocation.Room = room;
                roomLocation.LocalPosition = location.GetPosition();
                roomLocation.LocalRotation = location.GetRotation();
                spawnpoint = roomLocation;
            }
            
            spawnpoint.Scale = location.GetScale();
        }
    }

    private static void Initialize(ImportContext context)
    {
        foreach (AegisSpawnable spawnable in context.Bundle.GetComponentsInChildren<AegisSpawnable>(true))
        {
            spawnable.InitializeInEditor();

            if (spawnable is AegisPrimitive primitive && primitive.ObjectRenderer != null)
                primitive.ObjectRenderer.enabled = primitive.IsVisible;
        }
    }

    private static bool IsGeneratedId(string id) => id.Length == 8 && id.All(Uri.IsHexDigit);

    private static RoomType GetRoomType(string room)
    {
        string[] split = room.Split('_');

        if (split.Length != 3)
            return RoomType.Unknown;

        if (split[2] == "Pocket")
            return RoomType.PocketWorld;

        if (split[2] != "Unnamed")
            return System.Enum.TryParse(split[2], true, out RoomType named) ? named : RoomType.Unknown;

        string zone = split[0] switch
        {
            "LightContainment" => "Lcz",
            "HeavyContainment" => "Hcz",
            _ => "Ez",
        };

        string shape = split[1] switch
        {
            "Straight" => "Straight",
            "Curve" => "Curve",
            "TShape" => zone switch { "Lcz" => "TCross", "Hcz" => "ThreeWayIntersection", _ => "ThreeWay" },
            "XShape" => "Crossing",
            _ => null,
        };

        return System.Enum.TryParse(zone + shape, out RoomType type) ? type : RoomType.Unknown;
    }
}
