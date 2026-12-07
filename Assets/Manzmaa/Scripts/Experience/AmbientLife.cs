using UnityEngine;

/// <summary>
/// Small things that make the steppe feel alive: sheep that bleat now and then (from where they
/// stand), a soft wind bed, and clouds drifting very slowly across the sky.
/// </summary>
public class AmbientLife : MonoBehaviour
{
    [Header("Sheep")]
    [SerializeField] private AudioClip[] bleats;
    [SerializeField] private Vector2 bleatEvery = new Vector2(6f, 15f);
    [SerializeField] private float bleatRange = 30f;
    [SerializeField, Range(0f, 1f)] private float bleatVolume = 0.55f;

    [Header("Wind")]
    [SerializeField] private AudioClip windLoop;
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.12f;

    [Header("Clouds")]
    [SerializeField] private Transform clouds;
    [SerializeField] private Vector3 cloudDrift = new Vector3(0.12f, 0f, 0.05f);   // m/s, very slow
    [SerializeField] private float cloudWrap = 60f;                                // drift back after this far

    private float _nextBleat;
    private Vector3 _cloudStart;
    private Animator[] _sheep;

    private void Start()
    {
        _nextBleat = Time.time + Random.Range(bleatEvery.x, bleatEvery.y);
        var shear = GameObject.Find("Shear");
        _sheep = shear != null ? shear.GetComponentsInChildren<Animator>() : new Animator[0];
        if (clouds != null) _cloudStart = clouds.position;

        if (windLoop != null)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = windLoop; src.loop = true; src.volume = windVolume; src.spatialBlend = 0f;
            src.playOnAwake = false; src.Play();
        }
    }

    private void Update()
    {
        if (clouds != null)
        {
            clouds.position += cloudDrift * Time.deltaTime;
            if ((clouds.position - _cloudStart).magnitude > cloudWrap) clouds.position = _cloudStart - cloudDrift.normalized * cloudWrap * 0.5f;
        }

        if (Time.time >= _nextBleat && bleats != null && bleats.Length > 0 && _sheep.Length > 0)
        {
            _nextBleat = Time.time + Random.Range(bleatEvery.x, bleatEvery.y);
            var head = ExperienceEvents.Head;
            var s = _sheep[Random.Range(0, _sheep.Length)];
            if (head != null && s != null && s.gameObject.activeInHierarchy && (s.transform.position - head.position).magnitude < bleatRange)
            {
                var src = s.GetComponent<AudioSource>();
                if (src == null)
                {
                    src = s.gameObject.AddComponent<AudioSource>();
                    src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Logarithmic; src.minDistance = 1.5f; src.maxDistance = bleatRange;
                    src.playOnAwake = false;
                }
                src.pitch = Random.Range(0.9f, 1.12f);
                src.PlayOneShot(bleats[Random.Range(0, bleats.Length)], bleatVolume);
            }
        }
    }
}
