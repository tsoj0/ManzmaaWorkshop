using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Empty places for Manzmaa's lines: one per story moment. Nothing is shown or said yet.
/// The story calls <see cref="Tell"/> when a moment comes. That plays the moment's Voice, if it has one,
/// and raises its On Moment event and <see cref="WhenTold"/>, for showing a line of text.
/// </summary>
public class ManzmaaStoryHooks : MonoBehaviour
{
    public static ManzmaaStoryHooks Instance { get; private set; }

    public enum Moment { Arrival, AfterShearing, AfterBeating, MidFelting, FeltReady, Rain, Inside }

    [Serializable]
    public class Hook
    {
        public Moment moment;
        [Tooltip("Spoken by Manzmaa at this moment. Empty = silent.")]
        public AudioClip voice;
        public UnityEvent onMoment = new UnityEvent();
    }

    [SerializeField] private List<Hook> hooks = new List<Hook>();

    /// <summary>For scripts: raised at every moment.</summary>
    public event Action<Moment> WhenTold;

    private AudioSource _voice;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Tell(Moment moment)
    {
        foreach (Hook hook in hooks)
        {
            if (hook.moment != moment) continue;
            if (hook.voice != null) Say(hook.voice);
            hook.onMoment.Invoke();
        }
        WhenTold?.Invoke(moment);
    }

    private void Say(AudioClip clip)
    {
        if (_voice == null)
        {
            _voice = new GameObject("Voice").AddComponent<AudioSource>();
            _voice.transform.SetParent(transform, false);
            _voice.playOnAwake = false;
            _voice.spatialBlend = 1f;
            _voice.minDistance = 2f;
        }
        var manzmaa = GetComponent<ManzmaaCharacter>();
        if (manzmaa != null) _voice.transform.position = manzmaa.HeadPosition;
        _voice.clip = clip;       // a new line replaces one that's still being said
        _voice.Play();
    }
}
