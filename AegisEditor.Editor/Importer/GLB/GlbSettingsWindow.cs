using UnityEditor;
using UnityEngine;

namespace AegisEditor.Editor.Importer.Glb;

/// <summary>
/// Modal window asking for the GLB import options.
/// </summary>
internal sealed class GlbSettingsWindow : EditorWindow
{
    private GlbSettings _settings;
    private bool _accepted;

    /// <summary>
    /// Opens the window and waits until it is closed.
    /// </summary>
    /// <param name="settings">The options to edit.</param>
    /// <returns>True if the import was confirmed.</returns>
    public static bool Prompt(GlbSettings settings)
    {
        GlbSettingsWindow window = CreateInstance<GlbSettingsWindow>();
        window.titleContent = new GUIContent("GLB Import");
        window.minSize = window.maxSize = new Vector2(400f, 240f);
        window._settings = settings;
        window.ShowModalUtility();
        return window._accepted;
    }

    private void OnGUI()
    {
        _settings.Scale = Mathf.Max(0.001f, EditorGUILayout.FloatField("Scale", _settings.Scale));
        _settings.MaxPrimitives = EditorGUILayout.IntSlider("Max primitives", _settings.MaxPrimitives, 50, 10000);
        _settings.TextureDetail = EditorGUILayout.IntSlider("Texture detail", _settings.TextureDetail, 0, 4);
        _settings.DetailThreshold = EditorGUILayout.Slider("Detail threshold", _settings.DetailThreshold, 0.02f, 0.5f);
        _settings.ColorMerge = EditorGUILayout.Slider("Color merge", _settings.ColorMerge, 0f, 0.5f);
        _settings.Simplify = EditorGUILayout.Slider("Simplify (%)", _settings.Simplify, 0f, 10f);
        _settings.Collidable = EditorGUILayout.Toggle("Collidable", _settings.Collidable);
        _settings.DoubleSided = EditorGUILayout.Toggle("Double sided", _settings.DoubleSided);
        _settings.Culling = EditorGUILayout.Toggle("Culling parent", _settings.Culling);

        GUILayout.FlexibleSpace();

        if (!GUILayout.Button("Import", GUILayout.Height(30f)))
            return;

        _settings.Save();
        _accepted = true;
        Close();
        GUIUtility.ExitGUI();
    }
}