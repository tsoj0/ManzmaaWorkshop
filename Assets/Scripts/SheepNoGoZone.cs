using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A box the sheep must stay out of (the workshop area, a ger). Built by
/// Tools/Manzmaa/Setup Sheep Zones And Felting, which also puts a "SheepBlocked" NavMeshModifierVolume
/// on the same object, so the baked NavMesh already keeps sheep paths out. This list is the second
/// safety net: SheepWanderer never picks a wander target inside a zone.
/// No collider, so it can't get in the way of pointers, grabs or teleport rays.
/// </summary>
public class SheepNoGoZone : MonoBehaviour
{
    [Tooltip("Box centre, in this object's local space.")]
    public Vector3 center;
    [Tooltip("Box size, in this object's local space.")]
    public Vector3 size = new Vector3(4f, 10f, 4f);

    private static readonly List<SheepNoGoZone> Zones = new List<SheepNoGoZone>();

    private void OnEnable() => Zones.Add(this);
    private void OnDisable() => Zones.Remove(this);

    public bool Contains(Vector3 world)
    {
        Vector3 p = transform.InverseTransformPoint(world) - center;
        Vector3 h = size * 0.5f;
        return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.z) <= h.z;   // height ignored
    }

    /// <summary>True if the point is inside any active zone.</summary>
    public static bool IsBlocked(Vector3 world)
    {
        for (int i = 0; i < Zones.Count; i++)
            if (Zones[i] != null && Zones[i].Contains(world)) return true;
        return false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(center, size);
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(center, size);
    }
}
