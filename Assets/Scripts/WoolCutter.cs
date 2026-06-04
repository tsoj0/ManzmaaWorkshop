using UnityEngine;

public class WoolCutter : MonoBehaviour
{
    [Header("Settings")]
    public float woolMass = 3f;
    public float woolDrag = 1f;
    public GameObject woolParticlePrefab;
    public LayerMask woolLayer;

    private void OnTriggerEnter(Collider other)
    {
        if (((1 << other.gameObject.layer) & woolLayer) != 0)
        {
            IdleGlowController.NotifyTouched(other.gameObject);
            CutWool(other.gameObject);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (((1 << other.gameObject.layer) & woolLayer) != 0)
            IdleGlowController.NotifyTouched(other.gameObject);
    }

    void CutWool(GameObject wool)
    {
        // Skip if already cut (parent is null = already detached)
        if (wool.transform.parent == null) return;

        // Notify tracker BEFORE detaching so the sheep hierarchy is still intact
        var tracker = FindObjectOfType<WoolTracker>();

        wool.transform.SetParent(null);

        Rigidbody rb = wool.GetComponent<Rigidbody>();
        if (rb == null) rb = wool.AddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.mass = woolMass;
        rb.drag = woolDrag;

        if (woolParticlePrefab != null)
            Instantiate(woolParticlePrefab, wool.transform.position, Quaternion.identity);

        tracker?.OnWoolCut(wool);
    }
}
