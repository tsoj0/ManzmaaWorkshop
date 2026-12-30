using System.Collections;
using UnityEngine;

/// <summary>
/// The step from the intro into the game. The story starts it with <see cref="Begin"/> when the player
/// presses the start button (ArrivalSequence): it then switches on the persistent HUD and the clippers
/// and tells ManzmaaFeedback that the intro is over.
///
/// It can first show the controller pictures (Begin(true)): one StepPanel at a time with its narration
/// clip, waiting for a per-step input "gate" before advancing. The final step auto-advances and fades
/// the whole canvas out.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class TutorialSequence : MonoBehaviour
{
    [Header("Steps (one panel per step, in order)")]
    [SerializeField] private GameObject[] stepPanels;

    [Tooltip("Narration clip per step. Leave an element empty for a silent step (e.g. index 0).")]
    [SerializeField] private AudioClip[] stepAudio;

    [Header("References")]
    [SerializeField] private AudioSource narrator;
    [SerializeField] private CanvasGroup tutorialGroup;

    [Tooltip("Objects to enable once the tutorial finishes fading out (e.g. the Left/Right HUD, the haircutter).")]
    [SerializeField] private GameObject[] revealOnComplete;

    [Tooltip("Extra CanvasGroups faded out together with the tutorial (e.g. the dim overlay).")]
    [SerializeField] private CanvasGroup[] extraFadeGroups;

    [Tooltip("The Skip button. Only shows with the controller pictures.")]
    [SerializeField] private GameObject skipButton;

    [Tooltip("Optional 3D dim sphere; its material alpha fades to 0 then the object is disabled on completion.")]
    [SerializeField] private Renderer dimSphereRenderer;

    [Header("Gate thresholds")]
    [SerializeField, Range(0f, 1f)] private float gripThreshold = 0.8f;
    [SerializeField, Range(0f, 1f)] private float thumbstickThreshold = 0.3f;

    [Header("Timing")]
    [Tooltip("Minimum time on a step before its gate can fire (debounces the input that advanced the previous step).")]
    [SerializeField] private float minStepTime = 0.4f;
    [Tooltip("How long the final 'Complete' step stays up before fading.")]
    [SerializeField] private float completeHold = 1.5f;
    [SerializeField] private float fadeDuration = 1.0f;

    [Header("Skip Audio Settings")]
    [Tooltip("Audio clip that plays immediately when the skip button is pressed.")]
    [SerializeField] private AudioClip skipAudioClip;
    [SerializeField, Range(0f, 1f)] private float skipVolume = 1.0f;

    private int _current = -1;
    private float _stepStartTime;
    private bool _completing;
    private bool _cueStarted;
    private bool _finished;
    private bool _holding;

    [Tooltip("Seconds for the dim sphere to fade in when the tutorial starts after the arrival.")]
    [SerializeField] private float dimFadeIn = 1.0f;

    /// <summary>Raised once when the tutorial is over: finished, skipped, or skipped on a reload.</summary>
    public event System.Action Ended;

    /// <summary>Raised the moment Skip is pressed (the tutorial then fades out and raises <see cref="Ended"/>).</summary>
    public event System.Action Skipped;

    private void Start()
    {
        if (tutorialGroup == null) tutorialGroup = GetComponent<CanvasGroup>();

        // Reloaded into a phase by the nav HUD (◀ / ↻): no intro, straight into play.
        if (PhaseManager.ConsumeSkipTutorial())
        {
            FinishInstantly();
            return;
        }

        if (_holding)
        {
            // The arrival runs first, with its own start button: nothing of this shows.
            if (stepPanels != null)
                foreach (var p in stepPanels) if (p != null) p.SetActive(false);
            if (skipButton != null) skipButton.SetActive(false);
            if (dimSphereRenderer != null) dimSphereRenderer.gameObject.SetActive(false);
            return;
        }

        GoToStep(0);
    }

    /// <summary>ArrivalSequence calls this in Awake: wait for <see cref="Begin"/> instead of starting.</summary>
    public void HoldForArrival() => _holding = true;

    /// <summary>The player has pressed the start button: into the game at once, or first the controller
    /// pictures (grip, left stick, right stick) with the view dimmed.</summary>
    public void Begin(bool controllerGuide = false)
    {
        if (!_holding || _completing) return;
        _holding = false;
        if (!controllerGuide || stepPanels == null || stepPanels.Length < 3) { Finish(); return; }
        if (skipButton != null) skipButton.SetActive(true);
        if (dimSphereRenderer != null)
        {
            dimSphereRenderer.gameObject.SetActive(true);
            StartCoroutine(FadeDimIn(dimSphereRenderer.material));
        }
        GoToStep(1);     // 0 is the old start panel
    }

    private IEnumerator FadeDimIn(Material sphereMat)
    {
        float full = sphereMat.color.a;
        for (float t = 0f; t < dimFadeIn; t += Time.deltaTime)
        {
            SetMatAlpha(sphereMat, Mathf.Lerp(0f, full, t / dimFadeIn));
            yield return null;
        }
        SetMatAlpha(sphereMat, full);
    }

    private void Update()
    {
        if (_completing || _current < 0) return;
        if (Time.unscaledTime - _stepStartTime < minStepTime) return;

        // The user must let the step's narration finish before any input can advance.
        if (narrator != null && narrator.isPlaying) return;

        // Narration done -> the user may act. Start the "act now" blink cue once.
        if (!_cueStarted)
        {
            _cueStarted = true;
            var panel = stepPanels != null && _current < stepPanels.Length ? stepPanels[_current] : null;
            if (panel != null)
            {
                var cue = panel.GetComponentInChildren<BlinkCue>(true);
                if (cue != null) cue.Begin();
            }
        }

        if (IsGateMet(_current))
            GoToStep(_current + 1);
    }

    private bool IsGateMet(int step)
    {
        switch (step)
        {
            case 0: 
                return false;
            case 1: 
                return OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger) > gripThreshold
                    || OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger) > gripThreshold;
            case 2: 
                return OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick).magnitude > thumbstickThreshold;
            case 3: 
                return OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).magnitude > thumbstickThreshold;
            case 4: 
                return false;
            default:
                return false;
        }
    }

    private void GoToStep(int index)
    {
        if (stepPanels == null || index < 0 || index >= stepPanels.Length)
            return;

        _current = index;
        _stepStartTime = Time.unscaledTime;
        _cueStarted = false;

        for (int i = 0; i < stepPanels.Length; i++)
            if (stepPanels[i] != null)
                stepPanels[i].SetActive(i == index);

        PlayStepAudio(index);

        if (index == stepPanels.Length - 1)
            StartCoroutine(CompleteAndFade());
    }

    private void PlayStepAudio(int index)
    {
        if (narrator == null || stepAudio == null || index >= stepAudio.Length)
            return;

        AudioClip clip = stepAudio[index];
        if (clip == null)
        {
            narrator.Stop(); 
            return;
        }

        narrator.clip = clip;
        narrator.Play();
    }

    private IEnumerator CompleteAndFade()
    {
        _completing = true;
        yield return new WaitForSeconds(completeHold);
        yield return FadeOutAndFinish();
    }

    [ContextMenu("Test: Skip Tutorial (Play mode)")]
    private void TestSkip() { if (Application.isPlaying) SkipTutorial(); }

    /// <summary>Skip the tutorial immediately (Skip button): play skip audio, stop narration, fade out, jump to gameplay.</summary>
    public void SkipTutorial()
    {
        if (_completing && !gameObject.activeInHierarchy) return; 

        // 1. Play skip sound independently so it doesn't get destroyed when this object shuts off
        if (skipAudioClip != null)
        {
            // Plays audio at the player camera's location with volume control
            Vector3 spawnPosition = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(skipAudioClip, spawnPosition, skipVolume);
        }

        StopAllCoroutines();
        if (narrator != null) narrator.Stop();
        _completing = true;
        Skipped?.Invoke();
        StartCoroutine(FadeOutAndFinish());
    }

    public void AdvanceStep()
    {
        if (_completing) return;
        GoToStep(_current + 1);
    }

    private IEnumerator FadeOutAndFinish()
    {
        float startAlpha = tutorialGroup != null ? tutorialGroup.alpha : 1f;
        Material sphereMat = dimSphereRenderer != null ? dimSphereRenderer.material : null;
        float sphereStart = sphereMat != null ? sphereMat.color.a : 0f;

        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float n = Mathf.Clamp01(t / fadeDuration);
            ApplyFadeAlpha(Mathf.Lerp(startAlpha, 0f, n));
            if (sphereMat != null) SetMatAlpha(sphereMat, Mathf.Lerp(sphereStart, 0f, n));
            yield return null;
        }

        if (sphereMat != null) SetMatAlpha(sphereMat, 0f);
        Finish();
    }

    /// <summary>The intro is over: everything of it goes, the game's own things come.</summary>
    private void Finish()
    {
        bool first = !_finished;
        CloseAndReveal();
        if (first) ManzmaaFeedback.Instance?.OnTutorialComplete();
        Ended?.Invoke();
        gameObject.SetActive(false);
    }

    /// <summary>End the tutorial at once, silently (no skip sound, no completion cue).</summary>
    private void FinishInstantly()
    {
        CloseAndReveal();
        ManzmaaFeedback.Instance?.OnTutorialSkippedOnReload();
        Ended?.Invoke();
        gameObject.SetActive(false);
    }

    private void CloseAndReveal()
    {
        _completing = true;
        _finished = true;
        if (narrator != null) narrator.Stop();
        if (stepPanels != null)
            foreach (var p in stepPanels) if (p != null) p.SetActive(false);
        ApplyFadeAlpha(0f);
        SetGroupNonInteractive(tutorialGroup);
        if (extraFadeGroups != null)
            foreach (var g in extraFadeGroups) SetGroupNonInteractive(g);
        if (dimSphereRenderer != null) dimSphereRenderer.gameObject.SetActive(false);
        if (revealOnComplete != null)
            foreach (var go in revealOnComplete)
                if (go != null && !(go.TryGetComponent(out LazyFollowPanel panel) && panel.SwitchedOff)) go.SetActive(true);
    }

    private static void SetMatAlpha(Material m, float a)
    {
        var c = m.color;
        c.a = a;
        m.color = c;
    }

    private void ApplyFadeAlpha(float a)
    {
        if (tutorialGroup != null) tutorialGroup.alpha = a;
        if (extraFadeGroups != null)
            foreach (var g in extraFadeGroups)
                if (g != null) g.alpha = a;
    }

    private static void SetGroupNonInteractive(CanvasGroup g)
    {
        if (g == null) return;
        g.alpha = 0f;
        g.interactable = false;
        g.blocksRaycasts = false;
    }
}