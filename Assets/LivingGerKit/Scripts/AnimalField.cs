using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared by all roaming animals: knows the things they must walk around, and where every animal is.</summary>
[DisallowMultipleComponent]
public class AnimalField : MonoBehaviour
{
    [System.Serializable]
    public struct Obstacle { public string name; public Vector2 min, max; }       // x and z, in this object's space

    [Tooltip("Camp pieces near the animals. Move these if you move the pieces.")]
    public Obstacle[] obstacles;

    readonly List<AnimalRoam> animals = new List<AnimalRoam>();

    public void Join(AnimalRoam a) { if (!animals.Contains(a)) animals.Add(a); }
    public void Leave(AnimalRoam a) { animals.Remove(a); }

    /// <summary>True if an animal of this size can stand here without touching a camp piece.</summary>
    public bool ClearOfCamp(Vector2 p, float radius)
    {
        if (obstacles == null) return true;
        foreach (var o in obstacles)
        {
            float dx = Mathf.Max(o.min.x - p.x, 0f, p.x - o.max.x);
            float dz = Mathf.Max(o.min.y - p.y, 0f, p.y - o.max.y);
            if (dx * dx + dz * dz < radius * radius) return false;
        }
        return true;
    }

    /// <summary>True if the straight walk from a to b misses every camp piece.</summary>
    public bool ClearPath(Vector2 a, Vector2 b, float radius)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.2f));
        for (int i = 1; i <= steps; i++)
            if (!ClearOfCamp(Vector2.Lerp(a, b, i / (float)steps), radius)) return false;
        return true;
    }

    /// <summary>True if another animal is standing on the straight walk from a to b.</summary>
    public bool SomeoneInTheWay(AnimalRoam self, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        foreach (var o in animals)
        {
            if (o == null || o == self) continue;
            float gap = self.bodyRadius + o.bodyRadius + 0.1f;
            float t = Mathf.Clamp01(Vector2.Dot(o.Position - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
            if (t > 0f && (a + ab * t - o.Position).sqrMagnitude < gap * gap) return true;
        }
        return false;
    }

    /// <summary>True if stepping from 'from' to 'to' would bring this animal closer to another one that is already too near.</summary>
    public bool BumpsInto(AnimalRoam self, Vector2 from, Vector2 to)
    {
        foreach (var a in animals)
        {
            if (a == null || a == self) continue;
            float gap = self.bodyRadius + a.bodyRadius;
            float now = (a.Position - from).sqrMagnitude, next = (a.Position - to).sqrMagnitude;
            if (next < gap * gap && next < now) return true;
        }
        return false;
    }
}
