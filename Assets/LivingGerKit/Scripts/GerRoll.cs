using UnityEngine;

/// <summary>
/// The shapes behind the building animation: how a felt or cloth lies rolled up, how a rope lies in a coil, how both
/// come off onto the ger, and how a lattice wall folds. Only maths, no objects; GerBuild uses it.
///
/// All positions here are in "ger space": metres, x = east, y = north (the door is at -y), z = up.
/// Every point of a cloth or rope carries a mark (u, h, b, e):
///   u = how far along the cloth it is, h = its height above the surface it will lie on,
///   b = its place across the cloth,    e = where the cloth ends on this line across.
/// Everything with u smaller than "front" already lies on the ger. The rest is still in the roll, which touches the ger at "front".
///
/// Keep this file simple (no LINQ, no inline "out" variables): GerKit_Source/scripts/ger_roll.py compiles the same text
/// for Blender, so that the video, the Blender file and Unity all show the same movement.
/// </summary>
public static class GerRoll
{
    // kinds
    public const int Ring = 0;        // goes around the wall
    public const int Roof = 1;        // lies on the roof
    public const int Crown = 2;       // the crown cover: a square that is unrolled over the crown and then folded double
    public const int Line = 3;        // a rope along a line of points
    public const int Lattice = 4;     // a folding wall
    public const int Loop = 5;        // a lashing that is wound on

    // places in the list of numbers "k" that belongs to one cloth, rope or wall
    public const int Radius = 0;      // Ring, Loop: radius of the wall
    public const int Start = 1;       // Ring: angle where it starts (0 = door, east is positive). Lattice: angle of the edge that stays
    public const int Dir = 2;         // Ring, Roof, Crown: +1 or -1, which way it runs
    public const int Off = 3;         // Roof, Crown: height of the cloth above the roof poles
    public const int Pitch = 4;       // thickness of one layer in the roll
    public const int Core = 5;        // radius of the hole in the middle of the roll
    public const int Slope = 6;       // Roof, Crown: metres of cloth per metre seen from above
    public const int Settle = 7;      // Roof: over this distance behind the roll the hem drops into place
    public const int Flat = 8;        // Roof, Crown: height of the roll while it is still straight
    public const int Coil = 9;        // 1 = a rope coil instead of a roll
    public const int Folded = 10;     // Lattice: width when folded, as a part of the open width
    public const int Rise = 11;       // Lattice: slope of a lath, height / half a cell
    public const int Foot = 12;       // Lattice: height of the foot
    public const int Open = 13;       // Crown: when "front" is here, the whole square lies open; from here on it is folded
    public const int Crease = 14;     // Crown: where the fold is at the end
    public const int Axis = 15;       // Crown: height of the middle of the bend above the roof
    public const int Middle = 16;     // Crown: height of the middle of the felt above the roof

    const int CoilSteps = 1024;       // the coil table has this many rows of 4: length, turn angle, radius, height

    static float Clamp01(float x)
    {
        return x < 0f ? 0f : (x > 1f ? 1f : x);
    }

    public static float Smooth(float x)
    {
        x = Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    static float Dot(Vector3 a, Vector3 b)
    {
        return a.x * b.x + a.y * b.y + a.z * b.z;
    }

    static Vector3 Unit(Vector3 a)
    {
        float l = Mathf.Sqrt(Dot(a, a));
        return l > 1e-9f ? a * (1f / l) : a;
    }

    // ---- how a part travels from its pile to its place; t = 0 .. 1

    /// <summary>Where the part is, seen from its place: starts at "from", passes "over" (just before it goes in), ends at zero.</summary>
    public static Vector3 Carry(float t, Vector3 from, Vector3 over, float lift)
    {
        float a = Smooth(t / 0.75f);
        float b = Smooth((t - 0.6f) / 0.4f);
        return from * (1f - a) + over * (a * (1f - b)) + new Vector3(0f, 0f, lift * Mathf.Sin(a * 3.14159265f));
    }

    /// <summary>How much of its turn the part has made.</summary>
    public static float Turned(float t)
    {
        return Smooth((t - 0.08f) / 0.67f);
    }

    /// <summary>How much a roof roll bends over the roof while it lands.</summary>
    public static float Bend(float t)
    {
        return Smooth((t - 0.55f) / 0.45f);
    }

    /// <summary>The pace of unrolling: soft start and stop.</summary>
    public static float Ease(float t)
    {
        return 0.35f * Clamp01(t) + 0.65f * Smooth(t);
    }

    /// <summary>Height of the roof poles at this distance from the middle.</summary>
    static float Cone(float r)
    {
        return 1.765f + (2.93f - r) * 0.370892f;
    }

    static float RoofHeight(int kind, float x, float y, float off)
    {
        float r = Mathf.Sqrt(x * x + y * y);
        if (kind == Roof)
        {
            float q = r / 0.86f;
            return Cone(r) + off + (q < 1f ? 0.2f * (1f - q * q) : 0f);       // a roll that starts on the crown rides over it
        }
        float dome = Mathf.Max(2.63f, 2.875f - 0.27f * (r / 0.8f) * (r / 0.8f) + 0.034f);
        float outside = Cone(Mathf.Max(r, 0.86f)) + 0.074f;
        if (r < 0.80f) return dome + off;
        if (r > 0.95f) return outside + off;
        float w = (r - 0.80f) / 0.15f;
        return (1f - w) * Mathf.Max(2.63f, 2.639f) + w * outside + off;
    }

    /// <summary>The place where the cloth touches the ger at (u, b): point p, direction t in which it unrolls, n away from the ger, s across.</summary>
    public static void Frame(int kind, float[] k, float[] line, int points, float u, float b, float flex, out Vector3 p, out Vector3 t, out Vector3 n, out Vector3 s)
    {
        if (kind == Ring)
        {
            float a = k[Start] + k[Dir] * u / k[Radius];
            float c = Mathf.Cos(a);
            float d = Mathf.Sin(a);
            p = new Vector3(k[Radius] * d, -k[Radius] * c, b);
            t = new Vector3(k[Dir] * c, k[Dir] * d, 0f);
            n = new Vector3(d, -c, 0f);
            s = new Vector3(0f, 0f, 1f);
            return;
        }
        if (kind == Line)
        {
            // rows of 7: length, point, direction away from the ger
            int i = 0;
            while (i < points - 2 && u > line[(i + 1) * 7]) i++;
            int A = i * 7;
            int B = A + 7;
            float w = (u - line[A]) / (line[B] - line[A]);
            Vector3 pa = new Vector3(line[A + 1], line[A + 2], line[A + 3]);
            Vector3 pb = new Vector3(line[B + 1], line[B + 2], line[B + 3]);
            Vector3 na = new Vector3(line[A + 4], line[A + 5], line[A + 6]);
            Vector3 nb = new Vector3(line[B + 4], line[B + 5], line[B + 6]);
            p = pa + (pb - pa) * w;
            t = Unit(pb - pa);
            n = na + (nb - na) * Clamp01(w);
            n = Unit(n - t * Dot(n, t));
            s = new Vector3(n.y * t.z - n.z * t.y, n.z * t.x - n.x * t.z, n.x * t.y - n.y * t.x);
            p = p + s * b;
            return;
        }
        // Roof and Crown: u is measured on the ground plan, b is x
        float y = k[Dir] * u;
        float z = RoofHeight(kind, b, y, k[Off]);
        float slope = (RoofHeight(kind, b, y + 0.01f * k[Dir], k[Off]) - RoofHeight(kind, b, y - 0.01f * k[Dir], k[Off])) / 0.02f * flex;
        float len = Mathf.Sqrt(1f + slope * slope);
        p = new Vector3(b, y, k[Flat] + (z - k[Flat]) * flex);
        t = new Vector3(0f, k[Dir] / len, slope / len);
        n = new Vector3(0f, -k[Dir] * slope / len, 1f / len);
        s = new Vector3(1f, 0f, 0f);
    }

    /// <summary>
    /// The crown cover while its front corner is folded over to the back. The bend travels from that corner to the crease, wide at first
    /// and tight at the end. Like Frame, but for what is already folded over: upside down, on top of the rest.
    /// </summary>
    public static void FoldFrame(float[] k, float[] line, int points, float u, float b, float front, out Vector3 p, out Vector3 t, out Vector3 n, out Vector3 s)
    {
        float way = Smooth((front - k[Open]) / (k[Open] - k[Crease]));
        float bend = k[Open] + (k[Crease] - k[Open]) * way;
        float wide = 0.6f * way * (1f - way);                 // measured straight up, so that the edge of the crown does not show in the bend
        float round = k[Axis] - k[Middle] + wide;
        float turn = (u - bend) / round;
        if (turn <= 0f)
        {
            Frame(Crown, k, line, points, u, b, 1f, out p, out t, out n, out s);
            return;
        }
        if (turn >= 3.14159265f)
        {
            Frame(Crown, k, line, points, bend - (turn - 3.14159265f) * round, b, 1f, out p, out t, out n, out s);
            p = p + n * (2f * k[Axis]) + new Vector3(0f, 0f, 2f * wide);
            t = t * -1f;
            n = n * -1f;
            return;
        }
        Frame(Crown, k, line, points, bend, b, 1f, out p, out t, out n, out s);
        float c = Mathf.Cos(turn);
        float e = Mathf.Sin(turn);
        Vector3 up = n;
        Vector3 on = t;
        n = up * c - on * e;
        t = on * c + up * e;
        p = p + (up - n) * k[Axis] + new Vector3(0f, k[Dir] * e, 1f - c) * wide;
    }

    /// <summary>Table of a rope coil: "turns" loops from the inside out, then the next layer from the outside in, and so on.</summary>
    public static void MakeCoil(float length, float inner, float gap, int turns, float[] table)
    {
        float turn = 0f;
        float at = 0f;
        float step = length / (CoilSteps - 1);
        float middle = 0f;
        for (int i = 0; i < CoilSteps; i++)
        {
            float layer = Mathf.Floor(turn / turns);
            float part = turn - layer * turns;
            float half = Mathf.Floor(layer / 2f) * 2f;
            float r = inner + gap * (half == layer ? part : turns - part);
            float up = gap * 0.9f * (layer + Smooth((part - turns + 0.5f) * 2f));
            table[i * 4] = at;
            table[i * 4 + 1] = turn * 6.2831853f;
            table[i * 4 + 2] = r;
            table[i * 4 + 3] = up;
            middle = up * 0.5f;
            turn += step / (6.2831853f * r);
            at += step;
        }
        for (int i = 0; i < CoilSteps; i++) table[i * 4 + 3] -= middle;
    }

    static float CoilAt(float[] table, float length, int column)
    {
        float x = length / table[(CoilSteps - 1) * 4] * (CoilSteps - 1);
        if (x < 0f) x = 0f;
        if (x > CoilSteps - 1.001f) x = CoilSteps - 1.001f;
        int i = (int)x;
        float w = x - i;
        return table[i * 4 + column] * (1f - w) + table[i * 4 + 4 + column] * w;
    }

    /// <summary>Radius of the roll that is left when the cloth is laid up to "front".</summary>
    public static float RollRadius(float[] k, float[] coil, float front, float end)
    {
        float left = Mathf.Max(0f, end - front) * k[Slope];
        return k[Coil] > 0.5f ? CoilAt(coil, left, 2) : Mathf.Sqrt(k[Core] * k[Core] + left * k[Pitch] / 3.14159265f);
    }

    /// <summary>
    /// Shapes one cloth, rope or wall. home / homeN = points and normals when it is in place, mark = (u, h, b, e) of every point,
    /// localN = normals seen from the frame at their own place (LocalNormals). front = how far it is laid;
    /// flex = 0 while a roof roll is still straight, 1 when it bends over the roof.
    /// </summary>
    public static void Shape(int kind, float[] k, float[] line, int points, float[] coil, Vector3[] home, Vector3[] homeN, Vector4[] mark, Vector3[] localN,
                             int count, float front, float flex, Vector3[] outP, Vector3[] outN)
    {
        Vector3 p;
        Vector3 t;
        Vector3 n;
        Vector3 s;
        if (kind == Lattice)
        {
            Fold(k, home, homeN, mark, count, front, outP, outN);
            return;
        }
        if (kind == Loop)
        {
            // a lashing grows along itself: what is not wound on yet waits at the end that is
            for (int i = 0; i < count; i++)
            {
                outP[i] = home[i];
                outN[i] = homeN[i];
                if (mark[i].x <= front) continue;
                float a = front * 6.2831853f;
                float a0 = mark[i].x * 6.2831853f;
                float dr = 0.019f * (Mathf.Cos(a) - Mathf.Cos(a0));
                float dx = 0.045f * (Mathf.Sin(a) - Mathf.Sin(a0));
                float dz = 0.006f * (Mathf.Sin(2f * a) - Mathf.Sin(2f * a0));
                outP[i] = new Vector3(home[i].x + dx, home[i].y - dr, home[i].z + dz);
            }
            return;
        }

        float lastU = -1e9f;
        float lastB = -1e9f;
        p = new Vector3(0f, 0f, 0f);
        t = p;
        n = p;
        s = p;
        for (int i = 0; i < count; i++)
        {
            float u = mark[i].x;
            float h = mark[i].y;
            float b = mark[i].z;
            if (kind == Crown && u <= front)
            {
                outP[i] = home[i];
                outN[i] = homeN[i];
                if (u <= k[Crease] || front >= 2f * k[Open] - k[Crease] - 0.00001f) continue;
                FoldFrame(k, line, points, u, b, front, out p, out t, out n, out s);
                lastU = -1e9f;
                outP[i] = p + n * h;
                outN[i] = t * localN[i].x + n * localN[i].y + s * localN[i].z;
                continue;
            }
            if (u <= front)
            {
                outP[i] = home[i];
                outN[i] = homeN[i];
                if (k[Settle] > 0f && front - u < k[Settle])
                {
                    // just laid: still straight, the hem has not dropped yet
                    Frame(kind, k, line, points, u, b, flex, out p, out t, out n, out s);
                    lastU = -1e9f;
                    float w = Smooth((front - u) / k[Settle]);
                    Vector3 lies = p + n * h;
                    Vector3 stands = t * localN[i].x + n * localN[i].y + s * localN[i].z;
                    outP[i] = lies + (home[i] - lies) * w;
                    outN[i] = Unit(stands + (homeN[i] - stands) * w);
                }
                continue;
            }

            if (lastU != front || lastB != b)
            {
                Frame(kind, k, line, points, front, b, flex, out p, out t, out n, out s);
                lastU = front;
                lastB = b;
            }
            float left = Mathf.Max(0f, mark[i].w - front) * k[Slope];
            float d = (u - front) * k[Slope];
            float R;
            float r;
            float angle;
            float up = 0f;
            if (k[Coil] > 0.5f)
            {
                R = CoilAt(coil, left, 2);
                r = CoilAt(coil, left - d, 2);
                angle = CoilAt(coil, left, 1) - CoilAt(coil, left - d, 1);
                up = CoilAt(coil, left - d, 3) * Smooth(d / 0.5f);
                if (d > left) angle += (d - left) / r;
            }
            else
            {
                R = Mathf.Sqrt(k[Core] * k[Core] + left * k[Pitch] / 3.14159265f);
                r = Mathf.Sqrt(Mathf.Max(0.25f * k[Core] * k[Core], R * R - d * k[Pitch] / 3.14159265f));
                angle = 6.2831853f / k[Pitch] * (R - r);
            }
            float c = Mathf.Cos(angle);
            float e = Mathf.Sin(angle);
            Vector3 along = t * c + n * e;
            Vector3 away = n * c - t * e;
            // the middle of the roll is R above the ger; "away" points from the cloth to that middle
            outP[i] = p + n * R - away * (r - h) + s * up;
            outN[i] = along * localN[i].x + away * localN[i].y + s * localN[i].z;
        }
    }

    /// <summary>The normals as seen from the ger's surface at each point. Needed once, before Shape.</summary>
    public static void LocalNormals(int kind, float[] k, float[] line, int points, Vector3[] homeN, Vector4[] mark, int count, Vector3[] localN)
    {
        Vector3 p;
        Vector3 t;
        Vector3 n;
        Vector3 s;
        for (int i = 0; i < count; i++)
        {
            localN[i] = homeN[i];
            if (kind == Lattice || kind == Loop) continue;
            if (kind == Crown) FoldFrame(k, line, points, mark[i].x, mark[i].z, 2f * k[Open] - k[Crease], out p, out t, out n, out s);
            else Frame(kind, k, line, points, mark[i].x, mark[i].z, 1f, out p, out t, out n, out s);
            localN[i] = new Vector3(Dot(homeN[i], t), Dot(homeN[i], n), Dot(homeN[i], s));
        }
    }

    /// <summary>
    /// A lattice wall, open = 0 (folded) to 1. The laths keep their length and turn on their knots, so a folded wall is narrow and tall.
    /// mark = (angle and height of the middle of the lath, -, +1 / -1 which way the lath leans, 0 for a knot).
    /// </summary>
    static void Fold(float[] k, Vector3[] home, Vector3[] homeN, Vector4[] mark, int count, float open, Vector3[] outP, Vector3[] outN)
    {
        float wide = k[Folded] + (1f - k[Folded]) * open;
        float rise = k[Rise];
        float tall = Mathf.Sqrt(1f + rise * rise - wide * wide) / rise;
        float turn = Mathf.Atan2(rise * tall, wide) - Mathf.Atan2(rise, 1f);
        for (int i = 0; i < count; i++)
        {
            float r = Mathf.Sqrt(home[i].x * home[i].x + home[i].y * home[i].y);
            float a = Mathf.Atan2(home[i].x, -home[i].y);
            float q = turn * mark[i].w;
            float c = Mathf.Cos(q);
            float e = Mathf.Sin(q);
            float du = (a - mark[i].x) * k[Radius];
            float dz = home[i].z - mark[i].y;
            float a1 = k[Start] + (mark[i].x - k[Start]) * wide + (du * c - dz * e) / k[Radius];
            float z1 = k[Foot] + (mark[i].y - k[Foot]) * tall + du * e + dz * c;
            outP[i] = new Vector3(r * Mathf.Sin(a1), -r * Mathf.Cos(a1), z1);
            float nu = homeN[i].x * Mathf.Cos(a) + homeN[i].y * Mathf.Sin(a);
            float nr = homeN[i].x * Mathf.Sin(a) - homeN[i].y * Mathf.Cos(a);
            float nz = homeN[i].z;
            float mu = nu * c - nz * e;
            float mz = nu * e + nz * c;
            outN[i] = new Vector3(mu * Mathf.Cos(a1) + nr * Mathf.Sin(a1), mu * Mathf.Sin(a1) - nr * Mathf.Cos(a1), mz);
        }
    }
}
