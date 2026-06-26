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
///   Beat3  — every wool clump has been fully beaten (the finale); then the big Restart appears.
///
/// The two sticker Images live on the existing head-locked Restart canvas (HeadLockedHUD), so they
/// inherit its follow behaviour — no separate follower is added here.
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
    [Tooltip("Subtitle label on the head-locked HUD canvas, shown when the Beat3 finale starts.")]
    [SerializeField] private TMP_Text subtitleText;
    [Tooltip("The text shown when Beat3 starts playing (the finale). Stays up through the end.")]
    [TextArea]
    [SerializeField] private string beat3Subtitle = "Well done!";

    [Header("References")]
    [Tooltip("CenterEyeAnchor. The cue AudioSource is parented here so cues play head-centred.")]
    [SerializeField] private Transform centerEyeAnchor;

    [Header("End of experience (Beat3 finale)")]
    [Tooltip("The Restart button. Once everything is done it's moved to centre and enlarged.")]
    [SerializeField] private RectTransform restartButton;
    [Tooltip("Anchored position the Restart button moves to for the finale. (0,0) = canvas centre.")]
    [SerializeField] private Vector2 endRestartCenteredPos = Vector2.zero;
    [Tooltip("Scale multiplier applied to the Restart button for the finale ('big').")]
    [SerializeField] private float endRestartScale = 2.5f;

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
    /// clump is done, plays the Beat3 finale and then presents the big centred Restart button.
    /// Counted once per clump, never by collisions.
    /// </summary>
    public void RegisterWoolBeaten()
    {
        woolBeatenCount++;

        if (!beatingMilestoneFired && woolBeatenCount >= beatingTarget)
        {
            beatingMilestoneFired = true;
            PlayCue(Beat3);                       // every clump beaten -> finale cue
            ShowBeat3Subtitle();                  // finale subtitle on the HUD
            IdleGlowController.StopAllGlowing();   // stop the clumps glowing/hinting

            // Finale: let the Beat3 cue play out, then present the big centred Restart button.
            StartCoroutine(EndAfterCue(Beat3));
        }
    }

    /// <summary>Half the shearing goal: shear2 plays once this many patches have landed. Read from the
    /// firing WoolTracker's patchesToAdvance so it tracks the goal automatically.</summary>
    private static int ComputeHalfWoolTarget()
    {
        var tracker = FindObjectOfType<WoolTracker>();
        int goal = tracker != null ? tracker.PatchesToAdvance : 180;
        return Mathf.Max(1, goal / 2);
    }

    // ---- End of experience --------------------------------------------------

    /// <summary>Everything's done (all clumps beaten, Beat3 played out): present the Restart button
    /// big and centred so the player can start over. Replaces the old advance-to-poster hand-off.</summary>
    private void ShowEndRestart()
    {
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
        if (subtitleText == null) return;
        EnsureCanvasActive(subtitleText);
        subtitleText.text = beat3Subtitle;
        subtitleText.enabled = true;
    }

    /// <summary>Hide the Beat3 subtitle (called as the finale Restart takes centre stage).</summary>
    private void HideSubtitle()
    {
        if (subtitleText == null) return;
        subtitleText.text = string.Empty;
        subtitleText.enabled = false;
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

    /// <summary>Wait for the finale cue to finish, then clear the subtitle and reveal the big centred
    /// Restart button.</summary>
    private IEnumerator EndAfterCue(AudioClip afterClip)
    {
        if (afterClip != null)
            yield return new WaitForSeconds(afterClip.length);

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
        subtitleText.text = string.Empty;
        subtitleText.enabled = false;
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
