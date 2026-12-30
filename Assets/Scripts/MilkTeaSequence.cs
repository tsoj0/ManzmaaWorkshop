using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The last phase, after the felt is finished and the ger is covered. GerEnding runs its two halves:
///   <see cref="Collect"/> - outside: put argal (dried dung, the steppe's fuel) in the basket before the rain.
///   <see cref="Cook"/>    - inside: open the stove's fire door, argal in, light it, the lid off, pot on the
///                           stove, then water, dry tea, milk and salt in any order, and let it boil.
/// Manzmaa tells each step in her bubble. The HUD's Next button does the current step for the player
/// (<see cref="SkipStep"/>). A scene reload (Restart / Previous) puts everything back.
/// The parts are made by Tools/Manzmaa/Build Milk Tea Ending.
/// </summary>
public class MilkTeaSequence : MonoBehaviour
{
    public static MilkTeaSequence Instance { get; private set; }

    public enum Step { Idle, Collecting, OpeningStove, Fuelling, Lighting, TakingLid, PlacingPot, Filling, Boiling, FillingTeapot, FillingBowls, Drinking, Done }

    [Header("Collecting argal (outside)")]
    [SerializeField] private Transform basket;
    [Tooltip("Where the basket stands outside, near the player.")]
    [SerializeField] private Transform basketOutside;
    [Tooltip("Where it stands inside, next to the stove.")]
    [SerializeField] private Transform basketInside;
    [Tooltip("The things in the ger take their light from the light probes here.")]
    [SerializeField] private Transform insideLight;
    [Tooltip("One grabbable piece per shape in the argal clusters, in the cluster's own space.")]
    [SerializeField] private KitchenItem[] argalPieces = new KitchenItem[0];
    [Tooltip("The clusters lying on the steppe. The nearest ones come apart into pieces for this step.")]
    [SerializeField] private Transform argalClusters;
    [SerializeField, Min(1)] private int argalNeeded = 6;
    [SerializeField, Min(1)] private int maxLoosePieces = 30;
    [SerializeField, Min(1f)] private float clusterReach = 20f;
    [Tooltip("Let go this close (m) to the basket and it goes in.")]
    [SerializeField, Min(0.1f)] private float basketReach = 0.75f;

    [Header("The stove (inside)")]
    [Tooltip("The opening of the firebox. Its blue arrow points out of the stove.")]
    [SerializeField] private Transform fireDoor;
    [Tooltip("The fire door itself: closed until the player taps it.")]
    [SerializeField] private GerDoor stoveDoor;
    [Tooltip("The lid on top: the player takes it off before the pot goes on.")]
    [SerializeField] private KitchenItem stoveLid;
    [Tooltip("Where the lid lies when it's off.")]
    [SerializeField] private Transform lidRest;
    [Tooltip("Where the pieces of argal lie on the grate. They stay there.")]
    [SerializeField] private Transform[] argalPlaces = new Transform[0];
    [Tooltip("Width (m) of a piece of argal in the stove.")]
    [SerializeField, Min(0.05f)] private float argalWidth = 0.25f;
    [SerializeField, Min(1)] private int fuelNeeded = 3;
    [SerializeField, Min(0.1f)] private float fireDoorReach = 0.6f;
    [Tooltip("The bottom of the pot when it's on the stove.")]
    [SerializeField] private Transform potSpot;
    [SerializeField, Min(0.1f)] private float potReach = 0.7f;
    [SerializeField] private KitchenItem match;
    [Tooltip("The match's burning end.")]
    [SerializeField] private Transform matchTip;
    [SerializeField] private ParticleSystem matchFlame;

    [Header("The tea")]
    [SerializeField] private KitchenItem pot;
    [Tooltip("What's in the pot: a flat disc, a child of the pot.")]
    [SerializeField] private Transform liquid;
    [Tooltip("Height of the liquid above the pot's bottom and its width (m), when empty and full.")]
    [SerializeField] private Vector2 liquidHeight = new Vector2(0.04f, 0.2f);
    [SerializeField] private Vector2 liquidWidth = new Vector2(0.3f, 0.44f);
    [SerializeField] private KitchenItem[] ingredients = new KitchenItem[0];
    [Header("At the table")]
    [SerializeField] private KitchenItem teapot;
    [Tooltip("The bowl the player drinks from, and Manzmaa's.")]
    [SerializeField] private KitchenItem playerBowl, herBowl;
    [Tooltip("The tea in each bowl: a flat disc.")]
    [SerializeField] private Transform playerTea, herTea;
    [Tooltip("Height of the tea above a bowl's bottom and its width (m), when empty and full.")]
    [SerializeField] private Vector2 bowlHeight = new Vector2(0.024f, 0.064f), bowlWidth = new Vector2(0.084f, 0.146f);
    [Tooltip("How far (m) from the teapot's or a bowl's middle the tea may be poured and still land in it.")]
    [SerializeField, Min(0.05f)] private float teapotReach = 0.35f, bowlReach = 0.2f;
    [Tooltip("The player drinks while the bowl is this close (m) to their mouth.")]
    [SerializeField, Min(0.05f)] private float drinkReach = 0.24f;
    [SerializeField, Min(0.5f)] private float drinkSeconds = 3f;

    [Header("Pouring")]
    [Tooltip("How far (m) from the middle of the pot something may be poured and still land in it.")]
    [SerializeField, Min(0.1f)] private float pourReach = 0.5f;
    [Tooltip("Tea leaves that float on the water for a moment.")]
    [SerializeField] private ParticleSystem floatingLeaves;
    [SerializeField, Min(1f)] private float boilSeconds = 8f;
    [SerializeField] private Color waterColour = new Color(0.62f, 0.78f, 0.85f), teaColour = new Color(0.42f, 0.2f, 0.08f), milkTeaColour = new Color(0.86f, 0.68f, 0.5f);

    [Header("What Manzmaa says")]
    [TextArea] [SerializeField] private string collectText = "The rain is coming! Pick up dry argal from the grass and put it in the basket. We burn it to keep warm.";
    [TextArea] [SerializeField] private string collectedText = "That's plenty. Here comes the rain, let's go inside!";
    [TextArea] [SerializeField] private string openText = "Let's warm up our ger. First open the stove: point at its front door and pull the trigger.";
    [TextArea] [SerializeField] private string fuelText = "Now take argal from the basket and put it inside the stove.";
    [TextArea] [SerializeField] private string lightText = "Now take the match and hold its flame to the argal.";
    [TextArea] [SerializeField] private string lidText = "A lovely fire! Now take the lid off the top of the stove.";
    [TextArea] [SerializeField] private string potText = "Bring the pot and put it on the stove, over the fire.";
    [TextArea] [SerializeField] private string waterText = "Time for milk tea! Pick up the water container and pour it into the pot.";
    [TextArea] [SerializeField] private string teaText = "The dry tea is on the cooking cabinet. Sprinkle some into the water.";
    [TextArea] [SerializeField] private string milkText = "Now the milk. Take the milk can and pour it in.";
    [TextArea] [SerializeField] private string saltText = "And sprinkle in a little salt from the cabinet. That's how we drink it in Mongolia!";
    [TextArea] [SerializeField] private string boilText = "Mmm... let it boil for a moment.";
    [TextArea] [SerializeField] private string readyText = "Our milk tea is ready! Come, let's sit down at the table.";
    [TextArea] [SerializeField] private string teapotText = "Take the pot and pour the milk tea into the teapot.";
    [TextArea] [SerializeField] private string bowlsText = "Now fill our two bowls from the teapot.";
    [TextArea] [SerializeField] private string drinkText = "Let's drink together! Lift your bowl to your mouth.";
    [TextArea] [SerializeField] private string doneText = "Mmm, delicious! Thank you for my warm new ger.";

    public Step Current { get; private set; } = Step.Idle;
    /// <summary>True while the player works at the stove: no tap-for-info on the furniture then.</summary>
    public static bool IsCooking => Instance != null && Instance.Current != Step.Idle && Instance.Current != Step.Collecting && Instance.Current != Step.Done;

    /// <summary>The argal basket.</summary>
    public Transform Basket => basket;

    /// <summary>What the player should handle now, for ManzmaaGuide: the thing to fetch, and once it's in a
    /// hand the place it belongs. Null = nothing.</summary>
    public Transform TaskNow
    {
        get
        {
            switch (Current)
            {
                case Step.Collecting: return _loose.Exists(p => p.IsHeld) ? basket : NearestArgal();
                case Step.OpeningStove: return fireDoor;
                case Step.Fuelling: return _inBasket.Exists(p => p.IsHeld) ? fireDoor : basket;
                case Step.Lighting: return match.IsHeld ? fireDoor : match.transform;
                case Step.TakingLid: return potSpot;
                case Step.PlacingPot: return pot.IsHeld ? potSpot : pot.transform;
                case Step.Filling: return _wanted == null || System.Array.Exists(ingredients, i => i.IsHeld) ? potSpot : _wanted.transform;
                case Step.Boiling: return potSpot;
                default: return null;
            }
        }
    }

    private KitchenItem _wanted;     // the ingredient Manzmaa asks for
    private KitchenItem _nextArgal;

    /// <summary>The loose piece nearest to the player. The last one stays it until another is clearly nearer.</summary>
    private Transform NearestArgal()
    {
        Camera eye = Camera.main;
        if (eye == null || _loose.Count == 0) return basket;
        KitchenItem best = null;
        float nearest = float.MaxValue;
        foreach (KitchenItem piece in _loose)
        {
            float away = Flat(piece.transform.position - eye.transform.position) - (piece == _nextArgal ? 1f : 0f);
            if (away < nearest) { nearest = away; best = piece; }
        }
        _nextArgal = best;
        return best.transform;
    }

    private bool _skip;
    private int _count;
    private readonly List<KitchenItem> _loose = new List<KitchenItem>();
    private readonly List<KitchenItem> _inBasket = new List<KitchenItem>();
    private readonly List<KitchenItem> _inStove = new List<KitchenItem>();
    private readonly Dictionary<KitchenItem.Kind, float> _amount = new Dictionary<KitchenItem.Kind, float>();
    private OverheadProgressBar _bar;
    private LineRenderer _stream, _ring;
    private Renderer _liquidRenderer;
    private MaterialPropertyBlock _block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        _block = new MaterialPropertyBlock();
        if (basket != null) basket.gameObject.SetActive(false);
        if (match != null) match.gameObject.SetActive(false);
        if (matchFlame != null) matchFlame.gameObject.SetActive(false);
        if (liquid != null) { _liquidRenderer = liquid.GetComponent<Renderer>(); liquid.gameObject.SetActive(false); }
        foreach (KitchenItem piece in argalPieces) piece.gameObject.SetActive(false);
        if (playerTea != null) playerTea.gameObject.SetActive(false);
        if (herTea != null) herTea.gameObject.SetActive(false);
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>The HUD's Next button: do the current step for the player.</summary>
    public void SkipStep() { if (Current != Step.Idle && Current != Step.Done) _skip = true; }

    private bool TakeSkip() { bool s = _skip; _skip = false; return s; }

    private static void Say(string line, ManzmaaActing.Gesture gesture = ManzmaaActing.Gesture.Talk, Transform at = null) =>
        ManzmaaFeedback.Instance?.ShowInstruction(line, gesture, at);

    private void Enter(Step step) { Current = step; _skip = false; _count = 0; }

    // ---- Outside ----------------------------------------------------------------------

    /// <summary>Put the basket and the loose argal out. Meant for when the screen is black.</summary>
    public void PrepareOutside()
    {
        if (basket != null && basketOutside != null)
        {
            basket.SetPositionAndRotation(basketOutside.position, basketOutside.rotation);
            basket.gameObject.SetActive(true);
        }
        if (argalClusters == null || argalPieces.Length == 0) return;

        var near = new List<Transform>();
        foreach (Transform c in argalClusters)
            if (c.gameObject.activeSelf && c.name.StartsWith("SM_Argal_Cakes") && Flat(c.position - basketOutside.position) < clusterReach) near.Add(c);
        near.Sort((a, b) => Flat(a.position - basketOutside.position).CompareTo(Flat(b.position - basketOutside.position)));
        foreach (Transform cluster in near)
        {
            if (_loose.Count + argalPieces.Length > maxLoosePieces) break;
            foreach (KitchenItem shape in argalPieces)
            {
                Transform s = shape.transform;
                KitchenItem piece = Instantiate(shape, cluster.TransformPoint(s.localPosition), cluster.rotation * s.localRotation, transform);
                piece.transform.localScale = Vector3.Scale(cluster.lossyScale, s.localScale);
                piece.name = "Argal_" + _loose.Count;
                piece.gameObject.SetActive(true);
                _loose.Add(piece);
            }
            cluster.gameObject.SetActive(false);   // its pieces lie exactly where it was
        }
    }

    public IEnumerator Collect()
    {
        Enter(Step.Collecting);
        foreach (KitchenItem piece in _loose) { piece.SetHome(); piece.Released += OnArgalReleased; piece.SetGrabbable(true); }
        Say(collectText, ManzmaaActing.Gesture.Gather);
        Bar(basket, 0.75f);

        while (_count < argalNeeded)
        {
            KitchenItem carried = _loose.Find(p => p.IsHeld);
            Ring(basket.position + Vector3.up * 0.45f, 0.3f, carried != null);
            _bar.SetValue((float)_count / argalNeeded, $"{_count}/{argalNeeded}");
            if (TakeSkip())
                foreach (KitchenItem piece in new List<KitchenItem>(_loose))
                {
                    if (_count >= argalNeeded) break;
                    if (!piece.IsHeld) PutInBasket(piece);
                }
            yield return null;
        }

        HideHints();
        foreach (KitchenItem piece in _loose) { piece.Released -= OnArgalReleased; piece.SetGrabbable(false); }
        Say(collectedText, ManzmaaActing.Gesture.Cheer);
        yield return new WaitForSeconds(2f);
        ClearBar();
        Current = Step.Idle;
    }

    private void OnArgalReleased(KitchenItem piece)
    {
        if (Current != Step.Collecting) return;
        Vector3 d = piece.transform.position - basket.position;
        if (Flat(d) < basketReach && d.y > -0.2f) PutInBasket(piece);
        else piece.DropToGround();
    }

    private void PutInBasket(KitchenItem piece)
    {
        if (_inBasket.Contains(piece)) return;
        piece.Released -= OnArgalReleased;
        piece.SetGrabbable(false);
        _loose.Remove(piece);
        int i = _inBasket.Count;
        _inBasket.Add(piece);
        _count++;
        piece.transform.SetParent(basket, true);
        float turn = i * 137.5f;
        Vector3 at = basket.position + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (0.09f * basket.lossyScale.x) + Vector3.up * ((0.34f + 0.05f * i) * basket.lossyScale.y);
        piece.MoveTo(at, Quaternion.Euler(12f, turn, 8f), 0.35f, null, false, 0.85f);
    }

    // ---- Inside ------------------------------------------------------------------------

    /// <summary>Everything in its place for cooking. Meant for when the screen is black.</summary>
    public void PrepareInside()
    {
        ClearBar();
        foreach (KitchenItem piece in _loose) if (piece != null) Destroy(piece.gameObject);
        _loose.Clear();
        if (basket != null && basketInside != null)
        {
            basket.localScale *= 0.75f;
            basket.SetPositionAndRotation(basketInside.position, basketInside.rotation);
        }
        if (stoveDoor != null) { stoveDoor.Locked = false; stoveDoor.SetOpen(false); }
        foreach (KitchenItem piece in _inBasket) piece.SetHome();
        foreach (KitchenItem i in ingredients) i.UseCarrySize();
        if (match != null) match.gameObject.SetActive(true);
        if (insideLight == null) return;
        foreach (Renderer r in basket.GetComponentsInChildren<Renderer>(true)) r.probeAnchor = insideLight;
        foreach (KitchenItem piece in _inBasket) piece.LitFrom(insideLight);
        foreach (KitchenItem i in ingredients) i.LitFrom(insideLight);
        if (match != null) match.LitFrom(insideLight);
        if (pot != null) pot.LitFrom(insideLight);
        if (stoveLid != null) stoveLid.LitFrom(insideLight);
    }

    public IEnumerator Cook()
    {
        yield return OpenStove();
        yield return Fuel();
        yield return Light();
        yield return TakeLid();
        yield return PlacePot();
        yield return Fill();
        yield return Boil();
    }

    private IEnumerator OpenStove()
    {
        if (stoveDoor == null) yield break;
        Enter(Step.OpeningStove);
        Say(openText, ManzmaaActing.Gesture.Point, fireDoor);
        while (!stoveDoor.IsOpen)
        {
            Ring(fireDoor.position + fireDoor.forward * 0.12f, 0.3f, true, true);
            if (TakeSkip()) stoveDoor.SetOpen(true);
            yield return null;
        }
        stoveDoor.Locked = true;      // it stays open while we cook
        HideHints();
        yield return new WaitForSeconds(0.9f);
    }

    private IEnumerator Fuel()
    {
        Enter(Step.Fuelling);
        Say(fuelText, ManzmaaActing.Gesture.Point, fireDoor);
        int need = Mathf.Min(fuelNeeded, _inBasket.Count);
        foreach (KitchenItem piece in _inBasket) { piece.Released += OnFuelReleased; piece.SetGrabbable(true); }
        while (_count < need)
        {
            Ring(fireDoor.position, 0.2f, _inBasket.Exists(p => p.IsHeld), true);
            if (TakeSkip())
                foreach (KitchenItem piece in new List<KitchenItem>(_inBasket))
                    if (_count < need) Burn(piece);
            yield return null;
        }
        foreach (KitchenItem piece in _inBasket) { piece.Released -= OnFuelReleased; piece.SetGrabbable(false); }
        HideHints();
        yield return new WaitForSeconds(0.6f);
    }

    private void OnFuelReleased(KitchenItem piece)
    {
        if (Vector3.Distance(piece.transform.position, fireDoor.position) < fireDoorReach) Burn(piece);
        else piece.ReturnHome();
    }

    /// <summary>In through the fire door and down on the grate, where it stays.</summary>
    private void Burn(KitchenItem piece)
    {
        piece.Released -= OnFuelReleased;
        piece.SetGrabbable(false);
        _inBasket.Remove(piece);
        Transform place = argalPlaces.Length > 0 ? argalPlaces[_inStove.Count % argalPlaces.Length] : fireDoor;
        _inStove.Add(piece);
        _count++;
        piece.transform.SetParent(transform, true);
        Vector3 size = Vector3.Scale(piece.GetComponent<MeshFilter>().sharedMesh.bounds.size, piece.transform.lossyScale);
        float fits = Mathf.Min(1f, argalWidth / Mathf.Max(0.01f, size.x, size.z));
        piece.MoveTo(fireDoor.position + fireDoor.forward * 0.05f, place.rotation, 0.3f, () => piece.MoveTo(place.position, place.rotation, 0.3f), false, fits);
    }

    private IEnumerator Light()
    {
        Enter(Step.Lighting);
        Say(lightText, ManzmaaActing.Gesture.Point, match.transform);
        match.Released += GoHome;
        match.SetGrabbable(true);
        float touching = 0f;
        while (touching < 0.6f)
        {
            bool held = match.IsHeld;
            if (matchFlame.gameObject.activeSelf != held) { matchFlame.gameObject.SetActive(held); if (held) matchFlame.Play(true); }
            Ring(fireDoor.position, 0.2f, held, true);
            touching = held && Vector3.Distance(matchTip.position, fireDoor.position) < fireDoorReach * 0.6f ? touching + Time.deltaTime : 0f;
            if (TakeSkip()) break;
            yield return null;
        }
        HideHints();
        GerEnding.Instance?.SetFire(true);
        foreach (KitchenItem piece in _inStove) piece.Burns = true;
        match.Released -= GoHome;
        match.SetGrabbable(false);
        matchFlame.gameObject.SetActive(false);
        match.ReturnHome();
        ManzmaaActing.Instance?.Play(ManzmaaActing.Gesture.Clap, 1.6f);
        yield return new WaitForSeconds(1.6f);
    }

    /// <summary>The player lifts the lid off, or just taps it. Then it goes to its place beside the stove.</summary>
    private IEnumerator TakeLid()
    {
        if (stoveLid == null || lidRest == null) yield break;
        Enter(Step.TakingLid);
        Say(lidText, ManzmaaActing.Gesture.Point, stoveLid.transform);
        bool off = false;
        void Off(KitchenItem lid) => off = true;
        stoveLid.Released += Off;
        stoveLid.Tapped += Off;
        stoveLid.SetGrabbable(true);
        while (!off)
        {
            if (TakeSkip()) off = true;
            yield return null;
        }
        stoveLid.Released -= Off;
        stoveLid.Tapped -= Off;
        stoveLid.SetGrabbable(false);
        Vector3 up = stoveLid.transform.position;
        up.y = Mathf.Max(up.y, potSpot.position.y + 0.35f);       // over the edge first
        stoveLid.MoveTo(up, lidRest.rotation, 0.35f, () => stoveLid.MoveTo(lidRest.position, lidRest.rotation, 0.6f));
        yield return new WaitForSeconds(1f);
    }

    private IEnumerator PlacePot()
    {
        Enter(Step.PlacingPot);
        Say(potText, ManzmaaActing.Gesture.Point, pot.transform);
        bool placed = false;
        void Let(KitchenItem p)
        {
            if (Vector3.Distance(p.transform.position, potSpot.position) < potReach) placed = true;
            else p.ReturnHome();
        }
        pot.Released += Let;
        pot.SetGrabbable(true);
        while (!placed)
        {
            Ring(potSpot.position + Vector3.up * 0.16f, 0.3f, pot.IsHeld);
            if (TakeSkip()) placed = true;
            yield return null;
        }
        pot.Released -= Let;
        pot.SetGrabbable(false);
        HideHints();
        bool there = false;
        pot.MoveTo(potSpot.position, potSpot.rotation, 0.35f, () => there = true);
        while (!there) yield return null;
    }

    private static void GoHome(KitchenItem item) => item.ReturnHome();

    // ---- Filling the pot ---------------------------------------------------------------

    // The order Manzmaa asks for. The player may use another one.
    private static readonly KitchenItem.Kind[] Order = { KitchenItem.Kind.Water, KitchenItem.Kind.Tea, KitchenItem.Kind.Milk, KitchenItem.Kind.Salt };

    private float Amount(KitchenItem.Kind kind) => _amount.TryGetValue(kind, out float a) ? a : 0f;

    private static float Seconds(KitchenItem.Kind kind)
    {
        switch (kind)
        {
            case KitchenItem.Kind.Water: return 3f;
            case KitchenItem.Kind.Milk: return 2.2f;
            case KitchenItem.Kind.Tea: return 2.4f;
            default: return 1.8f;
        }
    }

    private IEnumerator Fill()
    {
        Enter(Step.Filling);
        foreach (KitchenItem i in ingredients) { i.Released += GoHome; i.SetGrabbable(true); }
        Bar(potSpot, 0.62f);
        KitchenItem.Kind? asked = null;
        while (true)
        {
            KitchenItem.Kind? next = null;
            foreach (KitchenItem.Kind kind in Order) if (Amount(kind) < 1f) { next = kind; break; }
            if (next == null) break;
            if (asked != next)
            {
                asked = next;
                KitchenItem item = _wanted = Find(next.Value);
                string line = next == KitchenItem.Kind.Water ? waterText : next == KitchenItem.Kind.Tea ? teaText : next == KitchenItem.Kind.Milk ? milkText : saltText;
                Say(line, ManzmaaActing.Gesture.Point, item != null ? item.transform : null);
            }
            if (TakeSkip()) Add(next.Value, 1f);

            KitchenItem pouring = System.Array.Find(ingredients, i => i.IsTipped);
            KitchenItem held = System.Array.Find(ingredients, i => i.IsHeld);
            bool lands = pouring != null && OverPot(pouring);
            if (pouring != null) Pour(pouring, lands); else StopPouring();
            if (lands) Add(pouring.kind, Time.deltaTime / Seconds(pouring.kind));
            Ring(potSpot.position + Vector3.up * 0.32f, 0.28f, held != null && !lands);

            KitchenItem.Kind shown = pouring != null ? pouring.kind : next.Value;
            _bar.SetValue(Amount(shown), Name(shown));
            yield return null;
        }
        foreach (KitchenItem i in ingredients)
        {
            i.Released -= GoHome;
            i.SetGrabbable(false);
            i.ReturnHome();
        }
        HideHints();
    }

    private KitchenItem Find(KitchenItem.Kind kind) => System.Array.Find(ingredients, i => i.kind == kind);

    private string Name(KitchenItem.Kind kind) { KitchenItem i = Find(kind); return i != null ? i.label : kind.ToString(); }

    private void Add(KitchenItem.Kind kind, float amount)
    {
        float before = Amount(kind);
        _amount[kind] = Mathf.Clamp01(before + amount);
        ShowLiquid();
        if (before < 1f && _amount[kind] >= 1f) ManzmaaActing.Instance?.Play(ManzmaaActing.Gesture.Nod, 1.2f);
    }

    private bool OverPot(KitchenItem item)
    {
        Vector3 d = item.spout.position - potSpot.position;
        return Flat(d) < pourReach && d.y > 0.15f;
    }

    private void ShowLiquid()
    {
        float water = Amount(KitchenItem.Kind.Water), tea = Amount(KitchenItem.Kind.Tea), milk = Amount(KitchenItem.Kind.Milk);
        float full = Mathf.Clamp01(water * 0.7f + milk * 0.27f + tea * 0.03f);
        if (liquid == null) return;
        liquid.gameObject.SetActive(full > 0.005f);
        liquid.localPosition = Vector3.up * (Mathf.Lerp(liquidHeight.x, liquidHeight.y, full) / Mathf.Max(0.001f, pot.transform.lossyScale.y));
        float width = Mathf.Lerp(liquidWidth.x, liquidWidth.y, Mathf.Sqrt(full)) / Mathf.Max(0.001f, pot.transform.lossyScale.x);
        liquid.localScale = new Vector3(width, liquid.localScale.y, width);
        Color c = Color.Lerp(waterColour, teaColour, tea);
        Color white = Color.Lerp(new Color(0.96f, 0.94f, 0.9f), milkTeaColour, tea);
        c = Color.Lerp(c, white, milk * (water > 0.01f || tea > 0.01f ? 0.9f : 1f));
        _liquidRenderer.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, c);
        _liquidRenderer.SetPropertyBlock(_block);
    }

    /// <summary>What comes out of the held container: into the pot, or down to the floor. Water, milk and tea
    /// run in a stream, dry tea and salt fall loose.</summary>
    private void Pour(KitchenItem item, bool lands, Vector3? into = null)
    {
        if (item.sprinkle != null) { StreamOn(false); Sprinkle(item, lands); return; }
        Sprinkle(null, false);
        if (_stream == null) _stream = Line("PourStream", 6);
        StreamOn(true);
        Color c; float width;
        switch (item.kind)
        {
            case KitchenItem.Kind.Water: c = new Color(0.6f, 0.82f, 1f, 0.8f); width = 0.03f; break;
            case KitchenItem.Kind.Milk: c = new Color(0.98f, 0.96f, 0.92f, 1f); width = 0.03f; break;
            default: c = milkTeaColour; width = 0.022f; break;
        }
        _stream.startColor = _stream.endColor = c;
        _stream.widthMultiplier = width * (0.9f + 0.1f * Mathf.Sin(Time.time * 40f));
        Vector3 from = item.PourPoint;
        Vector3 to = lands && into.HasValue ? into.Value : lands
            ? potSpot.position + Vector3.up * liquidHeight.y * 0.6f + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(from - potSpot.position, Vector3.up), 0.12f)
            : new Vector3(from.x, potSpot.position.y - 0.88f, from.z);
        for (int i = 0; i < 6; i++)
        {
            float t = i / 5f;      // out of the mouth first, then falling
            Vector3 flat = Vector3.Lerp(from, to, Mathf.Sqrt(t));
            _stream.SetPosition(i, new Vector3(flat.x, Mathf.Lerp(from.y, to.y, t * t * 0.4f + t * 0.6f), flat.z));
        }
    }

    private void StreamOn(bool on) { if (_stream != null && _stream.enabled != on) _stream.enabled = on; }

    private void StopPouring() { StreamOn(false); Sprinkle(null, false); }

    private ParticleSystem _sprinkling;

    /// <summary>Tea leaves or grains of salt falling out of the tipped bowl. With no item it stops.</summary>
    private void Sprinkle(KitchenItem item, bool lands)
    {
        ParticleSystem bits = item != null ? item.sprinkle : null;
        if (_sprinkling != bits)
        {
            if (_sprinkling != null) _sprinkling.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (bits != null) bits.Play(true);
            _sprinkling = bits;
        }
        if (bits == null) return;

        Vector3 from = item.PourPoint;
        float ends = !lands ? potSpot.position.y - 0.86f
                   : liquid != null && liquid.gameObject.activeSelf ? liquid.position.y : potSpot.position.y + liquidHeight.x;
        bits.transform.position = from;
        ParticleSystem.MainModule main = bits.main;
        main.startLifetime = Mathf.Sqrt(2f * Mathf.Max(0.03f, from.y - ends) / 9.81f);      // until it lands
        if (!lands || item.kind != KitchenItem.Kind.Tea || floatingLeaves == null || Random.value > Time.deltaTime * 40f) return;

        Vector3 at = Vector3.ProjectOnPlane(from - potSpot.position, Vector3.up) + Random.insideUnitSphere * 0.07f;
        at = potSpot.position + Vector3.ClampMagnitude(new Vector3(at.x, 0f, at.z), 0.17f);
        at.y = ends + 0.004f;
        floatingLeaves.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.02f,
            rotation3D = new Vector3(90f, 0f, Random.value * 360f), startLifetime = Random.Range(2.5f, 5f)
        }, 1);
    }

    private IEnumerator Boil()
    {
        Enter(Step.Boiling);
        Say(boilText, ManzmaaActing.Gesture.Stir);
        GerEnding.Instance?.SetSteam("PotSteam", true);
        float size = liquid != null ? liquid.localScale.x : 1f;
        for (float t = 0f; t < 1f && !TakeSkip(); t += Time.deltaTime / boilSeconds)
        {
            _bar.SetValue(t, "Boiling");
            if (liquid != null)
            {
                float simmer = 1f + 0.015f * Mathf.Sin(Time.time * 17f) * Mathf.Sin(Time.time * 5.3f);
                liquid.localScale = new Vector3(size * simmer, liquid.localScale.y, size * (2f - simmer));
            }
            yield return null;
        }
        ClearBar();
        Current = Step.Idle;
        Say(readyText, ManzmaaActing.Gesture.Cheer);
        yield return new WaitForSeconds(3.5f);
    }

    // ---- At the table ---------------------------------------------------------------------

    /// <summary>The pot stands beside the table again. Meant for when the screen is black.</summary>
    public void PrepareTable()
    {
        GerEnding.Instance?.SetSteam(false);
        pot.PutHome();
        if (stoveLid != null) stoveLid.PutHome();       // over the hole again, now that the pot is off
        foreach (KitchenItem i in new[] { teapot, playerBowl, herBowl }) if (i != null && insideLight != null) i.LitFrom(insideLight);
    }

    /// <summary>Into the teapot, into the two bowls, and drink together.</summary>
    public IEnumerator Serve()
    {
        yield return FillTeapot();
        yield return FillBowls();
        yield return DrinkTogether();
    }

    private IEnumerator FillTeapot()
    {
        Enter(Step.FillingTeapot);
        Say(teapotText, ManzmaaActing.Gesture.Pour);
        pot.Released += GoHome;
        pot.SetGrabbable(true);
        Bar(teapot.transform, 0.62f);
        float full = 0f;
        while (full < 1f)
        {
            bool lands = pot.IsTipped && Above(pot, teapot, teapotReach);
            if (pot.IsTipped) Pour(pot, lands, teapot.spout.position); else StopPouring();
            if (lands) full += Time.deltaTime / 3f;
            if (TakeSkip()) full = 1f;
            PotLevel(1f - 0.75f * Mathf.Clamp01(full));
            _bar.SetValue(full, "");
            Ring(teapot.spout.position + Vector3.up * 0.06f, 0.12f, pot.IsHeld && !lands);
            yield return null;
        }
        pot.Released -= GoHome;
        pot.SetGrabbable(false);
        pot.ReturnHome();
        HideHints();
        ClearBar();
    }

    private IEnumerator FillBowls()
    {
        Enter(Step.FillingBowls);
        Say(bowlsText, ManzmaaActing.Gesture.Point, playerBowl.transform);
        teapot.Released += GoHome;
        teapot.SetGrabbable(true);
        float mine = 0f, hers = 0f;
        while (mine < 1f || hers < 1f)
        {
            bool inMine = false, inHers = false;
            if (teapot.IsTipped)
            {
                Vector3 from = teapot.PourPoint;
                float toMine = Flat(from - playerBowl.transform.position), toHers = Flat(from - herBowl.transform.position);
                inMine = Above(teapot, playerBowl, bowlReach) && (toMine <= toHers || !Above(teapot, herBowl, bowlReach));
                inHers = !inMine && Above(teapot, herBowl, bowlReach);
                Pour(teapot, inMine || inHers, (inHers ? herBowl : playerBowl).transform.position + Vector3.up * 0.03f);
            }
            else StopPouring();
            if (inMine) mine += Time.deltaTime / 1.4f;
            if (inHers) hers += Time.deltaTime / 1.4f;
            if (TakeSkip()) mine = hers = 1f;
            BowlLevel(playerTea, mine);
            BowlLevel(herTea, hers);
            KitchenItem next = mine < 1f ? playerBowl : herBowl;
            Ring(next.transform.position + Vector3.up * 0.09f, 0.11f, true);
            yield return null;
        }
        teapot.Released -= GoHome;
        teapot.SetGrabbable(false);
        teapot.ReturnHome();
        HideHints();
        GerEnding.Instance?.SetSteam("TeaSteam", true);
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator DrinkTogether()
    {
        Enter(Step.Drinking);
        Say(drinkText);
        playerBowl.Released += GoHome;
        playerBowl.SetGrabbable(true);
        ManzmaaActing acting = ManzmaaCharacter.IsHidden ? null : ManzmaaActing.Instance;      // hidden: her bowl stays on the table
        if (acting != null) acting.StartDrinking(herBowl.transform);
        float drunk = 0f, time = 0f;
        while (drunk < 1f || time < 5f)      // she gets her first sip as well
        {
            time += Time.deltaTime;
            Camera eye = Camera.main;
            if (playerBowl.IsHeld && eye != null)
            {
                Vector3 lips = eye.transform.position - eye.transform.up * 0.08f + eye.transform.forward * 0.07f;
                if (Vector3.Distance(playerBowl.transform.position + playerBowl.transform.up * 0.05f, lips) < drinkReach) drunk += Time.deltaTime / drinkSeconds;
            }
            if (TakeSkip()) { drunk = 1f; time = 5f; }
            BowlLevel(playerTea, 1f - drunk);
            if (acting != null) BowlLevel(herTea, 1f - 0.8f * Mathf.Clamp01(time / 12f));
            yield return null;
        }
        Current = Step.Done;
        playerBowl.Released -= GoHome;
        playerBowl.SetGrabbable(false);
        playerBowl.ReturnHome();
        if (acting != null) acting.StopDrinking();
        yield return new WaitForSeconds(1f);
        ManzmaaCharacter.Instance?.SetMood(ManzmaaCharacter.Mood.Happy);
        Say(doneText, ManzmaaActing.Gesture.Cheer);
    }

    private static bool Above(KitchenItem from, KitchenItem into, float reach)
    {
        Vector3 d = from.PourPoint - (into.spout != null ? into.spout.position : into.transform.position);
        return Flat(d) < reach && d.y > -0.05f;
    }

    private void PotLevel(float full)
    {
        if (liquid == null) return;
        liquid.localPosition = Vector3.up * Mathf.Lerp(liquidHeight.x, liquidHeight.y, full);
        float width = Mathf.Lerp(liquidWidth.x, liquidWidth.y, Mathf.Sqrt(full));
        liquid.localScale = new Vector3(width, liquid.localScale.y, width);
    }

    private void BowlLevel(Transform tea, float full)
    {
        if (tea == null) return;
        full = Mathf.Clamp01(full);
        tea.gameObject.SetActive(full > 0.02f);
        tea.localPosition = Vector3.up * Mathf.Lerp(bowlHeight.x, bowlHeight.y, full);
        float width = Mathf.Lerp(bowlWidth.x, bowlWidth.y, full);
        tea.localScale = new Vector3(width, tea.localScale.y, width);
        Renderer r = tea.GetComponent<Renderer>();
        r.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, milkTeaColour);
        r.SetPropertyBlock(_block);
    }

    // ---- Hints --------------------------------------------------------------------------

    private void Bar(Transform over, float height)
    {
        ClearBar();
        _bar = OverheadProgressBar.Create("TeaMeter", over, null, height, 0.6f);
        _bar.SetValue(0f, "");
    }

    private void ClearBar() { if (_bar != null) Destroy(_bar.gameObject); _bar = null; }

    /// <summary>A soft pulsing ring where the held thing belongs. <paramref name="upright"/>: facing the door, for the fire door.</summary>
    private void Ring(Vector3 at, float radius, bool show, bool upright = false)
    {
        if (_ring == null)
        {
            _ring = Line("TargetRing", 33);
            _ring.widthMultiplier = 0.018f;
        }
        _ring.enabled = show;
        if (!show) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        _ring.startColor = _ring.endColor = new Color(1f, 0.78f, 0.25f, 0.45f + 0.5f * pulse);
        radius *= 1f + 0.08f * pulse;
        for (int i = 0; i <= 32; i++)
        {
            float a = i / 32f * Mathf.PI * 2f;
            Vector3 p = upright ? fireDoor.right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            _ring.SetPosition(i, at + p * radius);
        }
    }

    private void HideHints()
    {
        if (_ring != null) _ring.enabled = false;
        StopPouring();
    }

    private LineRenderer Line(string name, int points)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.useWorldSpace = true;
        line.positionCount = points;
        line.numCapVertices = 2;
        line.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
