using UnityEngine;
using Oculus.Interaction;

/// <summary>
/// A handle on a rope tied to the finished roll. Grab it and pull: everything the hand (or the player
/// walking backwards) moves in the pull direction counts towards Progress. Let go and it swings back
/// to the end of the rope, so the player can pull hand over hand. FeltingSequence decides what each
/// pull does (wrapping the hide, dragging the roll).
/// </summary>
public class PullHandle : MonoBehaviour
{
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("How far the handle rests from the roll's centre, in the pull direction (meters).")]
    [SerializeField] private float ropeLength = 1.2f;
    [Tooltip("How far above the roll's centre the handle rests (meters).")]
    [SerializeField] private float restLift = 0.5f;

    [Header("Rope")]
    [Tooltip("Rope from the roll to the handle. Created automatically if left empty.")]
    [SerializeField] private LineRenderer rope;
    [SerializeField] private Material ropeMaterial;
    [SerializeField] private float ropeWidth = 0.03f;

    public bool IsHeld => _grabbable != null && _grabbable.SelectingPointsCount > 0;
    /// <summary>How much of the current pull is done, 0..1.</summary>
    public float Progress => _distance > 0f ? Mathf.Clamp01(_pulled / _distance) : 0f;

    private Transform _anchor;
    private Vector3 _direction, _last;
    private float _distance, _pulled;
    private bool _active, _wasHeld;

    /// <summary>Start a pull of <paramref name="distance"/> meters along <paramref name="direction"/>,
    /// with the rope tied to <paramref name="anchor"/>.</summary>
    public void Begin(Vector3 direction, float distance, Transform anchor)
    {
        if (_grabbable == null) _grabbable = GetComponent<Grabbable>();
        if (rope == null) rope = BuildRope();
        gameObject.SetActive(true);

        _direction = direction.normalized;
        _distance = distance;
        _anchor = anchor;
        _pulled = 0f;
        _active = true;
        if (!IsHeld) Rest();
    }

    /// <summary>Count the current pull as finished.</summary>
    public void Complete() => _pulled = _distance;

    /// <summary>Drop out of the hand and put the handle away.</summary>
    public void End()
    {
        _active = false;
        foreach (var interactable in GetComponentsInChildren<GrabInteractable>(true)) interactable.enabled = false;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(true)) interactable.enabled = false;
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

        rope.SetPosition(0, _anchor.position);
        rope.SetPosition(1, transform.position);
    }

    private void Rest()
    {
        transform.position = _anchor.position + _direction * ropeLength + Vector3.up * restLift;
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
