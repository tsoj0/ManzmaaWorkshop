using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class Book : MonoBehaviour
{
    [Header("Page Settings")]
    [SerializeField] float pageSpeed = 3f;
    [SerializeField] List<Transform> pages;
    [SerializeField] float pageOffsetX = 0.02f;

    [Header("Book Positions")]
    [SerializeField] Vector3 startPosition = new Vector3(-4.56f, -2.43f, -1.85f);
    [SerializeField] Vector3 readingPosition = new Vector3(-5.9f, -3.36f, 0f);
    [SerializeField] Vector3 endPosition = new Vector3(-4.56f, -2.43f, -1.85f);

    [Header("UI & Audio")]
    [SerializeField] GameObject backButton;
    [SerializeField] GameObject forwardButton;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip page;

    private List<Vector3> initialPagePositions = new List<Vector3>();
    private int index = -1;
    private bool rotate = false;

    private void Start()
    {
        XRSettings.eyeTextureResolutionScale = 1.4f;
        if (OVRManager.instance != null)
            OVRManager.foveatedRenderingLevel = OVRManager.FoveatedRenderingLevel.High;

        for (int i = 0; i < pages.Count; i++)
            initialPagePositions.Add(pages[i].localPosition);

        InitialState();
    }

    private void Update()
    {
        if (rotate) return;

        if (OVRInput.GetDown(OVRInput.RawButton.B))
            RotateForward();

        if (OVRInput.GetDown(OVRInput.RawButton.Y))
            RotateBack();
    }

    public void InitialState()
    {
        if (initialPagePositions.Count != pages.Count)
        {
            initialPagePositions.Clear();
            for (int i = 0; i < pages.Count; i++)
                initialPagePositions.Add(pages[i].localPosition);
        }

        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].transform.rotation = Quaternion.identity;
            pages[i].localPosition = initialPagePositions[i];
        }

        transform.localPosition = startPosition;
        index = -1;
        rotate = false;
        pages[0].SetAsLastSibling();

        if (backButton) backButton.SetActive(false);
        if (forwardButton) forwardButton.SetActive(true);
    }

    public void RotateForward()
    {
        if (rotate) return;
        if (index >= pages.Count - 1) return;

        index++;
        pages[index].SetAsLastSibling();
        ForwardButtonActions();
        StartCoroutine(RotateRoutine(-180f, true));
    }

    public void RotateBack()
    {
        if (rotate) return;
        if (index < 0) return;

        pages[index].SetAsLastSibling();
        BackButtonActions();
        StartCoroutine(RotateRoutine(0f, false));
    }

    void ForwardButtonActions()
    {
        if (backButton && !backButton.activeInHierarchy) backButton.SetActive(true);
        if (index == pages.Count - 1 && forwardButton) forwardButton.SetActive(false);
    }

    void BackButtonActions()
    {
        if (forwardButton && !forwardButton.activeInHierarchy) forwardButton.SetActive(true);
        if (index - 1 < 0 && backButton) backButton.SetActive(false);
    }

    IEnumerator RotateRoutine(float angle, bool forward)
    {
        rotate = true;
        if (audioSource != null && page != null) audioSource.PlayOneShot(page);

        float value = 0f;
        Quaternion targetRotation = Quaternion.Euler(0, angle, 0);
        Quaternion startRotation = pages[index].rotation;

        // Snapshot all positions before move
        List<Vector3> startPositions = new List<Vector3>();
        for (int i = 0; i < pages.Count; i++)
            startPositions.Add(pages[i].localPosition);

        // Calculate target position for every page
        List<Vector3> targetPositions = new List<Vector3>();
        for (int i = 0; i < pages.Count; i++)
        {
            if (forward)
            {
                if (i == index)
                    // Turning page — stays in place, rotation handles it
                    targetPositions.Add(startPositions[i]);
                else if (i > index)
                    // Unturned queue — shift forward +0.02
                    targetPositions.Add(startPositions[i] + new Vector3(pageOffsetX, 0f, 0f));
                else
                    // Already turned stack — shift back -0.02
                    targetPositions.Add(startPositions[i] + new Vector3(-pageOffsetX, 0f, 0f));
            }
            else
            {
                if (i == index)
                    // Unturning page — stays in place
                    targetPositions.Add(startPositions[i]);
                else if (i > index)
                    // Queue — shift back -0.02
                    targetPositions.Add(startPositions[i] + new Vector3(-pageOffsetX, 0f, 0f));
                else
                    // Already turned stack — shift forward +0.02
                    targetPositions.Add(startPositions[i] + new Vector3(pageOffsetX, 0f, 0f));
            }
        }

        // Book position
        Vector3 bookStartPos = transform.localPosition;
        Vector3 bookTargetPos = bookStartPos;
        bool moveBook = false;

        if (forward && index == 0) { bookTargetPos = readingPosition; moveBook = true; }
        else if (forward && index == pages.Count - 1) { bookTargetPos = endPosition; moveBook = true; }
        else if (!forward && index == 0) { bookTargetPos = startPosition; moveBook = true; }
        else if (!forward && index == pages.Count - 1) { bookTargetPos = readingPosition; moveBook = true; }

        while (true)
        {
            value += Time.deltaTime * pageSpeed;
            float t = Mathf.Clamp01(value);

            // Rotate current page
            pages[index].rotation = Quaternion.Slerp(startRotation, targetRotation, t);

            // Move all pages
            for (int i = 0; i < pages.Count; i++)
                pages[i].localPosition = Vector3.Lerp(startPositions[i], targetPositions[i], t);

            // Move book
            if (moveBook)
                transform.localPosition = Vector3.Lerp(bookStartPos, bookTargetPos, t);

            if (t >= 1f)
            {
                // Snap to final values
                pages[index].rotation = targetRotation;
                for (int i = 0; i < pages.Count; i++)
                    pages[i].localPosition = targetPositions[i];

                if (moveBook) transform.localPosition = bookTargetPos;
                if (!forward) index--;

                rotate = false;
                break;
            }
            yield return null;
        }
    }
}