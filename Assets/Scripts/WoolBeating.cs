using UnityEngine;
using System.Collections;

public class WoolBeating : MonoBehaviour
{
    [Header("Settings")]
    public int hitsRequired = 20;
    public Color tangledColor = Color.gray;
    public Color fluffyColor = Color.white;

    [Header("Size Change")]
    public Vector3 startScale = new Vector3(0.5f, 0.5f, 0.5f);
    public Vector3 endScale = new Vector3(0.8f, 0.8f, 0.8f);

    [Header("Shake Effect")]
    public float shakeAmount = 0.05f;
    public float shakeDuration = 0.2f;

    [Header("Assignments")]
    public Renderer woolRenderer;
    public GameObject hitParticle;

    private int currentHits = 0;
    private bool isShaking = false;
    private Vector3 originalPosition;
    private bool beatingFinished = false;

    void Start()
    {
        originalPosition = transform.localPosition;
        transform.localScale = startScale;
        if (woolRenderer != null) woolRenderer.material.color = tangledColor;
    }

    void Update()
    {
        // When beating is done, let the user press A to continue to the poster phase
        if (beatingFinished)
        {
            if (OVRInput.GetDown(OVRInput.Button.One))
            {
                GoToPosterScene();
            }
        }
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

        if (woolRenderer != null)
            woolRenderer.material.color = Color.Lerp(tangledColor, fluffyColor, progress);

        transform.localScale = Vector3.Lerp(startScale, endScale, progress);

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
    }

    void GoToPosterScene()
    {
        // TODO: unfinished — this was only hiding the (now removed) "Press A" text
        // and never actually loaded a poster scene. Wire up SceneManager.LoadScene here
        // if a poster phase is still wanted.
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
