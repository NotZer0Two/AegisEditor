using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LabApi.Loader.Features.Paths;
using MEC;
using Logger = LabApi.Features.Console.Logger;

namespace AegisEditor.API.Features.Importers;

/// <summary>
/// Finds the live importers, tracks what they spawned and reloads it when its files change.
/// </summary>
public static class LiveImporterRegistry
{
    private sealed class Loaded(LiveImportContext context, List<PrefabInfo> prefabs)
    {
        public readonly LiveImportContext Context = context;
        public readonly List<PrefabInfo> Prefabs = prefabs;
        public DateTime Written = context.LastWrite();
    }

    private static readonly Dictionary<string, Loaded> Imports = new(StringComparer.OrdinalIgnoreCase);
    private static List<LiveImporter> _importers;
    private static CoroutineHandle _watcher;

    /// <summary>
    /// All discovered and registered importers.
    /// </summary>
    public static IReadOnlyList<LiveImporter> Importers => _importers ??= AegisPlugin.Assembly.GetTypes()
        .Where(t => !t.IsAbstract && typeof(LiveImporter).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
        .Select(t => (LiveImporter)Activator.CreateInstance(t))
        .ToList();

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

    /// <summary>
    /// Adds an importer from another assembly.
    /// </summary>
    public static void Register(LiveImporter importer)
    {
        _ = Importers;
        _importers.Add(importer);
    }

    /// <summary>
    /// Gets the importer that accepts the path, null if none does.
    /// </summary>
    public static LiveImporter Find(string path) => Importers.FirstOrDefault(i => i.CanImport(path));

    /// <summary>
    /// Names of the map files.
    /// </summary>
    public static string[] List() =>
        Directory.Exists(MapsDirectory)
            ? Directory.GetFiles(MapsDirectory, "*.yml").Select(Path.GetFileNameWithoutExtension).ToArray()
            : Array.Empty<string>();

    /// <summary>
    /// Loads the maps or schematics, "*" loads every map.
    /// </summary>
    public static void LoadAll(IEnumerable<string> names)
    {
        foreach (string name in names.SelectMany(n => n == "*" ? List() : new[] { n }).Distinct().ToArray())
        {
            if (Load(name, out string message))
                Logger.Info(message);
            else
                Logger.Error(message);
        }
    }

    /// <summary>
    /// Loads or reloads a map or a schematic by name.
    /// </summary>
    public static bool Load(string name, out string message)
    {
        string path = Path.Combine(MapsDirectory, name + ".yml");

        if (!File.Exists(path))
            path = Path.Combine(SchematicsDirectory, name);

        LiveImporter importer = Find(path);

        if (importer == null)
        {
            message = $"No map or schematic \"{name}\" in {Root}.";
            return false;
        }

        LiveImportContext context = new(path);

        try
        {
            importer.Import(context);
        }
        catch (Exception e)
        {
            context.Discard();
            message = $"[{importer.Name}] Failed to load \"{name}\": {e.Message}";
            return false;
        }

        Unload(name);
        List<PrefabInfo> prefabs = context.Spawn();
        Imports[name] = new Loaded(context, prefabs);

        if (!_watcher.IsRunning)
            _watcher = Timing.RunCoroutine(Watch());

        message = $"[{importer.Name}] Loaded \"{name}\": {prefabs.Count} prefab(s).";
        return true;
    }

    /// <summary>
    /// Despawns an import.
    /// </summary>
    public static bool Unload(string name)
    {
        if (!Imports.TryGetValue(name, out Loaded loaded))
            return false;

        foreach (PrefabInfo prefab in loaded.Prefabs)
            prefab.Unload();

        Imports.Remove(name);
        return true;
    }

    /// <summary>
    /// Despawns every import.
    /// </summary>
    public static void UnloadAll()
    {
        foreach (string name in Imports.Keys.ToArray())
            Unload(name);

        Timing.KillCoroutines(_watcher);
    }

    private static IEnumerator<float> Watch()
    {
        while (Imports.Count > 0)
        {
            yield return Timing.WaitForSeconds(2f);

            foreach (KeyValuePair<string, Loaded> pair in Imports.ToArray())
            {
                if (!File.Exists(pair.Value.Context.SourcePath) && !Directory.Exists(pair.Value.Context.SourcePath))
                {
                    Unload(pair.Key);
                    continue;
                }

                DateTime written = pair.Value.Context.LastWrite();

                if (written == pair.Value.Written)
                    continue;

                pair.Value.Written = written;

                if (!Load(pair.Key, out string message))
                    Logger.Error(message);
            }
        }
    }
}
