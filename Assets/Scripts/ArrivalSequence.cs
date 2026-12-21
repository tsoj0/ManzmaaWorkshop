using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The arrival, before the control tutorial: the view fades in from black inside the bare ger frame,
/// Manzmaa stands worried and looks at the empty walls, and the player has a moment to look round.
/// Then she glances at the player and the existing <see cref="TutorialSequence"/> starts.
///
/// Runs on a fresh start only (first start, Previous from Shearing, Restart after the end). When the
/// nav HUD reloads into a phase it does nothing, like the tutorial. The tutorial's Skip button skips
/// both. Nothing is shown or said: the Arrival story hook (<see cref="ManzmaaStoryHooks"/>) is told
/// when the view is open, for a line to be added later.
/// </summary>
public class ArrivalSequence : MonoBehaviour
{
    public static ArrivalSequence Instance { get; private set; }

    [SerializeField] private TutorialSequence tutorial;

    [Header("Timing")]
    [Tooltip("Seconds for the view to fade in from black.")]
    [SerializeField, Min(0.1f)] private float fadeInSeconds = 2f;
    [Tooltip("Seconds to look around after the fade, before the tutorial starts by itself.")]
    [SerializeField, Min(0f)] private float lookAroundSeconds = 8f;
    [Tooltip("A trigger press starts the tutorial sooner (once the view has faded in).")]
    [SerializeField] private bool triggerStartsSooner = true;

    [Header("Manzmaa")]
    [Tooltip("Points Manzmaa looks at in turn, in her own space (x right, y up, z ahead of her): the empty walls and roof.")]
    [SerializeField] private Vector3[] lookAround = { new Vector3(-1.4f, 2.1f, 2.2f), new Vector3(1.4f, 2.0f, 2.2f) };
    [Tooltip("Seconds on each of those points.")]
    [SerializeField, Min(0.5f)] private float secondsPerLook = 2.5f;
    [Tooltip("Seconds she looks at the player before the tutorial starts, and for a moment after.")]
    [SerializeField, Min(0f)] private float glanceSeconds = 1.2f;

    [Header("Music")]
    [Tooltip("The background music fades in with the view.")]
    [SerializeField] private bool fadeInMusic = true;

    /// <summary>True from the fade-in until the tutorial starts (or is skipped).</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Raised once, when the tutorial starts or the arrival is skipped.</summary>
    public event Action Finished;

    private bool _skipped;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;

        // Reloaded into a phase by the nav HUD: no arrival (the tutorial skips itself too).
        if (PhaseManager.WillSkipIntro || tutorial == null)
        {
            if (tutorial == null) Debug.LogWarning("ArrivalSequence: no Tutorial set, so there's no arrival.", this);
            enabled = false;
            return;
        }

        IsRunning = true;
        tutorial.HoldForArrival();
        tutorial.Ended += OnTutorialEnded;
        tutorial.Skipped += OnTutorialEnded;

        // Black from the very first frame: OVRScreenFade fades in by itself when it starts.
        OVRScreenFade fade = PhaseManager.GetOrAddScreenFade();
        if (fade != null)
        {
            fade.fadeColor = Color.black;
            fade.fadeTime = fadeInSeconds;
            fade.fadeOnStart = true;
        }
    }

    private void Start()
    {
        if (!IsRunning) return;
        if (fadeInMusic) StartCoroutine(FadeInMusic());
        StartCoroutine(Run());
    }

    private void OnDestroy()
    {
        if (tutorial != null) { tutorial.Ended -= OnTutorialEnded; tutorial.Skipped -= OnTutorialEnded; }
        if (Instance == this) Instance = null;
    }

    private IEnumerator Run()
    {
        ManzmaaCharacter manzmaa = ManzmaaCharacter.Instance;
        if (manzmaa != null)
        {
            manzmaa.GoTo(ManzmaaCharacter.Spot.Arrival);
            manzmaa.SetMood(ManzmaaCharacter.Mood.Worried, true);
        }

        // Looking around: Manzmaa looks from one empty wall to the next.
        float started = Time.time;
        float open = started + fadeInSeconds;
        float end = open + lookAroundSeconds;
        bool told = false;
        int look = -1;
        while (Time.time < end - glanceSeconds)
        {
            if (!told && Time.time >= open)
            {
                told = true;
                ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.Arrival);
            }
            int next = lookAround.Length == 0 ? -1 : (int)((Time.time - started) / secondsPerLook) % lookAround.Length;
            if (manzmaa != null && next >= 0 && next != look)
                manzmaa.LookAt(manzmaa.transform.TransformPoint(lookAround[look = next]));
            if (triggerStartsSooner && Time.time >= open + 0.5f && TriggerPressed())
                break;
            yield return null;
        }
        if (!told) ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.Arrival);

        // A glance at the player, then the tutorial.
        if (manzmaa != null) manzmaa.LookAtPlayer();
        yield return new WaitForSeconds(glanceSeconds);
        IsRunning = false;
        tutorial.Begin();
        Finished?.Invoke();
        yield return new WaitForSeconds(glanceSeconds);
        if (manzmaa != null && !_skipped) manzmaa.LookAsMoodSays();
    }

    private static bool TriggerPressed() =>
        OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger) || OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger);

    // Skip pressed during the arrival: it's over as well.
    private void OnTutorialEnded()
    {
        if (!IsRunning) return;
        IsRunning = false;
        _skipped = true;
        StopAllCoroutines();
        if (fadeInMusic) StartCoroutine(FadeInMusic(0.5f));
        ManzmaaCharacter.Instance?.LookAsMoodSays();
        Finished?.Invoke();
    }

    private IEnumerator FadeInMusic(float? seconds = null)
    {
        yield return null;   // the music starts in BackgroundMusicPlayer.Start
        AudioSource music = BackgroundMusicPlayer.Source;
        if (music == null) yield break;
        float full = BackgroundMusicPlayer.Volume;
        float time = seconds ?? fadeInSeconds;
        float from = seconds.HasValue ? Mathf.Min(music.volume, full) : 0f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            music.volume = Mathf.Lerp(from, full, t / time);
            yield return null;
        }
        music.volume = full;
    }

    [ContextMenu("Test: Start the tutorial now (Play mode)")]
    private void TestStartNow()
    {
        if (!Application.isPlaying || !IsRunning) return;
        StopAllCoroutines();
        IsRunning = false;
        ManzmaaCharacter.Instance?.LookAsMoodSays();
        if (fadeInMusic) StartCoroutine(FadeInMusic(0.3f));
        tutorial.Begin();
        Finished?.Invoke();
    }
}
