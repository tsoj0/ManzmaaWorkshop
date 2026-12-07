using UnityEngine;

public class BookFollowCamera : MonoBehaviour
{
    [SerializeField] Transform centerEye;

    [Header("Offsets (relative to the eye)")]
    [Tooltip("Position while the book is opened (a middle page is showing).")]
    [SerializeField] Vector3 offset = new Vector3(0f, -0.3f, 0.5f);
    [Tooltip("Position while the book is closed: first page not turned yet, or last page turned.")]
    [SerializeField] Vector3 closedOffset = new Vector3(0f, -0.3f, 0.65f);

    [Tooltip("Rotation offset (euler) while the book is opened.")]
    [SerializeField] Vector3 rotationOffset = new Vector3(0f, 0f, 0f);
    [Tooltip("Rotation offset (euler) while the book is closed: first page not turned yet, or last page turned.")]
    [SerializeField] Vector3 closedRotationOffset = new Vector3(0f, -0.5f, 0f);

    [SerializeField] float positionSpeed = 5f;
    [SerializeField] float rotationSpeed = 5f;

    private Book book;

    void Awake()
    {
        book = GetComponent<Book>();
    }

    // The offset that matches the book's current state (opened vs cover/end).
    private Vector3 CurrentOffset
    {
        get
        {
            if (book == null) return offset;
            return book.IsOpened ? offset : closedOffset;
        }
    }

    // The rotation offset that matches the book's current state (opened vs cover/end).
    private Vector3 CurrentRotationOffset
    {
        get
        {
            if (book == null) return rotationOffset;
            return book.IsOpened ? rotationOffset : closedRotationOffset;
        }
    }
public Vector3 GetOffset()
{
    return CurrentOffset;
}
    void LateUpdate()
    {
        Vector3 targetPos = centerEye.position + centerEye.TransformDirection(CurrentOffset);
        transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * positionSpeed);

        Quaternion targetRot = Quaternion.LookRotation(transform.position - centerEye.position) 
                               * Quaternion.Euler(CurrentRotationOffset);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationSpeed);
    }
}
