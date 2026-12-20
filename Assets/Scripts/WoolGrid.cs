using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Divides the quilt into a grid and lets the user place exactly one wool piece per cell.
/// Put this on the quilt root (next to QuiltRoller). The grid lies in the quilt's local
/// X/Z plane, centred on its pivot, so it follows the quilt if you move, rotate or scale it.
/// </summary>
public class WoolGrid : MonoBehaviour
{
    [Header("Grid")]
    public int columns = 8;
    public int rows = 8;
    [Tooltip("Quilt width (local X) and length (local Z) in meters. Quilt.fbx is 2 x 2.")]
    public Vector2 quiltSize = new Vector2(2f, 2f);
    [Tooltip("Height of the quilt's top surface above its pivot. Quilt.fbx is 0.03.")]
    public float surfaceHeight = 0.03f;

    [Header("Wool")]
    public GameObject woolPrefab;
    [Tooltip("Optional parent for spawned wool (keeps the hierarchy tidy).")]
    public Transform woolParent;
    [Tooltip("How far (meters) outside the quilt wool can be let go and still land in the nearest free square.")]
    public float dropMargin = 0.15f;

    [Header("Mouse placement (legacy Input Manager)")]
    [Tooltip("Click on the quilt to place wool. Turn off if you place wool from your own code.")]
    public bool clickToPlace = true;
    public Camera placementCamera;
    [Tooltip("Layers the click ray can hit, e.g. the quilt's top collider.")]
    public LayerMask clickLayers = ~0;

    [Header("Visible grid (in the headset)")]
    public Color gridColor = new Color(1f, 0.9f, 0.3f, 0.9f);
    [Tooltip("Grid line width in meters.")]
    public float lineWidth = 0.006f;
    [Tooltip("Highlight on the square a held wool piece would drop into.")]
    public Color freeCellColor = new Color(0.4f, 1f, 0.4f, 0.45f);

    [Header("Events")]
    public UnityEvent<Vector2Int> onWoolPlaced;
    public UnityEvent onAllCellsFilled;
    public UnityEvent onAllWoolSoaked;

    WetWool[,] cells;
    int soakedCount;
    GameObject gridLines;
    MeshRenderer highlight;
    Material visualMaterial;

    public int FilledCount { get; private set; }
    public int CellCount => columns * rows;
    public bool AllFilled => FilledCount == CellCount;
    public bool AllSoaked => AllFilled && soakedCount == CellCount;

    Vector2 CellSize => new Vector2(quiltSize.x / columns, quiltSize.y / rows);

    /// <summary>Width of one square in world meters (includes the quilt's scale).</summary>
    public float CellWorldWidth => CellSize.x * transform.lossyScale.x;

    /// <summary>Length of one square in world meters (includes the quilt's scale).</summary>
    public float CellWorldLength => CellSize.y * transform.lossyScale.z;

    void Awake()
    {
        cells = new WetWool[columns, rows];
        if (placementCamera == null) placementCamera = Camera.main;
    }

#if ENABLE_LEGACY_INPUT_MANAGER
    void Update()
    {
        if (!clickToPlace || placementCamera == null || !Input.GetMouseButtonDown(0)) return;
        var ray = placementCamera.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out var hit, 100f, clickLayers))
            PlaceWoolAt(hit.point);
    }
#endif

    /// <summary>World point -> cell. Returns false if the point is off the quilt.</summary>
    public bool TryGetCell(Vector3 worldPoint, out Vector2Int cell)
    {
        var local = transform.InverseTransformPoint(worldPoint);
        int x = Mathf.FloorToInt((local.x + quiltSize.x * 0.5f) / CellSize.x);
        int z = Mathf.FloorToInt((local.z + quiltSize.y * 0.5f) / CellSize.y);
        cell = new Vector2Int(x, z);
        return x >= 0 && x < columns && z >= 0 && z < rows;
    }

    /// <summary>True if the point is over the quilt, or within <paramref name="margin"/> meters of it.</summary>
    public bool IsNearQuilt(Vector3 worldPoint, float margin)
    {
        var local = transform.InverseTransformPoint(worldPoint);
        Vector3 scale = transform.lossyScale;
        return Mathf.Abs(local.x) <= quiltSize.x * 0.5f + margin / scale.x
            && Mathf.Abs(local.z) <= quiltSize.y * 0.5f + margin / scale.z;
    }

    /// <summary>The free square a piece let go at <paramref name="worldPoint"/> should land in: the one
    /// nearest to it, so a drop on a taken square, or up to dropMargin outside the quilt, still lands
    /// well. Returns false if the point is farther off the quilt, or the grid is full.</summary>
    public bool TryGetDropCell(Vector3 worldPoint, out Vector2Int cell)
    {
        cell = default;
        if (!IsNearQuilt(worldPoint, dropMargin)) return false;

        float best = float.MaxValue;
        for (int x = 0; x < columns; x++)
            for (int z = 0; z < rows; z++)
            {
                var c = new Vector2Int(x, z);
                if (IsFilled(c)) continue;
                float d = Vector3.ProjectOnPlane(CellCenter(c) - worldPoint, transform.up).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                cell = c;
            }
        return best < float.MaxValue;
    }

    /// <summary>World position of a cell's centre on the quilt's top surface.</summary>
    public Vector3 CellCenter(Vector2Int cell)
    {
        var local = new Vector3(
            -quiltSize.x * 0.5f + CellSize.x * (cell.x + 0.5f),
            surfaceHeight,
            -quiltSize.y * 0.5f + CellSize.y * (cell.y + 0.5f));
        return transform.TransformPoint(local);
    }

    public bool IsFilled(Vector2Int cell) => cells[cell.x, cell.y] != null;

    /// <summary>The first square with no wool in it. Returns false if the grid is full.</summary>
    public bool TryGetFreeCell(out Vector2Int cell)
    {
        for (int x = 0; x < columns; x++)
            for (int z = 0; z < rows; z++)
            {
                cell = new Vector2Int(x, z);
                if (!IsFilled(cell)) return true;
            }
        cell = default;
        return false;
    }

    public IEnumerable<WetWool> PlacedWool
    {
        get { foreach (var w in cells) if (w != null) yield return w; }
    }

    /// <summary>Spawn a wool prefab in the cell under worldPoint. Returns null if off-quilt or taken.</summary>
    public WetWool PlaceWoolAt(Vector3 worldPoint)
    {
        if (woolPrefab == null || !TryGetCell(worldPoint, out var cell) || IsFilled(cell)) return null;
        var go = Instantiate(woolPrefab, woolParent);
        var wool = go.GetComponent<WetWool>();
        if (wool == null) { Destroy(go); Debug.LogError("Wool prefab needs a WetWool component.", this); return null; }
        Assign(wool, cell);
        return wool;
    }

    /// <summary>Snap a wool piece the user dragged and dropped into the nearest free square. Returns
    /// false if it was dropped away from the quilt, or the grid is full.</summary>
    public bool TrySnapWool(WetWool wool, Vector3 dropPoint)
    {
        if (!TryGetDropCell(dropPoint, out var cell)) return false;
        Assign(wool, cell);
        return true;
    }

    /// <summary>Take the wool out of a cell (e.g. undo). The caller decides whether to destroy it.</summary>
    public WetWool RemoveWool(Vector2Int cell)
    {
        var wool = cells[cell.x, cell.y];
        if (wool == null) return null;
        cells[cell.x, cell.y] = null;
        FilledCount--;
        if (wool.IsSoaked) soakedCount--;
        wool.onSoaked.RemoveListener(OnWoolSoaked);
        return wool;
    }

    void Assign(WetWool wool, Vector2Int cell)
    {
        var t = wool.transform;
        t.SetPositionAndRotation(CellCenter(cell), transform.rotation * PrefabRotation);
        var body = wool.GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;   // sit still on the cell

        cells[cell.x, cell.y] = wool;
        FilledCount++;
        wool.onSoaked.AddListener(OnWoolSoaked);
        onWoolPlaced?.Invoke(cell);
        if (AllFilled) onAllCellsFilled?.Invoke();
    }

    // Keep any rotation the imported prefab carries (FBX axis fix-up).
    Quaternion PrefabRotation =>
        woolPrefab != null ? woolPrefab.transform.rotation : Quaternion.identity;

    void OnWoolSoaked()
    {
        soakedCount++;
        if (AllSoaked) onAllWoolSoaked?.Invoke();
    }

    /// <summary>Show or hide the grid lines drawn on the quilt.</summary>
    public void ShowGrid(bool show)
    {
        if (show && gridLines == null) BuildGridLines();
        if (gridLines != null) gridLines.SetActive(show);
        if (!show) SetHover(null);
    }

    /// <summary>Highlight the square wool let go at worldPoint would land in. Null hides it.</summary>
    public void SetHover(Vector3? worldPoint)
    {
        if (worldPoint == null || !TryGetDropCell(worldPoint.Value, out var cell))
        {
            if (highlight != null) highlight.enabled = false;
            return;
        }
        if (highlight == null) BuildHighlight();
        var c = CellCenter(cell);
        highlight.transform.position = c + transform.up * 0.004f;
        highlight.material.color = freeCellColor;
        highlight.enabled = true;
    }

    Material VisualMaterial()
    {
        // Sprites/Default is always included in builds and renders vertex/tint colour unlit.
        if (visualMaterial == null) visualMaterial = new Material(Shader.Find("Sprites/Default"));
        return visualMaterial;
    }

    void BuildGridLines()
    {
        gridLines = new GameObject("GridLines");
        gridLines.transform.SetParent(transform, false);
        float y = surfaceHeight + 0.003f;
        float hx = quiltSize.x * 0.5f, hz = quiltSize.y * 0.5f;
        for (int i = 0; i <= columns; i++)
        {
            float x = -hx + quiltSize.x * i / columns;
            AddLine(new Vector3(x, y, -hz), new Vector3(x, y, hz));
        }
        for (int j = 0; j <= rows; j++)
        {
            float z = -hz + quiltSize.y * j / rows;
            AddLine(new Vector3(-hx, y, z), new Vector3(hx, y, z));
        }
    }

    void AddLine(Vector3 a, Vector3 b)
    {
        var go = new GameObject("Line");
        go.transform.SetParent(gridLines.transform, false);
        // TransformZ alignment lays the line flat in the object's XY plane; tip the object so that
        // plane is the quilt surface, and express the end points in the tipped space.
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var inv = Quaternion.Inverse(go.transform.localRotation);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.alignment = LineAlignment.TransformZ;
        lr.positionCount = 2;
        lr.SetPosition(0, inv * a);
        lr.SetPosition(1, inv * b);
        lr.widthMultiplier = lineWidth;
        lr.sharedMaterial = VisualMaterial();
        lr.startColor = lr.endColor = gridColor;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
    }

    void BuildHighlight()
    {
        var go = new GameObject("CellHighlight");
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(CellSize.x * 0.92f, 1f, CellSize.y * 0.92f);
        var mesh = new Mesh { name = "CellQuad" };
        mesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        highlight = go.AddComponent<MeshRenderer>();
        highlight.sharedMaterial = new Material(VisualMaterial());
        highlight.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        highlight.receiveShadows = false;
        highlight.enabled = false;
    }

    void OnDrawGizmos()
    {
        if (columns <= 0 || rows <= 0) return;
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        float y = surfaceHeight + 0.002f;
        float hx = quiltSize.x * 0.5f, hz = quiltSize.y * 0.5f;
        for (int i = 0; i <= columns; i++)
        {
            float x = -hx + quiltSize.x * i / columns;
            Gizmos.DrawLine(new Vector3(x, y, -hz), new Vector3(x, y, hz));
        }
        for (int j = 0; j <= rows; j++)
        {
            float z = -hz + quiltSize.y * j / rows;
            Gizmos.DrawLine(new Vector3(-hx, y, z), new Vector3(hx, y, z));
        }
    }
}
