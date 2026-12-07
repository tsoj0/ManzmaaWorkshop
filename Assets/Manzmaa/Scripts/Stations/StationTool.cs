using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A stage tool that waits on the workshop station until the player picks it up. Reach the tool with
/// the controller and press grip: the tool attaches to that hand in exactly the held pose it had
/// before (the pose the existing tool scripts are tuned for), so it stays in hand without holding
/// grip, like before. Its own scripts (WoolCutter, WaterPourer, the Stick tag) work unchanged.
/// Whether the tool exists at all is still decided by the existing logic (PhaseManager groups,
/// TutorialSequence reveal, FeltingSequence's water bottle).
/// </summary>
public class StationTool : MonoBehaviour
{
    public enum Hand { Right, Left }

    [Tooltip("The hand this tool goes into (the anchor it originally sat on).")]
    [SerializeField] private Hand hand = Hand.Right;
    [SerializeField] private Transform handAnchor;
    [SerializeField] private Vector3 heldLocalPosition;
    [SerializeField] private Quaternion heldLocalRotation = Quaternion.identity;
    [SerializeField] private Vector3 heldLocalScale = Vector3.one;

    [Tooltip("Where the tool rests on the station (pose saved by Tools/Manzmaa/Build Workshop).")]
    [SerializeField] private Transform homeParent;
    [SerializeField] private Vector3 homeLocalPosition;
    [SerializeField] private Quaternion homeLocalRotation = Quaternion.identity;

    [Tooltip("How close (meters) the controller must be to the tool to pick it up.")]
    [SerializeField] private float reach = 0.2f;

    public bool IsHeld { get; private set; }
    public Hand ToolHand => hand;

    private static readonly Dictionary<Hand, StationTool> Holding = new Dictionary<Hand, StationTool>();
    private Rigidbody _rb;
    private bool _rbWasKinematic;
    private Collider[] _colliders;

    /// <summary>Editor setup: remember the held pose (current parent = the hand anchor).</summary>
    public void CaptureHeldPose(Hand h)
    {
        hand = h;
        handAnchor = transform.parent;
        heldLocalPosition = transform.localPosition;
        heldLocalRotation = transform.localRotation;
        heldLocalScale = transform.localScale;
    }

    /// <summary>Editor setup: put the tool on the station at a pose relative to homeParent.</summary>
    public void SetHome(Transform parent, Vector3 localPos, Quaternion localRot)
    {
        homeParent = parent;
        homeLocalPosition = localPos;
        homeLocalRotation = localRot;
        PlaceHome();
    }

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        if (_rb != null) _rbWasKinematic = _rb.isKinematic;
        _colliders = GetComponentsInChildren<Collider>(true);
        if (transform.parent != handAnchor) PlaceHome();
    }

    private void OnDestroy()
    {
        if (Holding.TryGetValue(hand, out var t) && t == this) Holding.Remove(hand);
    }

    public void PlaceHome()
    {
        if (homeParent == null) return;
        if (IsHeld && Holding.TryGetValue(hand, out var t) && t == this) Holding.Remove(hand);
        IsHeld = false;
        transform.SetParent(homeParent, false);
        transform.localPosition = homeLocalPosition;
        transform.localRotation = homeLocalRotation;
        transform.localScale = heldLocalScale;
        if (_rb != null) _rb.isKinematic = true;   // rests on the station, never falls
    }

    private void Update()
    {
        if (IsHeld || handAnchor == null) return;
        if (Holding.TryGetValue(hand, out var other) && other != null && other != this && other.isActiveAndEnabled) return;

        var controller = hand == Hand.Right ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;
        if (!OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, controller)) return;
        if (DistanceTo(handAnchor.position) > reach) return;
        PickUp();
    }

    /// <summary>Attach to the hand in the original held pose.</summary>
    public void PickUp()
    {
        if (handAnchor == null) return;
        transform.SetParent(handAnchor, false);
        transform.localPosition = heldLocalPosition;
        transform.localRotation = heldLocalRotation;
        transform.localScale = heldLocalScale;
        if (_rb != null) _rb.isKinematic = _rbWasKinematic;
        IsHeld = true;
        Holding[hand] = this;
        Debug.Log($"[Station] {name} picked up ({hand} hand)");

        var controller = hand == Hand.Right ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;
        OVRInput.SetControllerVibration(1f, 0.4f, controller);
        Invoke(nameof(StopHaptics), 0.08f);
    }

    private void StopHaptics() =>
        OVRInput.SetControllerVibration(0f, 0f, hand == Hand.Right ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch);

    /// <summary>Distance from a point to the tool's nearest collider surface (or renderer bounds).</summary>
    public float DistanceTo(Vector3 p)
    {
        float best = float.MaxValue;
        if (_colliders != null)
            foreach (var c in _colliders)
            {
                if (c == null || !c.enabled) continue;
                Vector3 q = (c is MeshCollider mc && !mc.convex) ? c.bounds.ClosestPoint(p) : c.ClosestPoint(p);
                best = Mathf.Min(best, Vector3.Distance(p, q));
            }
        if (best == float.MaxValue)
            foreach (var r in GetComponentsInChildren<Renderer>())
                best = Mathf.Min(best, Vector3.Distance(p, r.bounds.ClosestPoint(p)));
        return best;
    }
}
