using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The basket of wool beside the quilt. Fills its slots with WetWoolTuft pieces and, each time one
/// is placed on the quilt, puts a fresh one in the freed slot — until exactly enough tufts have been
/// handed out to fill every square of the grid.
/// Put this on an unscaled basket root; scale the basket model as a child instead, so spawned tufts
/// keep their own size (fitted to the grid's squares by default).
/// </summary>
public class WoolSupply : MonoBehaviour
{
    [SerializeField] private WoolGrid grid;
    [Tooltip("Tuft prefab (WetWool + PlaceableWool + Grabbable). Falls back to the grid's woolPrefab.")]
    [SerializeField] private GameObject woolPrefab;
    [Tooltip("Where tufts sit in the basket. One tuft per slot at a time.")]
    [SerializeField] private Transform[] slots;
    [Tooltip("Size each tuft from the grid so a soaked tuft just covers one square. Turn off to use woolScale.")]
    [SerializeField] private bool fitToGrid = true;
    [Tooltip("Square size (meters) Wool.fbx is modelled for at scale 1 (a soaked tuft covers this).")]
    [SerializeField] private float modelSquareSize = 0.25f;
    [Tooltip("Width (meters) of a tuft while it sits in the basket and is carried. It spreads out to the\n" +
             "square's size once placed. 0 = carry it at full square size.")]
    [SerializeField] private float carryWidth = 0.4f;
    [Tooltip("World scale of each tuft when fitToGrid is off.")]
    [SerializeField] private float woolScale = 1.2f;
    [Tooltip("Parent for tufts once they're on the quilt (keeps the hierarchy tidy). Optional.")]
    [SerializeField] private Transform placedParent;

    private readonly List<PlaceableWool> _spawned = new List<PlaceableWool>();
    private int _needed;

    /// <summary>Fill the basket for a fresh round of placing.</summary>
    public void Begin()
    {
        End();
        _needed = grid != null ? grid.CellCount : 0;
        if (slots == null) return;
        foreach (var slot in slots)
            if (slot != null && _spawned.Count < _needed) Spawn(slot);
    }

    /// <summary>Remove any tufts still in the basket (placed tufts stay on the quilt).</summary>
    public void End()
    {
        foreach (var wool in _spawned)
            if (wool != null && !wool.IsPlaced) Destroy(wool.gameObject);
        _spawned.RemoveAll(w => w == null || !w.IsPlaced);
    }

    /// <summary>Lay the basket's tufts on every free square, as if the player had placed them.</summary>
    public void PlaceRemaining()
    {
        while (!grid.AllFilled && grid.TryGetFreeCell(out var cell))
        {
            var wool = _spawned.Find(w => w != null && !w.IsPlaced);
            if (wool == null) return;
            wool.PlaceAt(grid.CellCenter(cell));
        }
    }

    private void Spawn(Transform slot)
    {
        var prefab = woolPrefab != null ? woolPrefab : grid.woolPrefab;
        var go = Instantiate(prefab, slot.position, slot.rotation, transform);
        go.name = $"{prefab.name}_{_spawned.Count + 1:00}";
        Vector3 placed = Vector3.one * woolScale;
        if (fitToGrid)
        {
            placed.x = grid.CellWorldWidth / modelSquareSize;
            placed.z = grid.CellWorldLength / modelSquareSize;
            placed.y = Mathf.Min(placed.x, placed.z);
        }
        float carried = carryWidth > 0f ? Mathf.Min(placed.y, carryWidth / modelSquareSize) : placed.y;
        go.transform.localScale = Vector3.one * carried;

        var wool = go.GetComponent<PlaceableWool>();
        if (wool == null)
        {
            Debug.LogError("WoolSupply: the wool prefab needs a PlaceableWool component.", this);
            Destroy(go);
            return;
        }
        wool.Grid = grid;
        wool.Slot = slot;
        wool.PlacedScale = placed;
        wool.Placed += OnPlaced;
        _spawned.Add(wool);
    }

    private void OnPlaced(PlaceableWool wool)
    {
        wool.Placed -= OnPlaced;
        if (placedParent != null) wool.transform.SetParent(placedParent, true);
        if (_spawned.Count < _needed) Spawn(wool.Slot);
    }
}
