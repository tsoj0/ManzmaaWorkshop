using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A self-building world-space progress bar that floats above a target object, billboards toward
/// the camera, and shows a horizontal fill plus a numeric label. Created entirely from code
/// (no prefab needed) via <see cref="Create"/>, so drivers can spawn one with a single call.
///
/// Used two ways in this project:
///  - above each shearable sheep, showing how many wool patches remain (SheepWoolMeter)
///  - above each wool clump, filling as it gets beaten (WoolBeating)
/// </summary>
[DisallowMultipleComponent]
public class OverheadProgressBar : MonoBehaviour
{
    [SerializeField] private Transform target;
    [Tooltip("Optional renderer used to sit the bar just above the target's visible top. Falls back to target.position.")]
    [SerializeField] private Renderer sizeSource;
    [Tooltip("Extra world-space height above the target's top edge.")]
    [SerializeField] private float margin = 0.4f;
    [SerializeField] private float worldWidth = 0.6f;
    [SerializeField] private float worldHeight = 0.14f;
    [SerializeField] private Color backColor = new Color(0f, 0f, 0f, 0.55f);
    [SerializeField] private Color fillLow = new Color(0.88f, 0.28f, 0.24f);
    [SerializeField] private Color fillHigh = new Color(0.32f, 0.82f, 0.36f);

    [Tooltip("Spawn a spinning celebration star (via CelebrationStar) the first time the bar fills up.")]
    [SerializeField] private bool celebrateOnComplete = true;
    [Tooltip("How far above the bar the star pops in, in world units.")]
    [SerializeField] private float starHeightOffset = 0.35f;

    // Canvas "pixels" per world unit. The canvas is authored in these pixels then scaled down so the
    // bar ends up worldWidth metres wide, keeping text crisp.
    private const float PPU = 500f;

    private Camera _cam;
    private Canvas _canvas;
    private Image _fill;
    private Text _label;
    private bool _built;
    private bool _suppressed; // explicitly hidden by a driver (clump beaten / wool cleared)
    private bool _completed;  // star already fired for this bar

    private static Sprite _whiteSprite;

    /// <summary>Spawn a new bar GameObject that tracks <paramref name="target"/>.</summary>
    public static OverheadProgressBar Create(string name, Transform target, Renderer sizeSource, float margin)
    {
        var go = new GameObject(name);
        var bar = go.AddComponent<OverheadProgressBar>();
        bar.target = target;
        bar.sizeSource = sizeSource;
        bar.margin = margin;
        bar.Build();
        return bar;
    }

    private void Awake() { Build(); }

    private void Build()
    {
        if (_built) return;
        _built = true;

        _canvas = GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        if (GetComponent<CanvasScaler>() == null) gameObject.AddComponent<CanvasScaler>();

        var rt = _canvas.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(worldWidth * PPU, worldHeight * PPU);
        rt.localScale = Vector3.one / PPU;

        // Background plate.
        var bg = NewImage("BG", rt);
        bg.sprite = WhiteSprite();
        bg.color = backColor;
        Stretch(bg.rectTransform, 0f);

        // Coloured fill, inset slightly from the plate.
        float pad = worldHeight * PPU * 0.16f;
        _fill = NewImage("Fill", rt);
        _fill.sprite = WhiteSprite();
        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Horizontal;
        _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        _fill.fillAmount = 1f;
        _fill.color = fillHigh;
        Stretch(_fill.rectTransform, pad);

        // Numeric label centred over the bar.
        var lblGo = new GameObject("Label", typeof(RectTransform));
        lblGo.transform.SetParent(rt, false);
        _label = lblGo.AddComponent<Text>();
        _label.font = BuiltinFont();
        _label.alignment = TextAnchor.MiddleCenter;
        _label.color = Color.white;
        _label.raycastTarget = false;
        _label.fontStyle = FontStyle.Bold;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        _label.verticalOverflow = VerticalWrapMode.Overflow;
        _label.fontSize = Mathf.Max(1, Mathf.RoundToInt(worldHeight * PPU * 0.68f));
        Stretch(_label.rectTransform, 0f);

        _cam = Camera.main;
    }

    private void LateUpdate()
    {
        // The bar outlives nothing it shouldn't; if the tracked object is gone, so are we.
        if (target == null) { Destroy(gameObject); return; }

        // The bar is a free-standing root object, so it doesn't deactivate with its target. Hide it
        // whenever the target is inactive (e.g. clumps before the beating phase) or a driver has
        // suppressed it (clump beaten, sheep wool cleared).
        bool visible = !_suppressed && target.gameObject.activeInHierarchy;
        if (_canvas != null) _canvas.enabled = visible;
        if (!visible) return;

        Vector3 pos;
        if (sizeSource != null && sizeSource.enabled && sizeSource.gameObject.activeInHierarchy)
        {
            Bounds b = sizeSource.bounds;
            pos = new Vector3(b.center.x, b.max.y, b.center.z);
        }
        else
        {
            pos = target.position;
        }
        transform.position = pos + Vector3.up * margin;

        if (_cam == null) _cam = Camera.main;
        if (_cam == null) _cam = FindObjectOfType<Camera>();
        if (_cam != null) transform.rotation = _cam.transform.rotation; // face the viewer, no mirroring
    }

    /// <summary>Set the fill (0..1) and the centred label text.</summary>
    public void SetValue(float fill01, string label)
    {
        if (!_built) Build();
        fill01 = Mathf.Clamp01(fill01);
        if (_fill != null)
        {
            _fill.fillAmount = fill01;
            _fill.color = Color.Lerp(fillLow, fillHigh, fill01);
        }
        if (_label != null) _label.text = label;

        // First time the bar fills up, pop a spinning star above it.
        if (celebrateOnComplete && !_completed && fill01 >= 0.999f)
        {
            _completed = true;
            Vector3 starPos = transform.position + Vector3.up * starHeightOffset;
            CelebrationStar.Instance?.SpawnAt(starPos);
        }
    }

    /// <summary>Override the fill colour endpoints (low = empty, high = full).</summary>
    public void SetColors(Color low, Color high)
    {
        fillLow = low;
        fillHigh = high;
    }

    /// <summary>Show or hide the bar without destroying it. A hidden bar stays hidden until shown
    /// again, regardless of whether the target is active.</summary>
    public void Show(bool show)
    {
        _suppressed = !show;
        if (_canvas != null) _canvas.enabled = show;
    }

    // ---- Build helpers ------------------------------------------------------

    private static Image NewImage(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(pad, pad);
        rt.offsetMax = new Vector2(-pad, -pad);
    }

    private static Font BuiltinFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    private static Sprite WhiteSprite()
    {
        if (_whiteSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);
            _whiteSprite.name = "OverheadBarWhite";
        }
        return _whiteSprite;
    }
}
