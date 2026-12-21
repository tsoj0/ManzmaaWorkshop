using UnityEngine;

/// <summary>
/// Rain everywhere around the player, with the ger kept dry: the rain's emitter (a wide disc high up)
/// follows the player's head, and each frame any drop that is inside the ger's dry zone goes away.
///   - Over the ger (closer than roofEdge to its centre) a drop stops where it meets the roof.
///   - In the ring between roofEdge and roofEdge + dryMargin there is no rain at all, so nothing
///     falls next to the felt walls or in the doorway.
/// The drops themselves are world-space, so they don't move with the head, only new ones start near it.
/// Sits on the rain's ParticleSystem (GerEnding turns it on and off).
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class RainField : MonoBehaviour
{
    [Tooltip("The middle of the ger, on the ground.")]
    [SerializeField] private Transform gerCentre;
    [Tooltip("Who the rain follows. Empty = the main camera (the player's head).")]
    [SerializeField] private Transform follow;
    [Tooltip("Height of the rain's emitter above the ger's ground.")]
    [SerializeField] private float emitHeight = 9f;

    [Header("The ger's dry zone")]
    [Tooltip("Radius of the ger's roof edge (the felt cover reaches about 5.4 m).")]
    [SerializeField, Min(0f)] private float roofEdge = 5.4f;
    [Tooltip("How far past the roof edge it stays dry.")]
    [SerializeField, Min(0f)] private float dryMargin = 0.8f;
    [Tooltip("Roof height at its edge and at the top, above the ger's ground.")]
    [SerializeField] private float eaveHeight = 2.6f, roofTop = 4.1f;

    private ParticleSystem _rain;
    private ParticleSystem.Particle[] _drops;

    private void Awake()
    {
        _rain = GetComponent<ParticleSystem>();
        _drops = new ParticleSystem.Particle[_rain.main.maxParticles];
    }

    private void LateUpdate()
    {
        Transform head = follow != null ? follow : (Camera.main != null ? Camera.main.transform : null);
        float ground = gerCentre != null ? gerCentre.position.y : 0f;
        if (head != null)
            transform.position = new Vector3(head.position.x, ground + emitHeight, head.position.z);

        if (gerCentre == null) return;
        int count = _rain.GetParticles(_drops);
        if (count == 0) return;

        Vector3 c = gerCentre.position;
        float dry = roofEdge + dryMargin, drySq = dry * dry;
        bool changed = false;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = _drops[i].position;
            float dx = p.x - c.x, dz = p.z - c.z, dSq = dx * dx + dz * dz;
            if (dSq >= drySq) continue;
            float d = Mathf.Sqrt(dSq);
            bool gone = d >= roofEdge || p.y - c.y < RoofHeight(d);
            if (!gone) continue;
            _drops[i].remainingLifetime = -1f;
            changed = true;
        }
        if (changed) _rain.SetParticles(_drops, count);
    }

    /// <summary>The roof's height at <paramref name="d"/> metres from the ger's centre.</summary>
    private float RoofHeight(float d) => Mathf.Lerp(roofTop, eaveHeight, roofEdge > 0f ? d / roofEdge : 1f);

    private void OnDrawGizmosSelected()
    {
        if (gerCentre == null) return;
        Gizmos.color = new Color(0.4f, 0.7f, 1f);
        DrawCircle(gerCentre.position + Vector3.up * eaveHeight, roofEdge);
        DrawCircle(gerCentre.position + Vector3.up * 0.05f, roofEdge + dryMargin);
    }

    private static void DrawCircle(Vector3 at, float r)
    {
        Vector3 last = at + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector3 next = at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            Gizmos.DrawLine(last, next);
            last = next;
        }
    }
}
