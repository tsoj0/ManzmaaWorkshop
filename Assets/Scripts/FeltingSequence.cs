using UnityEngine;
using Oculus.Interaction.Locomotion;

/// <summary>
/// Runs the Felting phase, which follows Beating, in the traditional Mongolian order: soak the quilt
/// (the old "mother felt"), lay the beaten wool flat on it one square at a time, roll the quilt up
/// around the rod with the wool inside, pour water over the roll to bind the fibres, wrap the roll in
/// animal hide, drag it along the ground to press the wool into dense felt, then unroll the quilt
/// and fold the new felt twice.
///
/// Lives on the root of the felting area (quilt, wool basket, roll rod), which stays where it was
/// placed in the scene. PhaseManager calls Begin() under the black fade, which teleports the player
/// to PlayerStart (the quilt's near edge, facing it) and starts soaking.
/// Each step shows its instruction on the HUD subtitle and its own progress bar over the quilt;
/// when the new felt has been folded, ManzmaaFeedback.FinishFelting() ends the experience.
/// </summary>
public class FeltingSequence : MonoBehaviour
{
    public enum Step { Idle, Soaking, Placing, Rolling, WateringRoll, Wrapping, Dragging, Unrolling, Folding, Done }

    [Header("Parts")]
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

    [Header("Wrapping and dragging")]
    [Tooltip("Material of the hide wrapped around the roll.")]
    [SerializeField] private Material hideMaterial;
    [Tooltip("How far (meters) the handle must be pulled to wrap the roll.")]
    [SerializeField] private float wrapPullDistance = 1f;
    [Tooltip("Where the centre of the roll ends up. Move it in the Scene view to change the drag's " +
             "direction and length.")]
    [SerializeField] private Transform dragEnd;

    [Header("Unrolling and folding")]
    [Tooltip("Material of the finished felt. Leave empty to use the wool's own material.")]
    [SerializeField] private Material feltMaterial;
    [Tooltip("How much of the quilt the finished felt covers (1 = the whole quilt).")]
    [SerializeField, Range(0.5f, 1f)] private float feltCoverage = 0.9f;
    [Tooltip("Thickness of the finished felt (meters).")]
    [SerializeField] private float feltThickness = 0.02f;

    [Header("Player")]
    [Tooltip("Where the player is teleported when felting starts (under the black fade): the quilt's near " +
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
    [TextArea] [SerializeField] private string soakText = "First wet the old felt: tip the water bottle in your hand over it until the bar is full. Then you can lay the wool.";
    [TextArea] [SerializeField] private string placeText = "Take wool from the basket and lay one piece flat in every square of the wet felt.";
    [TextArea] [SerializeField] private string rollText = "Grab the rod on the edge of the felt and push it away to roll the old and new felt together.";
    [TextArea] [SerializeField] private string rollWaterText = "Pour water over the roll to lock the wool fibres together.";
    [TextArea] [SerializeField] private string wrapText = "Protect the roll. Grab the handle and pull to wrap it in animal hide.";
    [TextArea] [SerializeField] private string dragText = "Horses drag this roll for miles to press the wool. Pull the rope, hand over hand or walking backwards, to drag it.";
    [TextArea] [SerializeField] private string unrollText = "The wool is pressed. Take off the hide, grab the handle and pull to unroll the quilt.";
    [TextArea] [SerializeField] private string fold1Text = "Here is your new felt! Grab the handle on its edge and pull it over to fold it in half.";
    [TextArea] [SerializeField] private string fold2Text = "Fold it in half once more.";

    [Header("Progress bar")]
    [Tooltip("Height of the progress bar above the quilt.")]
    [SerializeField] private float barMargin = 0.45f;

    public Step Current { get; private set; } = Step.Idle;

    private OverheadProgressBar _bar;
    private float _poured;        // 0..1 through the current pouring step
    private Material _quilt;      // darkens as it's soaked
    private Color _dryQuilt;
    private Vector3 _rollStart;   // the rolling edge before the quilt was rolled
    private Transform _hide;      // the hide around the roll; its centre is the roll's centre
    private float _hideLength;    // local Y scale of the hide when it covers the whole roll
    private Vector3 _dragStart;   // the quilt's position before dragging
    private Vector3 _dragPath;    // how far the quilt moves over the whole drag
    private Vector3 _rollDirection; // which way the rolling edge travelled (flat)
    private float _rollLength;    // how far the rolling edge travelled
    private Transform _unrollAnchor; // follows the rolling edge while unrolling
    private Transform _felt;      // the finished felt sheet (four quarters)
    private Transform _foldPivot; // the hinge of the current fold
    private Transform _foldEdge;  // the edge the handle holds during the current fold
    private int _fold;            // 0 = first fold, 1 = second fold

    /// <summary>Start the felting phase. Safe to call once; later calls are ignored.</summary>
    public void Begin()
    {
        if (Current != Step.Idle) return;
        if (playerStart != null) MovePlayerToStart();
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);
        if (rollHandle != null) rollHandle.gameObject.SetActive(false);
        if (pullHandle != null) pullHandle.gameObject.SetActive(false);

        // Out from the start, so the player can see what's coming while the quilt is soaked.
        grid.ShowGrid(true);
        supply.Begin();
        StartSoaking();
    }

    /// <summary>Complete the current step as if the player had done it (the HUD's Next Step button).</summary>
    public void SkipStep()
    {
        switch (Current)
        {
            case Step.Soaking:      StartPlacing(); break;
            case Step.Placing:      supply.PlaceRemaining(); break;
            case Step.Rolling:      rollHandle.FinishNow(); break;
            case Step.WateringRoll: StartWrapping(); break;
            case Step.Wrapping:
            case Step.Dragging:
            case Step.Unrolling:
            case Step.Folding:      pullHandle.Complete(); break;
        }
    }

    // ---- Steps --------------------------------------------------------------

    private void StartSoaking()
    {
        if (waterBottle == null) { StartPlacing(); return; }

        Current = Step.Soaking;
        _quilt = roller.GetComponentInChildren<SkinnedMeshRenderer>().material;
        _dryQuilt = _quilt.color;
        StartPouring(soakText);
    }

    private void StartPlacing()
    {
        Current = Step.Placing;
        if (waterBottle != null) waterBottle.gameObject.SetActive(false);

        grid.onWoolPlaced.AddListener(OnWoolPlaced);
        grid.onAllCellsFilled.AddListener(StartRolling);

        // The wool is already out, so some may have been laid down while the quilt was soaking.
        foreach (var wool in grid.PlacedWool) wool.Soak();

        NewBar();
        _bar.SetValue((float)grid.FilledCount / grid.CellCount, $"{grid.FilledCount}/{grid.CellCount}");
        ManzmaaFeedback.Instance?.ShowInstruction(placeText);

        if (grid.AllFilled) StartRolling();
    }

    private void OnWoolPlaced(Vector2Int cell)
    {
        // The quilt is already wet, so each tuft soaks up water and settles flat as it's laid down.
        foreach (var wool in grid.PlacedWool) wool.Soak();

        if (_bar != null) _bar.SetValue((float)grid.FilledCount / grid.CellCount, $"{grid.FilledCount}/{grid.CellCount}");
    }

    private void StartRolling()
    {
        if (Current != Step.Placing) return;
        Current = Step.Rolling;
        grid.onWoolPlaced.RemoveListener(OnWoolPlaced);
        grid.onAllCellsFilled.RemoveListener(StartRolling);
        grid.ShowGrid(false);
        supply.End();

        // The last tuft may still be settling; the wool must be flat before it's skinned to the quilt.
        foreach (var wool in grid.PlacedWool) wool.SetWetnessImmediate(1f);

        rollHandle.onRolled.AddListener(StartWateringRoll);
        rollHandle.Begin();               // measures the roll path while the quilt is still flat
        _rollStart = roller.RollFront;
        roller.AttachWoolOnQuilt();       // skin the wet wool to the quilt so it rolls up inside

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(rollText);
    }

    private void StartWateringRoll()
    {
        if (Current != Step.Rolling) return;
        rollHandle.onRolled.RemoveListener(StartWateringRoll);

        Vector3 rolled = Vector3.ProjectOnPlane(roller.RollFront - _rollStart, Vector3.up);
        _rollLength = rolled.magnitude;
        _rollDirection = _rollLength > 0.001f ? rolled / _rollLength : roller.transform.forward;
        if (waterBottle == null) { Finish(); return; }

        Current = Step.WateringRoll;
        StartPouring(rollWaterText);
    }

    private void StartWrapping()
    {
        if (pullHandle == null || dragEnd == null) { Finish(); return; }

        Current = Step.Wrapping;
        waterBottle.gameObject.SetActive(false);

        BuildHide();
        pullHandle.Begin(Vector3.ProjectOnPlane(dragEnd.position - _hide.position, Vector3.up), wrapPullDistance, _hide);

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(wrapText);
    }

    private void StartDragging()
    {
        Current = Step.Dragging;
        _dragStart = roller.transform.position;
        _dragPath = Vector3.ProjectOnPlane(dragEnd.position - _hide.position, Vector3.up);
        pullHandle.Begin(_dragPath, _dragPath.magnitude, _hide);

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(dragText);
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
        if (_bar == null) return;

        if (Current == Step.Soaking)
        {
            bool soaked = Pour(StreamOnQuilt(), soakSeconds);
            _quilt.color = Color.Lerp(_dryQuilt, Color.black, _poured * (1f - soakedShade));
            if (soaked) StartPlacing();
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
        else if (Current == Step.Dragging)
        {
            float dragged = pullHandle.Progress;
            roller.transform.position = _dragStart + _dragPath * dragged;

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
        if (_hide != null) { Destroy(_hide.gameObject); _hide = null; }   // unwrap the hide

        if (_unrollAnchor == null) _unrollAnchor = new GameObject("UnrollAnchor").transform;
        _unrollAnchor.SetParent(transform, true);
        _unrollAnchor.position = roller.RollFront;
        // The rolling edge goes back the way it came.
        pullHandle.Begin(-_rollDirection, Mathf.Max(_rollLength, 0.5f), _unrollAnchor, 0.6f, 0.3f);

        NewBar();
        _bar.SetValue(0f, "0%");
        ManzmaaFeedback.Instance?.ShowInstruction(unrollText);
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
            _foldEdge = NewChild(_foldPivot, "FoldEdge1", new Vector3(halfW, 0f, 0f));
            pullHandle.Begin(-_felt.right, halfW * 2f, _foldEdge, 0.05f, 0.12f);
            ManzmaaFeedback.Instance?.ShowInstruction(fold1Text);
        }
        else
        {
            // Hinge across the middle (right axis), on top of the two layers; the far half folds over.
            _foldPivot = NewChild(_felt, "FoldHinge2", new Vector3(0f, 2f * t, 0f));
            foreach (var q in _quarters)
                if (_felt.InverseTransformPoint(q.position).z > 0f) q.SetParent(_foldPivot, true);
            _foldEdge = NewChild(_foldPivot, "FoldEdge2", new Vector3(0f, 0f, halfL));
            pullHandle.Begin(-_felt.forward, halfL * 2f, _foldEdge, 0.05f, 0.12f);
            ManzmaaFeedback.Instance?.ShowInstruction(fold2Text);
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
        ManzmaaFeedback.Instance?.ShowInstruction(instruction);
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
        Vector3 rollDirection = Vector3.ProjectOnPlane(roller.RollFront - _rollStart, Vector3.up).normalized;
        return Mathf.Abs(Vector3.Dot(point - roller.RollFront, rollDirection)) <= rollWaterRadius;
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

        Vector3 rollDirection = Vector3.ProjectOnPlane(roller.RollFront - _rollStart, Vector3.up).normalized;
        Vector3 axis = Vector3.Cross(Vector3.up, rollDirection);
        Vector3 size = bounds.size;
        float length = Mathf.Abs(axis.x) * size.x + Mathf.Abs(axis.z) * size.z + 0.1f;
        float across = Mathf.Abs(rollDirection.x) * size.x + Mathf.Abs(rollDirection.z) * size.z;
        float thickness = Mathf.Max(size.y, across) * 1.1f;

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
        _bar = OverheadProgressBar.Create("FeltingMeter", roller.transform,
            roller.GetComponentInChildren<SkinnedMeshRenderer>(), barMargin);
    }

    /// <summary>Teleport the player's feet to PlayerStart, facing the way it faces.</summary>
    private void MovePlayerToStart()
    {
        var pose = new Pose(playerStart.position, Quaternion.Euler(0f, playerStart.eulerAngles.y, 0f));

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
