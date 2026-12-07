using System;
using UnityEngine;

/// <summary>
/// One place that watches the game's progress and raises simple events for the "experience" layer
/// (narration, guide trail, celebrations, sunset, ending). It only reads the existing gameplay
/// scripts (PhaseManager, FeltingSequence, TutorialSequence), so none of them had to change.
/// </summary>
public class ExperienceEvents : MonoBehaviour
{
    public static ExperienceEvents Instance { get; private set; }

    public enum Beat { Intro, Shearing, Beating, Felting, Rolling, Finished }

    /// <summary>Raised when the story moves on (also once at start with Intro).</summary>
    public event Action<Beat> WhenBeat;

    public Beat Current { get; private set; } = Beat.Intro;
    public bool TutorialDone { get; private set; }
    public FeltingSequence Felting { get; private set; }

    private TutorialSequence _tutorial;
    private PhaseManager.Phase _lastPhase;
    private FeltingSequence.Step _lastStep;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        _tutorial = FindAnyObjectByType<TutorialSequence>(FindObjectsInactive.Include);
        Felting = FindAnyObjectByType<FeltingSequence>(FindObjectsInactive.Include);
        _lastPhase = PhaseManager.Instance != null ? PhaseManager.Instance.Current : PhaseManager.Phase.Shearing;
        _lastStep = Felting != null ? Felting.Current : FeltingSequence.Step.Idle;
        WhenBeat?.Invoke(Current);
    }

    private void Update()
    {
        // Tutorial: done once its canvas has faded out and switched off (or there is none).
        if (!TutorialDone && (_tutorial == null || !_tutorial.gameObject.activeInHierarchy))
        {
            TutorialDone = true;
            if (Current == Beat.Intro) Raise(Beat.Shearing);
        }

        var pm = PhaseManager.Instance;
        if (pm != null && pm.Current != _lastPhase)
        {
            _lastPhase = pm.Current;
            if (pm.Current == PhaseManager.Phase.Beating) Raise(Beat.Beating);
            else if (pm.Current == PhaseManager.Phase.Felting) Raise(Beat.Felting);
        }

        if (Felting != null && Felting.Current != _lastStep)
        {
            _lastStep = Felting.Current;
            if (_lastStep == FeltingSequence.Step.Rolling) Raise(Beat.Rolling);
            else if (_lastStep == FeltingSequence.Step.Done) Raise(Beat.Finished);
        }
    }

    private void Raise(Beat b)
    {
        if (b <= Current && b != Beat.Shearing) return;   // only forward
        Current = b;
        Debug.Log("[Experience] " + b);
        WhenBeat?.Invoke(b);
    }

    /// <summary>The player's head (CenterEyeAnchor), or the main camera.</summary>
    public static Transform Head
    {
        get
        {
            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null && rig.centerEyeAnchor != null) return rig.centerEyeAnchor;
            return Camera.main != null ? Camera.main.transform : null;
        }
    }
}
