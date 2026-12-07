using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BookInteraction : MonoBehaviour
{
    [Header("Glow Settings")]
    [SerializeField] Color glowColor = new Color(1f, 0.8f, 0.4f, 1f);
    [SerializeField] float glowIntensity = 1.5f;
    [SerializeField] float glowSpeed = 3f;

    [Header("Zoom Settings")]
    [SerializeField] Transform centerEye;
    [SerializeField] Vector3 zoomedOffset = new Vector3(0f, 0f, 0.4f);
    [SerializeField] Vector3 zoomedScale = new Vector3(1.8f, 1.8f, 1.8f);
    [SerializeField] Vector3 normalScale = new Vector3(1f, 1f, 1f);
    [SerializeField] float zoomSpeed = 4f;
    [SerializeField] float zoomDuration = 3f;

    [Header("Ray Settings")]
    [SerializeField] Transform rightController;
    [SerializeField] Transform leftController;
    [SerializeField] float rayDistance = 5f;
    [SerializeField] LayerMask bookLayer;

    private List<Material> allMats = new List<Material>();
    private Color baseEmission;
    private bool isPointed = false;
    private bool isZoomed = false;
    private Coroutine zoomCoroutine;
    private BookFollowCamera followScript;

    void Start()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
            allMats.Add(r.material);

        baseEmission = allMats[0].GetColor("_EmissionColor");
        followScript = GetComponent<BookFollowCamera>();
    }

    void Update()
    {
        CheckRaycast();
        HandleGlow();
    }

    void CheckRaycast()
    {
        isPointed = false;
        if (CastRay(rightController) || CastRay(leftController))
            isPointed = true;
    }

    bool CastRay(Transform controller)
    {
        if (controller == null) return false;
        Ray ray = new Ray(controller.position, controller.forward);
        return Physics.Raycast(ray, rayDistance, bookLayer);
    }

    void HandleGlow()
    {
        Color targetEmission = isPointed ? glowColor * glowIntensity : baseEmission;

        foreach (Material m in allMats)
        {
            Color current = m.GetColor("_EmissionColor");
            m.SetColor("_EmissionColor", Color.Lerp(current, targetEmission, Time.deltaTime * glowSpeed));
        }
    }

    public void OnPageTurned()
    {
        if (zoomCoroutine != null) StopCoroutine(zoomCoroutine);
        zoomCoroutine = StartCoroutine(ZoomRoutine());
    }

    IEnumerator ZoomRoutine()
    {
        isZoomed = true;
        if (followScript) followScript.enabled = false;

        Vector3 targetPos = centerEye.position + centerEye.TransformDirection(zoomedOffset);
        float t = 0f;
        Vector3 startPos = transform.position;
        Vector3 startScale = transform.localScale;

        while (t < 1f)
        {
            t += Time.deltaTime * zoomSpeed;
            transform.position = Vector3.Lerp(startPos, targetPos, Mathf.Clamp01(t));
            transform.localScale = Vector3.Lerp(startScale, zoomedScale, Mathf.Clamp01(t));
            yield return null;
        }

        yield return new WaitForSeconds(zoomDuration);

        t = 0f;
        startPos = transform.position;
        startScale = transform.localScale;

        while (t < 1f)
        {
            t += Time.deltaTime * zoomSpeed;
            transform.position = Vector3.Lerp(startPos,
                centerEye.position + centerEye.TransformDirection(followScript.GetOffset()),
                Mathf.Clamp01(t));
            transform.localScale = Vector3.Lerp(startScale, normalScale, Mathf.Clamp01(t));
            yield return null;
        }

        if (followScript) followScript.enabled = true;
        isZoomed = false;
    }
}