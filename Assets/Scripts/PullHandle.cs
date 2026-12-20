using UnityEngine;
using Oculus.Interaction;

/// <summary>
/// A handle on a rope tied to whatever is being pulled. Grab it and pull: everything the hand (or the
/// player walking backwards) moves in the pull direction counts towards Progress. Let go and it swings
/// back to its resting spot, so the player can pull hand over hand from where they stand: the rope
/// spans the distance, so nothing has to be reached for. It can be grabbed from afar too (point and
/// hold grip / pinch): it then follows the hand one to one. FeltingSequence decides what each pull does
/// (wrapping the hide, dragging the roll, unrolling, folding).
/// </summary>
public class PullHandle : MonoBehaviour
{
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("Seconds the rest of a pull takes to finish by itself, once it's past its finishing point.")]
    [SerializeField] private float finishTime = 0.8f;

    [Header("Rope")]
    [Tooltip("Rope from the pulled object to the handle. Created automatically if left empty.")]
    [SerializeField] private LineRenderer rope;
    [SerializeField] private Material ropeMaterial;
    [SerializeField] private float ropeWidth = 0.03f;

    public bool IsHeld => _grabbable != null && _grabbable.SelectingPointsCount > 0;
    /// <summary>How much of the current pull is done, 0..1.</summary>
    public float Progress => _distance > 0f ? Mathf.Clamp01(_pulled / _distance) : 0f;

    private Transform _anchor, _restSpot;
    private Vector3 _direction, _last;
    private float _distance, _pulled, _finishAt;
    private bool _active, _wasHeld;

    /// <summary>Start a pull of <paramref name="distance"/> meters along <paramref name="direction"/>,
    /// with the rope tied to <paramref name="anchor"/> and the handle resting at
    /// <paramref name="restSpot"/>. Past <paramref name="finishAt"/> (0..1) the rest of the pull
    /// happens by itself.</summary>
    public void Begin(Vector3 direction, float distance, Transform anchor, Transform restSpot, float finishAt = 1f)
    {
        SetGrabbable(true);
        if (_grabbable == null) _grabbable = GetComponent<Grabbable>();
        if (rope == null) rope = BuildRope();
        gameObject.SetActive(true);

        _direction = direction.normalized;
        _distance = distance;
        _finishAt = finishAt;
        _anchor = anchor;
        _restSpot = restSpot;
        _pulled = 0f;
        _wasHeld = false;   // a handle still held from the last pull counts from here
        _active = true;
        if (!IsHeld) Rest();
        DrawRope();
    }

    /// <summary>Count the current pull as finished.</summary>
    public void Complete() => _pulled = _distance;

    /// <summary>Drop out of the hand and put the handle away.</summary>
    public void End()
    {
        _active = false;
        SetGrabbable(false);
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!_active) return;

        if (IsHeld)
        {
            if (_wasHeld) _pulled += Mathf.Max(0f, Vector3.Dot(transform.position - _last, _direction));
            _last = transform.position;
            _wasHeld = true;
        }
        else
        {
            _wasHeld = false;
            Rest();
        }

        if (_pulled >= _distance * _finishAt)
            _pulled = Mathf.MoveTowards(_pulled, _distance, _distance / Mathf.Max(finishTime, 0.01f) * Time.deltaTime);

        DrawRope();
    }

    // The rod lies across the pull, so it's held like the bar of a rope swing.
    private void Rest() =>
        transform.SetPositionAndRotation(_restSpot.position, Quaternion.LookRotation(_direction, Vector3.up));

    private void DrawRope()
    {
        rope.SetPosition(0, _anchor.position);
        rope.SetPosition(1, transform.position);
    }

    private void SetGrabbable(bool on)
    {
        foreach (var interactable in GetComponentsInChildren<GrabInteractable>(true)) interactable.enabled = on;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(true)) interactable.enabled = on;
        foreach (var interactable in GetComponentsInChildren<DistanceGrabInteractable>(true)) interactable.enabled = on;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true)) interactable.enabled = on;
    }

    private LineRenderer BuildRope()
    {
        var go = new GameObject("Rope");
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.widthMultiplier = ropeWidth;
        lr.sharedMaterial = ropeMaterial;
        return lr;
    }
}
