using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class BackgroundMusicPlayer : MonoBehaviour
{
    [SerializeField] private AudioClip musicClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

    // The single music source that survives scene loads. It lives on its OWN
    // dedicated GameObject (created below) — NOT on this component's GameObject.
    // This GameObject also hosts per-scene components (ManzmaaFeedback,
    // IdleGlowController) whose serialized references differ per scene, so it must
    // stay scene-local; only the music itself should persist. Previously this
    // script called DontDestroyOnLoad(gameObject), which dragged Scene1's
    // ManzmaaFeedback (with no beat clips assigned) into Scene2 and let it destroy
    // Scene2's correctly-wired one — so the Scene2 beat cues never played.
    private static AudioSource _persistentSource;
    private static float _volume = 0.5f;

    /// <summary>The music that plays through every scene load, once it exists. (ArrivalSequence fades it in.)</summary>
    public static AudioSource Source => _persistentSource;
    /// <summary>The music's normal volume.</summary>
    public static float Volume => _volume;

    void Awake()
    {
        // Make sure the local (scene) AudioSource never plays on its own.
        var local = GetComponent<AudioSource>();
        local.playOnAwake = false;

        // First player to wake creates the persistent music object. Later scenes
        // already have it, so they don't double up the music.
        if (_persistentSource == null && musicClip != null)
        {
            var go = new GameObject("PersistentBackgroundMusic");
            DontDestroyOnLoad(go);

            _persistentSource = go.AddComponent<AudioSource>();
            _persistentSource.clip = musicClip;
            _persistentSource.loop = true;
            _persistentSource.playOnAwake = false;
            _persistentSource.spatialBlend = 0f; // 2D
            _persistentSource.volume = volume;
            _volume = volume;
        }
    }

    void Start()
    {
        if (_persistentSource != null && _persistentSource.clip != null && !_persistentSource.isPlaying)
            _persistentSource.Play();
    }
}
