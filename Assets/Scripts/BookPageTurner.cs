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

    [Header("UI & Audio")]
    [SerializeField] GameObject backButton;
    [SerializeField] GameObject forwardButton;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip page;

    private List<Vector3> initialPagePositions = new List<Vector3>();
    private int index = -1;
    private bool rotate = false;

    /// <summary>
    /// True while the book is "opened" (a middle page is showing): the first page has been turned
    /// and the last page has not. False at the cover (no page turned yet) and at the end (last page turned).
    /// </summary>
    public bool IsOpened => pages != null && index >= 0 && index < pages.Count - 1;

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
            pages[i].transform.localRotation = Quaternion.identity;
            pages[i].localPosition = initialPagePositions[i];
        }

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
        BookInteraction bookInteraction = GetComponent<BookInteraction>();
if (bookInteraction != null) bookInteraction.OnPageTurned();
rotate = true;
        if (audioSource != null && page != null) audioSource.PlayOneShot(page);

        float value = 0f;
        Quaternion targetRotation = Quaternion.Euler(0, angle, 0);
        Quaternion startRotation = pages[index].localRotation;

        List<Vector3> startPositions = new List<Vector3>();
        for (int i = 0; i < pages.Count; i++)
            startPositions.Add(pages[i].localPosition);

        List<Vector3> targetPositions = new List<Vector3>();
        for (int i = 0; i < pages.Count; i++)
        {
            if (forward)
            {
                if (i == index)
                    targetPositions.Add(startPositions[i]);
                else if (i > index)
                    targetPositions.Add(startPositions[i] + new Vector3(pageOffsetX, 0f, 0f));
                else
                    targetPositions.Add(startPositions[i] + new Vector3(-pageOffsetX, 0f, 0f));
            }
            else
            {
                if (i == index)
                    targetPositions.Add(startPositions[i]);
                else if (i > index)
                    targetPositions.Add(startPositions[i] + new Vector3(-pageOffsetX, 0f, 0f));
                else
                    targetPositions.Add(startPositions[i] + new Vector3(pageOffsetX, 0f, 0f));
            }
        }

        while (true)
        {
            value += Time.deltaTime * pageSpeed;
            float t = Mathf.Clamp01(value);

            pages[index].localRotation = Quaternion.Slerp(startRotation, targetRotation, t);

            for (int i = 0; i < pages.Count; i++)
                pages[i].localPosition = Vector3.Lerp(startPositions[i], targetPositions[i], t);

            if (t >= 1f)
            {
                pages[index].localRotation = targetRotation;
                for (int i = 0; i < pages.Count; i++)
                    pages[i].localPosition = targetPositions[i];

                if (!forward) index--;

                rotate = false;
                break;
            }
            yield return null;
        }
    }
}