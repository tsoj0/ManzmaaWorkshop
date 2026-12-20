using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The stretch of riverbank near the camp where sheep graze once they've been sheared.
/// Holds the river's centre line (filled in by Tools/Manzmaa/Setup Sheep Zones And Felting from the
/// FeltRiver path) and hands out grazing spots on the camp's side of the water, never in it.
/// </summary>
public class RiverPasture : MonoBehaviour
{
    public static RiverPasture Instance { get; private set; }

    [Tooltip("River centre line, every ~2 m (world space, on the ground).")]
    public Vector3[] points = new Vector3[0];
    [Tooltip("Half width of the water at each point (meters).")]
    public float[] halfWidths = new float[0];
    [Tooltip("The camp's centre. Sheep graze on this side of the river.")]
    public Vector3 campCenter;

    [Header("Grazing")]
    [Tooltip("Closest a grazing spot gets to the water's edge (meters).")]
    public float bankMin = 2f;
    [Tooltip("Furthest a grazing spot is from the water's edge (meters).")]
    public float bankMax = 6f;
    [Tooltip("How far along the bank (in points, ~2 m each) a sheep strolls to its next spot.")]
    public int strollPoints = 6;

    private void OnEnable() => Instance = this;
    private void OnDisable() { if (Instance == this) Instance = null; }

    public bool HasPath => points != null && points.Length >= 2;

    /// <summary>Index of the river point nearest to <paramref name="world"/>.</summary>
    public int Nearest(Vector3 world)
    {
        int best = 0; float bestD = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 d = points[i] - world; d.y = 0f;
            if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = i; }
        }
        return best;
    }

    /// <summary>Horizontal distance from the point to the water's edge (negative = in the water).</summary>
    public float DistanceToWater(Vector3 world)
    {
        float best = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 d = points[i] - world; d.y = 0f;
            float e = d.magnitude - HalfWidth(i);
            if (e < best) best = e;
        }
        return best;
    }

    /// <summary>A grazing spot on the bank near <paramref name="from"/>, on the NavMesh areas in
    /// <paramref name="areaMask"/>. False if none was found this time.</summary>
    public bool TryPickSpot(Vector3 from, int areaMask, out Vector3 spot)
    {
        spot = from;
        if (!HasPath) return false;
        int near = Nearest(from);

        for (int attempt = 0; attempt < 16; attempt++)
        {
            int i = Mathf.Clamp(near + Random.Range(-strollPoints, strollPoints + 1), 0, points.Length - 1);
            Vector3 p = points[i];
            Vector3 along = points[Mathf.Min(i + 1, points.Length - 1)] - points[Mathf.Max(i - 1, 0)];
            along.y = 0f;
            if (along.sqrMagnitude < 0.0001f) continue;
            Vector3 normal = Vector3.Cross(Vector3.up, along.normalized);

            // Stay on the camp's side, so sheep never need to cross the water.
            Vector3 toCamp = campCenter - p; toCamp.y = 0f;
            if (Vector3.Dot(toCamp, normal) < 0f) normal = -normal;

            Vector3 candidate = p + normal * (HalfWidth(i) + Random.Range(bankMin, bankMax));
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, areaMask)) continue;
            if (DistanceToWater(hit.position) < bankMin * 0.5f) continue;   // never in or at the water
            if (SheepNoGoZone.IsBlocked(hit.position)) continue;
            spot = hit.position;
            return true;
        }
        return false;
    }

    private float HalfWidth(int i) => halfWidths != null && i < halfWidths.Length ? halfWidths[i] : 1.5f;

    private void OnDrawGizmosSelected()
    {
        if (!HasPath) return;
        Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.9f);
        for (int i = 1; i < points.Length; i++) Gizmos.DrawLine(points[i - 1], points[i]);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(campCenter, 1f);
    }
}
