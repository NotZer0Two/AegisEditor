using System.Collections.Generic;
using AegisEditor.API.Enum;
using UnityEditor;
using UnityEngine;

namespace AegisEditor.API.Features.Spawnable;

/// <summary>
/// Spawns prefabs like doors. Crazy i know.
/// </summary>
public class AegisDoor : AegisSpawnable
{
    private static GUIContent _fallbackIcon;
    private const string PrefabFolder = "Packages/it.pyyra.aegiseditor/Assets/Prefabs/Door/";

    private GameObject _visual;
    private SpawnableDoorType _visualdoor;
    
    /// <inheritdoc />
    public override SpawnableType Type => SpawnableType.Door;
    
    /// <summary>
    /// The type of door.
    /// </summary>
    public SpawnableDoorType doorType = SpawnableDoorType.Entrance;
    
    /// <summary>
    /// Is the door opened.
    /// </summary>
    [Tooltip("Everything less than 0 will set the default game value")]
    public float Health = -1;

    /// <summary>
    /// Whether the door ignores all damage.
    /// </summary>
    [Tooltip("The door cannot be destroyed by anything.")]
    public bool Unbreakable;
    
    /// <summary>
    /// Is the door opened.
    /// </summary>
    public bool isOpened;
    
    /// <summary>
    /// Requires all permissions.
    /// </summary>
    public bool RequireAllPermissions;

    /// <summary>
    /// Permission.
    /// </summary>
    public DoorPermissionFlags Permissions;
    
    /// <summary>
    /// Lock.
    /// </summary>
    public DoorLockReasonEditor Lock;
    
    /// <summary>
    /// Actions executed when the door opens.
    /// </summary>
    public List<AegisAction> onOpened = new();

    /// <summary>
    /// Actions executed when the door closes.
    /// </summary>
    public List<AegisAction> onClosed = new();
    
    /// <inheritdoc />
    public override void InitializeInEditor()
    {
        RefreshVisual();

        SceneVisibilityManager.visibilityChanged -= ApplyVisibility; // avoids double subscribing
        SceneVisibilityManager.visibilityChanged += ApplyVisibility;
    }

    /// <inheritdoc />
    public override void OnUpdate()
    {
        if (!Application.isEditor)
            return;
        
        if (doorType != _visualdoor)
        {
            if (_visual != null)
                RefreshVisual();
            
            _visualdoor = doorType;
        }
        base.OnUpdate();
    }

    private static string GetPrefabName(SpawnableDoorType type) => type switch
    {
        SpawnableDoorType.LightContainment => "LCZ BreakableDoor",
        SpawnableDoorType.HeavyContainment => "HCZ BreakableDoor",
        SpawnableDoorType.Entrance => "EZ BreakableDoor",
        SpawnableDoorType.BulkDoor => "HCZ BulkDoor",
        SpawnableDoorType.Door914 => "914 Door",
        SpawnableDoorType.GarageDoorWhite => "GarageDoor_White Variant",
        SpawnableDoorType.GarageDoorWhiteTall => "GarageDoor_White_Tall",
        SpawnableDoorType.GarageDoorYellow => "GarageDoor_Yellow",
        SpawnableDoorType.GateDoor => "Keycard Pryable GateDoor",
        SpawnableDoorType.SZ_Exterior_Double => "SZ Exterior Double Door",
        SpawnableDoorType.SZ_Exterior_Single => "SZ Exterior Single door",
        SpawnableDoorType.SZ_Interior_Single => "SZ Interior Single door",
        _ => "EZ BreakableDoor",
    };
    
    private void RefreshVisual()
    {
        if (this == null || Application.isPlaying || EditorUtility.IsPersistent(this))
            return;

        if (_visual != null)
            DestroyImmediate(_visual);

        Transform old = transform.Find("EditorVisual");
        if (old != null)
            DestroyImmediate(old.gameObject);

        string prefabName = GetPrefabName(doorType);
        if (prefabName == null)
            return;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}{prefabName}.prefab");
        if (prefab == null)
            return;

        _visual = Instantiate(prefab, transform);
        _visual.name = "EditorVisual";
        _visual.transform.localPosition = Vector3.zero;
        _visual.transform.localRotation = Quaternion.identity;

        foreach (Transform child in _visual.GetComponentsInChildren<Transform>(true))
            child.gameObject.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
        
        ApplyVisibility();
    }
    
    private void OnDrawGizmos()
    {
        if (_visual != null || Application.isPlaying)
            return;

        _fallbackIcon ??= EditorGUIUtility.IconContent("BoxCollider Icon");
        Handles.Label(transform.position, _fallbackIcon);
    }
    
    /// <summary>
    /// Executes the actions for the given state.
    /// </summary>
    /// <param name="opened">Whether the door opened.</param>
    public void InvokeActions(bool opened, GameObject executor = null)
    {
        foreach (AegisAction action in opened ? onOpened : onClosed)
        {
            if (action != null)
                action.Execute(executor);
        }
    }

    private void ApplyVisibility()
    {
        if (this == null)
        {
            SceneVisibilityManager.visibilityChanged -= ApplyVisibility;
            return;
        }

        if (_visual == null)
            return;

        SceneVisibilityManager svm = SceneVisibilityManager.instance;
        bool hidden = false;

        for (Transform t = transform; t != null && !hidden; t = t.parent)
            hidden = svm.IsHidden(t.gameObject, false);

        foreach (Renderer r in _visual.GetComponentsInChildren<Renderer>(true))
            r.enabled = !hidden;
    }

    protected override void OnDestroy()
    {
        if (!Application.isPlaying) 
        {
            base.OnDestroy();
            return;
        }
        
        SceneVisibilityManager.visibilityChanged -= ApplyVisibility;

        if (_visual != null)
            DestroyImmediate(_visual);
    }
}