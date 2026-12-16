using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One per scene. Same pattern as BookInteraction: each frame a Physics.Raycast from each controller
/// anchor against the Furniture layer. The hovered piece (or ger door) glows through a
/// MaterialPropertyBlock on _EmissionColor (shared materials are never instanced).
/// Index trigger (or an index pinch with hand tracking, aimed from the hand's pointer pose) on a
/// tappable object (FurnitureInfo: ger furniture and outdoor camp props) shows its info pop-up on top
/// of it; the same object again, or empty space, hides it. The same press on a ger door (GerDoor)
/// opens or closes it.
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

    /// <summary>The GerDoor or FurnitureInfo the ray points at, or null.</summary>
    private Component Cast(Vector3 origin, Vector3 direction)
    {
        if (!Physics.Raycast(origin, direction, out RaycastHit hit, rayDistance,
                             furnitureLayer, QueryTriggerInteraction.Collide))
            return null;
        var door = hit.collider.GetComponentInParent<GerDoor>();
        if (door != null) return door;
        return hit.collider.GetComponentInParent<FurnitureInfo>();
    }

    private void Click(Component hit)
    {
        if (hit is GerDoor door)
        {
            door.Toggle();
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
