using UnityEngine;
using System.Collections.Generic;

public class IdleGlowController : MonoBehaviour
{
    public enum IdleMode { TrackedMovement, TouchIdle }

    [Header("Idle Settings")]
    public IdleMode idleMode = IdleMode.TrackedMovement;
    public float idleThreshold = 5f;
    public float glowIntensity = 2.5f;
    public Color glowColor = new Color(1f, 0.85f, 0.2f);
    public float pulseSpeed = 2f;

    [Header("Tracked Movement Mode")]
    public Transform trackedObject;

    [Header("Manual Glow Targets")]
    public List<Renderer> glowTargets = new List<Renderer>();

    [Header("Auto Add By Tag")]
    public bool addObjectsWithTag = false;
    public string targetTag = "wool";

    [Header("Auto Add By Layer")]
    public bool addObjectsOnSelectedLayer = false;
    public LayerMask targetLayers;

    private float _idleTimer = 0f;
    private bool _isGlowing = false;
    private bool _glowDisabled = false;
    private Vector3 _lastPos;

    private Dictionary<Renderer, Color> _originalEmissions =
        new Dictionary<Renderer, Color>();

    private static readonly List<IdleGlowController> _instances =
        new List<IdleGlowController>();

    void OnEnable()  { _instances.Add(this); }
    void OnDisable() { _instances.Remove(this); }

    void Start()
    {
        if (trackedObject == null)
            trackedObject = transform;

        // Add objects by tag
        if (addObjectsWithTag)
        {
            try
            {
                GameObject[] taggedObjects =
                    GameObject.FindGameObjectsWithTag(targetTag);

                foreach (GameObject obj in taggedObjects)
                {
                    Renderer[] renderers =
                        obj.GetComponentsInChildren<Renderer>(true);

                    foreach (Renderer r in renderers)
                    {
                        if (!glowTargets.Contains(r))
                            glowTargets.Add(r);
                    }
                }
            }
            catch
            {
                Debug.LogWarning(
                    $"Tag '{targetTag}' does not exist."
                );
            }
        }

        // Add objects by selected layers
        if (addObjectsOnSelectedLayer)
        {
            Renderer[] allRenderers =
                FindObjectsByType<Renderer>(FindObjectsSortMode.None);

            foreach (Renderer r in allRenderers)
            {
                if (((1 << r.gameObject.layer) & targetLayers.value) != 0)
                {
                    if (!glowTargets.Contains(r))
                        glowTargets.Add(r);
                }
            }
        }

        // Fallback to self if nothing assigned/found
        if (glowTargets.Count == 0)
        {
            Renderer r = GetComponent<Renderer>();

            if (r != null)
                glowTargets.Add(r);
        }

        foreach (Renderer r in glowTargets)
        {
            if (r != null)
                CacheEmission(r);
        }

        _lastPos = trackedObject.position;
    }

    void CacheEmission(Renderer r)
    {
        r.material = new Material(r.material);

        Color original = r.material.HasProperty("_EmissionColor")
            ? r.material.GetColor("_EmissionColor")
            : Color.black;

        _originalEmissions[r] = original;

        r.material.EnableKeyword("_EMISSION");
    }

    void Update()
    {
        if (_glowDisabled) return;

        if (idleMode == IdleMode.TouchIdle)
            UpdateTouchIdle();
        else
            UpdateTrackedMovement();
    }

    void UpdateTrackedMovement()
    {
        float moved = Vector3.Distance(
            trackedObject.position,
            _lastPos
        );

        if (moved > 0.02f)
        {
            _idleTimer = 0f;
            _lastPos = trackedObject.position;

            if (_isGlowing)
                StopGlow();
        }
        else
        {
            _idleTimer += Time.deltaTime;

            if (_idleTimer >= idleThreshold && !_isGlowing)
                _isGlowing = true;
        }

        if (_isGlowing)
            PulseGlow();
    }

    void UpdateTouchIdle()
    {
        _idleTimer += Time.deltaTime;

        if (_idleTimer >= idleThreshold && !_isGlowing)
            _isGlowing = true;

        if (_isGlowing)
            PulseGlow();
    }

    /// Tools (cutter, stick) call this when they contact a wool target.
    /// Resets the shared idle timer and stops all targets from glowing
    /// until idleThreshold passes with no further contact.
    public void NotifyTouch(GameObject obj)
    {
        if (idleMode != IdleMode.TouchIdle) return;

        _idleTimer = 0f;

        if (_isGlowing)
            StopGlow();
    }

    /// Static convenience so call sites don't need a direct reference.
    public static void NotifyTouched(GameObject obj)
    {
        for (int i = 0; i < _instances.Count; i++)
            _instances[i].NotifyTouch(obj);
    }

    /// Permanently stop this controller glowing and reset emission to its original (task done).
    public void DisableGlow()
    {
        _glowDisabled = true;
        StopGlow();
    }

    /// Static: permanently stop every active controller from glowing (e.g. all wool beaten).
    public static void StopAllGlowing()
    {
        for (int i = 0; i < _instances.Count; i++)
            _instances[i].DisableGlow();
    }

    void StopGlow()
    {
        _isGlowing = false;

        foreach (Renderer r in glowTargets)
        {
            if (r != null && _originalEmissions.ContainsKey(r))
            {
                r.material.SetColor(
                    "_EmissionColor",
                    _originalEmissions[r]
                );
            }
        }
    }

    void PulseGlow()
    {
        float pulse =
            (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        Color emission =
            glowColor * (glowIntensity * pulse);

        foreach (Renderer r in glowTargets)
        {
            if (r != null)
                r.material.SetColor(
                    "_EmissionColor",
                    emission
                );
        }
    }
}
