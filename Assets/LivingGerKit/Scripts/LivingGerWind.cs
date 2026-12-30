using UnityEngine;

/// <summary>
/// The wind. Everything with the shader "LivingGer/Felt Wind" moves in it (materials LG_Rope and LG_Fabric).
/// The arrow in the Scene view shows which way it blows: turn this object to change that.
/// It also turns the flag and the wind turbine into the wind, and spins the turbine.
/// One per scene. It runs in Play mode.
/// </summary>
public class LivingGerWind : MonoBehaviour
{
    [Range(0f, 1f)]
    [Tooltip("0 = calm, 0.5 = fresh breeze, 1 = steppe storm.")]
    public float strength = 0.5f;
    [Range(0f, 1f)]
    [Tooltip("How much the wind comes in waves. 0 = steady.")]
    public float gusts = 0.6f;
    [Range(0.25f, 3f)]
    [Tooltip("How fast things swing and flutter.")]
    public float speed = 1f;
    [Tooltip("Optional. Follows a Unity Wind Zone (its direction and Main value), so that grass, trees and cloth move together.")]
    public WindZone windZone;

    [Header("Parts that turn into the wind")]
    public Transform flag;
    public Transform turbineHead;
    public Transform turbineRotor;

    static readonly int WindId = Shader.PropertyToID("_LivingGerWind");

    Quaternion flagRest, headRest, rotorRest;
    float clock, spin;
    bool started;

    void Start()
    {
        if (flag != null) flagRest = flag.localRotation;
        if (turbineHead != null) headRest = turbineHead.localRotation;
        if (turbineRotor != null)
        {
            if (turbineHead != null) turbineRotor.SetParent(turbineHead, true);      // the blades go round with the head
            rotorRest = turbineRotor.localRotation;
        }
    }

    void OnDisable() => Shader.SetGlobalVector(WindId, Vector4.zero);

    void Update()
    {
        Transform source = windZone != null ? windZone.transform : transform;
        float now = Mathf.Clamp01(windZone != null ? windZone.windMain : strength);
        float wander = (Mathf.PerlinNoise(Time.time * 0.08f, 0.5f) - 0.5f) * 50f * gusts;      // the direction drifts a little
        Vector3 dir = Quaternion.AngleAxis(wander, Vector3.up) * Vector3.ProjectOnPlane(source.forward, Vector3.up).normalized;

        clock += Time.deltaTime * speed * (0.5f + now);
        Shader.SetGlobalVector(WindId, new Vector4(dir.x * now, dir.z * now, clock, gusts));

        if (now > 0.01f && dir != Vector3.zero)
        {
            float follow = started ? 1f - Mathf.Exp(-Time.deltaTime * (0.5f + 2f * now)) : 1f;
            Face(flag, flagRest, Vector3.left, dir, follow);              // in the model the flag flies to its left (-X)
            Face(turbineHead, headRest, Vector3.back, dir, follow);       // and the tail of the turbine points back (-Z)
            started = true;
        }
        if (turbineRotor != null)
        {
            spin = Mathf.Repeat(spin + 900f * now * Time.deltaTime, 360f);
            turbineRotor.localRotation = rotorRest * Quaternion.AngleAxis(spin, Vector3.forward);
        }
    }

    /// <summary>Turns a part around the vertical, so that the side called "tail" points down the wind.</summary>
    static void Face(Transform part, Quaternion rest, Vector3 tail, Vector3 dir, float follow)
    {
        if (part == null) return;
        Quaternion home = part.parent != null ? part.parent.rotation * rest : rest;
        float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(home * tail, Vector3.up), dir, Vector3.up);
        part.rotation = Quaternion.Slerp(part.rotation, Quaternion.AngleAxis(angle, Vector3.up) * home, follow);
    }

    void OnDrawGizmos()
    {
        Vector3 dir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, dir) * 0.3f, tip = transform.position + dir * 2f;
        Gizmos.color = new Color(0.25f, 0.65f, 1f);
        Gizmos.DrawLine(transform.position, tip);
        Gizmos.DrawLine(tip, tip - dir * 0.5f + side);
        Gizmos.DrawLine(tip, tip - dir * 0.5f - side);
    }
}
