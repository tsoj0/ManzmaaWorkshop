using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Slowly pulses a UI Graphic's alpha to cue the user to act.
/// Starts idle (solid). Call Begin() to start blinking; resets when re-enabled.
/// </summary>
[RequireComponent(typeof(Graphic))]
public class BlinkCue : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float minAlpha = 0.25f;
    [SerializeField, Range(0f, 1f)] private float maxAlpha = 1f;
    [Tooltip("Blink cycles per second (lower = slower).")]
    [SerializeField] private float speed = 0.8f;

    private Graphic _graphic;
    private bool _blinking;
    private float _baseAlpha = 1f;

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        _baseAlpha = _graphic.color.a;
    }

    private void OnEnable()
    {
        _blinking = false;
        SetAlpha(_baseAlpha);
    }

    /// <summary>Start the slow blink (e.g. once the step becomes actionable).</summary>
    public void Begin()
    {
        _blinking = true;
    }

    private void Update()
    {
        if (!_blinking) return;
        float t = (Mathf.Sin(Time.unscaledTime * speed * Mathf.PI * 2f) + 1f) * 0.5f;
        SetAlpha(Mathf.Lerp(minAlpha, maxAlpha, t));
    }

    private void SetAlpha(float a)
    {
        if (_graphic == null) return;
        var c = _graphic.color;
        c.a = a;
        _graphic.color = c;
    }
}
