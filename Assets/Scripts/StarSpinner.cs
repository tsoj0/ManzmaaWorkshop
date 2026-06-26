using UnityEngine;

/// <summary>
/// Drives a celebration star through its whole life: it pops in above the finished target, holds a
/// beat, then shrinks and flies into a head-locked row in front of the centre-eye anchor where it
/// stays — spinning — as the n-th collected star. <see cref="CelebrationStar"/> hands it its slot.
/// </summary>
public class StarSpinner : MonoBehaviour
{
    private enum Phase { Pop, Hold, Fly, Rest }

    private float _spinSpeed = 540f;
    private Vector3 _spinAxis = Vector3.up;

    private Phase _phase;
    private float _t;

    private Vector3 _popWorldPos;
    private float _popDur, _holdDur, _flyDur;

    private Transform _anchor;       // centre-eye anchor the star ends up parented to
    private Vector3 _slotLocal;      // resting local position in the head-locked row

    private Vector3 _baseScale;      // the model's authored scale
    private float _bigMul, _smallMul;

    private Vector3 _flyFromLocal;
    private Vector3 _flyFromScale;

    /// <summary>Start the pop-hold-fly-rest sequence. Call right after instantiation.</summary>
    public void Begin(Vector3 popWorldPos, Transform anchor, Vector3 slotLocal,
                      float bigMul, float smallMul, float spinSpeed, Vector3 spinAxis,
                      float popDur, float holdDur, float flyDur)
    {
        _popWorldPos = popWorldPos;
        _anchor = anchor;
        _slotLocal = slotLocal;
        _bigMul = bigMul;
        _smallMul = smallMul;
        _spinSpeed = spinSpeed;
        _spinAxis = spinAxis.sqrMagnitude < 1e-4f ? Vector3.up : spinAxis.normalized;
        _popDur = Mathf.Max(0.0001f, popDur);
        _holdDur = Mathf.Max(0f, holdDur);
        _flyDur = Mathf.Max(0.0001f, flyDur);

        _baseScale = transform.localScale;
        transform.position = _popWorldPos;
        transform.localScale = Vector3.zero;
        _phase = Phase.Pop;
        _t = 0f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        transform.Rotate(_spinAxis * (_spinSpeed * dt), Space.Self);

        switch (_phase)
        {
            case Phase.Pop:
                _t += dt;
                float p = Mathf.Clamp01(_t / _popDur);
                transform.localScale = _baseScale * (_bigMul * EaseOutBack(p));
                if (p >= 1f) { _t = 0f; _phase = Phase.Hold; }
                break;

            case Phase.Hold:
                _t += dt;
                if (_t >= _holdDur) BeginFly();
                break;

            case Phase.Fly:
                _t += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / _flyDur));
                transform.localPosition = Vector3.Lerp(_flyFromLocal, _slotLocal, u);
                transform.localScale = Vector3.Lerp(_flyFromScale, _baseScale * _smallMul, u);
                if (u >= 1f) { _phase = Phase.Rest; }
                break;

            case Phase.Rest:
                // Stay put in the head-locked row (parent keeps it in front of the eyes).
                transform.localPosition = _slotLocal;
                transform.localScale = _baseScale * _smallMul;
                break;
        }
    }

    private void BeginFly()
    {
        if (_anchor != null)
        {
            transform.SetParent(_anchor, true); // keep world pose, then animate in local space
            _flyFromLocal = transform.localPosition;
            _flyFromScale = transform.localScale;
            _t = 0f;
            _phase = Phase.Fly;
        }
        else
        {
            // No head anchor to fly to — just settle where it popped.
            _phase = Phase.Rest;
            _slotLocal = transform.localPosition;
        }
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float xm = x - 1f;
        return 1f + c3 * xm * xm * xm + c1 * xm * xm;
    }
}
