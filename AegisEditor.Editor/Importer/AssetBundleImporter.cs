using System.IO;
using System.Linq;
using AegisEditor.API.Features.Editor;
using AegisEditor.API.Features.Importers;
using AegisEditor.Editor.API.Features;
using UnityEngine;

namespace AegisEditor.Editor.Importer;

/// <summary>
/// Imports a previously built asset bundle back into a bundle prefab.
/// </summary>
public sealed class AssetBundleImporter : Importer<GameObject>
{
    /// <inheritdoc />
    public override string Name => "AssetBundle";

    /// <inheritdoc />
    public override bool CanImport(string path)
    {
        if (!File.Exists(path))
            return false;

        string extension = Path.GetExtension(path);
        return extension == string.Empty || extension == ".bundle" || extension == ".assets";
    }

    /// <inheritdoc />
    protected override string GetBundleName(string path) => Path.GetFileNameWithoutExtension(path);

    /// <inheritdoc />
    protected override GameObject Parse(string path)
    {
        AssetBundle bundle = AssetBundle.GetAllLoadedAssetBundles().FirstOrDefault(b => b.name == Path.GetFileName(path))
                             ?? AssetBundle.LoadFromFile(path);

        if (bundle == null)
            throw new IOException("Could not load the asset bundle.");

        try
        {
            GameObject[] prefabs = bundle.LoadAllAssets<GameObject>();

            return prefabs.FirstOrDefault(g => g.GetComponent<AegisPrefab>() != null)
                   ?? prefabs.FirstOrDefault()
                   ?? throw new IOException("The asset bundle does not contain any prefab.");
        }
        finally
        {
            bundle.Unload(false);
        }
    }

    /// <inheritdoc />
    protected override void Build(GameObject data, ImportContext context)
    {
        foreach (Transform child in data.transform)
            Object.Instantiate(child.gameObject, context.Bundle.transform).name = child.name;
    }
}