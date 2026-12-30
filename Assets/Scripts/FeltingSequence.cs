using UnityEngine;
using Oculus.Interaction.Locomotion;

/// <summary>
/// Runs the Felting phase, which follows Beating, in the traditional Mongolian order: lay the beaten
/// wool flat on the quilt (the old "mother felt") one square at a time, wet the wool, roll the quilt
/// up around the rod with the wool inside, pour water over the roll to bind the fibres, wrap the roll in
/// animal hide, let a horse drag it over the steppe to press the wool into dense felt, then unroll the
/// quilt and fold the new felt twice.
///
/// Everything but the drag happens on a raised table (FeltingTable), within reach of PlayerStart.
/// For the drag, a short fade ties the roll to the horse, which runs a round with it while the player stays
/// at the table and watches (HorseRide); another fade puts the roll back. With no HorseRide assigned, the
/// player drags the roll over the ground with the rope handle instead.
///
/// Lives on the root of the felting area (table, quilt, wool basket, roll rod), which stays where it
/// was placed in the scene. PhaseManager calls Begin() under the black fade, which teleports the
/// player to PlayerStart (the table's near edge, facing it) and starts laying the wool.
/// Each step shows its instruction on the HUD subtitle and its own progress bar over the quilt;
/// when the new felt has been folded, ManzmaaFeedback.FinishFelting() ends the experience.
/// </summary>
public class FeltingSequence : MonoBehaviour
{
    public enum Step { Idle, Placing, Soaking, Rolling, WateringRoll, Wrapping, Dragging, Unrolling, Folding, Done }

    [Header("Parts")]
    [Tooltip("The raised table. Its Height is the one value that sets how high the work area is.")]
    [SerializeField] private FeltingTable table;
    [SerializeField] private WoolGrid grid;
    [SerializeField] private QuiltRoller roller;
    [SerializeField] private WoolSupply supply;
    [Tooltip("The water bottle in the player's hand (active only during the two pouring steps).")]
    [SerializeField] private WaterPourer waterBottle;
    [Tooltip("The rod on the quilt's edge that the player pushes to roll it (inactive until rolling).")]
    [SerializeField] private QuiltRollHandle rollHandle;
    [Tooltip("The rope handle pulled to wrap and drag the roll (inactive until wrapping). Leave empty to " +
             "end the experience after the roll is watered.")]
    [SerializeField] private PullHandle pullHandle;

    [Header("Where the rope handle rests (within reach of the player)")]
    [SerializeField] private Transform wrapHandleSpot;
    [SerializeField] private Transform dragHandleSpot;
    [SerializeField] private Transform unrollHandleSpot;
    [Tooltip("First fold (the right half over the left).")]
    [SerializeField] private Transform fold1HandleSpot;
    [Tooltip("Second fold (the far half over the near half): the strap brings the handle to the middle.")]
    [SerializeField] private Transform fold2HandleSpot;

    [Header("Wrapping and dragging")]
    [Tooltip("Material of the hide wrapped around the roll.")]
    [SerializeField] private Material hideMaterial;
    [Tooltip("How far (meters) the handle must be pulled to wrap the roll.")]
    [SerializeField] private float wrapPullDistance = 0.6f;
    [Tooltip("How far (meters) the finished roll slides back towards the player, so it's in reach of the bottle.")]
    [SerializeField] private float rollSlide = 0.3f;
    [Tooltip("The horse that drags the roll while the player watches. Leave empty to let the player " +
             "drag it with the rope handle: the settings below are only for that.")]
    [SerializeField] private HorseRide ride;
    [Tooltip("Seconds between rideText and the horse setting off.")]
    [SerializeField, Min(0f)] private float rideTextSeconds = 2.5f;
    [Tooltip("On the ground: where the centre of the roll starts and ends. Move them in the Scene view to " +
             "change the drag's direction and length.")]
    [SerializeField] private Transform dragStart;
    [SerializeField] private Transform dragEnd;
    [Tooltip("Where the player is moved for the drag, facing the roll.")]
    [SerializeField] private Transform dragStand;
    [Tooltip("How far (meters) the handle must be pulled to drag the roll all the way.")]
    [SerializeField] private float dragPullDistance = 1.5f;
    [Tooltip("Seconds each half of the short fade to and from the drag takes.")]
    [SerializeField] private float spotFade = 0.4f;

    [Header("Unrolling and folding")]
    [Tooltip("How far (meters) the handle must be pulled to unroll the quilt, and for each fold.")]
    [SerializeField] private float unrollPullDistance = 0.6f;
    [SerializeField] private float foldPullDistance = 0.6f;
    [Tooltip("How much of a fold (0..1) must be pulled before the felt falls over by itself.")]
    [SerializeField, Range(0.5f, 1f)] private float foldFinishAt = 0.6f;
    [Tooltip("Material of the finished felt. Leave empty to use the wool's own material.")]
    [SerializeField] private Material feltMaterial;
    [Tooltip("How much of the quilt the finished felt covers (1 = the whole quilt).")]
    [SerializeField, Range(0.5f, 1f)] private float feltCoverage = 0.9f;
    [Tooltip("Thickness of the finished felt (meters).")]
    [SerializeField] private float feltThickness = 0.02f;

    [Header("Player")]
    [Tooltip("Where the player is teleported when felting starts (under the black fade): the table's near " +
             "edge, facing the quilt. Move or turn it in the Scene view to change the spot. Leave empty to " +
             "leave the player where they are.")]
    [SerializeField] private Transform playerStart;

    [Header("Pouring")]
    [Tooltip("Seconds of pouring onto the quilt needed to soak it.")]
    [SerializeField] private float soakSeconds = 3f;
    [Tooltip("How far (meters) outside the quilt the stream can land and still soak it.")]
    [SerializeField] private float soakMargin = 1f;
    [Tooltip("How dark the quilt gets when soaked, as a multiple of its dry colour.")]
    [SerializeField, Range(0f, 1f)] private float soakedShade = 0.6f;
    [Tooltip("Seconds of pouring onto the finished roll needed to finish.")]
    [SerializeField] private float rollWaterSeconds = 4f;
    [Tooltip("How far (meters) from the finished roll's edge the stream can land and still count.")]
    [SerializeField] private float rollWaterRadius = 0.5f;

    [Header("Instructions (HUD subtitle)")]
    [TextArea] [SerializeField] private string soakText = "Now wet the wool: tip the water bottle over it until the bar is full.";
    [TextArea] [SerializeField] private string placeText = "Take wool from the basket and lay one piece flat in every square of the felt.";
    [TextArea] [SerializeField] private string rollText = "Grab the rod on the edge of the felt and push it away to roll the old and new felt together.";
    [TextArea] [SerializeField] private string rollWaterText = "Pour water over the roll to lock the wool fibres together.";
    [TextArea] [SerializeField] private string wrapText = "Protect the roll. Grab the handle and pull to wrap it in animal hide.";
    [TextArea] [SerializeField] private string dragText = "Horses drag this roll for miles to press the wool. Pull the rope, hand over hand or walking backwards, to drag it.";
    [TextArea] [SerializeField] private string rideText = "Now my horse drags the roll over the steppe to press the wool. Stay here and watch!";
    [TextArea] [SerializeField] private string unrollText = "The wool is pressed. Take off the hide, grab the handle and pull to unroll the quilt.";
    [TextArea] [SerializeField] private string fold1Text = "Here is your new felt! Grab the handle on its edge and pull it over to fold it in half.";
    [TextArea] [SerializeField] private string fold2Text = "Fold it in half once more.";

    [Header("Progress bar")]
    [Tooltip("Where the progress bar floats while working at the table.")]
    [SerializeField] private Transform tableBarSpot;
    [Tooltip("Size of the bar at the table, which is seen from close by (1 = the size used elsewhere).")]
    [SerializeField] private float tableBarSize = 0.6f;
    [Tooltip("Lowest height of the progress bar above the start of the drag.")]
    [SerializeField] private float barMargin = 0.5f;
    [Tooltip("The bar is raised for taller players, so it's never further below eye level than this (degrees). " +
             "The instruction strip hangs lower and would cover it.")]
    [SerializeField, Range(0f, 30f)] private float barAngle = 11f;

    public Step Current { get; private set; } = Step.Idle;

    private OverheadProgressBar _bar;
    private float _poured;        // 0..1 through the current pouring step
    private Material _quilt;      // darkens as it's soaked
    private Color _dryQuilt;
    private Vector3 _rollStart;   // the rolling edge before the quilt was rolled
    private Pose _tablePose;      // where the quilt lies on the table
    private Coroutine _slide;     // the finished roll sliding closer
    private bool _changingSpot;   // between the table and the drag, under the short fade
    private Transform _hide;      // the hide around the roll; its centre is the roll's centre
    private float _hideLength;    // local Y scale of the hide when it covers the whole roll
    private float _hideRadius;    // meters
    private Vector3 _dragFrom;    // the quilt's position before dragging
    private Vector3 _dragPath;    // how far the quilt moves over the whole drag
    private Vector3 _rollDirection; // which way the rolling edge travelled (flat)
    private Transform _unrollAnchor; // follows the rolling edge while unrolling
    private Transform _felt;      // the finished felt sheet (four quarters)
    private Transform _foldPivot; // the hinge of the current fold
    private Transform _foldEdge;  // the edge the handle holds during the current fold
    private int _fold;            // 0 = first fold, 1 = second fold

    /// <summary>The finished felt sheet, once it exists (GerEnding lifts it away).</summary>
    public Transform FeltSheet => _felt;

    /// <summary>What the player works at now, for ManzmaaGuide. Null = nothing.</summary>
    public Transform TaskNow => _changingSpot || Current == Step.Idle || Current == Step.Done || (ride != null && ride.IsRiding) ? null : grid.transform;
    /// <summary>What Manzmaa looks at instead: the basket, while wool is taken from it, and the running horse.</summary>
    public Transform LookNow => Current == Step.Placing && supply != null ? supply.transform
                              : ride != null && ride.IsRiding ? ride.Horse : null;

    /// <summary>Which of the 9 felting steps is on: 1 lay wool, 2 wet it … 8 first fold, 9 second fold.
    /// 0 before felting begins, 10 once the felt is finished.</summary>
    public int StepNumber
    {
        get
        {
            switch (Current)
            {
                case Step.Idle:    return 0;
                case Step.Folding: return 8 + Mathf.Min(_fold, 1);
                case Step.Done:    return 10;
                default:           return (int)Current;   // Placing 1, Soaking 2 … Unrolling 7
            }
        }
    }

    /// <summary>Start the felting phase. Safe to call once; later calls are ignored.</summary>
    public void Begin()
    {
        if (Current != Step.Idle) return;
        if (table != null) table.Prepare();
        _tablePose = new Pose(roller.transform.position, roller.transform.rotation);
        if (playerStart != null) MovePlayerTo(playerStart);
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);
        if (rollHandle != null) rollHandle.gameObject.SetActive(false);
        if (pullHandle != null) pullHandle.gameObject.SetActive(false);

        grid.ShowGrid(true);
        supply.Begin();
        StartPlacing();
    }

    /// <summary>Complete the current step as if the player had done it (the HUD's Next Step button).</summary>
    public void SkipStep()
    {
        if (_changingSpot) return;
        switch (Current)
        {
            case Step.Placing:      supply.PlaceRemaining(); break;
            case Step.Soaking:      FinishSoaking(); break;
            case Step.Rolling:      rollHandle.FinishNow(); break;
            case Step.WateringRoll: StartWrapping(); break;
            case Step.Dragging:
                if (ride != null) _rideSkipped = true; else pullHandle.Complete();
                break;
            case Step.Wrapping:
            case Step.Unrolling:
            case Step.Folding:      pullHandle.Complete(); break;
        }
    }

    // The bar is a free-standing object: it goes when the felting area does (the tea phase).
    private void OnDisable()
    {
        if (_bar != null) Destroy(_bar.gameObject);
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);
    }

    // ---- Steps --------------------------------------------------------------

    private void StartPlacing()
    {
        Current = Step.Placing;
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);

        grid.onWoolPlaced.AddListener(OnWoolPlaced);
        grid.onAllCellsFilled.AddListener(StartSoaking);

        NewBar();
        _bar.SetValue((float)grid.FilledCount / grid.CellCount, $"{grid.FilledCount}/{grid.CellCount}");
        ManzmaaFeedback.Instance?.ShowInstruction(placeText, ManzmaaActing.Gesture.Gather);

        if (grid.AllFilled) StartSoaking();
    }

    private void OnWoolPlaced(Vector2Int cell)
    {
        // The wool stays dry and fluffy until it's wetted in the next step.
        if (_bar != null) _bar.SetValue((float)grid.FilledCount / grid.CellCount, $"{grid.FilledCount}/{grid.CellCount}");
    }

    /// <summary>All the wool is laid: pour water over it. The quilt darkens and the wool settles flat
    /// as the bar fills (faster where the stream lands).</summary>
    private void StartSoaking()
    {
        if (Current != Step.Placing) return;
        grid.onWoolPlaced.RemoveListener(OnWoolPlaced);
        grid.onAllCellsFilled.RemoveListener(StartSoaking);
        grid.ShowGrid(false);
        supply.End();

        Current = Step.Soaking;
        _quilt = roller.GetComponentInChildren<SkinnedMeshRenderer>().material;
        _dryQuilt = _quilt.color;
        if (waterBottle == null) { FinishSoaking(); return; }
        StartPouring(soakText);
    }

    private void FinishSoaking()
    {
        if (Current != Step.Soaking) return;
        if (_quilt != null) _quilt.color = Color.Lerp(_dryQuilt, Color.black, 1f - soakedShade);
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);
        StartRolling();
    }

    private void StartRolling()
    {
        if (Current != Step.Soaking) return;
        Current = Step.Rolling;

        // The last tuft may still be settling; the wool must be flat before it's skinned to the quilt.
        foreach (var wool in grid.PlacedWool) wool.SetWetnessImmediate(1f);

        rollHandle.onRolled.AddListener(StartWateringRoll);
        rollHandle.Begin();               // measures the roll path while the quilt is still flat
        _rollStart = roller.RollFront;
        roller.AttachWoolOnQuilt();       // skin the wet wool to the quilt so it rolls up inside

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(rollText, ManzmaaActing.Gesture.Push);
    }

    private void StartWateringRoll()
    {
        if (Current != Step.Rolling) return;
        rollHandle.onRolled.RemoveListener(StartWateringRoll);

        Vector3 rolled = Vector3.ProjectOnPlane(roller.RollFront - _rollStart, Vector3.up);
        _rollDirection = rolled.sqrMagnitude > 1e-6f ? rolled.normalized : roller.transform.forward;
        _slide = StartCoroutine(SlideRollCloser());
        if (waterBottle == null) { StartWrapping(); return; }

        Current = Step.WateringRoll;
        StartPouring(rollWaterText);
    }

    private void StartWrapping()
    {
        if (pullHandle == null || dragStart == null || dragEnd == null) { Finish(); return; }

        Current = Step.Wrapping;
        ManzmaaStoryHooks.Instance?.Tell(ManzmaaStoryHooks.Moment.MidFelting);   // step 5 of 9
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);

        BuildHide();
        pullHandle.Begin(-_rollDirection, wrapPullDistance, _hide, wrapHandleSpot, 0.85f);

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(wrapText, ManzmaaActing.Gesture.Pull);
    }

    private void StartDragging()
    {
        Current = Step.Dragging;
        if (ride != null) { StartCoroutine(Ride()); return; }
        ManzmaaFeedback.Instance?.ShowInstruction(dragText, ManzmaaActing.Gesture.Pull);
        StartCoroutine(ChangeSpot(dragStand, LayRollOnGround, () =>
        {
            pullHandle.Begin(_dragPath, dragPullDistance, _hide, dragHandleSpot, 0.95f);
            NewBar();
            _bar.SetValue(0f, "0%");
        }));
    }

    private bool _rideSkipped;

    /// <summary>Manzmaa says what comes, then the horse runs with the roll while the player watches from the table.</summary>
    private System.Collections.IEnumerator Ride()
    {
        _rideSkipped = false;
        pullHandle.End();
        if (_bar != null) _bar.Show(false);
        ManzmaaFeedback.Instance?.ShowInstruction(rideText);
        for (float t = 0f; t < rideTextSeconds && !_rideSkipped; t += Time.deltaTime) yield return null;

        if (!_rideSkipped)
        {
            yield return ChangeSpot(null, () =>
            {
                if (_slide != null) StopCoroutine(_slide);
                ride.Harness(roller.transform, _hide.position, _hide.up, _hideRadius, _hideLength * 2f);
            }, ride.Go);
            for (float t = 0f; !ride.IsDone && !_rideSkipped; t += Time.deltaTime)
            {
                if (t > 3.5f) ManzmaaSpeechBubble.Instance?.Hide();      // it would hide the horse
                yield return null;
            }
        }
        StartUnrolling();
    }

    /// <summary>Put the wrapped roll on the ground at DragStart, lying across the way it'll be dragged.</summary>
    private void LayRollOnGround()
    {
        if (_slide != null) StopCoroutine(_slide);
        _dragPath = Vector3.ProjectOnPlane(dragEnd.position - dragStart.position, Vector3.up);

        Transform quilt = roller.transform;
        float turn = Vector3.SignedAngle(_rollDirection, -_dragPath, Vector3.up);
        quilt.rotation = Quaternion.AngleAxis(turn, Vector3.up) * quilt.rotation;
        quilt.position += dragStart.position + Vector3.up * _hideRadius - _hide.position;
        _dragFrom = quilt.position;
    }

    /// <summary>Fade out, change things and move the player while it's black, fade back in.</summary>
    private System.Collections.IEnumerator ChangeSpot(Transform stand, System.Action underBlack, System.Action whenMoved)
    {
        _changingSpot = true;
        OVRScreenFade fade = PhaseManager.GetOrAddScreenFade();
        if (fade != null)
        {
            fade.fadeColor = Color.black;
            fade.fadeTime = spotFade;
            fade.FadeOut();
            yield return new WaitForSeconds(spotFade);
        }

        pullHandle.End();   // out of the hand, so moving the player isn't taken for a pull
        if (_bar != null) _bar.Show(false);
        underBlack();
        if (stand != null) MovePlayerTo(stand);
        yield return null;  // the locomotor moves the player at the end of the frame
        yield return null;
        whenMoved();
        _changingSpot = false;

        // A phase change or restart that began meanwhile runs its own fade.
        bool leaving = PhaseManager.Instance != null && PhaseManager.Instance.IsTransitioning;
        if (fade != null && !leaving) fade.FadeIn();
    }

    private System.Collections.IEnumerator SlideRollCloser()
    {
        Transform quilt = roller.transform;
        Vector3 from = quilt.position, to = from - _rollDirection * rollSlide;
        const float seconds = 0.7f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            quilt.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        quilt.position = to;
    }

    private void Finish()
    {
        if (Current == Step.Done) return;
        Current = Step.Done;
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);
        if (pullHandle != null && pullHandle.gameObject.activeSelf) pullHandle.End();

        if (_bar != null) _bar.SetValue(1f, "100%");
        ManzmaaFeedback.Instance?.FinishFelting();
    }

    private void Update()
    {
        if (_bar == null || _changingSpot) return;

        if (Current == Step.Soaking)
        {
            bool soaked = Pour(StreamOnQuilt(), soakSeconds);
            _quilt.color = Color.Lerp(_dryQuilt, Color.black, _poured * (1f - soakedShade));
            foreach (var wool in grid.PlacedWool)   // all of it settles as the bar fills
                if (wool.Wetness < _poured) wool.SetWetness(_poured);
            if (soaked) FinishSoaking();
        }
        else if (Current == Step.Rolling)
        {
            _bar.SetValue(roller.Progress, $"{Mathf.FloorToInt(roller.Progress * 100f)}%");
        }
        else if (Current == Step.WateringRoll)
        {
            if (Pour(StreamOnRoll(), rollWaterSeconds)) StartWrapping();
        }
        else if (Current == Step.Wrapping)
        {
            float wrapped = pullHandle.Progress;
            Vector3 scale = _hide.localScale;
            scale.y = _hideLength * wrapped;
            _hide.localScale = scale;

            _bar.SetValue(wrapped, $"{Mathf.FloorToInt(wrapped * 100f)}%");
            if (wrapped >= 1f) StartDragging();
        }
        else if (Current == Step.Dragging && ride == null)
        {
            float dragged = pullHandle.Progress;
            roller.transform.position = _dragFrom + _dragPath * dragged;

            _bar.SetValue(dragged, $"{Mathf.FloorToInt(dragged * 100f)}%");
            if (dragged >= 1f) StartUnrolling();
        }
        else if (Current == Step.Unrolling)
        {
            float unrolled = pullHandle.Progress;
            roller.SetProgress(1f - unrolled);
            _unrollAnchor.position = roller.RollFront;

            _bar.SetValue(unrolled, $"{Mathf.FloorToInt(unrolled * 100f)}%");
            if (unrolled >= 1f) StartFolding();
        }
        else if (Current == Step.Folding)
        {
            float folded = pullHandle.Progress;
            // Fold 1 turns the right half over the left (about the felt's forward axis); fold 2 turns
            // the far half over the near half (about its right axis).
            _foldPivot.localRotation = _fold == 0
                ? Quaternion.AngleAxis(180f * folded, Vector3.forward)
                : Quaternion.AngleAxis(180f * folded, Vector3.left);

            _bar.SetValue(folded, $"{Mathf.FloorToInt(folded * 100f)}%");
            if (folded >= 1f)
            {
                _fold++;
                if (_fold < 2) StartFold();
                else Finish();
            }
        }
    }

    // ---- Unrolling and folding ---------------------------------------------

    private void StartUnrolling()
    {
        Current = Step.Unrolling;
        ManzmaaFeedback.Instance?.ShowInstruction(unrollText, ManzmaaActing.Gesture.Pull);
        StartCoroutine(ChangeSpot(ride != null ? null : playerStart, LayRollOnTable, () =>
        {
            // The rolling edge goes back the way it came.
            pullHandle.Begin(-_rollDirection, unrollPullDistance, _unrollAnchor, unrollHandleSpot, 0.85f);
            NewBar();
            _bar.SetValue(0f, "0%");
        }));
    }

    /// <summary>Put the roll back where the quilt lies on the table, without its hide.</summary>
    private void LayRollOnTable()
    {
        if (ride != null) ride.PutBack();
        if (_hide != null) { Destroy(_hide.gameObject); _hide = null; }
        roller.transform.SetPositionAndRotation(_tablePose.position, _tablePose.rotation);

        if (_unrollAnchor == null) _unrollAnchor = new GameObject("UnrollAnchor").transform;
        _unrollAnchor.SetParent(transform, true);
        _unrollAnchor.position = roller.RollFront;
    }

    private void StartFolding()
    {
        Current = Step.Folding;
        roller.SetProgress(0f);

        // The pressed wool has become one sheet of felt: swap the separate tufts for it.
        Material mat = feltMaterial;
        foreach (var wool in grid.PlacedWool)
        {
            if (mat == null && wool != null && wool.Renderer != null) mat = wool.Renderer.sharedMaterial;
        }
        roller.ReleaseAllWool();
        foreach (var wool in grid.PlacedWool)
            if (wool != null) wool.gameObject.SetActive(false);

        BuildFelt(mat != null ? mat : hideMaterial);
        _fold = 0;
        StartFold();
    }

    private void StartFold()
    {
        float t = feltThickness;
        float halfW = _feltHalf.x, halfL = _feltHalf.y;

        if (_fold == 0)
        {
            // Hinge along the middle (forward axis), on top of the sheet; the right half folds over.
            _foldPivot = NewChild(_felt, "FoldHinge1", new Vector3(0f, t, 0f));
            foreach (var q in _quarters)
                if (q.localPosition.x > 0f) q.SetParent(_foldPivot, true);
            // Tied near the player's corner of the edge, where the handle rests.
            _foldEdge = NewChild(_foldPivot, "FoldEdge1", new Vector3(halfW, 0f, -halfL * 0.7f));
            pullHandle.Begin(-_felt.right, foldPullDistance, _foldEdge, fold1HandleSpot, foldFinishAt);
            ManzmaaFeedback.Instance?.ShowInstruction(fold1Text, ManzmaaActing.Gesture.Pull);
        }
        else
        {
            // Hinge across the middle (right axis), on top of the two layers; the far half folds over.
            _foldPivot = NewChild(_felt, "FoldHinge2", new Vector3(0f, 2f * t, 0f));
            foreach (var q in _quarters)
                if (_felt.InverseTransformPoint(q.position).z > 0f) q.SetParent(_foldPivot, true);
            _foldEdge = NewChild(_foldPivot, "FoldEdge2", new Vector3(-halfW * 0.5f, 0f, halfL));
            pullHandle.Begin(-_felt.forward, foldPullDistance, _foldEdge, fold2HandleSpot, foldFinishAt);
            ManzmaaFeedback.Instance?.ShowInstruction(fold2Text, ManzmaaActing.Gesture.Pull);
        }

        NewBar();
        _bar.SetValue(0f, "0%");
    }

    private Vector2 _feltHalf;    // half width (local X) and half length (local Z) of the felt sheet
    private readonly System.Collections.Generic.List<Transform> _quarters = new System.Collections.Generic.List<Transform>();

    /// <summary>A flat felt sheet on top of the unrolled quilt, made of four quarters so it can be
    /// folded in half twice.</summary>
    private void BuildFelt(Material mat)
    {
        Transform g = grid.transform;
        Vector3 scale = g.lossyScale;
        _feltHalf = new Vector2(grid.quiltSize.x * scale.x, grid.quiltSize.y * scale.z) * (feltCoverage * 0.5f);
        float t = feltThickness;

        Vector3 forward = Vector3.ProjectOnPlane(g.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        _felt = new GameObject("NewFelt").transform;
        _felt.SetPositionAndRotation(g.TransformPoint(new Vector3(0f, grid.surfaceHeight, 0f)) + Vector3.up * 0.004f,
            Quaternion.LookRotation(forward, Vector3.up));
        _felt.SetParent(transform, true);

        _quarters.Clear();
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"FeltQuarter_{(sx > 0 ? "R" : "L")}{(sz > 0 ? "F" : "N")}";
                Destroy(go.GetComponent<Collider>());
                if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
                Transform q = go.transform;
                q.SetParent(_felt, false);
                q.localPosition = new Vector3(sx * _feltHalf.x * 0.5f, t * 0.5f, sz * _feltHalf.y * 0.5f);
                q.localScale = new Vector3(_feltHalf.x, t, _feltHalf.y);
                _quarters.Add(q);
            }
    }

    private static Transform NewChild(Transform parent, string name, Vector3 localPosition)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPosition;
        return t;
    }

    // ---- Helpers ------------------------------------------------------------

    private void StartPouring(string instruction)
    {
        _poured = 0f;
        waterBottle.gameObject.SetActive(true);

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(instruction, ManzmaaActing.Gesture.Pour);
    }

    /// <summary>Fill the current pouring step's bar while the stream is on target. True once it's full.</summary>
    private bool Pour(bool onTarget, float seconds)
    {
        if (onTarget) _poured = Mathf.Clamp01(_poured + Time.deltaTime / seconds);
        _bar.SetValue(_poured, $"{Mathf.FloorToInt(_poured * 100f)}%");
        return _poured >= 1f;
    }

    private bool StreamOnQuilt() =>
        waterBottle.LandingPoint is Vector3 point && grid.IsNearQuilt(point, soakMargin);

    // The roll lies across the quilt, so only the distance along the rolling direction matters.
    private bool StreamOnRoll()
    {
        if (!(waterBottle.LandingPoint is Vector3 point)) return false;
        return Mathf.Abs(Vector3.Dot(point - roller.RollFront, _rollDirection)) <= rollWaterRadius;
    }

    /// <summary>A cylinder fitted around the rolled quilt, parented to it so it's dragged along with
    /// it. It starts with no length and grows from the middle of the roll as it's wrapped.</summary>
    private void BuildHide()
    {
        // Baked, because a skinned renderer's own bounds don't follow the roll.
        var quilt = roller.GetComponentInChildren<SkinnedMeshRenderer>();
        var baked = new Mesh();
        quilt.BakeMesh(baked, true);
        Bounds bounds = GeometryUtility.CalculateBounds(baked.vertices, quilt.transform.localToWorldMatrix);
        Destroy(baked);

        Vector3 axis = Vector3.Cross(Vector3.up, _rollDirection);
        Vector3 size = bounds.size;
        float length = Mathf.Abs(axis.x) * size.x + Mathf.Abs(axis.z) * size.z + 0.06f;
        float across = Mathf.Abs(_rollDirection.x) * size.x + Mathf.Abs(_rollDirection.z) * size.z;
        float thickness = Mathf.Max(size.y, across) * 1.1f;
        _hideRadius = thickness * 0.5f;

        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Hide";
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = hideMaterial;

        _hide = go.transform;
        _hide.SetPositionAndRotation(bounds.center, Quaternion.FromToRotation(Vector3.up, axis));
        _hide.localScale = new Vector3(thickness, length * 0.5f, thickness);   // the cylinder is 2 m tall
        _hide.SetParent(roller.transform, true);

        _hideLength = _hide.localScale.y;
        Vector3 scale = _hide.localScale;
        scale.y = 0f;
        _hide.localScale = scale;
    }

    /// <summary>A fresh bar per step.</summary>
    private void NewBar()
    {
        if (_bar != null) Destroy(_bar.gameObject);
        _bar = Current == Step.Dragging
            ? OverheadProgressBar.Create("FeltingMeter", dragStart, null, BarHeight(dragStart, dragStand, barMargin))
            : OverheadProgressBar.Create("FeltingMeter", tableBarSpot, null, BarHeight(tableBarSpot, playerStart, 0f), tableBarSize);
    }

    /// <summary>How far above <paramref name="spot"/> the bar has to float to be seen over the
    /// instruction strip by the player standing at <paramref name="stand"/>.</summary>
    private float BarHeight(Transform spot, Transform stand, float lowest)
    {
        var rig = FindAnyObjectByType<OVRCameraRig>();
        if (rig == null || stand == null) return lowest;
        Vector3 to = spot.position - stand.position;
        float eyes = rig.centerEyeAnchor.localPosition.y;   // floor-level tracking
        float distance = new Vector2(to.x, to.z).magnitude;
        return Mathf.Max(lowest, eyes - distance * Mathf.Tan(barAngle * Mathf.Deg2Rad) - to.y);
    }

    /// <summary>Teleport the player's feet to <paramref name="spot"/>, facing the way it faces. (Also used by GerEnding.)</summary>
    public static void MovePlayerTo(Transform spot)
    {
        var pose = new Pose(spot.position, Quaternion.Euler(0f, spot.eulerAngles.y, 0f));

        // Same path the teleport uses, so the player's body/collider moves with them.
        var locomotor = FindAnyObjectByType<FirstPersonLocomotor>();
        if (locomotor != null)
        {
            locomotor.HandleLocomotionEvent(new LocomotionEvent(0, pose,
                LocomotionEvent.TranslationType.Absolute, LocomotionEvent.RotationType.Absolute));
            return;
        }

        // No locomotor in the scene: turn and shift the camera rig so the head is over the start.
        var rig = FindAnyObjectByType<OVRCameraRig>();
        if (rig == null) return;
        Transform head = rig.centerEyeAnchor;
        Vector3 look = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (look.sqrMagnitude > 0.0001f)
            rig.transform.RotateAround(head.position, Vector3.up, Vector3.SignedAngle(look, pose.forward, Vector3.up));
        Vector3 shift = pose.position - head.position;
        shift.y = 0f;
        rig.transform.position += shift;
    }
}
