using UnityEngine;
using Oculus.Interaction;

/// <summary>
/// A handle on a rope tied to the finished roll. Grab it and pull: everything the hand (or the player
/// walking backwards) moves in the pull direction counts towards Progress. Let go and it swings back
/// to the end of the rope, so the player can pull hand over hand. It can be grabbed from afar too
/// (point and hold grip / pinch): it then follows the hand one to one, so pulling the hand back pulls it. FeltingSequence decides what each
/// pull does (wrapping the hide, dragging the roll).
/// </summary>
public class PullHandle : MonoBehaviour
{
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("How far the handle rests from the roll's centre, in the pull direction (meters).")]
    [SerializeField] private float ropeLength = 1.2f;
    [Tooltip("How far above the roll's centre the handle rests (meters).")]
    [SerializeField] private float restLift = 0.5f;
    [Tooltip("The handle never rests lower than this above the rope's anchor (meters).")]
    [SerializeField] private float minHeight = 0.35f;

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
    private float _rope, _lift;
    private bool _active, _wasHeld;

    /// <summary>Start a pull of <paramref name="distance"/> meters along <paramref name="direction"/>,
    /// with the rope tied to <paramref name="anchor"/>.</summary>
    public void Begin(Vector3 direction, float distance, Transform anchor) =>
        Begin(direction, distance, anchor, ropeLength, restLift);

    /// <summary>As above, with its own resting rope length and lift (e.g. a short grip on a felt edge).</summary>
    public void Begin(Vector3 direction, float distance, Transform anchor, float rest, float lift)
    {
        _rope = rest;
        _lift = lift;
        foreach (var interactable in GetComponentsInChildren<GrabInteractable>(true)) interactable.enabled = true;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(true)) interactable.enabled = true;
        foreach (var interactable in GetComponentsInChildren<DistanceGrabInteractable>(true)) interactable.enabled = true;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true)) interactable.enabled = true;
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
        foreach (var interactable in GetComponentsInChildren<DistanceGrabInteractable>(true)) interactable.enabled = false;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true)) interactable.enabled = false;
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
        // Never below knee height: a handle lying in the grass is hard to see and to reach.
        Vector3 p = _anchor.position + _direction * _rope + Vector3.up * _lift;
        p.y = Mathf.Max(p.y, _anchor.position.y + minHeight);
        transform.position = p;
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
