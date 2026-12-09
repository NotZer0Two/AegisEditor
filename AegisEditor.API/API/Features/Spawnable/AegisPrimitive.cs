using System.Collections.Generic;
using AegisEditor.API.Enum;
using AegisEditor.API.Extensions;
using AegisEditor.API.Features.Editor;
using AegisEditor.API.Features.Utils;
using AegisEditor.API.Interfaces;
using AegisEditor.API.Interfaces.Updates;
using UnityEngine;

namespace AegisEditor.API.Features.Spawnable;

/// <summary>
/// Primitive.
/// </summary>
public class AegisPrimitive : AegisSpawnable, ICollidable, INetworked, IPreCheckUseless, ITracked
{
    private SpawnablePrimitive _primitiveType;
    private Color _lastColor;
    private bool _lastCollidable, _lastVisibility;
    private Collider _collider;

    /// <summary>
    /// If this primitive was generated to stand in for an empty object so it can be a parent on the client.
    /// </summary>
    public bool IsParentOnly;

    /// <inheritdoc />
    public override SpawnableType Type => SpawnableType.Primitive;

    /// <summary>
    /// The type of primitive.
    /// </summary>
    public SpawnablePrimitive PrimitiveType;

    /// <summary>
    /// The color of the primitive.
    /// </summary>
    [ColorUsage(true, true)]
    public Color Color = Color.white;

    /// <summary>
    /// If the primitive is collidable.
    /// </summary>
    public bool IsCollidable = true;

    /// <summary>
    /// If the primitive is visible.
    /// </summary>
    public bool IsVisible = true;
    
    /// <inheritdoc />
    [HideInInspector]
    public uint NetID { get; set; }
    
    [HideInInspector]
    public MeshRenderer ObjectRenderer;

    [HideInInspector]
    public MeshFilter ObjectFilter;

    [HideInInspector]
    public Collider ObjectCollider;

    /// <summary>
    /// Converts a color to what the client expects, HDR values are multiplied because the game clamps them.
    /// </summary>
    public static Color ToNetworkColor(Color color) =>
        color.r <= 1 && color.g <= 1 && color.b <= 1
            ? color
            : new Color(color.r * 255f, color.g * 255f, color.b * 255f, color.a);

    /// <inheritdoc />
    public override void OnStart()
    {
        base.OnStart();
        
        _primitiveType = PrimitiveType;
        _lastColor = Color;
        _lastVisibility = IsVisible;
        _lastCollidable = IsCollidable;
    }

    /// <inheritdoc />
    public override void OnUpdate()
    {
        if (!Application.isEditor)
            return;
        
        if (PrimitiveType != _primitiveType)
        {
            if (ObjectFilter != null)
                this.ChangeType(PrimitiveType);
            
            _primitiveType = PrimitiveType;
        }

        if (Color != _lastColor)
        {
            if (ObjectRenderer != null)
            {
                ObjectRenderer.sharedMaterial = MaterialCache.GetMaterialFromCache(Color);
                MaterialCache.SetColorUsage(this, _lastColor, Color);
            }

            _lastColor = Color;
        }

        if (IsCollidable != _lastCollidable)
        {
            if (ObjectCollider != null)
                ObjectCollider.enabled = IsCollidable;
                
            _lastCollidable = IsCollidable;
        }

        if (IsVisible != _lastVisibility)
        {
            if (ObjectRenderer != null)
                ObjectRenderer.enabled = IsVisible;
                
            _lastVisibility = IsVisible;
        }
    }
    
    private void OnDrawGizmos()
    {
        if (IsVisible || ObjectFilter == null)
            return;
        
        Gizmos.color = Color;
        Gizmos.DrawWireMesh(ObjectFilter.sharedMesh, 0, transform.position, transform.rotation, transform.localScale);
    }
    
    /// <inheritdoc />
    public void RegisterTracked()
    {
        if (IsParentOnly)
            return;

        Track(PropertyUpdate.PrimitiveColor, () => Color, c => ToNetworkColor(c), (a, b) => a == b);
        Track(PropertyUpdate.PrimitiveType, () => PrimitiveType);
        Track(PropertyUpdate.PrimitiveFlags, GetFlags, onChanged: _ => UpdateColliderLayer());
    }

    private AegisPrimitiveFlags GetFlags()
    {
        AegisPrimitiveFlags flags = AegisPrimitiveFlags.None;

        if (IsVisible)
            flags |= AegisPrimitiveFlags.Visible;

        if (IsCollidable)
            flags |= AegisPrimitiveFlags.Collidable;

        return flags;
    }

    /// <inheritdoc />
    public override void InitializeInEditor()
    {
        // Mesh Filter
        ObjectFilter = this.GetComponentOrCreate<MeshFilter>();
        ObjectFilter.hideFlags = HideFlags.HideInInspector;

        ObjectFilter.mesh = MaterialCache.GetMeshFromCache(PrimitiveType);

        // Mesh Renderer
        ObjectRenderer = this.GetComponentOrCreate<MeshRenderer>();
        ObjectRenderer.hideFlags = HideFlags.HideInInspector;
            
        ObjectRenderer.material = MaterialCache.GetMaterialFromCache(Color);
        MaterialCache.SetColorUsage(this, Color.clear, Color);

        if (PrimitiveType == SpawnablePrimitive.Cube)
            ObjectCollider = this.GetComponentOrCreate<BoxCollider>();
        else
        {
            MeshCollider meshCollider = this.GetComponentOrCreate<MeshCollider>();
            meshCollider.convex = PrimitiveType != SpawnablePrimitive.Plane && PrimitiveType != SpawnablePrimitive.Quad;

            ObjectCollider = meshCollider;
        }

        ObjectCollider.hideFlags = HideFlags.HideInInspector;
    }

    /// <inheritdoc />
    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (!IsParentOnly)
            MaterialCache.StopUsingColor(this);
    }

    /// <inheritdoc />
    public bool SpawnCollider(List<Collider> colliders)
    {
        if (IsParentOnly)
            return false;

        if (PrimitiveType.IsCustom() && Application.isPlaying)
        {
            if (AegisAPI.ServerSpawner == null)
                return false;

            int start = colliders.Count;
            AegisAPI.ServerSpawner.OnRequestCollider(this, colliders);

            if (colliders.Count == start)
                return false;

            _collider = colliders[start];
            UpdateColliderLayer();
            return true;
        }

        Mesh mesh = MaterialCache.GetMeshFromCache(PrimitiveType);
        GameObject colliderObject = new GameObject($"{name}-SyncCollision");
        colliderObject.transform.SetParent(transform, false);
        colliderObject.transform.localPosition = mesh.bounds.center;

        MeshCollider meshCollider = colliderObject.AddComponent<MeshCollider>();
        meshCollider.sharedMesh = mesh;
        meshCollider.convex = !PrimitiveType.IsFlat();

        _collider = meshCollider;
        UpdateColliderLayer();

        colliders.Add(meshCollider);
        return true;
    }

    /// <inheritdoc />
    public bool IsUseless() => !IsParentOnly && !IsVisible && !IsCollidable;

    private void UpdateColliderLayer()
    {
        if (_collider == null)
            return;
        
        _collider.enabled = IsCollidable;
        
        int layer = LayerMask.NameToLayer(IsVisible ? "Default" : "Glass");

        if (_collider.gameObject.layer != layer)
            _collider.gameObject.layer = layer;
    }
}