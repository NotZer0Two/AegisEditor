using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AegisEditor.API.Extensions;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace AegisEditor.API.Features.Importers;

/// <summary>
/// State shared by every importer during one import. Prefabs are spawned once everything is built.
/// </summary>
public sealed class LiveImportContext
{
    private readonly List<(GameObject Template, Vector3 Position, Quaternion Rotation, Vector3 Scale)> _pending;
    private readonly HashSet<string> _sources;

    internal LiveImportContext(string sourcePath) : this(sourcePath, Vector3.zero, Quaternion.identity, Vector3.one, new(), new())
    {
    }

    private LiveImportContext(string sourcePath, Vector3 position, Quaternion rotation, Vector3 scale,
        List<(GameObject, Vector3, Quaternion, Vector3)> pending, HashSet<string> sources)
    {
        SourcePath = sourcePath;
        Position = position;
        Rotation = rotation;
        Scale = scale;
        _pending = pending;
        _sources = sources;
    }

    /// <summary>
    /// The imported file or folder.
    /// </summary>
    public string SourcePath { get; }

    /// <summary>
    /// Where the source has to be placed.
    /// </summary>
    public Vector3 Position { get; }

    /// <summary>
    /// How the source has to be rotated.
    /// </summary>
    public Quaternion Rotation { get; }

    /// <summary>
    /// How the source has to be scaled.
    /// </summary>
    public Vector3 Scale { get; }

    /// <summary>
    /// Objects created so far.
    /// </summary>
    public int Count => _pending.Count;

    internal IReadOnlyCollection<string> Sources => _sources;

    /// <summary>
    /// Marks a file as part of the import, changing it reloads the import.
    /// </summary>
    public void Watch(string file) => _sources.Add(file);

    /// <summary>
    /// Creates the root of a new prefab.
    /// </summary>
    public Transform Create(string name, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        GameObject template = new(name);
        template.SetActive(false);
        _pending.Add((template, position, rotation, scale));
        return template.transform;
    }

    /// <summary>
    /// Imports another source at a pose with the importer that accepts it.
    /// </summary>
    public void Import(string path, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        LiveImporter importer = LiveImporterRegistry.Find(path)
                                ?? throw new FileNotFoundException($"No importer accepts {path}.");

        importer.Import(new LiveImportContext(path, position, rotation, scale, _pending, _sources));
    }

    internal List<PrefabInfo> Spawn()
    {
        List<PrefabInfo> prefabs = new();

        foreach ((GameObject template, Vector3 position, Quaternion rotation, Vector3 scale) in _pending)
        {
            PrefabInfo prefab = BundleInfo.Runtime.CreateRuntimePrefab(template.name, template);

            if (!prefab.Spawn(position, rotation.eulerAngles, scale, null, false))
            {
                Logger.Error($"Failed to spawn \"{template.name}\".");
                prefab.Unload();
                continue;
            }

            prefabs.Add(prefab);
            prefab.ShowAll();
        }

        _pending.Clear();
        return prefabs;
    }

    internal void Discard()
    {
        foreach (GameObject template in _pending.Select(p => p.Template))
            UnityEngine.Object.Destroy(template);

        _pending.Clear();
    }

    internal DateTime LastWrite() => _sources.Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max();
}
