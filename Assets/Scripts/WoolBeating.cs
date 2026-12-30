using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public class WoolBeating : MonoBehaviour
{
    [Header("Settings")]
    public int hitsRequired = 20;
    public Color tangledColor = Color.gray;
    public Color fluffyColor = Color.white;

    [Header("Size Change (grows as beaten)")]
    [Tooltip("Final size as a multiple of the clump's authored scale when fully beaten (1 = no growth, 1.6 = 60% bigger).")]
    public float beatenScaleMultiplier = 1.6f;

    [Header("Shake Effect")]
    public float shakeAmount = 0.05f;
    public float shakeDuration = 0.2f;

    [Header("Assignments")]
    public Renderer woolRenderer;
    public GameObject hitParticle;

    [Header("Beaten -> placing wool")]
    [Tooltip("Model the clump turns into once fully beaten — the Wool.fbx tuft that gets laid on the quilt. " +
             "Leave empty to keep the clump as it is.")]
    [SerializeField] private GameObject beatenTuftPrefab;
    [Tooltip("Width (meters) of that tuft. Match the tufts placed on the quilt.")]
    [SerializeField] private float beatenTuftWidth = 1.25f;
    [Tooltip("Tuft colour — the same dry colour the quilt tufts start with (WetWool.dryColor).")]
    [SerializeField] private Color beatenTuftColor = new Color(0.86f, 0.80f, 0.68f);
    [Tooltip("Seconds the clump takes to turn into the tuft.")]
    [SerializeField] private float transformTime = 0.6f;

    [Header("Progress Bar")]
    [Tooltip("World-space height of the beaten-progress bar above the clump.")]
    [SerializeField] private float barMargin = 0.5f;
    private OverheadProgressBar _bar;

    [Header("Audio")]
    [SerializeField] private AudioClip beatClip;
    [SerializeField, Range(0f, 1f)] private float beatVolume = 1f;
    [SerializeField] private AudioSource beatAudioSource;

    [Header("Scene Transition & Audio")]
    [Tooltip("The exact build index or name of Scene 3.")]
    public string nextSceneName = "Scene3_PosterPhase"; 
    [Tooltip("Audio clip to play completely after pressing A, right before transitioning.")]
    [SerializeField] private AudioClip transitionAudioClip;
    [Tooltip("How long the camera fade-to-black should take (in seconds).")]
    [SerializeField] private float fadeDuration = 1.0f;

    [Header("VR Canvas Fade Assignment")]
    [Tooltip("Drag a simple UI Image component here that sits right in front of the VR camera.")]
    [SerializeField] private UnityEngine.UI.Image fadeOverlayImage;

    private int currentHits = 0;
    private bool isShaking = false;
    private Vector3 originalPosition;
    private Vector3 baseScale;
    private bool beatingFinished = false;
    private bool isTransitioning = false; 

    /// <summary>True once it's fully beaten.</summary>
    public bool IsBeaten => beatingFinished;

    void Start()
    {
        originalPosition = transform.localPosition;
        baseScale = transform.localScale; 
        if (woolRenderer != null) woolRenderer.material.color = tangledColor;

        if (beatAudioSource == null) beatAudioSource = GetComponent<AudioSource>();
        if (beatAudioSource == null)
        {
            beatAudioSource = gameObject.AddComponent<AudioSource>();
            beatAudioSource.playOnAwake = false;
            beatAudioSource.spatialBlend = 1f;
        }

        // Make sure our fade overlay starts completely clear/invisible
        if (fadeOverlayImage != null)
        {
            Color c = fadeOverlayImage.color;
            c.a = 0f;
            fadeOverlayImage.color = c;
            fadeOverlayImage.gameObject.SetActive(false);
        }

        // Floating beaten-progress bar above the clump. Start() only runs once the clump is activated
        // for the Beating phase, so the bar appears exactly when beating begins. Fill grows as it's
        // beaten; the label counts down the hits still needed.
        _bar = OverheadProgressBar.Create("ClumpMeter_" + name, transform,
            woolRenderer != null ? woolRenderer : GetComponent<Renderer>(), barMargin);
        _bar.SetValue(0f, hitsRequired.ToString());
    }

    void Update()
    {
        // Single-scene merge: the per-clump "press A to load Scene3" hand-off is retired. Beating ->
        // poster is now driven centrally by ManzmaaFeedback (all clumps beaten -> PhaseManager
        // .AdvancePhase), so the A-press can't load a missing scene. TransitionSequence() below is
        // left intact but no longer invoked.
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Stick"))
        {
            IdleGlowController.NotifyTouched(gameObject);
            ProcessHit();
        }
    }

    void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("Stick"))
            IdleGlowController.NotifyTouched(gameObject);
    }

    void ProcessHit()
    {
        if (beatingFinished) return;

        currentHits++;

        float progress = (float)currentHits / (float)hitsRequired;

        if (_bar != null)
            _bar.SetValue(progress, Mathf.Max(0, hitsRequired - currentHits).ToString());

        if (woolRenderer != null)
            woolRenderer.material.color = Color.Lerp(tangledColor, fluffyColor, progress);

        transform.localScale = Vector3.Lerp(baseScale, baseScale * beatenScaleMultiplier, progress);

        if (beatAudioSource != null && beatClip != null)
            beatAudioSource.PlayOneShot(beatClip, beatVolume);

        if (hitParticle != null) Instantiate(hitParticle, transform.position, Quaternion.identity);
        if (!isShaking) StartCoroutine(ShakeRoutine());

        if (currentHits >= hitsRequired)
        {
            FinishBeating();
        }
    }

    void FinishBeating()
    {
        beatingFinished = true;
        if (_bar != null)
        {
            _bar.SetValue(1f, "0");
            _bar.Show(false); // clump fully beaten — drop its bar
        }
        ManzmaaFeedback.Instance?.RegisterWoolBeaten();

        if (beatenTuftPrefab != null)
            StartCoroutine(TurnIntoTuft());
    }

    // The fully beaten clump shrinks away in a puff and the wool tuft that goes on the quilt grows in
    // its place, sitting on the ground under the clump. The tuft is parented next to the clump, so it
    // leaves with the beating group at the phase change.
    IEnumerator TurnIntoTuft()
    {
        while (isShaking) yield return null;   // let the last hit's shake settle first

        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;  // no more stick contact

        Bounds b = woolRenderer != null ? woolRenderer.bounds : new Bounds(transform.position, Vector3.zero);
        Vector3 spot = new Vector3(b.center.x, b.min.y, b.center.z);
        float nearest = float.MaxValue;
        foreach (var hit in Physics.RaycastAll(spot + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.rigidbody != null || hit.distance >= nearest) continue;   // ground, not clumps/sheep
            nearest = hit.distance;
            spot.y = hit.point.y;
        }

        Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * beatenTuftPrefab.transform.rotation;
        GameObject tuft = Instantiate(beatenTuftPrefab, spot, rot, transform.parent);
        tuft.name = name + "_Tuft";
        float parentScale = transform.parent != null ? transform.parent.lossyScale.x : 1f;
        Vector3 tuftScale = Vector3.one * (beatenTuftWidth / WoolModelWidth / parentScale);
        tuft.transform.localScale = Vector3.zero;
        foreach (var r in tuft.GetComponentsInChildren<Renderer>())
            r.material.color = beatenTuftColor;

        if (hitParticle != null) Instantiate(hitParticle, b.center, Quaternion.identity);

        Vector3 clumpScale = transform.localScale;
        for (float t = 0f; t < transformTime; t += Time.deltaTime)
        {
            float k = t / transformTime;
            transform.localScale = Vector3.Lerp(clumpScale, Vector3.zero, k * k);
            tuft.transform.localScale = tuftScale * EaseOutBack(k);
            yield return null;
        }
        tuft.transform.localScale = tuftScale;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        transform.localScale = clumpScale;
    }

    // Width of Wool.fbx's tuft at scale 1 (meters).
    const float WoolModelWidth = 0.26f;

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float xm = x - 1f;
        return 1f + c3 * xm * xm * xm + c1 * xm * xm;
    }

    IEnumerator TransitionSequence()
    {
        isTransitioning = true;

        float audioLength = 0f;

        // 1. Start the audio track
        if (beatAudioSource != null && transitionAudioClip != null)
        {
            beatAudioSource.PlayOneShot(transitionAudioClip, beatVolume);
            audioLength = transitionAudioClip.length;
        }

        // Calculate time buffer so fade completes exactly as audio finishes
        float timeBeforeFade = Mathf.Max(0f, audioLength - fadeDuration);
        yield return new WaitForSeconds(timeBeforeFade);

        // 2. Perform manual screen fade to black
        if (fadeOverlayImage != null)
        {
            fadeOverlayImage.gameObject.SetActive(true);
            float elapsed = 0f;
            Color fadeColor = fadeOverlayImage.color;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                fadeColor.a = Mathf.Clamp01(elapsed / fadeDuration);
                fadeOverlayImage.color = fadeColor;
                yield return null;
            }
        }
        else
        {
            // Fallback if no overlay image is assigned
            yield return new WaitForSeconds(fadeDuration);
        }

        // 3. Load Scene 3
        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
        else
        {
            Debug.LogError("Next Scene Name is missing in the Inspector!");
        }
    }

    IEnumerator ShakeRoutine()
    {
        isShaking = true;
        float elapsed = 0.0f;
        while (elapsed < shakeDuration)
        {
            Vector3 randomPoint = originalPosition + Random.insideUnitSphere * shakeAmount;
            transform.localPosition = randomPoint;
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.localPosition = originalPosition;
        isShaking = false;
    }
}