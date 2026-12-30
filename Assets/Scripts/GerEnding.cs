using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The ending, after the second fold (ManzmaaFeedback.FinishFelting calls <see cref="Play"/>):
///   1. The new felt lifts off the table and fades.
///   2. Under black the player stands in front of the ger frame, Manzmaa beside them; the building of the ger
///      goes on, from the lining to the furniture (GerStory). Next shows the finished ger at once.
///   3. The tea phase (MilkTeaSequence): the player collects argal in a basket before the rain.
///   4. Rain starts everywhere round the player, the ger staying dry (RainField), and the Rain story hook.
///   5. Under black the player is inside (and the Inside story hook). The player lights the stove and
///      cooks milk tea; Manzmaa is happy.
///   6. A moment later the end Restart button appears.
/// Without a tea phase set up, the collecting is left out and the fire and tea are simply there inside.
/// Nothing here is shown at the start, so every scene load (Restart, Previous) begins without it.
/// Inside a covered ger the rain sounds muffled, as if it's hitting the felt roof.
/// </summary>
public class GerEnding : MonoBehaviour
{
    public static GerEnding Instance { get; private set; }

    [Header("Places")]
    [SerializeField] private GerCoverState cover;
    [Tooltip("Where the player stands to watch the ger being covered, facing it.")]
    [SerializeField] private Transform coverView;
    [Tooltip("Where the player stands inside at the end, facing the stove.")]
    [SerializeField] private Transform insideView;
    [Tooltip("Where the player sits down at the table for the milk tea, facing Manzmaa.")]
    [SerializeField] private Transform tableView;
    [Tooltip("The middle of the ger, on the ground: inside this radius the rain sounds muffled.")]
    [SerializeField] private Transform gerCentre;
    [SerializeField, Min(0.5f)] private float gerRadius = 4.2f;

    [Header("Timing (seconds)")]
    [Tooltip("After the second fold, before the felt lifts (Manzmaa is happy, the good sticker shows).")]
    [SerializeField, Min(0f)] private float waitAfterFold = 2.5f;
    [SerializeField, Min(0.1f)] private float feltLift = 2f;
    [SerializeField, Min(0.1f)] private float fade = 1f;
    [Tooltip("Rain outside, before going inside.")]
    [SerializeField, Min(0f)] private float rainOutside = 4f;
    [Tooltip("Inside, before the end Restart button appears.")]
    [SerializeField, Min(0f)] private float insideBeforeRestart = 4f;

    [Header("Rain")]
    [SerializeField] private ParticleSystem[] rain = new ParticleSystem[0];
    [Tooltip("Rain sound. Empty = a placeholder rain sound made when the scene starts.")]
    [SerializeField] private AudioClip rainSound;
    [SerializeField] private AudioSource rainAudio;
    [SerializeField, Range(0f, 1f)] private float rainVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float insideVolume = 0.3f;
    [Tooltip("Highest pitch heard outside and inside the covered ger (Hz).")]
    [SerializeField] private float outsideCutoff = 7000f, insideCutoff = 700f;
    [SerializeField, Min(0.1f)] private float rainFadeIn = 3f;

    [Header("Inside")]
    [Tooltip("Stove fire, its glow and the chimney smoke.")]
    [SerializeField] private ParticleSystem[] fire = new ParticleSystem[0];
    [Tooltip("Steam over the pot and the tea.")]
    [SerializeField] private ParticleSystem[] steam = new ParticleSystem[0];

    /// <summary>True from Play until the end Restart button shows.</summary>
    public bool IsPlaying { get; private set; }
    public bool IsRaining { get; private set; }

    private AudioLowPassFilter _muffle;
    private float _rainLevel;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        SetEffects(rain, false);
        SetEffects(fire, false);
        SetEffects(steam, false);
        if (rainAudio != null)
        {
            rainAudio.playOnAwake = false;
            rainAudio.loop = true;
            rainAudio.spatialBlend = 0f;
            rainAudio.volume = 0f;
            rainAudio.Stop();
            _muffle = rainAudio.GetComponent<AudioLowPassFilter>();
            if (_muffle == null) _muffle = rainAudio.gameObject.AddComponent<AudioLowPassFilter>();
            _muffle.cutoffFrequency = outsideCutoff;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Run the ending; <paramref name="whenDone"/> shows the end Restart button.</summary>
    public void Play(Action whenDone)
    {
        if (IsPlaying) return;
        IsPlaying = true;
        StartCoroutine(Run(whenDone));
    }

    /// <summary>The ending from the tea phase on, with the ger already covered (Restart / Previous).</summary>
    public void PlayTea(Action whenDone)
    {
        if (IsPlaying) return;
        IsPlaying = true;
        DayProgression.Instance?.SetCloudiness(1f, true);
        MovePlayer(coverView);
        if (GerStory.Instance != null) GerStory.Instance.ShowReady();
        else if (cover != null) cover.CoverInstantly();
        MilkTeaSequence.Instance?.PrepareOutside();
        StartCoroutine(RunTea(whenDone, true));
    }

    /// <summary>The stove fire with its glow and the chimney smoke.</summary>
    public void SetFire(bool on) => SetEffects(fire, on);

    /// <summary>Steam over the pot and the tea.</summary>
    public void SetSteam(bool on) => SetEffects(steam, on);

    /// <summary>Only the steam over the pot, or only that over the table.</summary>
    public void SetSteam(string which, bool on) => SetEffects(Array.FindAll(steam, s => s != null && s.name == which), on);

    private IEnumerator Run(Action whenDone)
    {
        yield return new WaitForSeconds(waitAfterFold);

        // 1. The felt lifts and fades.
        var felting = FindAnyObjectByType<FeltingSequence>();
        Transform felt = felting != null ? felting.FeltSheet : null;
        if (felt != null)
        {
            Vector3 from = felt.position, scale = felt.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / feltLift)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                felt.position = from + Vector3.up * (0.5f * e);
                felt.localScale = scale * Mathf.Lerp(1f, 0.02f, e * e);
                yield return null;
            }
            felt.gameObject.SetActive(false);
        }

        // 2. In front of the ger, which is covered.
        yield return FadeOut();
        ManzmaaFeedback.Instance?.HideInstruction();
        DayProgression.Instance?.SetCloudiness(1f, true);   // fully overcast for the rain, even if the steps were skipped
        bool tea = PhaseManager.Instance != null && PhaseManager.Instance.EnterTeaPhase() && MilkTeaSequence.Instance != null;
        if (tea && GerStory.Instance == null) MilkTeaSequence.Instance.PrepareOutside();
        MovePlayer(coverView);
        ManzmaaCharacter manzmaa = ManzmaaCharacter.Instance;
        if (manzmaa != null)
        {
            manzmaa.GoTo(ManzmaaCharacter.Spot.Door);
            manzmaa.SetMood(ManzmaaCharacter.Mood.Happy, true);
        }
        yield return null;
        yield return null;
        FadeIn();
        yield return new WaitForSeconds(fade);

        GerStory story = GerStory.Instance;
        if (story != null)
        {
            if (tea) ManzmaaFeedback.Instance?.ShowNextButton(true);
            story.FeltFinished();
            while (story.Now == GerStory.Part.Covers) yield return null;
            // Now that the camp is there: the argal, and the basket for it.
            if (tea) { MilkTeaSequence.Instance.PrepareOutside(); story.Bring(MilkTeaSequence.Instance.Basket); }
        }
        else if (cover != null)
        {
            cover.Cover();
            while (cover.IsCovering) yield return null;
        }

        yield return RunTea(whenDone, tea);
    }

    private IEnumerator RunTea(Action whenDone, bool tea)
    {
        ManzmaaCharacter manzmaa = ManzmaaCharacter.Instance;
        MilkTeaSequence cooking = tea ? MilkTeaSequence.Instance : null;
        tea = cooking != null;

        // 3. Argal, before the rain.
        if (tea)
        {
            ManzmaaFeedback.Instance?.ShowNextButton(true);
            yield return null;
            yield return cooking.Collect();
        }

        // 4. Rain.
        StartRain();
        ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.Rain);
        yield return new WaitForSeconds(rainOutside);

        // 5. Inside, by the stove.
        yield return FadeOut();
        ManzmaaFeedback.Instance?.HideInstruction();
        MovePlayer(insideView);
        if (manzmaa != null) manzmaa.GoTo(ManzmaaCharacter.Spot.Inside);
        if (tea) cooking.PrepareInside();
        else { SetFire(true); SetSteam(true); }
        yield return null;
        yield return null;
        FadeIn();
        ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.Inside);
        if (tea)
        {
            yield return new WaitForSeconds(fade);
            yield return cooking.Cook();

            // To the table: into the teapot, into the bowls, and drink together.
            yield return FadeOut();
            ManzmaaFeedback.Instance?.HideInstruction();
            MovePlayer(tableView);
            if (manzmaa != null) manzmaa.GoTo(ManzmaaCharacter.Spot.Table);
            cooking.PrepareTable();
            yield return null;
            yield return null;
            FadeIn();
            yield return new WaitForSeconds(fade);
            yield return cooking.Serve();
        }
        else yield return new WaitForSeconds(fade);
        yield return new WaitForSeconds(insideBeforeRestart);

        // 6. The end.
        IsPlaying = false;
        whenDone?.Invoke();
    }

    private void Update()
    {
        if (!IsRaining || rainAudio == null) return;
        _rainLevel = Mathf.MoveTowards(_rainLevel, 1f, Time.deltaTime / rainFadeIn);

        bool inside = cover != null && cover.Current == GerCoverState.State.Covered && IsInside();
        float k = 1f - Mathf.Exp(-3f * Time.deltaTime);
        rainAudio.volume = Mathf.Lerp(rainAudio.volume, _rainLevel * (inside ? insideVolume : rainVolume), k);
        if (_muffle != null)
            _muffle.cutoffFrequency = Mathf.Lerp(_muffle.cutoffFrequency, inside ? insideCutoff : outsideCutoff, k);
    }

    private bool IsInside()
    {
        Camera eye = Camera.main;
        if (eye == null || gerCentre == null) return false;
        Vector3 d = eye.transform.position - gerCentre.position;
        return d.x * d.x + d.z * d.z < gerRadius * gerRadius;
    }

    private void StartRain()
    {
        IsRaining = true;
        SetEffects(rain, true);
        if (rainAudio == null) return;
        rainAudio.clip = rainSound != null ? rainSound : MakeRainSound();
        rainAudio.volume = 0f;
        rainAudio.Play();
    }

    private static void SetEffects(ParticleSystem[] systems, bool on)
    {
        foreach (ParticleSystem ps in systems)
        {
            if (ps == null) continue;
            if (on) { ps.gameObject.SetActive(true); ps.Play(true); }
            else { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.gameObject.SetActive(false); }
        }
    }

    // ---- Fades and moving the player ---------------------------------------------------

    private IEnumerator FadeOut()
    {
        OVRScreenFade f = PhaseManager.GetOrAddScreenFade();
        if (f == null) yield break;
        f.fadeColor = Color.black;
        f.fadeTime = fade;
        f.FadeOut();
        yield return new WaitForSeconds(fade);
    }

    private void FadeIn()
    {
        // A Restart that began meanwhile runs its own fade.
        if (PhaseManager.Instance != null && PhaseManager.Instance.IsTransitioning) return;
        OVRScreenFade f = PhaseManager.GetOrAddScreenFade();
        if (f == null) return;
        f.fadeTime = fade;
        f.FadeIn();
    }

    private static void MovePlayer(Transform to)
    {
        if (to != null) FeltingSequence.MovePlayerTo(to);
    }

    // ---- A placeholder rain sound ---------------------------------------------------------

    /// <summary>Eight seconds of steady rain, looping without a seam: a soft wash of falling water,
    /// many small drops pattering close by, a few bigger ones, and a slow swell like gusts.</summary>
    private static AudioClip MakeRainSound()
    {
        const int rate = 22050, length = rate * 8, overlap = rate / 2;
        var data = new float[length + overlap];
        var random = new System.Random(7);
        float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);

        float washLow = 0f, washLower = 0f;          // the wash: band-limited noise
        float tickLow = 0f, tickEnv = 0f;            // small drops: short bright clicks
        float plopLow = 0f, plopEnv = 0f, plopHz = 0f, plopPhase = 0f;   // bigger drops: a short low "plip"
        float swell = 1f, swellTarget = 1f;
        for (int i = 0; i < data.Length; i++)
        {
            if (i % (rate / 2) == 0) swellTarget = 0.8f + (float)random.NextDouble() * 0.4f;
            swell += (swellTarget - swell) * 0.00005f;

            float n = Noise();
            washLow += (n - washLow) * 0.45f;
            washLower += (washLow - washLower) * 0.03f;
            float wash = (washLow - washLower) * 0.55f;

            if (random.NextDouble() < 0.012) tickEnv = Mathf.Max(tickEnv, 0.15f + (float)(random.NextDouble() * random.NextDouble()) * 0.55f);
            tickEnv *= 0.965f;
            float t = Noise();
            tickLow += (t - tickLow) * 0.6f;
            float tick = (t - tickLow) * tickEnv;

            if (random.NextDouble() < 0.0006) { plopEnv = 0.25f + (float)random.NextDouble() * 0.35f; plopHz = 900f + (float)random.NextDouble() * 1400f; }
            plopEnv *= 0.9975f;
            plopPhase += plopHz / rate;
            plopLow += (Noise() - plopLow) * 0.2f;
            float plop = (Mathf.Sin(plopPhase * Mathf.PI * 2f) * 0.6f + plopLow * 0.4f) * plopEnv;

            data[i] = (wash + tick + plop) * swell;
        }
        // Fold the extra end over the start, so the loop has no click.
        var clip = new float[length];
        float peak = 0.0001f;
        for (int i = 0; i < length; i++)
        {
            float v = data[i];
            if (i < overlap) { float a = (float)i / overlap; v = v * a + data[length + i] * (1f - a); }
            clip[i] = v;
            peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        for (int i = 0; i < length; i++) clip[i] *= 0.8f / peak;
        AudioClip sound = AudioClip.Create("RainPlaceholder", length, 1, rate, false);
        sound.SetData(clip, 0);
        return sound;
    }

    [ContextMenu("Test: Play the ending now (Play mode)")]
    private void TestPlay() { if (Application.isPlaying) Play(() => Debug.Log("GerEnding: done (the end Restart would show now).")); }
}
