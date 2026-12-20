using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A 3D felt button on a modelled panel (Panel_Start, Panel_Video). It needs a collider; FeltButtonPointer
/// aims at it with the controller ray (trigger) or the hand ray (pinch) and calls Press().
/// The button's mesh pops up slightly while aimed at and sinks into the panel when pressed.
/// The panel models face their local -Z, so "into the panel" is local +Z.
/// </summary>
[DisallowMultipleComponent]
public class FeltButton : MonoBehaviour
{
    [Tooltip("Called when the button is pressed.")]
    public UnityEvent onPressed = new UnityEvent();

    [Tooltip("How far (local units of the panel model, i.e. meters before panel scaling) the button sinks when pressed.")]
    [SerializeField] private float pressDepth = 0.014f;
    [Tooltip("Scale while aimed at.")]
    [SerializeField] private float hoverScale = 1.06f;
    [Tooltip("Seconds before the button can be pressed again (stops double presses).")]
    [SerializeField] private float cooldown = 0.5f;

    [Header("Audio (optional)")]
    [SerializeField] private AudioClip clickClip;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 0.7f;

    public bool Interactable { get; set; } = true;

    private Vector3 _restPos;
    private Vector3 _restScale;
    private bool _hovered;
    private float _pressT = 1f;      // 0..1 through the press animation; 1 = idle
    private float _lastPress = -99f;
    private bool _captured;

    private void Awake() => Capture();

    private void OnEnable()
    {
        if (!_captured) Capture();
        _hovered = false;
        _pressT = 1f;
        transform.localPosition = _restPos;
        transform.localScale = _restScale;
    }

    private void Capture()
    {
        _restPos = transform.localPosition;
        _restScale = transform.localScale;
        _captured = true;
    }

    public void SetHovered(bool hovered) => _hovered = hovered;

    /// <summary>True while a pointer rests on this button.</summary>
    public bool IsHovered => _hovered;

    /// <summary>Press the button (fires onPressed unless still cooling down).</summary>
    public bool Press()
    {
        if (!Interactable || !isActiveAndEnabled) return false;
        if (Time.unscaledTime - _lastPress < cooldown) return false;
        _lastPress = Time.unscaledTime;
        _pressT = 0f;

        if (clickClip != null)
        {
            Vector3 at = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(clickClip, at, clickVolume);
        }

        Debug.Log($"[FeltButton] {name} pressed");
        onPressed.Invoke();
        return true;
    }

    private void Update()
    {
        // Press: sink in quickly, then come back out.
        if (_pressT < 1f) _pressT = Mathf.Min(1f, _pressT + Time.unscaledDeltaTime / 0.25f);
        float sink = _pressT < 1f ? Mathf.Sin(_pressT * Mathf.PI) : 0f;

        float targetScale = _hovered && Interactable ? hoverScale : 1f;
        Vector3 scale = Vector3.Lerp(transform.localScale, _restScale * targetScale, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));

        transform.localScale = scale;
        transform.localPosition = _restPos + Vector3.forward * (pressDepth * sink);
    }
}
