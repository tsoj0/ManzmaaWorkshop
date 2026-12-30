using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The arrival, before the game: the view fades in from black in front of the empty place where the ger will
/// stand, with Manzmaa beside the player. She tells that the ger is built now, and it is (GerStory), up to where
/// the felt should come. "We don't have the felt!" Then one button appears: "Let's help Manzmaa". Pressing it
/// starts the game.
///
/// Without a GerStory in the scene she looks round and greets the player instead.
///
/// Runs on a fresh start only (first start, Previous from Shearing, Restart after the end). When the
/// nav HUD reloads into a phase it does nothing. The Arrival story hook (<see cref="ManzmaaStoryHooks"/>)
/// is told when the view is open.
/// </summary>
public class ArrivalSequence : MonoBehaviour
{
    public static ArrivalSequence Instance { get; private set; }

    [SerializeField] private TutorialSequence tutorial;
    [Tooltip("The \"Let's help Manzmaa\" button (Tools/Manzmaa/Build Feedback HUD makes it). Off in the scene.")]
    [SerializeField] private FeltButton startButton;
    [Tooltip("Show the controller pictures (grip, left stick, right stick) after the start button.")]
    [SerializeField] private bool controllerGuide = false;

    [Header("Timing")]
    [Tooltip("Seconds for the view to fade in from black.")]
    [SerializeField, Min(0.1f)] private float fadeInSeconds = 2f;
    [Tooltip("Seconds after Manzmaa begins her greeting before the start button appears.")]
    [SerializeField, Min(0f)] private float buttonAfter = 2.5f;

    [Header("Manzmaa")]
    [Tooltip("Points Manzmaa looks at in turn, in her own space (x right, y up, z ahead of her): the empty walls and roof.")]
    [SerializeField] private Vector3[] lookAround = { new Vector3(-1.4f, 2.1f, 2.2f), new Vector3(1.4f, 2.0f, 2.2f) };
    [Tooltip("Seconds on each of those points.")]
    [SerializeField, Min(0.5f)] private float secondsPerLook = 2.5f;
    [Tooltip("What Manzmaa says in her bubble when she notices the player. Empty = nothing.")]
    [TextArea] [SerializeField] private string greeting = "Hello! I'm Manzmaa. Winter is coming and my ger has no felt. Will you help me make some?";
    [Tooltip("Seconds after the view opens before she says it.")]
    [SerializeField, Min(0f)] private float greetAfter = 2.5f;

    [Header("The building of the ger (GerStory)")]
    [Tooltip("What she says before the ger is built.")]
    [TextArea] [SerializeField] private string buildLine = "Look, this is how our ger is built.";
    [Tooltip("What she says when the building stops.")]
    [TextArea] [SerializeField] private string missingLine = "Oh no! We don't have the felt!";
    [Tooltip("Seconds after the view opens before her first line, and the time to read a line once she has said it.")]
    [SerializeField, Min(0f)] private float lineAfter = 1.2f, readSeconds = 1.5f;

    [Header("Music")]
    [Tooltip("The background music fades in with the view.")]
    [SerializeField] private bool fadeInMusic = true;

    /// <summary>True from the fade-in until the start button is pressed.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Raised once, when the start button is pressed.</summary>
    public event Action Finished;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        if (startButton != null) startButton.transform.parent.gameObject.SetActive(false);

        // Reloaded into a phase by the nav HUD: no arrival (the tutorial skips itself too).
        if (PhaseManager.WillSkipIntro || tutorial == null)
        {
            if (tutorial == null) Debug.LogWarning("ArrivalSequence: no Tutorial set, so there's no arrival.", this);
            enabled = false;
            return;
        }

        IsRunning = true;
        tutorial.HoldForArrival();
        if (startButton != null) startButton.onPressed.AddListener(StartStory);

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
        if (startButton != null) startButton.onPressed.RemoveListener(StartStory);
        if (Instance == this) Instance = null;
    }

    private IEnumerator Run()
    {
        ManzmaaCharacter manzmaa = ManzmaaCharacter.Instance;
        if (manzmaa != null)
        {
            manzmaa.GoTo(ManzmaaCharacter.Spot.Arrival);
            manzmaa.SetMood(GerStory.Instance != null ? ManzmaaCharacter.Mood.Hopeful : ManzmaaCharacter.Mood.Worried, true);
        }
        if (GerStory.Instance != null) { yield return ShowBuilding(manzmaa); yield break; }

        // Looking around: Manzmaa looks from one empty wall to the next, until she notices the player.
        float started = Time.time, open = started + fadeInSeconds;
        bool told = false;
        int look = -1;
        while (Time.time < open + greetAfter)
        {
            if (!told && Time.time >= open)
            {
                told = true;
                ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.Arrival);
            }
            int next = lookAround.Length == 0 ? -1 : (int)((Time.time - started) / secondsPerLook) % lookAround.Length;
            if (manzmaa != null && next >= 0 && next != look)
                manzmaa.LookAt(manzmaa.transform.TransformPoint(lookAround[look = next]));
            yield return null;
        }
        if (!string.IsNullOrEmpty(greeting)) ManzmaaFeedback.Instance?.ShowInstruction(greeting, ManzmaaActing.Gesture.Wave);
        else if (manzmaa != null) manzmaa.LookAtPlayer();
        yield return new WaitForSeconds(buttonAfter);
        yield return ShowButton();
    }

    /// <summary>Manzmaa's two lines, with the frame of the ger being built in between.</summary>
    private IEnumerator ShowBuilding(ManzmaaCharacter manzmaa)
    {
        GerStory story = GerStory.Instance;
        if (manzmaa != null) manzmaa.LookAtPlayer();
        yield return new WaitForSeconds(fadeInSeconds);
        ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.Arrival);
        yield return new WaitForSeconds(lineAfter);

        yield return Say(buildLine, ManzmaaActing.Gesture.Wave);
        ManzmaaFeedback.Instance?.HideInstruction();
        story.IntroFinished();
        while (story.Now == GerStory.Part.Frame) yield return null;

        if (manzmaa != null) manzmaa.SetMood(ManzmaaCharacter.Mood.Worried);
        yield return Say(missingLine, ManzmaaActing.Gesture.Talk);
        story.MissingFinished();        // the line stays up beside the button
        yield return ShowButton();
    }

    private IEnumerator Say(string line, ManzmaaActing.Gesture gesture)
    {
        ManzmaaFeedback.Instance?.ShowInstruction(line, gesture);
        yield return null;
        while (ManzmaaActing.Instance != null && ManzmaaActing.Instance.IsSpeaking) yield return null;
        yield return new WaitForSeconds(readSeconds);
    }

    private IEnumerator ShowButton()
    {
        if (startButton == null) { StartStory(); yield break; }
        Transform button = startButton.transform.parent;
        button.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            button.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, 1f - (1f - t) * (1f - t));
            yield return null;
        }
        button.localScale = Vector3.one;
    }

    /// <summary>The start button: off to help Manzmaa.</summary>
    [ContextMenu("Test: Start button (Play mode)")]
    public void StartStory()
    {
        if (!Application.isPlaying || !IsRunning) return;
        IsRunning = false;
        StopAllCoroutines();
        if (fadeInMusic) StartCoroutine(FadeInMusic(0.5f));
        if (startButton != null) startButton.transform.parent.gameObject.SetActive(false);
        ManzmaaCharacter.Instance?.SetMood(ManzmaaCharacter.Mood.Hopeful);
        ManzmaaCharacter.Instance?.LookAsMoodSays();
        ManzmaaFeedback.Instance?.HideInstruction();
        tutorial.Begin(controllerGuide);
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
}
