using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class WoolTracker : MonoBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string nextSceneName = "Scene2";
    [SerializeField] private float sceneFadeDuration = 3f;

    private int _totalWool;
    private int _cutCount;
    private readonly HashSet<int> _cutIDs = new HashSet<int>();
    private bool _transitioning;

    void Awake()
    {
        // Total wool = number of cuttable wool patches (each has a SphereCollider)
        foreach (var sc in GetComponentsInChildren<SphereCollider>(true))
            _totalWool++;
    }

    // Called by WoolCutter each time a wool patch is cut.
    public void OnWoolCut(GameObject wool)
    {
        if (!_cutIDs.Add(wool.GetInstanceID())) return;
        _cutCount++;

        if (!_transitioning && _totalWool > 0 && _cutCount >= _totalWool)
        {
            _transitioning = true;
            StartCoroutine(FadeAndLoadNextScene());
        }
    }

    // Fade the headset view to black over sceneFadeDuration, then load the next scene.
    IEnumerator FadeAndLoadNextScene()
    {
        var ovrFade = GetOrAddScreenFade();
        if (ovrFade != null)
        {
            ovrFade.fadeColor = Color.black;
            ovrFade.fadeTime = sceneFadeDuration;
            ovrFade.FadeOut();
        }

        yield return new WaitForSeconds(sceneFadeDuration);

        if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
    }

    OVRScreenFade GetOrAddScreenFade()
    {
        var existing = FindObjectOfType<OVRScreenFade>();
        if (existing != null) return existing;

        var rig = FindObjectOfType<OVRCameraRig>();
        if (rig == null) return null;

        var fade = rig.centerEyeAnchor.gameObject.AddComponent<OVRScreenFade>();
        fade.fadeColor = Color.black;
        return fade;
    }
}
