using System.Collections;
using UnityEngine;

// Workaround for an OVRScreenFade bug: when fadeOnStart is false, OVRScreenFade
// still creates an *enabled* MeshRenderer in Start() but never assigns its fade
// material or disables it (SetMaterialAlpha only runs once a fade is triggered).
// The renderer is left showing Unity's default material, which renders as a pink
// quad in URP directly in front of the camera. This hides it until a real fade
// (e.g. WoolTracker.FadeOut) re-enables it.
public class OVRScreenFadeStartupFix : MonoBehaviour
{
    IEnumerator Start()
    {
        // Wait one frame so OVRScreenFade.Start() has created its MeshRenderer.
        yield return null;

        var fade = GetComponent<OVRScreenFade>();
        var meshRenderer = GetComponent<MeshRenderer>();
        if (fade != null && meshRenderer != null && fade.currentAlpha <= 0f)
            meshRenderer.enabled = false;
    }
}
