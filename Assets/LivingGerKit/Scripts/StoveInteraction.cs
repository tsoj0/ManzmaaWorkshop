using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Stove rules: the pot only fits in the hole when the lid is off, and argal only goes in
/// when the fire door is open. Put this on the LivingGer_Stove root.
/// </summary>
public class StoveInteraction : MonoBehaviour
{
    public KitPart lid;
    public KitPart fireDoor;
    public KitPart pot;
    public KitPart[] argal = new KitPart[0];
    public Transform potSocket;
    public Transform fuelSocket;

    [Tooltip("Let go of the pot this close (meters) to the hole and it drops in.")]
    public float potSnapDistance = 0.20f;
    [Tooltip("Let go of argal this close (meters) to the firebox and it stays inside.")]
    public float fuelSnapDistance = 0.28f;
    [Range(0f, 1f)] public float doorOpenEnough = 0.5f;
    public int maxFuel = 3;

    public UnityEvent onPotPlaced;
    public UnityEvent onPotRemoved;
    [Tooltip("Sends how many pieces of argal are in the firebox.")]
    public UnityEvent<int> onFuelChanged;

    // Resting spots on the grate (checked in Blender: clear of the stove; the pieces press into each other slightly, like a pile).
    static readonly Vector3[] FuelOffsets =
        { new Vector3(0f, 0.012f, 0.03f), new Vector3(-0.08f, 0.012f, -0.10f), new Vector3(0.09f, 0.012f, -0.10f) };

    readonly List<KitPart> burning = new List<KitPart>();

    public bool PotOnStove { get; private set; }
    public int FuelCount => burning.Count;
    bool LidOff => lid == null || !lid.IsHome;
    bool DoorOpen => fireDoor == null || !fireDoor.IsHome || fireDoor.Openness >= doorOpenEnough;

    void Awake()
    {
        if (lid != null) lid.canReturn = () => !PotOnStove;
        if (pot != null) pot.onPlace = PlacePot;
        foreach (var a in argal) if (a != null) a.onPlace = PlaceArgal;
    }

    void Update()
    {
        if (PotOnStove && pot.IsHeld) { PotOnStove = false; onPotRemoved?.Invoke(); }
        for (int i = burning.Count - 1; i >= 0; i--)
            if (burning[i].IsHeld) { burning.RemoveAt(i); onFuelChanged?.Invoke(FuelCount); }
    }

    /// <summary>Forgets the pot and the argal that were put on the stove (before the ger is built again).</summary>
    public void Clear()
    {
        bool hadPot = PotOnStove;
        bool hadFuel = burning.Count > 0;
        PotOnStove = false;
        burning.Clear();
        if (hadPot) onPotRemoved?.Invoke();
        if (hadFuel) onFuelChanged?.Invoke(0);
    }

    bool PlacePot(KitPart p)
    {
        if (!LidOff || Vector3.Distance(p.transform.position, potSocket.position) > potSnapDistance) return false;
        p.transform.SetPositionAndRotation(potSocket.position, potSocket.rotation);
        PotOnStove = true;
        onPotPlaced?.Invoke();
        return true;
    }

    bool PlaceArgal(KitPart p)
    {
        int slots = Mathf.Min(maxFuel, FuelOffsets.Length);
        if (!DoorOpen || FuelCount >= slots) return false;
        if (Vector3.Distance(p.transform.position, fuelSocket.position) > fuelSnapDistance) return false;
        for (int i = 0; i < slots; i++)
        {
            Vector3 spot = fuelSocket.position + fuelSocket.rotation * FuelOffsets[i];      // the sockets are turned like the stove
            if (burning.Exists(b => Vector3.Distance(b.transform.position, spot) < 0.01f)) continue;
            p.transform.SetPositionAndRotation(spot, fuelSocket.rotation);
            burning.Add(p);
            onFuelChanged?.Invoke(FuelCount);
            return true;
        }
        return false;
    }
}
