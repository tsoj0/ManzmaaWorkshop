using System.Collections;
using UnityEngine;

public class WoolCutter : MonoBehaviour
{
    [Header("Settings")]
    public float woolMass = 3f;
    public float woolDrag = 1f;
    public GameObject woolParticlePrefab;
    public LayerMask woolLayer;

    [Header("Audio")]
    [SerializeField] private AudioClip cutterToneClip;
    [SerializeField, Range(0f, 1f)] private float cutterToneVolume = 1f;
    [SerializeField] private AudioSource cutterAudioSource;

    [Header("Haptics (right hand only)")]
    [SerializeField, Range(0f, 1f)] private float hapticFrequency = 1f;
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.7f;
    [SerializeField] private float hapticDuration = 0.15f;
    private const OVRInput.Controller HapticController = OVRInput.Controller.RTouch;

    private void Awake()
    {
        if (cutterAudioSource == null) cutterAudioSource = GetComponent<AudioSource>();
        if (cutterAudioSource == null)
        {
            cutterAudioSource = gameObject.AddComponent<AudioSource>();
            cutterAudioSource.playOnAwake = false;
            cutterAudioSource.spatialBlend = 1f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (((1 << other.gameObject.layer) & woolLayer) != 0)
        {
            IdleGlowController.NotifyTouched(other.gameObject);
            PlayCutterFeedback();
            CutWool(other.gameObject);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (((1 << other.gameObject.layer) & woolLayer) != 0)
            IdleGlowController.NotifyTouched(other.gameObject);
    }

    void CutWool(GameObject wool)
    {
        // Skip if already cut (parent is null = already detached)
        if (wool.transform.parent == null) return;

        // Notify tracker BEFORE detaching so the sheep hierarchy is still intact
        var tracker = FindAnyObjectByType<WoolTracker>();

        wool.transform.SetParent(null);

        Rigidbody rb = wool.GetComponent<Rigidbody>();
        if (rb == null) rb = wool.AddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.mass = woolMass;
        rb.linearDamping = woolDrag;

        // Let the freshly-cut piece report when it settles (drives the Manzmaa wool-landing
        // count). Settling is detected from the Rigidbody coming to rest, never from collisions.
        if (wool.GetComponent<WoolPiece>() == null)
            wool.AddComponent<WoolPiece>();

        if (woolParticlePrefab != null)
            Instantiate(woolParticlePrefab, wool.transform.position, Quaternion.identity);

        tracker?.OnWoolCut(wool);
    }

    private void PlayCutterFeedback()
    {
        // Vibration first: a missing or broken sound must never stop it.
        StartCoroutine(PulseHaptics());

        if (cutterAudioSource != null && cutterToneClip != null)
            cutterAudioSource.PlayOneShot(cutterToneClip, cutterToneVolume);
    }

    private IEnumerator PulseHaptics()
    {
        OVRInput.SetControllerVibration(hapticFrequency, hapticAmplitude, HapticController);
        yield return new WaitForSeconds(hapticDuration);
        OVRInput.SetControllerVibration(0f, 0f, HapticController);
    }
}
