using UnityEngine;

/// <summary>
/// Fades a head-locked HUD's opacity based on user activity.
/// Idle (no input)        -> fullAlpha   (default 100%)
/// Doing an action (input)-> activeAlpha (default 60%)
/// "Action" = any OVR controller input: buttons, triggers, grips or thumbsticks.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class HudOpacityController : MonoBehaviour
{
    [Header("Opacity")]
    [SerializeField, Range(0f, 1f)] private float fullAlpha = 1.0f;   // when idle
    [SerializeField, Range(0f, 1f)] private float activeAlpha = 0.6f; // while doing an action

    [Header("Timing")]
    [Tooltip("Seconds of no input before fading back to full opacity.")]
    [SerializeField] private float idleDelay = 0.4f;
    [Tooltip("How fast the opacity blends between states.")]
    [SerializeField] private float fadeSpeed = 6f;

    [Header("Input thresholds")]
    [SerializeField, Range(0f, 1f)] private float triggerThreshold = 0.15f;
    [SerializeField, Range(0f, 1f)] private float thumbstickThreshold = 0.2f;

    private CanvasGroup _group;
    private float _lastActionTime = -999f;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.alpha = fullAlpha;
    }

    private void Update()
    {
        if (HasAction())
            _lastActionTime = Time.unscaledTime;

        bool active = (Time.unscaledTime - _lastActionTime) < idleDelay;
        float target = active ? activeAlpha : fullAlpha;

        _group.alpha = Mathf.MoveTowards(
            _group.alpha, target, fadeSpeed * Time.unscaledDeltaTime);
    }

    private bool HasAction()
    {
        // Any button on either controller.
        if (OVRInput.Get(OVRInput.Button.Any)) return true;

        // Triggers and grips.
        if (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger) > triggerThreshold) return true;
        if (OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > triggerThreshold) return true;
        if (OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger) > triggerThreshold) return true;
        if (OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger) > triggerThreshold) return true;

        // Thumbsticks.
        if (OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick).sqrMagnitude
            > thumbstickThreshold * thumbstickThreshold) return true;
        if (OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).sqrMagnitude
            > thumbstickThreshold * thumbstickThreshold) return true;

        return false;
    }
}
