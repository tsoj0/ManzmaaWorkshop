using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Drives the single-scene experience through its phases by toggling pre-placed, deactivated object
/// groups — no scene loading. The shared environment, camera rig, audio and the ManzmaaFeedback hub
/// stay live the whole time; only the phase-specific groups swap.
///
/// Assign the groups in the Inspector (the tool/clump objects copied in and left inactive).
/// AdvancePhase() fades the headset to black via the existing OVRScreenFade, swaps the active group,
/// then fades back in. Felting (soak the quilt -> lay wool on it -> roll it -> water the roll -> wrap it
/// -> drag it) follows Beating when a felting group is assigned; FeltingSequence runs its steps and
/// ManzmaaFeedback presents the
/// end-of-experience Restart button when the felt is rolled. With no felting group, Beating is final.
/// </summary>
public class PhaseManager : MonoBehaviour
{
    public static PhaseManager Instance { get; private set; }

    public enum Phase { Shearing, Beating, Felting, Tea }

    [Header("Phase groups (assign the inactive copied-in objects — one or many per phase)")]
    [Tooltip("Shearing tools — active at start. Sheep/NavMesh live outside this group; see below.")]
    [SerializeField] private GameObject[] shearingGroup;
    [Tooltip("Beating tools — the stick + wool clumps. Start inactive.")]
    [SerializeField] private GameObject[] beatingGroup;
    [Tooltip("Felting area — table, quilt, wool basket, roll handle (with FeltingSequence on it). " +
             "Start inactive. Leave empty to end the experience after Beating.")]
    [SerializeField] private GameObject[] feltingGroup;
    [Tooltip("Milk tea ending (MilkTeaSequence): collecting argal, the stove, cooking. Start inactive. " +
             "Leave empty to end the experience with the ger covered and no cooking.")]
    [SerializeField] private GameObject[] teaGroup;

    [Header("Leaving Shearing (optional)")]
    [Tooltip("Objects switched off when Shearing ends — e.g. the sheep and anything NavMesh-driven — " +
             "so they stop running during Beating. Leave empty to skip.")]
    [SerializeField] private GameObject[] shearingOnlyObjects;

    [Header("Fade")]
    [Tooltip("Headset fade-to-black duration each way for a phase change. Inspector-tunable.")]
    [SerializeField] private float fadeDuration = 1.5f;

    /// <summary>The phase currently shown.</summary>
    public Phase Current { get; private set; } = Phase.Shearing;

    /// <summary>True if there is a phase after the current one with objects assigned to it.</summary>
    public bool HasNextPhase
    {
        get
        {
            if (Current >= Phase.Tea) return false;
            var next = GroupFor(Current + 1);
            return next != null && next.Length > 0;
        }
    }

    /// <summary>True once the last step is done (the felt is finished). ↻ then restarts from the very start.</summary>
    public bool ExperienceFinished { get; private set; }

    private bool _transitioning;

    /// <summary>True while a phase change or reload is fading the view.</summary>
    public bool IsTransitioning => _transitioning;

    // Set just before a reload so the reloaded scene opens straight into this phase (the nav HUD's
    // ◀ and ↻). A reload gives every phase a clean state (sheep wool, clumps, quilt), which toggling
    // groups back on could not.
    private static Phase? _pendingStartPhase;
    private static bool _skipTutorialOnLoad;

    /// <summary>TutorialSequence asks this once at start: true if the scene was reloaded into a phase,
    /// so the intro is skipped.</summary>
    /// <summary>True while loading into a phase (◀ / ↻), so the intro won't run. Doesn't consume it.</summary>
    public static bool WillSkipIntro => _skipTutorialOnLoad;

    public static bool ConsumeSkipTutorial()
    {
        bool skip = _skipTutorialOnLoad;
        _skipTutorialOnLoad = false;
        return skip;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // Enforce the opening state regardless of how the groups were left in the editor.
        Current = Phase.Shearing;
        SetGroupActive(shearingGroup, true);
        SetGroupActive(beatingGroup, false);
        SetGroupActive(feltingGroup, false);

        if (_pendingStartPhase.HasValue)
        {
            Phase target = _pendingStartPhase.Value;
            _pendingStartPhase = null;
            if (target != Phase.Shearing) StartCoroutine(JumpRoutine(target));
        }
    }

    // ---- Nav HUD (◀ previous / ↻ restart / ▶ next) ----------------------------

    /// <summary>◀ — go back one phase (reload into it). From Shearing, back to the very start (intro).</summary>
    public void PreviousStep()
    {
        if (_transitioning) return;
        if (Current == Phase.Shearing) ReloadInto(null);
        else ReloadInto(Current - 1);
    }

    /// <summary>↻ — restart the current phase. Once everything is finished, restart the whole experience.</summary>
    public void RestartStep()
    {
        if (_transitioning) return;
        ReloadInto(ExperienceFinished ? (Phase?)null : Current);
    }

    /// <summary>Called when the last step is done, so ↻ restarts the whole experience.</summary>
    public void MarkFinished() => ExperienceFinished = true;

    /// <summary>Reload the scene. With a phase, it opens straight into that phase (intro skipped);
    /// with null it starts from the very beginning.</summary>
    private void ReloadInto(Phase? phase)
    {
        _transitioning = true;
        StartCoroutine(ReloadRoutine(phase));
    }

    private IEnumerator ReloadRoutine(Phase? phase)
    {
        OVRScreenFade fade = GetOrAddScreenFade();
        float wait = Mathf.Min(fadeDuration, 0.6f);
        if (fade != null)
        {
            fade.fadeColor = Color.black;
            fade.fadeTime = wait;
            fade.FadeOut();
            yield return new WaitForSecondsRealtime(wait);
        }

        _pendingStartPhase = phase;
        _skipTutorialOnLoad = phase.HasValue;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Reloaded into a later phase: run each phase change in turn, instantly, so every phase's
    // set-up and clean-up (clear wool, start beating, begin felting) happens exactly as in play.
    private IEnumerator JumpRoutine(Phase target)
    {
        _transitioning = true;
        yield return null;   // let every other Start run first (FeltingSequence, tutorial skip, ...)
        while (Current < target && GroupFor(Current + 1) != null && GroupFor(Current + 1).Length > 0)
            ApplyPhaseChange(Current + 1, runIntro: Current + 1 == target);
        _transitioning = false;
    }

    /// <summary>Advance one phase (Shearing -> Beating -> Felting). Ignored at the last phase that has
    /// objects assigned, or while a transition is already running.</summary>
    public void AdvancePhase()
    {
        if (_transitioning || !HasNextPhase) return;
        _transitioning = true;
        StartCoroutine(TransitionRoutine(Current + 1));
    }

    /// <summary>Advance only if currently in <paramref name="expectedFrom"/>. Lets several callers
    /// request their own step without a late or duplicate call accidentally skipping a phase.</summary>
    public void AdvancePhase(Phase expectedFrom)
    {
        if (Current != expectedFrom) return;
        AdvancePhase();
    }

    /// <summary>The HUD's Next Step button: skip the current phase, or during Felting the current
    /// felting step. Ignored while a phase change is running.</summary>
    public void NextStep()
    {
        if (_transitioning) return;
        if (GerStory.Instance != null && GerStory.Instance.IsIntro) return;        // the game hasn't started yet
        if (GerStory.Instance != null && GerStory.Instance.SkipCovers()) return;   // the ger is being covered

        if (Current == Phase.Felting)
        {
            var felting = FindAnyObjectByType<FeltingSequence>();
            if (felting != null) felting.SkipStep();
            return;
        }
        if (Current == Phase.Tea)
        {
            MilkTeaSequence.Instance?.SkipStep();
            return;
        }
        AdvancePhase();
    }

    // Testing shortcuts (Play mode, PhaseManager's ⋮ menu): the HUD buttons, without a headset, and
    // a jump to the last phase.

    [ContextMenu("Test: Next (Play mode)")]
    private void TestNext() { if (Application.isPlaying) NextStep(); }

    [ContextMenu("Test: Previous (Play mode)")]
    private void TestPrevious() { if (Application.isPlaying) PreviousStep(); }

    [ContextMenu("Test: Restart (Play mode)")]
    private void TestRestart() { if (Application.isPlaying) RestartStep(); }

    /// <summary>Run each phase change in turn until the last phase, so felting can be tried without
    /// shearing and beating first.</summary>
    [ContextMenu("Skip To Last Phase (Play mode)")]
    private void SkipToLastPhase()
    {
        if (Application.isPlaying) StartCoroutine(SkipRoutine());
    }

    private IEnumerator SkipRoutine()
    {
        while (HasNextPhase)
        {
            AdvancePhase();
            while (_transitioning) yield return null;
        }
    }

    /// <summary>GerEnding calls this under black, once the felt is finished: on to the tea phase.
    /// False if there's no tea phase set up (the ending then runs without it).</summary>
    public bool EnterTeaPhase()
    {
        if (Current != Phase.Felting || !HasNextPhase) return false;
        ApplyPhaseChange(Phase.Tea, runIntro: false);
        return true;
    }

    private IEnumerator TransitionRoutine(Phase next)
    {
        // The live end of a phase (not a reload): Manzmaa's moment. After shearing she brightens as
        // the view goes dark; ApplyPhaseChange puts her at the next spot under black.
        if (Current == Phase.Shearing)
        {
            ManzmaaCharacter.Instance?.SetMood(ManzmaaCharacter.Mood.Hopeful);
            ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.AfterShearing);
        }
        else if (Current == Phase.Beating)
            ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.AfterBeating);

        OVRScreenFade fade = GetOrAddScreenFade();
        if (fade != null)
        {
            fade.fadeColor = Color.black;
            fade.fadeTime = fadeDuration;
            fade.FadeOut();
            yield return new WaitForSeconds(fadeDuration);
        }

        // Swap groups under cover of black.
        ApplyPhaseChange(next);

        if (fade != null)
        {
            fade.fadeTime = fadeDuration;
            fade.FadeIn();
            yield return new WaitForSeconds(fadeDuration);
        }

        _transitioning = false;
    }

    /// <summary>The phase change itself: swap the groups and run the phase's set-up.</summary>
    private void ApplyPhaseChange(Phase next, bool runIntro = true)
    {
        Phase leaving = Current;
        SetGroupActive(GroupFor(leaving), false);
        if (leaving == Phase.Shearing)
        {
            DisableShearingOnlyObjects();  // hide the Hair_Cutter; sheep stay active and keep roaming
            ClearAllWool();                // remove every wool patch — still on the sheep or already sheared
            SheepWanderer.SendAllToRiver(); // shearing is over: the flock goes to graze by the river
        }
        SetGroupActive(GroupFor(next), true);
        Current = next;

        // Under black or at load (Restart / Previous), so Manzmaa can change place unseen.
        ManzmaaCharacter manzmaa = ManzmaaCharacter.Instance;
        if (manzmaa != null)
        {
            manzmaa.SetMood(next == Phase.Tea ? ManzmaaCharacter.Mood.Happy : ManzmaaCharacter.Mood.Hopeful, true);
            manzmaa.GoTo(next == Phase.Beating ? ManzmaaCharacter.Spot.Beating
                       : next == Phase.Felting ? ManzmaaCharacter.Spot.Felting : ManzmaaCharacter.Spot.Door);
        }

        if (next == Phase.Beating && runIntro)
            ManzmaaFeedback.Instance?.StartBeating();  // fighting sticker + Beat1 intro cue

        if (next == Phase.Felting)
        {
            // Under black (or at load), so the player can be moved to the felting spot unseen.
            var felting = FindAnyObjectByType<FeltingSequence>();
            if (felting != null) felting.Begin();
        }

        // Restart / Previous into the tea phase: the ger is already covered. (After felting, GerEnding
        // is already running and shows the cover going on.)
        if (next == Phase.Tea && runIntro) ManzmaaFeedback.Instance?.StartTea();
    }

    private GameObject[] GroupFor(Phase p)
    {
        switch (p)
        {
            case Phase.Shearing: return shearingGroup;
            case Phase.Beating:  return beatingGroup;
            case Phase.Felting:  return feltingGroup;
            case Phase.Tea:      return teaGroup;
            default:             return null;
        }
    }

    private void DisableShearingOnlyObjects()
    {
        if (shearingOnlyObjects == null) return;
        foreach (var go in shearingOnlyObjects)
            if (go != null) go.SetActive(false);
    }

    // Destroy every wool patch when shearing ends: the ones still attached to each sheep AND the loose
    // sheared pieces on the ground. The sheep themselves are left alone (they're no longer in any
    // disabled group), so they keep roaming bald through Beating. Runs under the black fade so there's
    // no visible pop. Each SheepWoolMeter owns the full list of patches it started with — cut or not —
    // so clearing through the meters covers both cases; the WoolPiece sweep is a safety net.
    private static void ClearAllWool()
    {
        foreach (var meter in FindObjectsByType<SheepWoolMeter>(FindObjectsInactive.Include))
            if (meter != null) meter.ClearWool();

        // Safety net for any loose sheared piece whose sheep had no meter.
        foreach (var piece in FindObjectsByType<WoolPiece>(FindObjectsInactive.Include))
            if (piece != null) Destroy(piece.gameObject);
    }

    private static void SetGroupActive(GameObject[] group, bool active)
    {
        if (group == null) return;
        foreach (var go in group)
            if (go != null) go.SetActive(active);
    }

    /// <summary>Same fade-acquisition the gameplay scripts already use: reuse the one OVRScreenFade in
    /// the scene, or add one to the camera rig's centre-eye anchor if somehow absent.</summary>
    public static OVRScreenFade GetOrAddScreenFade()
    {
        var existing = FindAnyObjectByType<OVRScreenFade>();
        if (existing != null) return existing;

        var rig = FindAnyObjectByType<OVRCameraRig>();
        if (rig == null) return null;

        var fade = rig.centerEyeAnchor.gameObject.AddComponent<OVRScreenFade>();
        fade.fadeColor = Color.black;
        return fade;
    }
}
