using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A water bottle held in the hand. Tip it past pourAngle and water streams straight down from the
/// spout; any wet-wool tuft in the splash under the stream soaks up water (WetWool.AddWater).
/// The stream is a raycast plus a LineRenderer, so it doesn't depend on particle collisions.
/// Put this on the bottle root. To swap in a real bottle model, keep this root and its Spout child,
/// replace the model under it, and move Spout to the bottle's mouth with its green (up) axis
/// pointing out of the opening.
/// </summary>
public class WaterPourer : MonoBehaviour
{
    [Tooltip("The bottle's mouth. Its up (green) axis points out of the opening.")]
    [SerializeField] private Transform spout;
    [Tooltip("How far (degrees) the spout must tip from straight up before water flows. 90 = sideways.")]
    [SerializeField] private float pourAngle = 95f;
    [Tooltip("Water given to each tuft under the stream per second (WetWool.waterToSoak = fully wet).")]
    [SerializeField] private float waterPerSecond = 0.6f;
    [Tooltip("Thickness of the stream used to find what it hits (meters).")]
    [SerializeField] private float streamRadius = 0.03f;
    [Tooltip("Radius around the landing point that gets wet (meters).")]
    [SerializeField] private float splashRadius = 0.12f;
    [SerializeField] private float maxStreamLength = 3f;
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Visuals / audio (optional)")]
    [Tooltip("Stream line from spout to landing point. Created automatically if left empty.")]
    [SerializeField] private LineRenderer stream;
    [SerializeField] private Color streamColor = new Color(0.55f, 0.78f, 1f, 0.75f);
    [SerializeField] private float streamWidth = 0.02f;
    [Tooltip("Plays (looped) while pouring.")]
    [SerializeField] private AudioSource pourAudio;

    public bool IsPouring { get; private set; }
    /// <summary>Where the stream is landing this frame, or null when nothing is being poured on.</summary>
    public Vector3? LandingPoint { get; private set; }

    private readonly HashSet<WetWool> _wetThisFrame = new HashSet<WetWool>();
    private readonly Collider[] _overlap = new Collider[32];

    private void Awake()
    {
        if (spout == null) spout = transform;
        if (stream == null) stream = BuildStream();
        stream.enabled = false;
    }

    private void OnDisable()
    {
        SetPouring(false);
        LandingPoint = null;
    }

    private void Update()
    {
        bool tipped = Vector3.Angle(spout.up, Vector3.up) >= pourAngle;
        SetPouring(tipped);
        LandingPoint = null;
        if (!tipped) return;

        Vector3 origin = spout.position;
        Vector3 end = origin + Vector3.down * maxStreamLength;
        if (Physics.SphereCast(origin, streamRadius, Vector3.down, out var hit, maxStreamLength, hitLayers, QueryTriggerInteraction.Ignore))
        {
            end = origin + Vector3.down * hit.distance;
            LandingPoint = end;
            Soak(end);
        }

        stream.SetPosition(0, origin);
        stream.SetPosition(1, end);
    }

    private void Soak(Vector3 point)
    {
        _wetThisFrame.Clear();
        int n = Physics.OverlapSphereNonAlloc(point, splashRadius, _overlap, hitLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var wool = _overlap[i].GetComponentInParent<WetWool>();
            if (wool != null && _wetThisFrame.Add(wool))
                wool.AddWater(waterPerSecond * Time.deltaTime);
        }
    }

    private void SetPouring(bool pouring)
    {
        if (IsPouring == pouring) return;
        IsPouring = pouring;
        if (stream != null) stream.enabled = pouring;
        if (pourAudio != null)
        {
            if (pouring) { pourAudio.loop = true; pourAudio.Play(); }
            else pourAudio.Stop();
        }
    }

    private LineRenderer BuildStream()
    {
        var go = new GameObject("WaterStream");
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.widthMultiplier = streamWidth;
        lr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = lr.endColor = streamColor;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        return lr;
    }
}
