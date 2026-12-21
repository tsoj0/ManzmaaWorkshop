using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Central "Manzmaa" feedback hub: shows sticker images and plays the experience's milestone audio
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
/// The subtitle label doubles as the instruction line for the felting steps (ShowInstruction).
///
/// The sticker Images, the subtitle strip and the big Restart button live on the head-locked
/// FeedbackHUD canvas (built by Tools/Manzmaa/Build Feedback HUD), so they follow the view.
/// </summary>
public class ManzmaaFeedback : MonoBehaviour
{
    public static ManzmaaFeedback Instance { get; private set; }

    [Header("Sticker Images (children of the Restart canvas)")]
    [Tooltip("Always-on sticker, anchored bottom-left. Shown at tutorial complete and kept up.")]
    [SerializeField] private Image persistentStickerImage;
    [Tooltip("Pop-in sticker on its own anchor. Used for short celebratory cues (the milestone).")]
    [SerializeField] private Image transientStickerImage;

    [Header("Sprites")]
    [SerializeField] private Sprite fightingSticker;
    [SerializeField] private Sprite goodSticker;

    [Header("Audio cues")]
    [Tooltip("Played once when the tutorial finishes.")]
    [SerializeField] private AudioClip shear1;
    [Tooltip("Played once when half of the wool is on the ground (half the shearing goal has landed).")]
    [SerializeField] private AudioClip shear2;

    [Header("Milestone")]
    [Tooltip("How long the transient 'good' sticker stays fully visible before it fades.")]
    [SerializeField] private float goodStickerDuration = 2.5f;

    [Header("Scene2 (beating) options")]
    [Tooltip("Show the persistent fighting sticker immediately on Start. Use in Scene2, which has no " +
             "tutorial to reveal it. Leave false in Scene1 (the tutorial hook shows it there).")]
    [SerializeField] private bool showFightingStickerOnStart = false;
    [Tooltip("How many wool clumps must be fully beaten before the finale fires (Scene1 has 7).")]
    [SerializeField] private int beatingTarget = 7;

    [Header("Beating audio (Scene2)")]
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
    [Tooltip("Shown when shearing starts (after the intro, or on Restart / Previous into shearing).")]
    [TextArea]
    [SerializeField] private string shearingInstruction = "Touch the sheep's wool with the clippers in your right hand to shear it.";
    [Tooltip("Shown when beating starts. Cleared once every clump is beaten.")]
    [TextArea]
    [SerializeField] private string beatingInstruction = "Hit each wool clump with your sticks until its number reaches zero.";
    [Tooltip("Shown with the big Restart button at the very end.")]
    [TextArea]
    [SerializeField] private string endInstruction = "Press Restart to begin again.";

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

    [Header("Transient sticker tuning")]
    [SerializeField] private float popDuration = 0.18f;
    [SerializeField, Range(0f, 1f)] private float popStartScale = 0.6f;
    [SerializeField] private float fadeDuration = 0.4f;

    private int woolLandedCount = 0;
    private int woolBeatenCount = 0;
    private bool milestoneFired = false;
    private bool beatingMilestoneFired = false;
    private bool _tutorialHandled = false;

    // shear2 fires once this many sheared patches have landed. Derived from the shearing goal
    // (WoolTracker.patchesToAdvance / 2) on the first landing, so "half the wool is on the ground".
    private int _halfWoolTarget = -1;

    private AudioSource _cueSource;
    private Coroutine _transientRoutine;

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
        InitSticker(persistentStickerImage);
        InitSticker(transientStickerImage);
        InitSubtitle();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // Scene2 has no tutorial completion to reveal the fighting sticker, so show it here.
        if (showFightingStickerOnStart)
            ShowPersistentSticker(fightingSticker);

        // Beat1 now plays when the beating phase begins (StartBeating), not at scene load — the
        // merged scene opens in the shearing phase.
    }

    // ---- Public hooks -------------------------------------------------------

    /// <summary>
    /// Called once when the tutorial finishes (from TutorialSequence, after the persistent HUD is
    /// revealed). Shows the fighting sticker for the rest of the session and plays shear1.
    /// </summary>
    public void OnTutorialComplete()
    {
        if (_tutorialHandled) return;
        _tutorialHandled = true;

        ShowPersistentSticker(fightingSticker);
        PlayCue(shear1);
        ShowShearingInstruction();

        // Off to the sheep, once the player isn't looking at her or the sheep spot.
        ManzmaaCharacter.Instance?.GoToWhenUnseen(ManzmaaCharacter.Spot.Sheep);
    }

    /// <summary>
    /// Called instead of OnTutorialComplete when the scene was reloaded straight into a phase (the nav
    /// HUD's ◀ / ↻): the fighting sticker comes back, without the tutorial-complete cue.
    /// </summary>
    public void OnTutorialSkippedOnReload()
    {
        _tutorialHandled = true;
        ShowPersistentSticker(fightingSticker);
        ShowShearingInstruction();   // a reload into a later phase replaces it with that phase's own

        // Already at the sheep (a reload into a later phase moves her on from there).
        ManzmaaCharacter.Instance?.GoTo(ManzmaaCharacter.Spot.Sheep);
    }

    /// <summary>
    /// Called by PhaseManager when the beating phase begins (clumps activated). Reveals the fighting
    /// sticker and plays the opening Beat1 cue. Beat3 follows when every clump is beaten
    /// (RegisterWoolBeaten).
    /// </summary>
    public void StartBeating()
    {
        ShowPersistentSticker(fightingSticker);
        if (Beat1 != null)
            PlayCue(Beat1);
        ShowInstruction(beatingInstruction);
    }

    /// <summary>The shearing instruction, only while shearing is the current phase.</summary>
    private void ShowShearingInstruction()
    {
        var phases = PhaseManager.Instance;
        if (phases == null || phases.Current == PhaseManager.Phase.Shearing)
            ShowInstruction(shearingInstruction);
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
            PlayCue(shear2);                                      // half the wool is on the ground
            ShowTransientSticker(goodSticker, goodStickerDuration);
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
            ShowTransientSticker(goodSticker, goodStickerDuration);
            ShowBeat3Subtitle();                  // Beat3 subtitle on the HUD
            IdleGlowController.StopAllGlowing();   // stop the clumps glowing/hinting

            // Let the Beat3 cue play out, then continue to felting (or end).
            StartCoroutine(AfterBeatingCue(Beat3));
        }
    }

    /// <summary>Show a felting-step instruction on the HUD subtitle line. Stays up until replaced.</summary>
    public void ShowInstruction(string text)
    {
        SetSubtitle(text);
    }

    /// <summary>Clear the HUD subtitle / instruction line.</summary>
    public void HideInstruction() => HideSubtitle();

    /// <summary>
    /// Called by FeltingSequence once the felt is rolled up: pops the good sticker, plays the
    /// felting-done cue with its subtitle, then presents the big centred Restart button.
    /// </summary>
    public void FinishFelting()
    {
        if (nextStepButton != null) nextStepButton.SetActive(false);
        PlayCue(feltingDoneCue);
        ShowTransientSticker(goodSticker, goodStickerDuration);
        ManzmaaCharacter.Instance?.SetMood(ManzmaaCharacter.Mood.Happy);
        ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.FeltReady);
        ShowInstruction(feltingDoneSubtitle);

        // The ending (ger covered, rain, inside by the fire) runs first; the Restart button comes after.
        if (GerEnding.Instance != null)
            GerEnding.Instance.Play(() => { HideSubtitle(); ShowEndRestart(); });
        else
            StartCoroutine(EndAfter(feltingDoneCue != null ? feltingDoneCue.length : feltingDoneHold));
    }

    /// <summary>Half the shearing goal: shear2 plays once this many patches have landed. Read from the
    /// firing WoolTracker's patchesToAdvance so it tracks the goal automatically.</summary>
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
        ShowInstruction(endInstruction);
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
        if (subtitleText == null) return;
        bool show = !string.IsNullOrEmpty(text);
        if (show) EnsureCanvasActive(subtitleText);
        subtitleText.text = show ? text : string.Empty;
        subtitleText.enabled = show;
        if (subtitleBacking != null) subtitleBacking.SetActive(show);
    }

    // ---- Generic sticker API (extend by passing any sprite) -----------------

    /// <summary>Swap the always-on sticker and keep it visible (no auto-hide).</summary>
    public void ShowPersistentSticker(Sprite s)
    {
        if (persistentStickerImage == null) return;
        EnsureCanvasActive(persistentStickerImage);
        if (s != null) persistentStickerImage.sprite = s;
        persistentStickerImage.enabled = true;
        SetAlpha(persistentStickerImage, 1f);
    }

    /// <summary>Hide the always-on sticker.</summary>
    public void HidePersistentSticker()
    {
        if (persistentStickerImage == null) return;
        SetAlpha(persistentStickerImage, 0f);
        persistentStickerImage.enabled = false;
    }

    /// <summary>Pop a sticker in on the transient anchor, hold for <paramref name="dur"/>, then fade out and hide.</summary>
    public void ShowTransientSticker(Sprite s, float dur)
    {
        if (transientStickerImage == null) return;
        EnsureCanvasActive(transientStickerImage);
        if (s != null) transientStickerImage.sprite = s;

        if (_transientRoutine != null) StopCoroutine(_transientRoutine);
        _transientRoutine = StartCoroutine(TransientRoutine(dur));
    }

    private IEnumerator TransientRoutine(float dur)
    {
        RectTransform rt = transientStickerImage.rectTransform;
        transientStickerImage.enabled = true;

        // Pop in (scale overshoot + fade up).
        float t = 0f;
        float pop = Mathf.Max(0.0001f, popDuration);
        while (t < pop)
        {
            t += Time.deltaTime;
            float n = Mathf.Clamp01(t / pop);
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(popStartScale, 1f, EaseOutBack(n));
            SetAlpha(transientStickerImage, n);
            yield return null;
        }
        rt.localScale = Vector3.one;
        SetAlpha(transientStickerImage, 1f);

        // Hold.
        if (dur > 0f) yield return new WaitForSeconds(dur);

        // Fade out.
        t = 0f;
        float fade = Mathf.Max(0.0001f, fadeDuration);
        while (t < fade)
        {
            t += Time.deltaTime;
            SetAlpha(transientStickerImage, Mathf.Lerp(1f, 0f, t / fade));
            yield return null;
        }

        SetAlpha(transientStickerImage, 0f);
        transientStickerImage.enabled = false;
        _transientRoutine = null;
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

    /// <summary>Reset a sticker to its hidden start state and make sure it never blocks the Restart button.</summary>
    private static void InitSticker(Image img)
    {
        if (img == null) return;
        img.raycastTarget = false; // never intercept clicks meant for the Restart button
        img.sprite = null;
        SetAlpha(img, 0f);
        img.enabled = false;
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

    private static void SetAlpha(Image img, float a)
    {
        if (img == null) return;
        Color c = img.color;
        c.a = a;
        img.color = c;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float xm = x - 1f;
        return 1f + c3 * xm * xm * xm + c1 * xm * xm;
    }
}
