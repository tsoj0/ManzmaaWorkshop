using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One per scene. Same pattern as BookInteraction: each frame a Physics.Raycast from each controller
/// anchor against the Furniture layer. The hovered piece (or ger door) glows through a
/// MaterialPropertyBlock on _EmissionColor (shared materials are never instanced).
/// Index trigger on a furniture piece shows its info pop-up; the same piece again, or empty space,
/// hides it. Index trigger on a ger door (GerDoor) opens or closes it.
/// </summary>
public class FurniturePointer : MonoBehaviour
{
    [Header("Controller anchors (OVR camera rig)")]
    [SerializeField] private Transform rightAnchor;
    [SerializeField] private Transform leftAnchor;
    [SerializeField] private Transform head;

    [Header("Ray")]
    [SerializeField] private float rayDistance = 5f;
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
        Component right = Cast(rightAnchor);
        Component left = Cast(leftAnchor);

        _hoveredNow.Clear();
        if (right != null) _hoveredNow.Add(right);
        if (left != null) _hoveredNow.Add(left);
        UpdateGlow();

        if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch)) Click(right);
        if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch)) Click(left);
    }

    /// <summary>The GerDoor or FurnitureInfo the anchor points at, or null.</summary>
    private Component Cast(Transform anchor)
    {
        if (anchor == null) return null;
        if (!Physics.Raycast(anchor.position, anchor.forward, out RaycastHit hit, rayDistance,
                             furnitureLayer, QueryTriggerInteraction.Ignore))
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
