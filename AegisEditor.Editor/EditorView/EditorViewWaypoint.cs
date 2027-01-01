#pragma warning disable CS1591
using AegisEditor.API.Features.Spawnable;
using UnityEditor;

namespace AegisEditor.Editor.EditorView;

[CustomEditor(typeof(AegisWaypoint)), CanEditMultipleObjects]
public class EditorViewWaypoint : UnityEditor.Editor
{
    public AegisWaypoint Base => target as AegisWaypoint;

    public void OnEnable()
    {
        foreach (AegisWaypoint waypoint in targets)
            waypoint.InitializeInEditor();
    }

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        foreach (AegisWaypoint waypoint in targets)
        {
            waypoint.OnUpdate();
            if (waypoint.gameObject.isStatic)
                EditorGUILayout.HelpBox("Static waypoints ignore rotation and bounds size.", MessageType.Info);
        }
    }
}
