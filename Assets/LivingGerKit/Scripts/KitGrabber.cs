using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Grabs KitParts with the Quest controllers. Sits on each hand anchor (the setup menu adds it).
/// Grip = pick up a part, or open a door / drawer. Grip while holding the trigger = take a door or drawer off.
/// Uses Unity's built-in XR input, so it needs no extra package.
/// </summary>
public class KitGrabber : MonoBehaviour
{
    [Tooltip("LeftHand or RightHand.")]
    public XRNode hand = XRNode.RightHand;
    [Tooltip("Reach around the hand, meters.")]
    public float nearRadius = 0.08f;
    [Tooltip("How far the pointing ray reaches when nothing is close to the hand. 0 = off.")]
    public float rayLength = 4f;
    public LayerMask partLayers = ~0;

    readonly Collider[] hits = new Collider[64];
    KitPart held;
    bool wasGripping;

    void Update()
    {
        var device = InputDevices.GetDeviceAtXRNode(hand);
        device.TryGetFeatureValue(CommonUsages.gripButton, out bool grip);
        device.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger);

        if (grip && !wasGripping && held == null)
        {
            var p = Find();
            if (p != null && !p.IsHeld && p.BeginGrab(transform, trigger)) held = p;
        }
        else if (!grip) Release();
        wasGripping = grip;
    }

    void OnDisable() => Release();

    void Release()
    {
        if (held == null) return;
        held.EndGrab();
        held = null;
    }

    KitPart Find()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position, nearRadius, hits, partLayers, QueryTriggerInteraction.Ignore);
        KitPart best = null;
        float bestSize = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var p = hits[i].GetComponentInParent<KitPart>();
            float size = hits[i].bounds.size.sqrMagnitude;      // the smallest part in reach wins
            if (p != null && size < bestSize) { best = p; bestSize = size; }
        }
        if (best != null || rayLength <= 0f) return best;
        return Physics.Raycast(transform.position, transform.forward, out var hit, rayLength, partLayers, QueryTriggerInteraction.Ignore)
            ? hit.collider.GetComponentInParent<KitPart>() : null;
    }
}
