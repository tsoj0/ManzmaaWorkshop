using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The weather turns as you make the felt: the sky is clear when felting starts and clouds over step by
/// step, until it's overcast at the second fold, just before the rain. Only colours, brightness and
/// the clouds change; the sun's direction stays put so the baked shadows still match.
///
/// Clear is the scene as it is. Overcast is set below. Each felting step (1 soak … 9 second fold) moves
/// the weather one stage on, over Seconds Per Stage. Other scripts can set it with
/// <see cref="SetCloudiness"/>. Every scene load (so also Restart and Previous) starts clear.
/// </summary>
public class DayProgression : MonoBehaviour
{
    public static DayProgression Instance { get; private set; }

    [Serializable]
    public struct Mood
    {
        public Color sun; public float sunIntensity;
        public Color skyTint; public float skyExposure; public float sunSize; public float atmosphere;
        public Color fog; public float fogEnd;
        public Color ambientSky, ambientEquator, ambientGround;
        [Tooltip("Colour the clouds are tinted with.")] public Color clouds;
        [Tooltip("Top of the grey sky dome. Its horizon takes the fog colour.")] public Color skyDome;
    }

    [Header("Overcast (the last stage)")]
    [SerializeField] private Mood overcast = new Mood
    {
        sun = new Color(0.72f, 0.77f, 0.86f), sunIntensity = 0.35f,
        skyTint = new Color(0.30f, 0.33f, 0.38f), skyExposure = 0.65f, sunSize = 0f, atmosphere = 0.7f,
        fog = new Color(0.38f, 0.41f, 0.45f), fogEnd = 150f,
        ambientSky = new Color(0.42f, 0.45f, 0.51f), ambientEquator = new Color(0.45f, 0.47f, 0.50f), ambientGround = new Color(0.33f, 0.38f, 0.36f),
        clouds = new Color(0.42f, 0.44f, 0.48f),
        skyDome = new Color(0.32f, 0.34f, 0.38f),
    };

    [Header("Stages")]
    [Tooltip("Seconds for the weather to move on one stage.")]
    [SerializeField, Min(0.1f)] private float secondsPerStage = 6f;
    [Tooltip("Follow the felting steps: clear at step 1 (soak), overcast at step 9 (second fold).")]
    [SerializeField] private bool followFelting = true;

    [Header("Grey sky")]
    [Tooltip("The sky dome shader (LivingGer/OvercastDome). The built-in sky can't turn grey, so a dome fades in over it.")]
    [SerializeField] private Shader skyDomeShader;
    [Tooltip("How much the grey dome covers the sky when overcast.")]
    [SerializeField, Range(0f, 1f)] private float skyDomeCover = 0.9f;

    [Header("Clouds")]
    [Tooltip("The parent of the clouds.")]
    [SerializeField] private Transform clouds;
    [Tooltip("How much bigger the clouds are when overcast.")]
    [SerializeField, Min(1f)] private float cloudGrowth = 1.5f;
    [Tooltip("Raise each cloud as it grows, so its underside stays as high as it was (bigger, never lower).")]
    [SerializeField] private bool keepCloudBottoms = true;
    [Tooltip("Share of their height above the ground the clouds' undersides come down by when overcast (0.2 = 20% lower).")]
    [SerializeField, Range(0f, 0.5f)] private float cloudLower = 0.2f;
    [Tooltip("How many metres lower the clouds are when overcast.")]
    [SerializeField, Min(0f)] private float cloudDrop = 0f;
    [Tooltip("Share of the way every cloud drifts towards the ger.")]
    [SerializeField, Range(0f, 0.6f)] private float cloudDrift = 0.2f;
    [Tooltip("Where the nearest clouds gather overhead, so they're seen through the bare roof.")]
    [SerializeField] private Transform overhead;
    [SerializeField, Min(0)] private int cloudsOverhead = 3;
    [Tooltip("How far apart the clouds overhead are, in metres.")]
    [SerializeField, Min(0f)] private float overheadSpread = 9f;
    [Tooltip("The wind: the way the clouds drift, all the time (y is ignored).")]
    [SerializeField] private Vector3 windDirection = new Vector3(1f, 0f, 0.35f);
    [Tooltip("How fast the clouds drift, in metres per second. 0 = still.")]
    [SerializeField, Min(0f)] private float windSpeed = 0.6f;
    [Tooltip("Clouds drift this far past the ger (along the wind), shrink away, and come back on the other side, small and growing.")]
    [SerializeField, Min(20f)] private float windReach = 150f;
    [Tooltip("Share of the way near each end where a cloud shrinks away or grows back.")]
    [SerializeField, Range(0.05f, 0.5f)] private float windFade = 0.2f;

    /// <summary>0 = clear, 1 = overcast. Where the weather is now (it moves towards <see cref="Target"/>).</summary>
    public float Cloudiness { get; private set; }
    public float Target { get; private set; }

    private Mood _clear;
    private Light _sun;
    private Material _sky;
    private FeltingSequence _felting;
    private int _stage = -1;
    private Renderer _dome;
    private Material _domeMaterial;
    private float _drift;   // metres the wind has carried the clouds since the scene started
    private static readonly int ZenithId = Shader.PropertyToID("_Zenith"), HorizonId = Shader.PropertyToID("_Horizon"), AmountId = Shader.PropertyToID("_Amount");

    private struct Cloud { public Transform t; public Vector3 pos, scale, to; public float below; }   // below: pivot to underside, at its own size
    private readonly List<Cloud> _clouds = new List<Cloud>();
    private readonly List<Material> _cloudMaterials = new List<Material>();

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void Start()
    {
        _sun = RenderSettings.sun;
        // Work on a copy of the skybox, so the asset isn't changed in the Editor.
        if (RenderSettings.skybox != null) { _sky = new Material(RenderSettings.skybox); RenderSettings.skybox = _sky; }
        _clear = Capture();
        ReadClouds();
        BuildDome();
        _felting = FindAnyObjectByType<FeltingSequence>(FindObjectsInactive.Include);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_sky != null) Destroy(_sky);
        foreach (Material m in _cloudMaterials) if (m != null) Destroy(m);
        if (_domeMaterial != null) Destroy(_domeMaterial);
    }

    /// <summary>Set the weather: 0 = clear, 1 = overcast. It moves there at Seconds Per Stage per ninth, or at once.</summary>
    public void SetCloudiness(float amount, bool instantly = false)
    {
        Target = Mathf.Clamp01(amount);
        if (!instantly) return;
        Cloudiness = Target;
        Apply(Cloudiness);
    }

    private void Update()
    {
        if (followFelting && _felting != null)
        {
            int step = _felting.StepNumber;
            if (step != _stage)
            {
                _stage = step;
                // Step 1 (soak) is still clear, step 9 (second fold) and after are overcast.
                if (step >= 1) SetCloudiness((step - 1) / 8f);
            }
        }

        _drift += windSpeed * Time.deltaTime;
        if (Cloudiness != Target)
        {
            Cloudiness = Mathf.MoveTowards(Cloudiness, Target, Time.deltaTime / (secondsPerStage * 8f));
            Apply(Cloudiness);
        }
        else MoveClouds(Mathf.SmoothStep(0f, 1f, Cloudiness));
    }

    /// <summary>Where each cloud is: between its clear and overcast place, carried along by the wind.
    /// A cloud that drifts past the far end shrinks away and comes back from the near end, so the
    /// sky keeps moving one way without a jump.</summary>
    private void MoveClouds(float t)
    {
        Vector3 wind = new Vector3(windDirection.x, 0f, windDirection.z);
        wind = wind.sqrMagnitude > 1e-6f ? wind.normalized : Vector3.right;
        Vector3 centre = overhead != null ? overhead.position : (clouds != null ? clouds.position : Vector3.zero);
        float span = windReach * 2f;
        float ground = overhead != null ? overhead.position.y : 0f;
        foreach (Cloud c in _clouds)
        {
            if (c.t == null) continue;
            Vector3 p = Vector3.Lerp(c.pos, c.to, t);
            float along = Vector3.Dot(p - centre, wind) + _drift;
            float wrapped = Mathf.Repeat(along + windReach, span) - windReach;   // -reach .. reach
            p += wind * (wrapped - Vector3.Dot(p - centre, wind));
            float edge = 1f - Mathf.Abs(wrapped) / windReach;                    // 0 at either end
            float size = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / windFade));
            float growth = Mathf.Lerp(1f, cloudGrowth, t);
            if (keepCloudBottoms) p.y += c.below * (growth - 1f);
            if (cloudLower > 0f)
            {
                // Bring the underside down by a share of its height above the ground.
                float underside = p.y - c.below * growth;
                p.y -= (underside - ground) * cloudLower * t;
            }
            c.t.position = p;
            c.t.localScale = c.scale * (growth * Mathf.Max(size, 0.001f));
        }
    }

    /// <summary>How far the cloud's underside is below its pivot, at its own size.</summary>
    private static float Below(Transform cloud)
    {
        bool any = false;
        float bottom = 0f;
        foreach (Renderer r in cloud.GetComponentsInChildren<Renderer>(true))
        {
            bottom = any ? Mathf.Min(bottom, r.bounds.min.y) : r.bounds.min.y;
            any = true;
        }
        return any ? Mathf.Max(0f, cloud.position.y - bottom) : 0f;
    }

    // ---- Clouds -------------------------------------------------------------------

    private void ReadClouds()
    {
        if (clouds == null) return;
        Vector3 centre = overhead != null ? overhead.position : clouds.position;
        var all = new List<Transform>();
        foreach (Transform c in clouds) all.Add(c);
        all.Sort((a, b) => Flat(a.position - centre).CompareTo(Flat(b.position - centre)));

        for (int i = 0; i < all.Count; i++)
        {
            Transform c = all[i];
            Vector3 to = c.position + (centre - c.position) * cloudDrift;
            if (overhead != null && i < cloudsOverhead)
            {
                // Spread round the ger, so one is always somewhere above the open roof.
                float a = i * Mathf.PI * 2f / Mathf.Max(1, cloudsOverhead) + 0.6f;
                to = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (overheadSpread * (i == 0 ? 0.35f : 1f));
                to.y = c.position.y;
            }
            to.y -= cloudDrop;
            _clouds.Add(new Cloud { t = c, pos = c.position, scale = c.localScale, to = to, below = Below(c) });

            // Tint a copy of the material, so nothing else that shares it changes.
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.materials;   // copies
                _cloudMaterials.AddRange(mats);
            }
        }
    }

    // ---- Grey sky ------------------------------------------------------------------

    private void BuildDome()
    {
        if (skyDomeShader == null) return;
        Camera eye = Camera.main;
        float radius = Mathf.Min(eye != null ? eye.farClipPlane * 0.9f : 400f, 400f);
        var go = new GameObject("OvercastSky");
        go.transform.SetParent(transform, false);
        go.transform.position = overhead != null ? overhead.position : Vector3.zero;
        go.transform.localScale = Vector3.one * radius;
        go.AddComponent<MeshFilter>().sharedMesh = Sphere(18, 10);
        _dome = go.AddComponent<MeshRenderer>();
        _dome.sharedMaterial = _domeMaterial = new Material(skyDomeShader);
        _dome.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _dome.receiveShadows = false;
        _dome.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        _dome.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        _dome.enabled = false;
    }

    /// <summary>A unit sphere, low in triangles.</summary>
    private static Mesh Sphere(int around, int up)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int j = 0; j <= up; j++)
        {
            float v = Mathf.PI * j / up;
            for (int i = 0; i <= around; i++)
            {
                float u = 2f * Mathf.PI * i / around;
                verts.Add(new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)));
            }
        }
        for (int j = 0; j < up; j++)
            for (int i = 0; i < around; i++)
            {
                int a = j * (around + 1) + i, b = a + around + 1;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        var mesh = new Mesh { name = "OvercastSky" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        return mesh;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).sqrMagnitude;

    // ---- Applying ------------------------------------------------------------------

    private void Apply(float amount)
    {
        float t = Mathf.SmoothStep(0f, 1f, amount);
        Mood m = Lerp(_clear, overcast, t);

        if (_sun != null) { _sun.color = m.sun; _sun.intensity = m.sunIntensity; }
        if (GerCoverState.Instance != null) GerCoverState.Instance.SetRain(t);   // the baked light follows the sky
        if (_sky != null)
        {
            if (_sky.HasProperty("_SkyTint")) _sky.SetColor("_SkyTint", m.skyTint);
            if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", m.skyExposure);
            if (_sky.HasProperty("_SunSize")) _sky.SetFloat("_SunSize", m.sunSize);
            if (_sky.HasProperty("_AtmosphereThickness")) _sky.SetFloat("_AtmosphereThickness", m.atmosphere);
        }
        RenderSettings.fogColor = m.fog;
        RenderSettings.fogEndDistance = m.fogEnd;
        RenderSettings.ambientSkyColor = m.ambientSky;
        RenderSettings.ambientEquatorColor = m.ambientEquator;
        RenderSettings.ambientGroundColor = m.ambientGround;

        MoveClouds(t);
        if (_dome != null)
        {
            float cover = t * skyDomeCover;
            _dome.enabled = cover > 0.005f;
            _domeMaterial.SetColor(ZenithId, m.skyDome);
            _domeMaterial.SetColor(HorizonId, m.fog);
            _domeMaterial.SetFloat(AmountId, cover);
        }
        foreach (Material mat in _cloudMaterials)
            if (mat != null && mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", m.clouds);
    }

    private Mood Capture() => new Mood
    {
        sun = _sun != null ? _sun.color : Color.white, sunIntensity = _sun != null ? _sun.intensity : 1f,
        skyTint = Get("_SkyTint", Color.white), skyExposure = Get("_Exposure", 1f),
        sunSize = Get("_SunSize", 0.04f), atmosphere = Get("_AtmosphereThickness", 1f),
        fog = RenderSettings.fogColor, fogEnd = RenderSettings.fogEndDistance,
        ambientSky = RenderSettings.ambientSkyColor, ambientEquator = RenderSettings.ambientEquatorColor, ambientGround = RenderSettings.ambientGroundColor,
        clouds = CloudColour(),
        skyDome = overcast.skyDome,
    };

    private Color CloudColour()
    {
        Renderer r = clouds != null ? clouds.GetComponentInChildren<Renderer>() : null;
        Material m = r != null ? r.sharedMaterial : null;
        return m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
    }

    private Color Get(string name, Color fallback) => _sky != null && _sky.HasProperty(name) ? _sky.GetColor(name) : fallback;
    private float Get(string name, float fallback) => _sky != null && _sky.HasProperty(name) ? _sky.GetFloat(name) : fallback;

    private static Mood Lerp(Mood a, Mood b, float t) => new Mood
    {
        sun = Color.Lerp(a.sun, b.sun, t), sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
        skyTint = Color.Lerp(a.skyTint, b.skyTint, t), skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t),
        sunSize = Mathf.Lerp(a.sunSize, b.sunSize, t), atmosphere = Mathf.Lerp(a.atmosphere, b.atmosphere, t),
        fog = Color.Lerp(a.fog, b.fog, t), fogEnd = Mathf.Lerp(a.fogEnd, b.fogEnd, t),
        ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t), ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
        ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
        clouds = Color.Lerp(a.clouds, b.clouds, t),
        skyDome = Color.Lerp(a.skyDome, b.skyDome, t),
    };

    [ContextMenu("Test: Clear (Play mode)")] private void TestClear() { if (Application.isPlaying) { followFelting = false; SetCloudiness(0f); } }
    [ContextMenu("Test: Halfway (Play mode)")] private void TestHalf() { if (Application.isPlaying) { followFelting = false; SetCloudiness(0.5f); } }
    [ContextMenu("Test: Overcast (Play mode)")] private void TestOvercast() { if (Application.isPlaying) { followFelting = false; SetCloudiness(1f); } }
}
