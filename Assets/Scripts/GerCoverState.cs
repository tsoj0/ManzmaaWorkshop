using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

/// <summary>
/// The living ger's felt cover, on Ger_Living. It starts every game (and every Restart, which reloads
/// the scene) <see cref="State.Bare"/>: only the wooden frame, with daylight falling in. <see cref="Cover"/>
/// puts the cover on piece by piece: felt walls, felt roof, white canvas, straps and ropes, toono cover.
///
/// With <see cref="lightOnly"/> on, the building animation (GerBuild, led by GerStory) moves the pieces instead, and this
/// only switches the light.
///
/// Both states have their own baked light. The scene's own light is the covered one; the bare one is in
/// <see cref="bareLight"/>. They are switched near the end, when the cover is closed. Tools/Manzmaa/Bake
/// Light (Bare And Covered Ger) bakes both, so use that instead of the Lighting window's button.
///
/// Hidden pieces only stop being drawn: the inner cloth's collider still keeps the player inside.
/// </summary>
public class GerCoverState : MonoBehaviour
{
    public enum State { Bare, Covered }

    public enum Motion
    {
        /// <summary>Appears when the light switches: for layers that are hidden behind others by then.</summary>
        Show,
        /// <summary>Grows up from the ground.</summary>
        Rise,
        /// <summary>Rolls down from its top edge.</summary>
        Unroll,
        /// <summary>Slides down over the roof from its tip.</summary>
        Spread,
        /// <summary>A band closing around the walls.</summary>
        Tighten,
        /// <summary>Grows out of its own origin.</summary>
        Grow
    }

    [Serializable]
    public class Piece
    {
        public MeshRenderer renderer;
        public Motion motion;
        [Tooltip("When it starts and is in place, as a share of Cover Seconds.")]
        [Range(0f, 1f)] public float start;
        [Range(0f, 1f)] public float end = 1f;
        [Tooltip("Has its final light from the start, so it doesn't change when the light switches. For outer layers without a baked shadow on them.")]
        public bool finalLight;

        [NonSerialized] public Vector3 RestPosition, RestScale;
        [NonSerialized] public Bounds Bounds;
        [NonSerialized] public int LightmapIndex;
    }

    [Serializable]
    public class BakedLight
    {
        public Texture2D[] lightmaps = new Texture2D[0];
        public Texture2D[] shadowmasks = new Texture2D[0];
        public LightProbes probes;
    }

    [Tooltip("The building animation moves the pieces (GerStory). This only switches the baked light.")]
    [SerializeField] private bool lightOnly;
    [Tooltip("How long the whole cover takes to go on.")]
    [SerializeField, Min(0.1f)] private float coverSeconds = 8f;
    [Tooltip("When the light changes from bare to covered, as a share of Cover Seconds. Not before the toono cover is nearly in place: its shadow is baked onto the roof.")]
    [SerializeField, Range(0f, 1f)] private float switchLightAt = 0.92f;
    [Tooltip("Height of the roof cone's tip, where the roof pieces come from (ger space).")]
    [SerializeField] private float roofTip = 2.95f;
    [SerializeField] private List<Piece> pieces = new List<Piece>();
    [Tooltip("Filled in by Tools/Manzmaa/Bake Light (Bare And Covered Ger).")]
    [SerializeField] private BakedLight bareLight = new BakedLight();

    [Header("Hooks (optional)")]
    [Tooltip("Played once when the cover starts to go on.")]
    [SerializeField] private AudioClip coverSound;
    [SerializeField] private UnityEvent onCoverStarted = new UnityEvent();
    [SerializeField] private UnityEvent onCovered = new UnityEvent();

    [Tooltip("The empty place before the ger is built, under the clear sky. Filled in by the same menu.")]
    [SerializeField] private BakedLight emptyLight = new BakedLight();

    [Header("Rain")]
    [Tooltip("The same two states under the rainy sky. Filled in by the same menu. DayProgression says how rainy it is.")]
    [SerializeField] private BakedLight rainBareLight = new BakedLight();
    [SerializeField] private BakedLight rainCoveredLight = new BakedLight();

    public static GerCoverState Instance { get; private set; }

    private static readonly int TintId = Shader.PropertyToID("_BakedLightTint");
    private LightmapData[] _coveredMaps;
    private LightProbes _coveredProbes;
    private float _rain;
    private bool _empty;
    private LightProbes _blend;                       // between the clear and the rainy sky
    private SphericalHarmonicsL2[] _clear, _rainy, _mixed;
    private Color _tint;
    private Coroutine _covering;
    private AudioSource _audio;

    public State Current { get; private set; } = State.Covered;
    public bool IsCovering => _covering != null;
    public UnityEvent OnCoverStarted => onCoverStarted;
    public UnityEvent OnCovered => onCovered;

    private void Awake()
    {
        Instance = this;
        Shader.SetGlobalColor(TintId, Color.clear);
        _coveredMaps = LightmapSettings.lightmaps;
        _coveredProbes = LightmapSettings.lightProbes;
        if (pieces.RemoveAll(p => p.renderer == null) > 0 || pieces.Count == 0)
            Debug.LogWarning("GerCoverState: cover pieces are missing. Run Tools/Manzmaa/Set Up Ger Cover.", this);
        foreach (Piece piece in pieces)
        {
            Transform t = piece.renderer.transform;
            piece.RestPosition = t.localPosition;
            piece.RestScale = t.localScale;
            piece.Bounds = piece.renderer.localBounds;
            piece.LightmapIndex = piece.renderer.lightmapIndex;
        }
        ShowBare();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Shader.SetGlobalColor(TintId, Color.clear);
        if (_blend != null) Destroy(_blend);
    }

    /// <summary>True: the light of the empty place, without the ger's shadow. False: that of the frame.</summary>
    public void SetEmpty(bool empty)
    {
        if (_empty == empty || (empty && emptyLight.lightmaps.Length != _coveredMaps.Length)) return;
        _empty = empty;
        UseLight(Current);
    }

    private bool HasRain => rainBareLight.lightmaps.Length == _coveredMaps.Length && rainCoveredLight.lightmaps.Length == _coveredMaps.Length
                            && rainBareLight.probes != null && rainCoveredLight.probes != null;
    private bool IsRainy => _rain > 0.995f && HasRain;

    /// <summary>How rainy the sky is: 0 = clear, 1 = overcast. On the way the baked light is dimmed bit by bit; at 1 the light
    /// that was baked under the rainy sky takes over.</summary>
    public void SetRain(float amount)
    {
        if (_coveredMaps == null || !HasRain || bareLight.probes == null) return;
        bool was = IsRainy;
        if (amount > 0f && amount < 0.995f && Mathf.Abs(amount - _rain) < 0.01f) return;
        _rain = amount;
        if (IsRainy != was) UseLight(Current);
        if (!IsRainy) Dim();
    }

    /// <summary>The clear light on its way to the rainy one: the light probes in between, the lightmaps darker.</summary>
    private void Dim()
    {
        if (_blend == null)
        {
            _clear = bareLight.probes.bakedProbes;
            _rainy = rainBareLight.probes.bakedProbes;
            if (_clear.Length != _rainy.Length) { Debug.LogWarning("GerCoverState: the rainy light doesn't match. Run Tools/Manzmaa/Bake Light (Bare And Covered Ger).", this); _rain = 0f; return; }
            _mixed = new SphericalHarmonicsL2[_clear.Length];
            _blend = Instantiate(bareLight.probes);
            Vector3 a = Vector3.zero, b = Vector3.zero;
            for (int i = 0; i < _clear.Length; i++)
                for (int c = 0; c < 3; c++) { a[c] += _clear[i][c, 0]; b[c] += _rainy[i][c, 0]; }
            _tint = new Color(b.x / a.x - 1f, b.y / a.y - 1f, b.z / a.z - 1f, 0f);
        }
        Shader.SetGlobalVector(TintId, (Vector4)_tint * _rain);
        for (int i = 0; i < _mixed.Length; i++) _mixed[i] = _clear[i] * (1f - _rain) + _rainy[i] * _rain;
        _blend.bakedProbes = _mixed;
        LightmapSettings.lightProbes = _blend;
    }

    /// <summary>Puts the cover on piece by piece. Does nothing if it's already on or going on.</summary>
    public void Cover()
    {
        if (Current == State.Covered || IsCovering) return;
        if (lightOnly) { CoverInstantly(); return; }
        _covering = StartCoroutine(CoverRoutine());
    }

    /// <summary>The whole cover at once, e.g. behind a fade.</summary>
    public void CoverInstantly()
    {
        if (Current == State.Covered) return;
        bool started = IsCovering;
        StopCovering();
        if (!started) onCoverStarted.Invoke();
        Pose(1f);
        UseLight(State.Covered);
        Finish();
    }

    /// <summary>Takes the whole cover off at once.</summary>
    public void ShowBare()
    {
        StopCovering();
        Pose(0f);
        UseLight(State.Bare);
        Current = State.Bare;
    }

    private IEnumerator CoverRoutine()
    {
        onCoverStarted.Invoke();
        PlaySound();

        bool switched = false;
        for (float time = 0f; time < 1f; time += Time.deltaTime / coverSeconds)
        {
            if (!switched && time >= switchLightAt)
            {
                switched = true;
                UseLight(State.Covered);
            }
            Pose(time);
            yield return null;
        }

        if (!switched) UseLight(State.Covered);
        Pose(1f);
        _covering = null;
        Finish();
    }

    private void Finish()
    {
        Current = State.Covered;
        onCovered.Invoke();
    }

    private void StopCovering()
    {
        if (_covering != null) StopCoroutine(_covering);
        _covering = null;
        if (_audio != null) _audio.Stop();
    }

    /// <summary>Places every piece as it is at <paramref name="time"/>: 0 is bare, 1 is covered.</summary>
    private void Pose(float time)
    {
        if (lightOnly) return;
        foreach (Piece piece in pieces)
        {
            float start = piece.motion == Motion.Show ? switchLightAt : piece.start;
            bool visible = time >= 1f || time > start;
            piece.renderer.enabled = visible;
            if (!visible) continue;

            float t = piece.motion == Motion.Show || time >= 1f ? 1f : Mathf.InverseLerp(start, piece.end, time);
            t = Mathf.Max(0.001f, 1f - Mathf.Pow(1f - t, 3f));   // quick at first, settles softly

            Vector3 scale = Vector3.one, centre = Vector3.zero;   // the ger's origin is the middle of its floor
            switch (piece.motion)
            {
                case Motion.Rise: scale.y = t; break;
                case Motion.Unroll: scale.y = t; centre.y = piece.RestPosition.y + piece.Bounds.max.y; break;
                case Motion.Spread: scale *= t; centre.y = roofTip; break;
                case Motion.Tighten: scale = new Vector3(Mathf.Lerp(1.05f, 1f, t), t, Mathf.Lerp(1.05f, 1f, t)); centre.y = piece.RestPosition.y + piece.Bounds.center.y; break;
                case Motion.Grow: scale *= t; centre = piece.RestPosition; break;
            }
            Transform tr = piece.renderer.transform;
            tr.localPosition = centre + Vector3.Scale(scale, piece.RestPosition - centre);
            tr.localScale = Vector3.Scale(scale, piece.RestScale);
        }
    }

    private void UseLight(State state)
    {
        int count = _coveredMaps.Length;
        bool rainy = IsRainy;
        if (rainy) Shader.SetGlobalColor(TintId, Color.clear);
        LightmapData[] covered = rainy ? Maps(rainCoveredLight) : _coveredMaps;
        LightProbes coveredProbes = rainy ? rainCoveredLight.probes : _coveredProbes;
        BakedLight bareNow = rainy ? rainBareLight : _empty ? emptyLight : bareLight;
        bool bare = state == State.Bare && bareNow.lightmaps.Length > 0;
        if (bare && bareNow.lightmaps.Length != count)
        {
            Debug.LogWarning("GerCoverState: the bare ger's light doesn't match the scene's. Run Tools/Manzmaa/Bake Light (Bare And Covered Ger).", this);
            bare = false;
        }

        // While bare, the covered light comes after the bare one, for the pieces that already use it.
        LightmapData[] maps = covered;
        if (bare)
        {
            LightmapData[] open = Maps(bareNow);
            maps = new LightmapData[count * 2];
            for (int i = 0; i < count; i++)
            {
                maps[i] = open[i];
                maps[count + i] = covered[i];
            }
        }
        LightmapSettings.lightmaps = maps;
        LightmapSettings.lightProbes = bare && bareNow.probes != null ? bareNow.probes : coveredProbes;

        foreach (Piece piece in pieces)
            if (piece.finalLight) piece.renderer.lightmapIndex = piece.LightmapIndex + (bare ? count : 0);
    }

    private static LightmapData[] Maps(BakedLight light)
    {
        var maps = new LightmapData[light.lightmaps.Length];
        for (int i = 0; i < maps.Length; i++)
            maps[i] = new LightmapData { lightmapColor = light.lightmaps[i], shadowMask = i < light.shadowmasks.Length ? light.shadowmasks[i] : null };
        return maps;
    }

    private void PlaySound()
    {
        if (coverSound == null) return;
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.minDistance = 4f;
            _audio.playOnAwake = false;
        }
        _audio.PlayOneShot(coverSound);
    }

    // Play mode only: the scene itself always shows the covered ger.
    [ContextMenu("Test: Cover")] private void TestCover() { if (Application.isPlaying) Cover(); }
    [ContextMenu("Test: Cover Instantly")] private void TestCoverInstantly() { if (Application.isPlaying) CoverInstantly(); }
    [ContextMenu("Test: Bare")] private void TestBare() { if (Application.isPlaying) ShowBare(); }
}
