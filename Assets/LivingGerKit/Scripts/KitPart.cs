using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// One part that can be picked up: of the ger, the stove or the tea pot. It remembers where it belongs ("home"),
/// follows the hand while held, and snaps home when it is let go close enough.
/// Hinge and Slide parts open in place; hold the trigger as well to take them off completely.
/// </summary>
public class KitPart : MonoBehaviour
{
    public enum Motion { Free, Hinge, Slide }

    public Motion motion = Motion.Free;
    [Tooltip("Hinge / slide axis in the part's own space.")]
    public Vector3 axis = Vector3.up;
    [Tooltip("Degrees (Hinge) or meters (Slide) from closed to fully open. Can be negative.")]
    public float openAmount = 100f;
    [Tooltip("Let go closer than this (meters) to home and the part snaps back in place.")]
    public float snapDistance = 0.25f;
    [Tooltip("Parts that have to be taken off before this one can move.")]
    public KitPart[] blockedBy = new KitPart[0];
    [Tooltip("For a lid: the pot it lies on. The lid goes along when the pot is picked up, and can be lifted off.")]
    public KitPart sitsOn;

    public UnityEvent onRemoved;
    public UnityEvent onReturned;
    [Tooltip("Tried to grab it while another part still holds it.")]
    public UnityEvent onBlocked;

    /// <summary>Extra rule from another script. Return false to refuse snapping home.</summary>
    public System.Func<bool> canReturn;
    /// <summary>Called on release before snapping home. Return true if you placed the part yourself.</summary>
    public System.Func<KitPart, bool> onPlace;

    public bool IsHeld => hand != null;
    /// <summary>True while the part is attached (it may still be swung or slid open).</summary>
    public bool IsHome { get; private set; } = true;
    /// <summary>0 = closed, 1 = fully open. Always 0 for Free parts.</summary>
    public float Openness { get; private set; }

    Vector3 homePos;
    Quaternion homeRot;
    Transform homeParent;
    Transform looseParent;
    Transform hand;
    bool following;
    Vector3 grabPos;
    Quaternion grabRot;
    Vector3 lastHand;
    float travel;

    void Awake()
    {
        looseParent = transform.parent;
        RememberHome();
    }

    // Not in Awake: Unity can refuse a new parent while the objects are being switched on.
    void Start()
    {
        if (sitsOn == null) return;
        looseParent = sitsOn.transform.parent;
        transform.SetParent(sitsOn.transform, true);
        RememberHome();
    }

    void RememberHome()
    {
        homeParent = transform.parent;
        homePos = transform.localPosition;
        homeRot = transform.localRotation;
    }

    public bool IsBlocked()
    {
        if (!IsHome) return false;
        foreach (var p in blockedBy)
            if (p != null && p.IsHome) return true;
        return false;
    }

    /// <param name="takeOff">Pull a hinged or sliding part off instead of opening it.</param>
    public bool BeginGrab(Transform by, bool takeOff = false)
    {
        bool opensInPlace = motion != Motion.Free && IsHome && !takeOff;
        if (!opensInPlace && IsBlocked()) { onBlocked?.Invoke(); return false; }

        hand = by;
        following = !opensInPlace;
        lastHand = by.position;
        travel = Openness * openAmount;
        grabPos = Quaternion.Inverse(by.rotation) * (transform.position - by.position);
        grabRot = Quaternion.Inverse(by.rotation) * transform.rotation;

        if (following && IsHome)
        {
            if (sitsOn != null) transform.SetParent(looseParent, true);     // off the pot, so it stays put when the pot moves
            IsHome = false;
            Openness = 0f;
            onRemoved?.Invoke();
        }
        return true;
    }

    public void EndGrab()
    {
        if (hand == null) return;
        hand = null;
        if (!following) return;
        if (onPlace != null && onPlace(this)) return;
        if (Vector3.Distance(transform.position, HomeWorldPosition) <= snapDistance) ReturnHome();
    }

    public Vector3 HomeWorldPosition =>
        homeParent != null ? homeParent.TransformPoint(homePos) : homePos;

    /// <summary>Put the part back where it belongs, closed. Returns false if something is in the way.</summary>
    public bool ReturnHome()
    {
        if (canReturn != null && !canReturn()) return false;
        bool wasAway = !IsHome;
        hand = null;
        if (sitsOn != null) transform.SetParent(homeParent, true);
        transform.localPosition = homePos;
        transform.localRotation = homeRot;
        IsHome = true;
        Openness = 0f;
        if (wasAway) onReturned?.Invoke();
        return true;
    }

    /// <summary>Open or close a Hinge / Slide part from code, 0..1.</summary>
    public void SetOpenness(float t)
    {
        if (motion == Motion.Free || !IsHome) return;
        Openness = Mathf.Clamp01(t);
        float v = Openness * openAmount;
        if (motion == Motion.Hinge)
            transform.localRotation = homeRot * Quaternion.AngleAxis(v, axis.normalized);
        else
            transform.localPosition = homePos + homeRot * (axis.normalized * v);
    }

    void LateUpdate()
    {
        if (hand == null) return;

        if (following)
        {
            transform.SetPositionAndRotation(hand.position + hand.rotation * grabPos, hand.rotation * grabRot);
            return;
        }

        // Add up the hand's movement since the last frame, so a hinge can turn past 180 degrees.
        Quaternion parentRot = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
        Vector3 worldAxis = parentRot * homeRot * axis.normalized;
        if (motion == Motion.Hinge)
        {
            Vector3 a = Vector3.ProjectOnPlane(lastHand - transform.position, worldAxis);
            Vector3 b = Vector3.ProjectOnPlane(hand.position - transform.position, worldAxis);
            if (a.sqrMagnitude > 1e-6f && b.sqrMagnitude > 1e-6f) travel += Vector3.SignedAngle(a, b, worldAxis);
        }
        else travel += Vector3.Dot(hand.position - lastHand, worldAxis);

        lastHand = hand.position;
        travel = Mathf.Clamp(travel, Mathf.Min(0f, openAmount), Mathf.Max(0f, openAmount));
        SetOpenness(openAmount == 0f ? 0f : travel / openAmount);
    }
}
