using UnityEngine;

/// <summary>The way something flies out of the container: a smooth curve through a few points. GerBuild (the ger's parts)
/// and GerCamp (everything else) use it.</summary>
public static class GerWay
{
    /// <summary>The place on the curve at <paramref name="a"/>, 0..1, at an even pace.</summary>
    public static Vector3 Along(Vector3[] p, float a)
    {
        int last = p.Length - 1;
        float whole = 0f;
        for (int i = 0; i < last; i++) whole += Length(p, i);
        float want = Mathf.Clamp01(a) * whole;
        int s = 0;
        while (s < last - 1 && want > Length(p, s)) { want -= Length(p, s); s++; }
        float l = Length(p, s), u = want / l, u2 = u * u, u3 = u2 * u;
        return p[s] * (2f * u3 - 3f * u2 + 1f) + p[s + 1] * (3f * u2 - 2f * u3)
             + (Slope(p, s) * (u3 - 2f * u2 + u) + Slope(p, s + 1) * (u3 - u2)) * l;
    }

    /// <summary>How big it is at <paramref name="k"/>, 0..1 of its flight: small in the container's doorway, soon its own size.</summary>
    public static float Size(float k) => Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, k / 0.22f));

    private static float Length(Vector3[] p, int i) => Mathf.Max(0.001f, (p[i + 1] - p[i]).magnitude);

    private static Vector3 Slope(Vector3[] p, int i)
    {
        int a = Mathf.Max(0, i - 1), b = Mathf.Min(p.Length - 1, i + 1);
        float l = 0f;
        for (int j = a; j < b; j++) l += Length(p, j);
        return (p[b] - p[a]) / l;
    }
}
