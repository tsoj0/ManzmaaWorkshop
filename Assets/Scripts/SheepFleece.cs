using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every sheep wears wool patches and can be shorn, without the cost of every sheep's wool. A sheep's wool is
/// 180 loose tufts, too much for the Quest on the whole flock. So only the sheep nearest the player, and those
/// already being shorn, wear tufts that can be cut. The others wear the same patches joined into two light meshes.
/// Sheep without loose tufts of their own get them from <see cref="coat"/> when the player comes near.
/// Set up by Tools/Manzmaa/Wool Patches On All Sheep.
/// </summary>
[DefaultExecutionOrder(-200)]     // its Awake and first Update come before everyone else's
[RequireComponent(typeof(SheepWoolMeter))]
public class SheepFleece : MonoBehaviour
{
    [Tooltip("The tufts, in one group per bone (named after the bone), switched off.")]
    [SerializeField] private GameObject coat;
    [Tooltip("The same patches joined together, one mesh per bone.")]
    [SerializeField] private Renderer[] patches;

    // How many untouched sheep wear their tufts at once, and the head start of those that already do (m).
    private const int MostAtOnce = 3;
    private const float KeepBonus = 3f;

    private static readonly List<SheepFleece> _flock = new List<SheepFleece>();
    private static float _nextSort;

    private readonly List<Transform> _tufts = new List<Transform>();
    private SheepWoolMeter _meter;
    private bool _built, _building, _wearsTufts, _wanted, _over, _hidden;
    private float _distance;

    /// <summary>How many tufts a full coat has.</summary>
    public int CoatSize { get; private set; }

    private void Awake()
    {
        _meter = GetComponent<SheepWoolMeter>();
        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            if (r.gameObject.layer == _meter.WoolLayerIndex) _tufts.Add(r.transform);
        _built = _wearsTufts = _tufts.Count > 0;
        CoatSize = _tufts.Count;
        // The sheep's grab parts list all colliders they find under the sheep in their Start, and Meta's
        // distance grab goes on asking the last sheep pointed at for them, even once it can't be grabbed.
        // When the wool was destroyed after shearing that threw every frame, and nothing at all could be
        // grabbed any more. So the tufts stay hidden from them: off until every Start has run.
        foreach (Transform t in _tufts) t.gameObject.SetActive(false);
        _hidden = _tufts.Count > 0;
        ShowPatches(!_wearsTufts);
        if (!_built && coat != null) foreach (Transform group in coat.transform) CoatSize += group.childCount;
    }

    private void OnEnable() => _flock.Add(this);
    private void OnDisable() => _flock.Remove(this);

    private void Update()
    {
        if (_hidden)
        {
            _hidden = false;
            foreach (Transform t in _tufts) if (t != null) t.gameObject.SetActive(true);
        }
        if (_over || Time.time < _nextSort && _nextSort - Time.time < 1f) return;
        _nextSort = Time.time + 0.4f;
        Sort();
    }

    private static void Sort()
    {
        Camera eye = Camera.main;
        if (eye == null) return;
        foreach (SheepFleece s in _flock)
        {
            Vector3 d = s.transform.position - eye.transform.position;
            s._distance = new Vector2(d.x, d.z).magnitude - (s._wearsTufts ? KeepBonus : 0f);
        }
        _flock.Sort((a, b) => a._distance.CompareTo(b._distance));
        int untouched = 0;
        foreach (SheepFleece s in _flock)
        {
            if (s._over) continue;
            bool begun = s._built && s._meter.Begun;
            s._wanted = begun || untouched < MostAtOnce;
            if (!begun) untouched++;
            if (!s._wanted) s.Wear(false);
            else if (s._built) s.Wear(true);
            else if (!s._building && s.coat != null) s.StartCoroutine(s.Build());
        }
    }

    /// <summary>Makes the tufts a few at a time, unseen, and then puts them on all at once.</summary>
    private IEnumerator Build()
    {
        _building = true;
        const int perFrame = 6;
        int n = 0;
        foreach (Transform group in coat.transform)
        {
            Transform bone = Find(transform, group.name);
            if (bone == null) continue;
            foreach (Transform t in group)
            {
                Transform tuft = Instantiate(t, bone, false);
                tuft.name = t.name;
                tuft.GetComponent<Renderer>().enabled = false;
                if (tuft.TryGetComponent(out Collider c)) c.enabled = false;
                tuft.gameObject.SetActive(true);
                _tufts.Add(tuft);
                if (++n % perFrame == 0) { yield return null; if (_over) yield break; }
            }
        }
        _building = false;
        _built = true;
        _meter.SetPatches(_tufts);
        Wear(_wanted);
    }

    private void Wear(bool tufts)
    {
        if (_wearsTufts == tufts) return;
        _wearsTufts = tufts;
        foreach (Transform t in _tufts)
        {
            if (t == null) continue;
            if (t.TryGetComponent(out Renderer r)) r.enabled = tufts;
            if (t.TryGetComponent(out Collider c)) c.enabled = tufts;
        }
        ShowPatches(!tufts);
    }

    private void ShowPatches(bool show)
    {
        if (patches == null) return;
        foreach (Renderer r in patches) if (r != null) r.enabled = show;
    }

    /// <summary>Shearing is over and the loose tufts go: a sheep that was never shorn keeps its patches.</summary>
    public void Finish()
    {
        _over = true;
        ShowPatches(!(_built && _meter.Begun));
    }

    private static Transform Find(Transform under, string bone)
    {
        foreach (Transform t in under.GetComponentsInChildren<Transform>(true)) if (t.name == bone) return t;
        return null;
    }
}
