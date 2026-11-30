using System.Collections.Generic;
using AegisEditor.API.Enum;
using AegisEditor.API.Extensions;
using AegisEditor.API.Interfaces;
using AegisEditor.API.Interfaces.Updates;
using TMPro;
using UnityEngine;

namespace AegisEditor.API.Features.Spawnable;

/// <summary>
/// Text toy.
/// </summary>
public class AegisText : AegisSpawnable, INetworked, IPreCheckUseless, ITracked
{
    private string _previewText;
    private Vector2 _appliedSize;
    
    /// <inheritdoc />
    public override SpawnableType Type => SpawnableType.Text;
    
    /// <summary>
    /// The size of the display / text mesh pro.
    /// </summary>
    public Vector2 displaySize = new Vector2(200f, 50f);
    
    /// <summary>
    /// Text.
    /// </summary>
    public string text = "Hello World!";
    
    /// <summary>
    /// If true, rotation is marked dirty every update so the client keeps it facing the camera.
    /// </summary>
    public bool billboard;

    /// <summary>
    /// If true and billboard is set, locks the X axis rotation.
    /// </summary>
    public bool billboardLockX;
    
    /// <summary>
    /// If true and billboard is set, locks the Y axis rotation.
    /// </summary>
    public bool billboardLockY;
    
    /// <summary>
    /// If true and billboard is set, locks the Z axis rotation.
    /// </summary>
    public bool billboardLockZ;

    /// <summary>
    /// If true, instead of using the player's camera angle, uses the player's world position.
    /// </summary>
    public bool billboardPlayerPosition;
    
    /// <inheritdoc />
    public override void OnUpdate()
    {
        if (!Application.isEditor)
            return;

        if (text != _previewText && textMesh != null)
        {
            textMesh.text = text;
            _previewText = text;
        }

        if (textMesh == null)
            return;

        Vector2 rectSize = textMesh.rectTransform.sizeDelta;

        if (displaySize != _appliedSize)
        {
            textMesh.rectTransform.sizeDelta = displaySize;
            _appliedSize = displaySize;
        }
        else if (rectSize != _appliedSize)
        {
            displaySize = rectSize;
            _appliedSize = rectSize;
        }
    }
    
    /// <inheritdoc />
    public void RegisterTracked()
    {
        Track(PropertyUpdate.Text, () => text);
        Track(PropertyUpdate.DisplaySize, () => displaySize, equals: (a, b) => a == b);
    }

    /// <inheritdoc />
    public override bool UpdateClient(List<(PropertyUpdate propertyName, object value)> value)
    {
        bool changed = base.UpdateClient(value);

        if (billboard && !value.Exists(x => x.propertyName == PropertyUpdate.Rotation))
        {
            value.Add((PropertyUpdate.Rotation, transform.rotation));
            changed = true;
        }

        return changed;
    }
    
    private TextMeshPro textMesh;

    /// <inheritdoc />
    public override void InitializeInEditor()
    {
        textMesh = this.GetComponentOrCreate<TextMeshPro>();

        textMesh.hideFlags = HideFlags.HideInInspector;

        var meshRenderer = textMesh.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.hideFlags = HideFlags.HideInInspector;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        var meshFilter = textMesh.GetComponent<MeshFilter>();
        if (meshFilter != null) meshFilter.hideFlags = HideFlags.HideInInspector;

        textMesh.text = text;
        textMesh.fontSize = 9f;
        textMesh.enableAutoSizing = false;
        textMesh.enableWordWrapping = true;
        textMesh.overflowMode = TextOverflowModes.Overflow;
        textMesh.richText = true;
        textMesh.color = Color.white;
        textMesh.alignment = TextAlignmentOptions.Center;
        textMesh.margin = Vector4.zero;
        textMesh.rectTransform.sizeDelta = displaySize;
    }
    
    /// <inheritdoc />
    [HideInInspector]
    public uint NetID { get; set; }
    
    /// <inheritdoc />
    public bool IsUseless() => string.IsNullOrEmpty(text);
}