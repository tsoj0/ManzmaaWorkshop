using UnityEngine;
using Oculus.Interaction;

public class SheepGroundSnap : MonoBehaviour
{
    [SerializeField] private Grabbable _grabbable;
    private Rigidbody _rb;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        // Fall back to a Grabbable on this GameObject if one wasn't wired up in the Inspector.
        if (_grabbable == null)
            _grabbable = GetComponent<Grabbable>();

        if (_grabbable != null)
            _grabbable.WhenPointerEventRaised += OnPointerEvent;
        else
            Debug.LogWarning("SheepGroundSnap: no Grabbable found; pointer snapping disabled.", this);
    }

    void OnDestroy()
    {
        if (_grabbable != null)
            _grabbable.WhenPointerEventRaised -= OnPointerEvent;
    }

    void OnPointerEvent(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Unselect)
        {
            // Zero out velocity so it doesn't fly off
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }
}