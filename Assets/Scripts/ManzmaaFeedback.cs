using System.Collections;
using UnityEngine;
using TMPro;

/// <summary>
/// Central "Manzmaa" feedback hub: gives Manzmaa her lines and plays the experience's milestone audio
/// cues. Singleton so gameplay scripts can reach it without per-piece wiring (WoolPiece reports
/// landings; WoolBeating reports beaten clumps; TutorialSequence reports completion).
///
/// Cue map (the whole audio design lives here):
///   shear1 — tutorial complete.
///   shear2 — half of the wool is on the ground (half the shearing goal has landed).
///   Beat1  — the beating phase begins (PhaseManager.StartBeating).
///   Beat3  — every wool clump has been fully beaten; then the Felting phase begins (or, with no
///            felting group assigned, the big Restart appears).
///   feltingDoneCue — the felt has been rolled (FeltingSequence); then the big Restart appears.
///
/// Manzmaa says every instruction in the bubble next to her (ShowInstruction). The text strip in the view
/// is only for a scene without the bubble, or with Strip When Unseen on.
///
/// The strip and the big Restart button live on the head-locked FeedbackHUD canvas (built by
/// Tools/Manzmaa/Build Feedback HUD), so they follow the view.
/// </summary>
public class ManzmaaFeedback : MonoBehaviour
{
    public static ManzmaaFeedback Instance { get; private set; }

    [Header("Audio cues")]
    [Tooltip("Played once when the tutorial finishes.")]
    [SerializeField] private AudioClip shear1;
    [Tooltip("Played once when half of the wool is on the ground (half the shearing goal has landed).")]
    [SerializeField] private AudioClip shear2;

    [Header("Beating")]
    [Tooltip("How many wool clumps must be fully beaten before the finale fires (Scene1 has 7).")]
    [SerializeField] private int beatingTarget = 7;

    [Tooltip("Played once when the beating phase begins (e.g. Beat1). Leave empty to skip.")]
    [SerializeField] private AudioClip Beat1;
    [Tooltip("Played once when every wool clump has been fully beaten (the finale, e.g. Beat3).")]
    [SerializeField] private AudioClip Beat3;

    [Header("Beat3 subtitle")]
    [Tooltip("Show the message below once every clump is beaten. Off for now: the text is out of date " +
             "(it says the work is over and to open the book), but felting follows.")]
    [SerializeField] private bool showBeat3Subtitle = false;
    [Tooltip("Subtitle label on the head-locked HUD canvas, shown when the Beat3 finale starts.")]
    [SerializeField] private TMP_Text subtitleText;
    [Tooltip("The felt strip behind the subtitle. Shown and hidden together with it. Optional.")]
    [SerializeField] private GameObject subtitleBacking;
    [Tooltip("The text shown when Beat3 starts playing (the finale). Stays up through the end.")]
    [TextArea]
    [SerializeField] private string beat3Subtitle = "Well done!";

    [Header("Instructions (HUD subtitle)")]
    [Tooltip("Said right after the start button, until the player is near the sheep. Empty = nothing.")]
    [TextArea]
    [SerializeField] private string walkInstruction = "Thank you! Push the left stick to walk and the right stick to turn. Come with me to the sheep!";
    [Tooltip("Shown when shearing starts (after the intro, or on Restart / Previous into shearing).")]
    [TextArea]
    [SerializeField] private string shearingInstruction = "Touch the sheep's wool with the clippers in your right hand to shear it. We need the wool of 5 sheep!";
    [Tooltip("Shown when beating starts. Cleared once every clump is beaten.")]
    [TextArea]
    [SerializeField] private string beatingInstruction = "Hit each wool clump with your sticks until its number reaches zero.";
    [Tooltip("Shown with the big Restart button at the very end.")]
    [TextArea]
    [SerializeField] private string endInstruction = "Press Restart to begin again.";

    [Header("Manzmaa tells it")]
    [Tooltip("Show instructions in the bubble next to Manzmaa. Off = on the text strip in the view.")]
    [SerializeField] private bool speakInBubble = true;
    [Tooltip("Repeat her words on the text strip in the view while the bubble is out of sight.")]
    [SerializeField] private bool stripWhenUnseen = false;
    [Tooltip("Seconds the bubble has to be out of view before the strip comes up.")]
    [SerializeField, Min(0f)] private float stripAfter = 1.5f;

    [Header("References")]
    [Tooltip("CenterEyeAnchor. The cue AudioSource is parented here so cues play head-centred.")]
    [SerializeField] private Transform centerEyeAnchor;

    [Header("Felting (after beating)")]
    [Tooltip("Played once when the felt has been rolled up. Leave empty to skip.")]
    [SerializeField] private AudioClip feltingDoneCue;
    [Tooltip("Subtitle shown when the felt has been rolled up.")]
    [TextArea]
    [SerializeField] private string feltingDoneSubtitle = "Beautiful! The wool is pressed into a dense blanket of felt.";
    [Tooltip("Seconds the felting-done subtitle stays up before the Restart button appears " +
             "(used when no feltingDoneCue is set; otherwise the cue's length is used).")]
    [SerializeField] private float feltingDoneHold = 4f;

    [Header("End of experience")]
    [Tooltip("The Restart button. Once everything is done it's moved to centre and enlarged.")]
    [SerializeField] private RectTransform restartButton;
    [Tooltip("Anchored position the Restart button moves to for the finale. (0,0) = canvas centre.")]
    [SerializeField] private Vector2 endRestartCenteredPos = Vector2.zero;
    [Tooltip("Scale multiplier applied to the Restart button for the finale ('big').")]
    [SerializeField] private float endRestartScale = 2.5f;
    [Tooltip("The Next Step button. Hidden once the last step is done.")]
    [SerializeField] private GameObject nextStepButton;
    [Tooltip("The nav HUD panel. Tucked into its corner at the end so it doesn't cover the big Restart button.")]
    [SerializeField] private LazyFollowPanel navPanel;

    private int woolLandedCount = 0;
    private int woolBeatenCount = 0;
    private bool milestoneFired = false;
    private bool beatingMilestoneFired = false;
    private bool _tutorialHandled = false;

    // shear2 fires once this many sheared patches have landed. Derived from the shearing goal
    // (WoolTracker.PatchesToAdvance / 2) on the first landing, so "half the wool is on the ground".
    private int _halfWoolTarget = -1;

    private AudioSource _cueSource;
    private string _line;          // the instruction that's up now
    private float _unseenFor;      // seconds the bubble has been out of view

    /// <summary>Number of wool pieces that have come to rest this session (read-only).</summary>
    public int WoolLandedCount => woolLandedCount;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        SetupCueSource();
        InitSubtitle();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---- Public hooks -------------------------------------------------------

    /// <summary>
    /// Called once when the intro is over (from TutorialSequence, after the persistent HUD is revealed).
    /// Manzmaa tells how to get about, then what to do with the sheep.
    /// </summary>
    public void OnTutorialComplete()
    {
        if (_tutorialHandled) return;
        _tutorialHandled = true;

        PlayCue(shear1);

        // Off to the sheep: she walks ahead (ManzmaaGuide).
        ManzmaaCharacter.Instance?.SetOutFor(ManzmaaCharacter.Spot.Sheep);
        if (string.IsNullOrEmpty(walkInstruction)) ShowShearingInstruction();
        else StartCoroutine(TellTheWay());
    }

    /// <summary>How to get about first. What to do with the sheep once the player is nearly there.</summary>
    private IEnumerator TellTheWay()
    {
        ShowInstruction(walkInstruction, ManzmaaActing.Gesture.Beckon);
        float started = Time.time;
        ManzmaaGuide guide = FindAnyObjectByType<ManzmaaGuide>();
        while (_line == walkInstruction)
        {
            yield return new WaitForSeconds(0.25f);
            if (Time.time - started < 5f) continue;
            if (guide == null || Camera.main == null) break;
            Vector3 way = guide.Task != null ? guide.Task.position - Camera.main.transform.position : Vector3.zero;
            way.y = 0f;
            if (guide.Task != null && way.magnitude < 7f) break;
        }
        if (_line == walkInstruction) ShowShearingInstruction();
    }

    /// <summary>
    /// Called instead of OnTutorialComplete when the scene was reloaded straight into a phase (the nav
    /// HUD's ◀ / ↻): straight to the instruction, without the tutorial-complete cue.
    /// </summary>
    public void OnTutorialSkippedOnReload()
    {
        _tutorialHandled = true;
        ShowShearingInstruction();   // a reload into a later phase replaces it with that phase's own

        // Already at the sheep (a reload into a later phase moves her on from there).
        ManzmaaCharacter.Instance?.GoTo(ManzmaaCharacter.Spot.Sheep);
    }

    /// <summary>
    /// Called by PhaseManager when the beating phase begins (clumps activated). Plays the opening Beat1
    /// cue. Beat3 follows when every clump is beaten (RegisterWoolBeaten).
    /// </summary>
    public void StartBeating()
    {
        if (Beat1 != null)
            PlayCue(Beat1);
        ShowInstruction(beatingInstruction, ManzmaaActing.Gesture.Beat);
    }

    /// <summary>The shearing instruction, only while shearing is the current phase.</summary>
    private void ShowShearingInstruction()
    {
        var phases = PhaseManager.Instance;
        if (phases == null || phases.Current == PhaseManager.Phase.Shearing)
            ShowInstruction(shearingInstruction, ManzmaaActing.Gesture.Shear);
    }

    /// <summary>
    /// Called by each WoolPiece exactly once, the moment it settles (comes to rest). Never driven
    /// by collision events. Plays shear2 the first time half of the wool is on the ground.
    /// </summary>
    public void RegisterWoolLanded()
    {
        woolLandedCount++;

        if (milestoneFired) return;

        if (_halfWoolTarget < 0)
            _halfWoolTarget = ComputeHalfWoolTarget();

        if (woolLandedCount >= _halfWoolTarget)
        {
            milestoneFired = true;
            PlayCue(shear2);              // half the wool is on the ground
        }
    }

    /// <summary>
    /// Called by each WoolBeating clump the moment it finishes being beaten (its 50 hits). Once every
    /// clump is done, plays Beat3, then moves on to the Felting phase (or presents the big centred
    /// Restart button if there is no felting phase). Counted once per clump, never by collisions.
    /// </summary>
    public void RegisterWoolBeaten()
    {
        woolBeatenCount++;

        if (!beatingMilestoneFired && woolBeatenCount >= beatingTarget)
        {
            beatingMilestoneFired = true;
            PlayCue(Beat3);                       // every clump beaten -> Beat3 cue
            ShowBeat3Subtitle();
            ManzmaaActing.Instance?.Play(ManzmaaActing.Gesture.Cheer, 2.5f);
            IdleGlowController.StopAllGlowing();   // stop the clumps glowing/hinting

            // Let the Beat3 cue play out, then continue to felting (or end).
            StartCoroutine(AfterBeatingCue(Beat3));
        }
    }

    /// <summary>Manzmaa tells the player something: in her bubble, with a gesture. Stays up until replaced.</summary>
    public void ShowInstruction(string text, ManzmaaActing.Gesture gesture = ManzmaaActing.Gesture.Talk, Transform pointAt = null)
    {
        SetSubtitle(text);
        if (!string.IsNullOrEmpty(text)) ManzmaaActing.Instance?.Speak(text, gesture, pointAt);
    }

    /// <summary>One more sheep is shorn, and there are more to go.</summary>
    public void TellSheepDone(int done, int goal) =>
        ShowInstruction($"Well done! That's {done} of {goal} sheep.", ManzmaaActing.Gesture.Clap);

    /// <summary>Clear the HUD subtitle / instruction line.</summary>
    public void HideInstruction() => HideSubtitle();

    /// <summary>
    /// Called by FeltingSequence once the felt is folded: Manzmaa cheers, the felting-done cue plays,
    /// then the ending runs and the big centred Restart button appears.
    /// </summary>
    public void FinishFelting()
    {
        if (nextStepButton != null) nextStepButton.SetActive(false);
        PlayCue(feltingDoneCue);
        ManzmaaCharacter.Instance?.SetMood(ManzmaaCharacter.Mood.Happy);
        ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.FeltReady);
        ShowInstruction(feltingDoneSubtitle, ManzmaaActing.Gesture.Cheer);

        // The ending (ger covered, rain, inside by the fire) runs first; the Restart button comes after.
        if (GerEnding.Instance != null)
            GerEnding.Instance.Play(ShowEndRestart);
        else
            StartCoroutine(EndAfter(feltingDoneCue != null ? feltingDoneCue.length : feltingDoneHold));
    }

    /// <summary>Restart / Previous into the tea phase: the ending from where the argal is collected.</summary>
    public void StartTea()
    {
        HideSubtitle();
        if (GerEnding.Instance != null) GerEnding.Instance.PlayTea(ShowEndRestart);
        else ShowEndRestart();
    }

    /// <summary>The nav HUD's Next button. Hidden while there's nothing to skip to.</summary>
    public void ShowNextButton(bool show) { if (nextStepButton != null) nextStepButton.SetActive(show); }

    /// <summary>Half the shearing goal: shear2 plays once this many patches have landed. Read from the
    /// WoolTracker's PatchesToAdvance so it tracks the goal automatically.</summary>
    private static int ComputeHalfWoolTarget()
    {
        var tracker = FindAnyObjectByType<WoolTracker>();
        int goal = tracker != null ? tracker.PatchesToAdvance : 180;
        return Mathf.Max(1, goal / 2);
    }

    // ---- End of experience --------------------------------------------------

    /// <summary>Everything's done (felt rolled, or beating finished with no felting phase): present
    /// the Restart button big and centred so the player can start over.</summary>
    private void ShowEndRestart()
    {
        PhaseManager.Instance?.MarkFinished();   // the nav HUD's ↻ now restarts the whole experience
        if (nextStepButton != null) nextStepButton.SetActive(false);
        if (navPanel != null) navPanel.StayDocked();
        ShowInstruction(endInstruction, ManzmaaActing.Gesture.Wave);
        if (restartButton == null) return;
        EnsureCanvasActive(restartButton);
        restartButton.gameObject.SetActive(true);
        restartButton.anchoredPosition = endRestartCenteredPos;
        restartButton.localScale = Vector3.one * endRestartScale;
    }

    /// <summary>Show the Beat3 finale subtitle on the HUD. Stays up for the whole Beat3 cue, then
    /// HideSubtitle() clears it as the centred Restart appears (see EndAfterCue).</summary>
    private void ShowBeat3Subtitle()
    {
        SetSubtitle(showBeat3Subtitle ? beat3Subtitle : null);   // clears the beating instruction
    }

    /// <summary>Hide the Beat3 subtitle (called as the finale Restart takes centre stage).</summary>
    private void HideSubtitle() => SetSubtitle(null);

    /// <summary>Show <paramref name="text"/> on the subtitle strip, or hide the strip if it's empty.</summary>
    private void SetSubtitle(string text)
    {
        _line = text;
        _unseenFor = 0f;
        bool bubble = SpeaksInBubble;
        if (bubble) ManzmaaSpeechBubble.Instance.Show(text);
        if (string.IsNullOrEmpty(text)) ManzmaaActing.Instance?.StopSpeaking();
        ShowStrip(!string.IsNullOrEmpty(text) && !bubble);
    }

    private void ShowStrip(bool show)
    {
        if (subtitleText == null) return;
        show &= !ManzmaaCharacter.IsHidden;      // her words are hidden with her
        if (show) EnsureCanvasActive(subtitleText);
        subtitleText.text = show ? _line : string.Empty;
        subtitleText.enabled = show;
        if (subtitleBacking != null) subtitleBacking.SetActive(show);
    }

    private bool SpeaksInBubble => speakInBubble && ManzmaaSpeechBubble.Instance != null;

    // With Strip When Unseen, the strip stands in for the bubble while the player looks the other way.
    private void Update()
    {
        ManzmaaSpeechBubble bubble = ManzmaaSpeechBubble.Instance;
        if (!stripWhenUnseen || !speakInBubble || bubble == null || subtitleText == null || string.IsNullOrEmpty(_line)) return;
        _unseenFor = bubble.IsInView ? 0f : _unseenFor + Time.deltaTime;
        bool strip = _unseenFor > stripAfter && !ManzmaaCharacter.IsHidden;
        if (strip != subtitleText.enabled) ShowStrip(strip);
    }

    // ---- Helpers ------------------------------------------------------------

    private void SetupCueSource()
    {
        Transform parent = centerEyeAnchor != null ? centerEyeAnchor : transform;
        var go = new GameObject("ManzmaaCueAudio");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;

        _cueSource = go.AddComponent<AudioSource>();
        _cueSource.playOnAwake = false;
        _cueSource.loop = false;
        _cueSource.spatialBlend = 0f; // 2D: cue is consistent regardless of head orientation
    }

    private void PlayCue(AudioClip clip)
    {
        if (clip != null && _cueSource != null)
            _cueSource.PlayOneShot(clip);
    }

    /// <summary>Wait for the Beat3 cue to finish, clear its subtitle, then advance to the Felting
    /// phase. If no felting phase is set up, reveal the big centred Restart button instead.</summary>
    private IEnumerator AfterBeatingCue(AudioClip afterClip)
    {
        if (afterClip != null)
            yield return new WaitForSeconds(afterClip.length);

        // The Next Step button may have moved on during the cue; felting's instructions are up now.
        var phases = PhaseManager.Instance;
        if (phases != null && phases.Current != PhaseManager.Phase.Beating) yield break;

        HideSubtitle();

        if (phases != null && phases.HasNextPhase)
            phases.AdvancePhase(PhaseManager.Phase.Beating);
        else
            ShowEndRestart();
    }

    /// <summary>Wait, then clear the subtitle and reveal the big centred Restart button.</summary>
    private IEnumerator EndAfter(float seconds)
    {
        if (seconds > 0f)
            yield return new WaitForSeconds(seconds);

        HideSubtitle();
        ShowEndRestart();
    }

    /// <summary>Start the Beat3 subtitle label hidden; it only appears when Beat3 plays.</summary>
    private void InitSubtitle()
    {
        if (subtitleText == null) return;
        subtitleText.raycastTarget = false; // never intercept clicks meant for the Restart button
        SetSubtitle(null);
    }

    /// <summary>The Restart canvas is enabled around tutorial-complete; make sure it's on before showing.</summary>
    private static void EnsureCanvasActive(Component c)
    {
        if (c == null) return;
        Canvas canvas = c.GetComponentInParent<Canvas>(true);
        if (canvas != null && !canvas.gameObject.activeSelf)
            canvas.gameObject.SetActive(true);
    }
}
