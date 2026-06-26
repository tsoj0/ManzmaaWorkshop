using UnityEngine;

/// <summary>
/// Holds the star model and, each time a progress bar completes, pops a spinning star above the
/// finished object that then shrinks and flies into a head-locked row in front of the centre-eye
/// anchor. Stars stack evenly left-to-right in the order they're collected (1, 2, 3, 4 …).
///
/// Singleton — put this on the managers GameObject (the one with PhaseManager), drag
/// Assets/Models/Star.fbx into <see cref="starPrefab"/>, and (optionally) assign the CenterEyeAnchor.
/// </summary>
public class CelebrationStar : MonoBehaviour
{
    public static CelebrationStar Instance { get; private set; }

    [Header("Star model")]
    [Tooltip("The star model spawned on completion (Assets/Models/Star.fbx).")]
    [SerializeField] private GameObject starPrefab;

    [Header("Head-locked row")]
    [Tooltip("CenterEyeAnchor the collected stars parent to. Auto-uses Camera.main if left empty.")]
    [SerializeField] private Transform centerEyeAnchor;
    [Tooltip("Local position (relative to the eye) of the FIRST star in the row: x right, y up, z forward.")]
    [SerializeField] private Vector3 rowBaseLocalPos = new Vector3(-0.22f, -0.18f, 0.55f);
    [Tooltip("Local offset added per star — keep it on X for a horizontal row.")]
    [SerializeField] private Vector3 rowStepLocalPos = new Vector3(0.13f, 0f, 0f);

    [Header("Scale (multiplies the model's authored size)")]
    [Tooltip("Size of the celebratory pop above the finished object.")]
    [SerializeField] private float bigStarScale = 1f;
    [Tooltip("Size once collected into the head-locked row (smaller).")]
    [SerializeField] private float hudStarScale = 0.3f;

    [Header("Spin")]
    [SerializeField] private float spinSpeed = 540f;       // degrees / second
    [SerializeField] private Vector3 spinAxis = Vector3.up;

    [Header("Timing (seconds)")]
    [SerializeField] private float popInDuration = 0.3f;
    [SerializeField] private float holdDuration = 0.45f;
    [SerializeField] private float flyDuration = 0.7f;

    private int _collected;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Pop a spinning star at <paramref name="worldPos"/> that flies into the next slot of
    /// the head-locked row.</summary>
    public GameObject SpawnAt(Vector3 worldPos)
    {
        if (starPrefab == null)
        {
            Debug.LogWarning("CelebrationStar: no starPrefab assigned — nothing to spawn.");
            return null;
        }

        Transform anchor = EyeAnchor();
        Vector3 slotLocal = rowBaseLocalPos + rowStepLocalPos * _collected;

        GameObject go = Instantiate(starPrefab, worldPos, Quaternion.identity);
        StarSpinner star = go.GetComponent<StarSpinner>();
        if (star == null) star = go.AddComponent<StarSpinner>();
        star.Begin(worldPos, anchor, slotLocal, bigStarScale, hudStarScale,
                   spinSpeed, spinAxis, popInDuration, holdDuration, flyDuration);

        _collected++;
        return go;
    }

    private Transform EyeAnchor()
    {
        if (centerEyeAnchor != null) return centerEyeAnchor;
        Camera cam = Camera.main;
        return cam != null ? cam.transform : null;
    }
}
