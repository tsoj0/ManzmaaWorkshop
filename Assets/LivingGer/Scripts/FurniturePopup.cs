using TMPro;
using UnityEngine;

/// <summary>
/// The shared world-space info pop-up for living-ger furniture. FurniturePointer moves it to the
/// clicked piece's anchor; every frame it turns around Y only to face the head. It has no buttons
/// and no GraphicRaycaster, so it never takes the trigger away from OVRInputModule.
/// </summary>
public class FurniturePopup : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [Tooltip("The head to face (CenterEyeAnchor). Found from the OVRCameraRig if left empty.")]
    [SerializeField] private Transform head;

    public FurnitureInfo Current { get; private set; }

    public Transform Head { get => head; set => head = value; }

    private void Awake()
    {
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
        transform.position = info.AnchorPosition;
        FaceHead();
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        Current = null;
        gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (Current != null) transform.position = Current.AnchorPosition;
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
