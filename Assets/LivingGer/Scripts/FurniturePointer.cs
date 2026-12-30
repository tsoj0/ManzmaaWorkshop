using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One per scene. Same pattern as BookInteraction: each frame a Physics.Raycast from each controller
/// anchor against the Furniture layer. The hovered piece (or ger door) glows through a
/// MaterialPropertyBlock on _EmissionColor (shared materials are never instanced).
/// Index trigger (or an index pinch with hand tracking, aimed from the hand's pointer pose) on a
/// tappable object (FurnitureInfo: ger furniture and outdoor camp props) shows its info pop-up on top
/// of it; the same object again, or empty space, hides it. The same press on a door (GerDoor: the ger's,
/// the outhouse's, the stove's) opens or closes it, and on the stove's lid (KitchenItem) takes it off.
/// </summary>
public class FurniturePointer : MonoBehaviour
{
    [Header("Controller anchors (OVR camera rig)")]
    [SerializeField] private Transform rightAnchor;
    [SerializeField] private Transform leftAnchor;
    [SerializeField] private Transform head;

    [Header("Ray")]
    [SerializeField] private float rayDistance = 40f;
    [SerializeField] private LayerMask furnitureLayer;

    [Header("Hover glow")]
    [SerializeField] private Color glowColor = new Color(1f, 0.8f, 0.4f, 1f);
    [SerializeField] private float glowIntensity = 0.6f;

    [Header("Pop-up")]
    [Tooltip("The FurniturePopup prefab (instantiated once) or a scene instance.")]
    [SerializeField] private FurniturePopup popup;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private readonly HashSet<Component> _glowing = new HashSet<Component>();
    private readonly HashSet<Component> _hoveredNow = new HashSet<Component>();
    private MaterialPropertyBlock _block;
    private OVRHand _leftHand, _rightHand;
    private readonly RaycastHit[] _hits = new RaycastHit[16];
    private bool _leftWasPinching, _rightWasPinching;

    private void Start()
    {
        _block = new MaterialPropertyBlock();

        var rig = FindAnyObjectByType<OVRCameraRig>();
        if (rig != null)
        {
            if (rightAnchor == null) rightAnchor = rig.rightControllerAnchor;
            if (leftAnchor == null) leftAnchor = rig.leftControllerAnchor;
            if (head == null) head = rig.centerEyeAnchor;
        }
        if (furnitureLayer.value == 0) furnitureLayer = LayerMask.GetMask("Furniture");

        foreach (var h in FindObjectsByType<OVRHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var which = h.GetHand();
            if (which == OVRPlugin.Hand.HandLeft && _leftHand == null) _leftHand = h;
            if (which == OVRPlugin.Hand.HandRight && _rightHand == null) _rightHand = h;
        }

        if (popup != null && !popup.gameObject.scene.IsValid())   // a prefab asset: make the one instance
            popup = Instantiate(popup);
        if (popup != null)
        {
            popup.Head = head;
            popup.Hide();
        }
    }

    private void Update()
    {
        Component right = Side(rightAnchor, _rightHand, OVRInput.Controller.RTouch, ref _rightWasPinching, out bool rightPress);
        Component left = Side(leftAnchor, _leftHand, OVRInput.Controller.LTouch, ref _leftWasPinching, out bool leftPress);

        _hoveredNow.Clear();
        if (right != null) _hoveredNow.Add(right);
        if (left != null) _hoveredNow.Add(left);
        UpdateGlow();

        if (rightPress) Click(right);
        if (leftPress) Click(left);
    }

    /// <summary>
    /// One hand: the ray comes from the hand's pointer pose while it is tracked without a controller,
    /// otherwise from the controller anchor. Press is the index pinch or the index trigger.
    /// </summary>
    private Component Side(Transform anchor, OVRHand hand, OVRInput.Controller controller,
                           ref bool wasPinching, out bool press)
    {
        bool useHand = hand != null && hand.IsTracked && hand.IsPointerPoseValid
                       && !OVRInput.IsControllerConnected(controller);
        if (useHand)
        {
            var pose = hand.PointerPose;
            bool pinching = hand.GetFingerIsPinching(OVRHand.HandFinger.Index);
            press = pinching && !wasPinching;
            wasPinching = pinching;
            return Cast(pose.position, pose.forward);
        }

        wasPinching = false;
        press = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, controller);
        if (anchor == null || !anchor.gameObject.activeInHierarchy) return null;
        return Cast(anchor.position, anchor.forward);
    }

    /// <summary>
    /// The door, lid or FurnitureInfo the ray points at, or null. A door or lid wins over the info box of
    /// the object it belongs to (the outhouse's tap box surrounds its door), unless something solid is
    /// in front of it.
    /// </summary>
    private Component Cast(Vector3 origin, Vector3 direction)
    {
        // The things to grab while cooking have their own layer.
        int layers = furnitureLayer | (MilkTeaSequence.IsCooking ? 1 << KitchenItem.GrabLayer : 0);
        // From just behind the hand, so a door that the controller touches can be tapped too.
        int n = Physics.RaycastNonAlloc(origin - direction * 0.1f, direction, _hits, rayDistance, layers,
                                        QueryTriggerInteraction.Collide);
        Component tap = null; float tapDist = float.MaxValue;
        FurnitureInfo info = null; float infoDist = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            Component t = Tappable(h.collider);
            if (t != null)
            {
                if (h.distance < tapDist) { tapDist = h.distance; tap = t; }
                continue;
            }
            var fi = h.collider.GetComponentInParent<FurnitureInfo>();
            if (fi != null && fi.enabled && !MilkTeaSequence.IsCooking && h.distance < infoDist) { infoDist = h.distance; info = fi; }
        }
        for (int i = 0; i < n && tap != null; i++)
        {
            Collider c = _hits[i].collider;
            if (_hits[i].distance >= tapDist || c.isTrigger || c.gameObject.layer == KitchenItem.GrabLayer || Tappable(c) != null) continue;
            if (c is BoxCollider && tap.transform.IsChildOf(c.transform)) continue;   // the rough box round the stove itself
            tap = null;
        }
        return tap != null ? tap : info;
    }

    /// <summary>The door or lid that a tap on this collider opens now, or null.</summary>
    private static Component Tappable(Collider c)
    {
        var door = c.GetComponentInParent<GerDoor>();
        if (door != null) return door.Locked ? null : door;
        var item = c.GetComponentInParent<KitchenItem>();
        return item != null && item.CanTap ? item : null;
    }

    private void Click(Component hit)
    {
        if (KitchenItem.AnyHeld) return;   // cooking: a pinch holds something, it doesn't tap

        if (hit is GerDoor door)
        {
            door.Toggle();
            return;
        }
        if (hit is KitchenItem item)
        {
            item.Tap();
            return;
        }

        if (popup == null) return;
        var info = hit as FurnitureInfo;
        if (info == null || info == popup.Current) popup.Hide();
        else popup.Show(info);
    }

    private void UpdateGlow()
    {
        foreach (var c in _hoveredNow)
            if (_glowing.Add(c)) SetGlow(c, glowColor * glowIntensity);

        _glowing.RemoveWhere(c =>
        {
            if (c == null) return true;
            if (_hoveredNow.Contains(c)) return false;
            SetGlow(c, Color.black);
            return true;
        });
    }

    private void SetGlow(Component c, Color emission)
    {
        foreach (var r in c.GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(_block);
            _block.SetColor(EmissionId, emission);
            r.SetPropertyBlock(_block);
        }
    }

    private void OnDisable()
    {
        if (_block == null) return;
        foreach (var c in _glowing)
            if (c != null) SetGlow(c, Color.black);
        _glowing.Clear();
    }
}
