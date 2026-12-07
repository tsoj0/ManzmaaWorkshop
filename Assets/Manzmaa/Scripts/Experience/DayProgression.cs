using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The day moves on as you make the felt: midday for shearing, warmer afternoon for beating, golden
/// light for felting and a soft sunset when the felt is finished (like the storybook). Only colours
/// and brightness change; the sun's direction stays put so the baked shadows still match.
/// </summary>
public class DayProgression : MonoBehaviour
{
    [Serializable]
    public struct Mood
    {
        public Color sun; public float sunIntensity;
        public Color skyTint; public float skyExposure;
        public Color fog;
        public Color ambientSky, ambientEquator, ambientGround;
    }

    [SerializeField] private Mood afternoon = new Mood
    {
        sun = new Color(1f, 0.88f, 0.72f), sunIntensity = 1.2f, skyTint = new Color(0.55f, 0.74f, 0.95f), skyExposure = 1.45f,
        fog = new Color(0.70f, 0.78f, 0.85f),
        ambientSky = new Color(0.80f, 0.86f, 0.95f), ambientEquator = new Color(0.97f, 0.88f, 0.76f), ambientGround = new Color(0.64f, 0.80f, 0.68f),
    };
    [SerializeField] private Mood golden = new Mood
    {
        sun = new Color(1f, 0.78f, 0.55f), sunIntensity = 1.1f, skyTint = new Color(0.70f, 0.66f, 0.80f), skyExposure = 1.35f,
        fog = new Color(0.86f, 0.76f, 0.70f),
        ambientSky = new Color(0.82f, 0.80f, 0.88f), ambientEquator = new Color(1.00f, 0.82f, 0.66f), ambientGround = new Color(0.68f, 0.76f, 0.62f),
    };
    [SerializeField] private Mood sunset = new Mood
    {
        sun = new Color(1f, 0.62f, 0.42f), sunIntensity = 0.95f, skyTint = new Color(0.95f, 0.55f, 0.55f), skyExposure = 1.25f,
        fog = new Color(0.95f, 0.70f, 0.62f),
        ambientSky = new Color(0.85f, 0.70f, 0.78f), ambientEquator = new Color(1.00f, 0.72f, 0.58f), ambientGround = new Color(0.66f, 0.68f, 0.58f),
    };
    [SerializeField] private float transitionSeconds = 12f;

    private Mood _start;
    private Light _sun;
    private Material _sky;

    private void Start()
    {
        _sun = RenderSettings.sun;
        // work on a copy of the skybox so the asset isn't changed in the Editor
        if (RenderSettings.skybox != null) { _sky = new Material(RenderSettings.skybox); RenderSettings.skybox = _sky; }
        _start = Capture();
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat += OnBeat;
    }

    private void OnDestroy()
    {
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat -= OnBeat;
    }

    private void OnBeat(ExperienceEvents.Beat b)
    {
        switch (b)
        {
            case ExperienceEvents.Beat.Beating: StopAllCoroutines(); StartCoroutine(Blend(afternoon)); break;
            case ExperienceEvents.Beat.Felting: StopAllCoroutines(); StartCoroutine(Blend(golden)); break;
            case ExperienceEvents.Beat.Finished: StopAllCoroutines(); StartCoroutine(Blend(sunset)); break;
        }
    }

    private IEnumerator Blend(Mood to)
    {
        var from = Capture();
        for (float t = 0f; t < 1f; t += Time.deltaTime / transitionSeconds)
        {
            Apply(Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }
        Apply(to);
        DynamicGI.UpdateEnvironment();   // refresh the sky ambient (used by the clouds)
    }

    private Mood Capture() => new Mood
    {
        sun = _sun != null ? _sun.color : Color.white, sunIntensity = _sun != null ? _sun.intensity : 1f,
        skyTint = _sky != null && _sky.HasProperty("_SkyTint") ? _sky.GetColor("_SkyTint") : Color.white,
        skyExposure = _sky != null && _sky.HasProperty("_Exposure") ? _sky.GetFloat("_Exposure") : 1f,
        fog = RenderSettings.fogColor,
        ambientSky = RenderSettings.ambientSkyColor, ambientEquator = RenderSettings.ambientEquatorColor, ambientGround = RenderSettings.ambientGroundColor,
    };

    private void Apply(Mood m)
    {
        if (_sun != null) { _sun.color = m.sun; _sun.intensity = m.sunIntensity; }
        if (_sky != null)
        {
            if (_sky.HasProperty("_SkyTint")) _sky.SetColor("_SkyTint", m.skyTint);
            if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", m.skyExposure);
        }
        RenderSettings.fogColor = m.fog;
        RenderSettings.ambientSkyColor = m.ambientSky;
        RenderSettings.ambientEquatorColor = m.ambientEquator;
        RenderSettings.ambientGroundColor = m.ambientGround;
    }

    private static Mood Lerp(Mood a, Mood b, float t) => new Mood
    {
        sun = Color.Lerp(a.sun, b.sun, t), sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
        skyTint = Color.Lerp(a.skyTint, b.skyTint, t), skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t),
        fog = Color.Lerp(a.fog, b.fog, t),
        ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t), ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
        ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
    };
}
