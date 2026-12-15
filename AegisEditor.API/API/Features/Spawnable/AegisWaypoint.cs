using AegisEditor.API.Enum;
using AegisEditor.API.Interfaces;
using UnityEngine;

namespace AegisEditor.API.Features.Spawnable;

/// <summary>
/// Waypoint.
/// </summary>
public class AegisWaypoint : AegisSpawnable, IStaticIgnore
{
    /// <summary>
    /// Maximum size of each bounds axis.
    /// </summary>
    public const float MaxBounds = 255.9961f;

    /// <inheritdoc />
    public override SpawnableType Type => SpawnableType.Waypoint;

    /// <summary>
    /// Priority of the waypoint.
    /// </summary>
    [Tooltip("When two waypoints overlap, the one with higher priority will be used.")]
    public float waypointPriority;

    /// <summary>
    /// Visualize bounds.
    /// </summary>
    [Tooltip("Whether the bounds should be visible in-game. (this applies in game too)")]
    public bool visualizeBounds;

    /// <summary>
    /// Size of the waypoint bounds. Each axis is clamped to <see cref="MaxBounds"/>.
    /// </summary>
    [HideInInspector]
    public Vector3 boundsSize = Vector3.one * MaxBounds;

    public BoxCollider boundsCollider;

    /// <inheritdoc />
    public override void InitializeInEditor() => EnsureCollider();

    /// <inheritdoc />
    public override void OnUpdate()
    {
        if (!Application.isPlaying)
            EnsureCollider();
    }

    private void EnsureCollider()
    {
        if (boundsCollider != null)
            return;

        boundsCollider = GetComponent<BoxCollider>();
        if (boundsCollider == null)
        {
            boundsCollider = gameObject.AddComponent<BoxCollider>();
            SetBoundsSize(boundsSize);
        }

        boundsCollider.isTrigger = true;
    }

    public void SetBoundsSize(Vector3 size)
    {
        boundsSize = Limit(size);
        if (!boundsCollider)
            return;

        var scale = boundsCollider.transform.lossyScale;
        var local = boundsSize;
        for (int i = 0; i < 3; i++)
            if (scale[i] != 0f)
                local[i] /= Mathf.Abs(scale[i]);
        boundsCollider.size = local;
    }

    private static Vector3 Limit(Vector3 size) => Vector3.Min(
        new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)), Vector3.one * MaxBounds);

    public Vector3 WorldSize => boundsCollider
        ? Limit(Vector3.Scale(boundsCollider.size, boundsCollider.transform.lossyScale))
        : Limit(boundsSize);

    private void OnDrawGizmos()
    {
        if (!boundsCollider && !visualizeBounds)
            return;

        var center = boundsCollider ? boundsCollider.transform.TransformPoint(boundsCollider.center) : transform.position;
        var rotation = gameObject.isStatic ? Quaternion.identity : transform.rotation;
        var matrix = Gizmos.matrix;
        var color = Gizmos.color;
        Gizmos.matrix = Matrix4x4.TRS(center, rotation, Vector3.one);
        Gizmos.color = new(1f, 0f, 0f, 0.1f);
        Gizmos.DrawCube(Vector3.zero, WorldSize);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(Vector3.zero, WorldSize);
        Gizmos.matrix = matrix;
        Gizmos.color = color;
    }
}