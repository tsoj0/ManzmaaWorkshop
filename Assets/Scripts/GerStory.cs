using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Manzmaa shows how the ger is built, the felt is missing, the felt game, then the rest of the building.
/// GerBuild (on Ger_Living/Building) moves the parts; this decides when. On an object of its own, outside Ger_Living.
///
///   1. Fresh start: the empty place. ArrivalSequence lets Manzmaa say her line, then calls <see cref="IntroFinished"/>.
///   2. The frame is built, up to <see cref="stopBefore"/>. ArrivalSequence: "we don't have the felt", then
///      <see cref="MissingFinished"/>, and the game's start button comes.
///   3. GerEnding calls <see cref="FeltFinished"/> once the felt is folded for the second time. The building goes on.
///      With the furniture the ger's doors open, and the rest of the camp comes out of the container (GerCamp).
///   4. <see cref="Part.Ready"/>: the ger's covered light is on, and GerEnding goes on with the argal.
///
/// Reloaded into a phase (Previous / Restart), the frame simply stands there; into the tea phase, GerEnding calls
/// <see cref="ShowReady"/>.
/// </summary>
[DefaultExecutionOrder(200)]        // after GerBuild (100) has loaded its files; keep this number higher
public class GerStory : MonoBehaviour
{
    public enum Part { NotStarted, Intro, Frame, FeltMissing, FeltGame, Covers, Ready }

    public static GerStory Instance { get; private set; }

    [Tooltip("Empty: found in the scene.")]
    public GerBuild build;
    [Tooltip("The building stops just before this step. 5 = lining, the first fabric. 6 = felt.")]
    public int stopBefore = 5;

    [Header("The rest of the ger")]
    [Tooltip("Switches the baked light from the bare to the covered ger.")]
    [SerializeField] private GerCoverState cover;
    [Tooltip("The camp in the container and the small things in the ger, not seen until the furniture comes.")]
    [SerializeField] private GerCamp camp;
    [Tooltip("The ger's door leaves: open while the furniture appears.")]
    [SerializeField] private GerDoor[] doors = new GerDoor[0];
    [Tooltip("Seconds for the container's doors to open before the building goes on.")]
    [SerializeField, Min(0f)] private float openFirst = 0.8f;
    [Tooltip("The step the furniture comes in: the light changes, the doors open and the camp comes. 10 = stove and furniture.")]
    [SerializeField] private int furnitureStep = 10;
    [Tooltip("Keeps people out of the doorway while the doors are off.")]
    [SerializeField] private Collider doorway;
    [Tooltip("What Manzmaa looks at while the ger is being built.")]
    [SerializeField] private Transform watchPoint;

    [Header("What happens")]
    [Tooltip("Manzmaa says: Look, this is how our ger is built. ArrivalSequence does that and calls IntroFinished.")]
    public UnityEvent onIntro = new UnityEvent();
    [Tooltip("Manzmaa says: Oh no! We don't have the felt! ArrivalSequence does that and calls MissingFinished.")]
    public UnityEvent onFeltMissing = new UnityEvent();
    [Tooltip("The felt game starts (ArrivalSequence shows its start button).")]
    public UnityEvent onFeltGame = new UnityEvent();
    [Tooltip("The building goes on.")]
    public UnityEvent onContinue = new UnityEvent();
    [Tooltip("The ger is ready. GerEnding goes on with the argal.")]
    public UnityEvent onGerReady = new UnityEvent();

    public Part Now { get; private set; } = Part.NotStarted;

    /// <summary>The ger while it's being built, for Manzmaa to look at. Otherwise null.</summary>
    public Transform WatchNow => Now == Part.Frame || Now == Part.Covers ? watchPoint : null;

    /// <summary>True until Manzmaa has said that the felt is missing.</summary>
    public bool IsIntro => Now == Part.Intro || Now == Part.Frame || Now == Part.FeltMissing;

    private bool _intoPhase, _atOnce, _furnished;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        _intoPhase = PhaseManager.WillSkipIntro;      // asked here: it's used up when the tutorial starts
        if (build == null) build = FindAnyObjectByType<GerBuild>();
        if (build == null) { Debug.LogError("Ger Story: there is no GerBuild in the scene. Run Tools > Manzmaa > Build Ger Story.", this); return; }
        build.playOnStart = false;
        build.stepByStep = false;
        build.controllerButtons = false;
        build.showPiles = false;        // the rolls of felt must not lie there while it is missing
    }

    void Start()
    {
        if (build == null) return;
        if (build.StepCount == 0) { Debug.LogError("Ger Story: GerBuild has not loaded. Is it switched on, and does it start before this script?", this); return; }
        build.onStep.AddListener(OnStep);
        build.onFinished.AddListener(OnFinished);
        if (camp != null) camp.Hide();
        if (doorway != null) doorway.enabled = true;

        if (_intoPhase)
        {
            Now = Part.FeltGame;
            build.GoToStep(stopBefore);
            return;
        }
        Now = Part.Intro;
        if (cover != null) cover.SetEmpty(true);
        build.GoToStep(0);              // the ger is taken away; the clock waits at 0
        onIntro.Invoke();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (build == null) return;
        build.onStep.RemoveListener(OnStep);
        build.onFinished.RemoveListener(OnFinished);
    }

    /// <summary>Manzmaa's first line is over.</summary>
    public void IntroFinished()
    {
        if (Now != Part.Intro) return;
        Now = Part.Frame;
        StartCoroutine(OpenAndBuild(Part.Frame));
    }

    void OnStep(int step)
    {
        if (Now == Part.Frame && step >= stopBefore)
        {
            Now = Part.FeltMissing;
            build.Pause();
            build.GoToStep(stopBefore);     // exactly to the start of the step, so that no fabric is in the air
            if (camp != null) camp.OpenContainer(false);
            if (cover != null) cover.SetEmpty(false);
            onFeltMissing.Invoke();
        }
        else if (Now == Part.Covers && step >= furnitureStep) FurnishAndLight();
    }

    /// <summary>Manzmaa's second line is over.</summary>
    public void MissingFinished()
    {
        if (Now != Part.FeltMissing) return;
        Now = Part.FeltGame;
        onFeltGame.Invoke();
    }

    /// <summary>The felt is won: the building goes on from where it stopped.</summary>
    public void FeltFinished()
    {
        if (Now != Part.FeltGame) return;
        Now = Part.Covers;
        onContinue.Invoke();
        StartCoroutine(OpenAndBuild(Part.Covers));
    }

    private IEnumerator OpenAndBuild(Part part)
    {
        if (camp != null) camp.OpenContainer(true);
        yield return new WaitForSeconds(openFirst);
        if (Now == part && build.IsBuilding) build.Play();
    }

    /// <summary>Something new for the camp (the argal basket): it comes out of the container as well.</summary>
    public void Bring(Transform thing)
    {
        if (camp == null || _atOnce) return;
        camp.OpenContainer(true);
        camp.Bring(thing);
        camp.CloseWhenDone();
    }

    /// <summary>The Next button while the ger is being covered: the finished ger at once. False if there's nothing to skip.</summary>
    public bool SkipCovers()
    {
        if (Now != Part.Covers) return false;
        _atOnce = true;
        build.Finish();
        if (camp != null) camp.ShowAll();
        return true;
    }

    /// <summary>The finished ger at once, when the scene was reloaded into the tea phase.</summary>
    public void ShowReady()
    {
        if (Now != Part.FeltGame) return;
        Now = Part.Covers;
        _atOnce = true;
        build.Finish();
    }

    void OnFinished()
    {
        if (Now != Part.Covers) return;
        FurnishAndLight();
        if (_atOnce) Ready();
        else StartCoroutine(WaitForCamp());
    }

    private IEnumerator WaitForCamp()
    {
        while (camp != null && camp.IsBusy) yield return null;
        Ready();
    }

    private void Ready()
    {
        if (Now != Part.Covers) return;
        if (camp != null) { camp.ShowAll(); camp.OpenContainer(false); }
        foreach (GerDoor d in doors) if (d != null) d.SetOpen(false);
        if (doorway != null) doorway.enabled = false;
        Now = Part.Ready;
        onGerReady.Invoke();
    }

    private void FurnishAndLight()
    {
        if (_furnished) return;
        _furnished = true;
        if (cover != null) cover.CoverInstantly();
        if (_atOnce) return;
        foreach (GerDoor d in doors) if (d != null) d.SetOpen(true);
        if (camp != null) camp.Deliver();
    }

    [ContextMenu("Test: Felt finished (Play mode)")] private void TestFelt() { if (Application.isPlaying) FeltFinished(); }
}
