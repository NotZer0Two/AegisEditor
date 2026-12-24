using System.IO;
using AegisEditor.API.Features.Importers;
using AegisEditor.LiveImporter.MER.Data;
using UnityEngine;

namespace AegisEditor.Importers;

/// <summary>
/// Spawns a MER schematic folder as its own prefab.
/// </summary>
public sealed class MerSchematicImporter : LiveImporter<string>
{
    /// <inheritdoc />
    public override string Name => "MER schematic";

    /// <inheritdoc />
    public override bool CanImport(string path) => Directory.Exists(path) && File.Exists(JsonPath(path));

    /// <inheritdoc />
    protected override string Parse(string path) => path;

    /// <inheritdoc />
    protected override void Build(string directory, LiveImportContext context)
    {
        string name = Path.GetFileName(directory);
        context.Watch(JsonPath(directory));

        Transform root = context.Create(name, context.Position, context.Rotation, context.Scale);
        MerBuilder.BuildSchematic(directory, name, root);
    }

    private static string JsonPath(string directory) => Path.Combine(directory, Path.GetFileName(directory) + ".json");
}
