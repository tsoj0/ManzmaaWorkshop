using System.Collections;
using System.Reflection;
using UnityEngine;

/// Marker + settle-detection for every sheared wool patch.
public class WoolPiece : MonoBehaviour
{
    public enum WoolState { Falling, Settling, Settled }

    public WoolState CurrentState { get; private set; } = WoolState.Falling;
    public Rigidbody Rb           { get; private set; }

    [SerializeField] private float settleTime    = 0.5f;
    [SerializeField] private float settleSpeedSq = 0.05f * 0.05f;

    private float _settledTimer;

    private static FieldInfo _selectingPointsField;

    void Awake()
    {
        Rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        if (Rb == null || Rb.isKinematic) { _settledTimer = 0f; return; }

        if (Rb.velocity.sqrMagnitude < settleSpeedSq)
        {
            _settledTimer += Time.fixedDeltaTime;
            CurrentState   = WoolState.Settling;
            if (_settledTimer >= settleTime)
                CurrentState = WoolState.Settled;
        }
        else
        {
            _settledTimer = 0f;
            CurrentState  = WoolState.Falling;
        }
    }

    public void SetState(WoolState s) => CurrentState = s;

    /// True while this piece is actively held by a hand / controller.
    public bool IsGrabbed()
    {
        var grab = GetComponent("Grabbable") as MonoBehaviour;
        if (grab == null) return Rb != null && Rb.isKinematic;

        if (_selectingPointsField == null)
            _selectingPointsField = grab.GetType().GetField(
                "_selectingPoints", BindingFlags.Instance | BindingFlags.NonPublic);

        var list = _selectingPointsField?.GetValue(grab) as System.Collections.IList;
        return list != null && list.Count > 0;
    }
}
