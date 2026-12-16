using TMPro;
using UnityEngine;

/// <summary>
/// The shared world-space info pop-up for every tappable object (FurnitureInfo). FurniturePointer
/// shows it for the tapped object; its bottom edge rests on the object's anchor so it floats on top
/// of it. Every frame it turns around Y only to face the head and grows with distance, so a far
/// prop's text stays as readable as a near one's. It has no buttons and no GraphicRaycaster, so it
/// never takes the trigger away from OVRInputModule.
/// </summary>
public class FurniturePopup : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [Tooltip("The head to face (CenterEyeAnchor). Found from the OVRCameraRig if left empty.")]
    [SerializeField] private Transform head;

    [Header("Size")]
    [Tooltip("Up to this distance (m) the pop-up keeps its prefab size.")]
    [SerializeField] private float nearDistance = 1.5f;
    [Tooltip("Never grow past this many times the prefab size.")]
    [SerializeField] private float maxScaleFactor = 8f;

    public FurnitureInfo Current { get; private set; }

    public Transform Head { get => head; set => head = value; }

    private Vector3 _baseScale;
    private RectTransform _rect;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _rect = transform as RectTransform;
        if (head == null)
        {
            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null) head = rig.centerEyeAnchor;
        }
    }

    public void Show(FurnitureInfo info)
    {
        if (info == null) { Hide(); return; }
        Current = info;
        if (titleText != null) titleText.text = info.title;
        if (bodyText != null) bodyText.text = info.body;
        gameObject.SetActive(true);
        Place();
    }

    public void Hide()
    {
        Current = null;
        gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (Current == null) return;
        Place();
    }

    private void Place()
    {
        Vector3 anchor = Current.AnchorPosition;

        float scale = 1f;
        if (head != null)
            scale = Mathf.Clamp(Vector3.Distance(head.position, anchor) / nearDistance, 1f, maxScaleFactor);
        transform.localScale = _baseScale * scale;

        // Lift by the part of the panel below its pivot, so the bottom edge sits on the anchor.
        float below = 0.5f;
        float height = 0.28f;
        if (_rect != null)
        {
            below = _rect.pivot.y;
            height = _rect.rect.height * _baseScale.y;
        }
        transform.position = anchor + Vector3.up * (height * scale * below);
        FaceHead();
    }

    // A uGUI canvas reads correctly when viewed along its +Z, so point +Z away from the head (Y only).
    private void FaceHead()
    {
        if (head == null) return;
        Vector3 away = transform.position - head.position;
        away.y = 0f;
        if (away.sqrMagnitude < 1e-6f) return;
        transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
    }
}
