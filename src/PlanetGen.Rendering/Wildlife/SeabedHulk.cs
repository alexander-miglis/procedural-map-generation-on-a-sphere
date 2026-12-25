using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A place where the planking has been stove in, in stations and shares of the height.</summary>
/// <param name="Side">+1 to port (+X), -1 to starboard.</param>
/// <param name="Long">Half its length and <paramref name="High"/> half its height, in the same measures.</param>
internal readonly record struct Hole(float Side, float U, float H, float Long, float High);

/// <summary>
/// What the sea has left of a wooden hull. Every strake is made of separate planks with an inside, an outside
/// and edges, and ends where it broke, so one can look into a hole from both sides and swim through it.
/// Stations u run from -1 at the stern to 1 at the bow and h from 0 at the keel to 1 at the sheer.
/// </summary>
internal sealed class Hulk(SeabedMesh m, HullForm form, Matrix4x4 place, int strakes, int salt, int lod)
{
    private const float Buried = -0.5f;

    /// <summary>The stations it still reaches to; short of -1 and 1 where it broke in two.</summary>
    public float From { get; init; } = -1;
    public float To { get; init; } = 1;
    public Hole[] Holes { get; init; } = [];

    /// <summary>Share of the planks that have come off.</summary>
    public float Loose { get; init; } = 0.06f;

    /// <summary>How high the planking still reaches at a station.</summary>
    public Func<float, float> Top { get; init; } = static _ => 1.2f;

    public float Thick { get; init; } = 0.07f;
    public bool Clinker { get; init; }

    public uint Wood { get; init; } = Pale;

    /// <summary>Oak that has lost its colour to the water.</summary>
    public static readonly uint Pale = Hue.Of(0.98f, 1, 1);

    public Matrix4x4 Place => place;

    /// <summary>Half the beam, metres.</summary>
    public float Size => form.HalfBeam;

    public bool Missing(float u, float h, float side) => Gone(u, h, side, Math.Clamp((int)(h * strakes), 0, strakes - 1));

    /// <summary>A hull at rest on the ground: turned, then let down till its lowest point is this deep.</summary>
    public static Matrix4x4 Settle(HullForm form, Matrix4x4 turn, float sink, Vector3 at, float from = -1, float to = 1)
    {
        float low = float.MaxValue;
        for (int i = 0; i <= 12; i++)
            for (int j = 0; j <= 6; j++)
            {
                Vector3 p = form.At(from + (to - from) * i / 12f, j / 6f);
                low = MathF.Min(low, MathF.Min(Vector3.Transform(p, turn).Y, Vector3.Transform(p with { X = -p.X }, turn).Y));
            }
        return turn * Matrix4x4.CreateTranslation(at.X, -low - sink, at.Z);
    }

    // ---- the surface ----

    private Vector3 Outward(float u, float h)
    {
        Vector3 along = form.At(MathF.Min(1, u + 0.02f), h) - form.At(MathF.Max(-1, u - 0.02f), h), up = form.At(u, MathF.Min(1, h + 0.03f)) - form.At(u, MathF.Max(0, h - 0.03f));
        Vector3 n = Vector3.Cross(up, along);
        return n.LengthSquared() < 1e-10f ? Vector3.UnitX : Vector3.Normalize(n);
    }

    /// <summary>A point of the hull in the ship's own measures.</summary>
    /// <param name="inset">How far in from the outer face of the planks.</param>
    public Vector3 On(float u, float h, float side, float inset = 0)
    {
        Vector3 p = form.At(u, h) - Outward(u, h) * inset;
        return new Vector3(MathF.Max(0, p.X) * side, p.Y, p.Z);
    }

    /// <summary>Where a point of the hull is on the sea floor, and which way is out.</summary>
    public (Vector3 At, Vector3 Out) Outside(float u, float h, float side)
    {
        Vector3 n = Outward(u, h);
        return (Vector3.Transform(On(u, h, side), place), Vector3.TransformNormal(new Vector3(n.X * side, n.Y, n.Z), place));
    }

    private float High(float u, float h, float side) => Vector3.Transform(On(u, h, side), place).Y;

    private bool Gone(float u, float h, float side, int strake)
    {
        if (strake < 0) return false;
        float own = strake * 3.7f, jag = Growing.Noise(new Vector3(own, u * 5, side * 11), salt);
        if (From > -1 && u < From + 0.16f * Growing.Noise(new Vector3(own, 1, side), salt + 1)) return true;
        if (To < 1 && u > To - 0.16f * Growing.Noise(new Vector3(own, 2, side), salt + 1)) return true;
        if (h > Top(u) + 0.22f * (jag - 0.5f)) return true;
        foreach (Hole hole in Holes)
        {
            if (hole.Side != side) continue;
            float a = (u - hole.U) / hole.Long, b = (h - hole.H) / hole.High;
            if (a * a + b * b < 1 + 1.4f * (jag - 0.5f)) return true;
        }
        // Planks are butted, each strake at places of its own.
        int plank = (int)MathF.Floor((u + 1) * 2.2f + strake * 0.37f % 1);
        var rng = new MoverRng(strake * 64 + plank, salt * 2 + (side > 0 ? 1 : 0));
        return rng.Next() < Loose || High(u, h, side) < Buried;
    }

    /// <summary>
    /// Colour of old wood under water: weed where light falls on it, black where worms and mud have been, and
    /// silt on whatever lies level.
    /// </summary>
    public static uint Aged(Vector3 at, Vector3 normal, uint wood)
    {
        float a = Growing.Noise(at * 0.9f, 41), b = Growing.Noise(at * 2.1f, 42), up = normal.Y;
        uint c = Hue.Mix(wood, Hue.Of(0.66f, 0.94f, 0.58f), Growing.Step(0.46f, 0.72f, a) * (0.50f + 0.35f * up));
        c = Hue.Mix(c, Hue.Of(0.56f, 0.60f, 0.66f), Growing.Step(0.55f, 0.8f, b) * 0.7f);
        c = Hue.Mix(c, Hue.Of(1, 0.97f, 0.86f), Growing.Step(0.5f, 1, up) * 0.35f);
        return Hue.Mix(c, Hue.Of(0.62f, 0.62f, 0.54f), Growing.Step(0.7f, -0.2f, at.Y) * 0.5f);
    }

    private uint Aged(Vector3 local, Vector3 normal) => Aged(Vector3.Transform(local, place), Vector3.TransformNormal(normal, place), Wood);

    /// <summary>A quadrilateral with its face to one side.</summary>
    private void Facing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 toward, uint tint)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), toward) >= 0) m.Flat([a, b, c, d], tint);
        else m.Flat([d, c, b, a], tint);
    }

    // ---- what it is made of ----

    /// <summary>A timber along a line, with blunt ends where one gets near enough to see them.</summary>
    private void Timber(Vector3[] path, float ra, float rb, Vector3 lit, int sides, bool start = true)
    {
        int n = path.Length;
        List<Vector3> line = [.. path];
        if (lod == 0)
        {
            line.Add(path[^1] + Vector3.Normalize(path[^1] - path[^2]) * rb * 0.35f);
            if (start) line.Insert(0, path[0] + Vector3.Normalize(path[0] - path[1]) * ra * 0.35f);
        }
        else sides = Math.Max(3, sides - 1);
        m.Stem([.. line], k => float.Lerp(ra, rb, Math.Clamp(k / (n - 1f), 0, 1)), k => Hue.Shade(Aged(line[k], lit), 1.05f), sides, startPoint: true);
    }

    public void Planks()
    {
        m.Push(place);
        m.With(KitMaterial.Planks);
        int rows = lod switch { 0 => strakes, 1 => (strakes + 1) / 2, _ => 3 }, pieces = lod switch { 0 => 12, 1 => 7, _ => 4 };
        float[] stations = [-1, .. Enumerable.Range(1, pieces - 1).Select(k => MathF.Sin(MathF.PI * (k / (float)pieces - 0.5f))), 1];
        // All strakes bend at the same stations and are straight between them, wherever a plank ends.
        Vector3 Bent(float u, float h, float side, float inset)
        {
            int k = 0;
            while (k + 2 < stations.Length && stations[k + 1] <= u) k++;
            return Vector3.Lerp(On(stations[k], h, side, inset), On(stations[k + 1], h, side, inset), (u - stations[k]) / (stations[k + 1] - stations[k]));
        }
        // From afar a strake is two sheets with the same corners, or they would cut through each other.
        float step = Clinker && lod == 0 ? 0.035f : lod == 2 ? 0 : 0.004f, lap = lod == 2 ? 0 : 0.07f, thick = lod == 2 ? 0.006f : Thick, length = form.At(1, 1).Z - form.At(-1, 1).Z;
        foreach (float side in (ReadOnlySpan<float>)[1, -1])
        {
            List<(float A, float B)>[] left = [.. Enumerable.Range(0, rows).Select(j => Runs(j, (j + 0.5f) / rows, side, lod == 0 ? 72 : 40))];
            // Whether an edge lies bare: the strake next to it is not there all the way.
            bool Open(float from, float to, int strake) =>
                strake >= 0 && (strake == rows || !left[strake].Any(run => run.A <= MathF.Max(-1, from - 0.05f) && run.B >= MathF.Min(1, to + 0.05f)));
            for (int j = 0; j < rows; j++)
            {
                // It laps a little over the one below, as a clinker hull does.
                float low = MathF.Max(0, (j - lap) / rows), high = (j + 1f) / rows, own = 0.86f + 0.24f * Growing.Noise(new Vector3(j * 2.3f, side, 0), salt + 9);
                foreach ((float a, float b) in left[j])
                {
                    List<float> bends = [a, .. stations.Where(u => u > a + 0.003f && u < b - 0.003f), b];
                    int n = bends.Count;
                    bool brokenA = a > -1, brokenB = b < 1;
                    // Broken across at a slant.
                    float slant = lod == 2 ? 0 : 0.045f, sa = slant * (Growing.Noise(new Vector3(j * 5.1f, a * 9, 1), salt) - 0.5f) * 2, sb = slant * (Growing.Noise(new Vector3(j * 5.1f, b * 9, 2), salt) - 0.5f) * 2;
                    float U(int r, int c)
                    {
                        float skew = c == 0 ? 1 : -1;
                        return r == 0 && brokenA ? Math.Clamp(a + skew * sa, -1, bends[1] - 0.002f) : r == n - 1 && brokenB ? Math.Clamp(b + skew * sb, bends[n - 2] + 0.002f, 1) : bends[r];
                    }
                    Vector3 Outer(int r, int c) => Bent(U(r, c), c == 0 ? low : high, side, c == 0 ? -step : 0);
                    Vector3 Inner(int r, int c) => Bent(U(r, c), (j + c) / (float)rows, side, thick);
                    uint Tone(int r, int c, float face) => Hue.Shade(Aged(Outer(r, c), new Vector3(face * side, 0, 0)), own * (c == 1 && Clinker ? 0.76f : 1) * (face < 0 ? 0.82f : 1));
                    Vector2 Uv(int r, int c) => new(U(r, c) * length / 2, c * 0.27f + j * 0.31f);
                    m.Skin(n, 2, Outer, (r, c) => Tone(r, c, 1), wrap: false, inside: side > 0, uv: Uv);
                    m.Skin(n, 2, Inner, (r, c) => Tone(r, c, -1), wrap: false, inside: side < 0, uv: Uv);
                    if (lod == 2) continue;
                    for (int r = 0; r + 1 < n; r++)
                    {
                        if (Clinker && lod == 0 || Open(U(r, 0), U(r + 1, 0), j - 1))
                            Facing(Outer(r, 0), Outer(r + 1, 0), Inner(r + 1, 0), Inner(r, 0), Outer(r, 0) - Outer(r, 1), Hue.Shade(Tone(r, 0, 1), 0.7f));
                        if (Open(U(r, 1), U(r + 1, 1), j + 1))
                            Facing(Outer(r, 1), Outer(r + 1, 1), Inner(r + 1, 1), Inner(r, 1), Outer(r, 1) - Outer(r, 0), Hue.Shade(Tone(r, 1, 1), 1.25f));
                    }
                    if (brokenA || MathF.Abs(Outer(0, 1).X) > 0.1f) Facing(Outer(0, 0), Outer(0, 1), Inner(0, 1), Inner(0, 0), Outer(0, 0) - Outer(1, 0), Hue.Shade(Tone(0, 0, 1), 1.15f));
                    if (brokenB) Facing(Outer(n - 1, 0), Outer(n - 1, 1), Inner(n - 1, 1), Inner(n - 1, 0), Outer(n - 1, 0) - Outer(n - 2, 0), Hue.Shade(Tone(n - 1, 0, 1), 1.15f));
                }
            }
        }
        m.Pop();
    }

    /// <summary>The stretches of a strake that are still there.</summary>
    private List<(float A, float B)> Runs(int strake, float h, float side, int cells)
    {
        var runs = new List<(float, float)>();
        int start = -1;
        for (int i = 0; i <= cells; i++)
        {
            bool there = i < cells && !Gone(From + (To - From) * (i + 0.5f) / cells, h, side, strake);
            if (there && start < 0) start = i;
            if (there || start < 0) continue;
            if (i - start > 2) runs.Add((From + (To - From) * start / cells, From + (To - From) * i / cells));
            start = -1;
        }
        return runs;
    }

    /// <summary>The flat stern of a big ship, plank for plank.</summary>
    public void Transom()
    {
        m.Push(place);
        m.With(KitMaterial.Planks);
        int rows = lod switch { 0 => strakes, 1 => (strakes + 1) / 2, _ => 3 };
        for (int j = 0; j < rows; j++)
        {
            Vector3 a = form.At(-1, j / (float)rows), b = form.At(-1, (j + 1f) / rows), inwards = new(0, 0, Thick);
            if (b.X < 0.05f || lod == 0 && j % 5 == 3) continue;
            Vector3 a2 = a with { X = -a.X }, b2 = b with { X = -b.X };
            uint tone = Hue.Shade(Aged((a + b) / 2, -Vector3.UnitZ), 0.86f + 0.24f * Growing.Noise(new Vector3(j * 2.7f, 0, 0), salt + 3));
            Facing(a, b, b2, a2, -Vector3.UnitZ, tone);
            Facing(a + inwards, b + inwards, b2 + inwards, a2 + inwards, Vector3.UnitZ, Hue.Shade(tone, 0.75f));
            if (lod == 0) Facing(a, b, b + inwards, a + inwards, Vector3.UnitX, tone);
            if (lod == 0) Facing(a2, b2, b2 + inwards, a2 + inwards, -Vector3.UnitX, tone);
            if (lod == 0) Facing(b, b2, b2 + inwards, b + inwards, Vector3.UnitY, tone);
            if (lod == 0) Facing(a, a2, a2 + inwards, a + inwards, -Vector3.UnitY, Hue.Shade(tone, 0.7f));
        }
        m.Pop();
    }

    /// <summary>The frames inside the planks. They hold out longest.</summary>
    /// <param name="apart">Metres from one to the next.</param>
    /// <param name="stand">The share of them that still reach the sheer.</param>
    public void Ribs(float apart, float thick, float stand)
    {
        m.Push(place);
        m.With(KitMaterial.Timber);
        float length = form.At(1, 0.5f).Z - form.At(-1, 0.5f).Z, du = 2 * apart / length * (lod == 0 ? 1 : lod == 1 ? 1.6f : 3);
        int steps = lod switch { 0 => 4, 1 => 3, _ => 2 }, index = 0;
        for (float u = MathF.Max(From, -0.92f) + 0.02f; u < MathF.Min(To, 0.92f); u += du, index++)
            foreach (float side in (ReadOnlySpan<float>)[1, -1])
            {
                var rng = new MoverRng(index * 2 + (side > 0 ? 1 : 0), salt + 77);
                float top = rng.Next() < stand ? rng.Range(0.94f, 1.04f) : rng.Range(0.35f, 0.85f), low = 0.02f;
                while (low < top && High(u, low, side) < -0.3f) low += 0.06f;
                if (top - low < 0.12f) continue;
                var path = new Vector3[steps + 1];
                for (int k = 0; k <= steps; k++)
                {
                    float h = low + (top - low) * k / steps;
                    path[k] = On(u, MathF.Min(1, h), side, Thick + thick * 0.8f) + new Vector3(0, MathF.Max(0, h - 1) * 3, 0);
                }
                float r = thick * (lod == 0 ? 1 : lod == 1 ? 1.3f : 2);
                Timber(path, r * 1.15f, r * 0.85f, new Vector3(-side, 0.2f, 0), 4, false);
            }
        m.Pop();
    }

    /// <summary>The keel, and the posts that rise from it fore and aft.</summary>
    public void Backbone(float thick)
    {
        var path = new List<Vector3>();
        int steps = lod == 2 ? 2 : 4;
        Vector3 Post(float end, float t)
        {
            Vector3 p = form.At(end, 0), q = form.At(end, 1);
            float y = float.Lerp(p.Y, q.Y, t);
            return new Vector3(0, y, end < 0 ? form.Stern(y) - thick * 0.6f : form.Bow(y) + thick * 0.6f);
        }
        if (From <= -1) for (int i = steps; i > 0; i--) path.Add(Post(-1, i / (float)steps * 1.04f));
        for (int i = 0; i <= steps + 2; i++)
        {
            float u = From + (To - From) * i / (steps + 2f);
            path.Add(form.At(u, 0) with { X = 0 } - new Vector3(0, thick * 0.5f, 0));
        }
        if (To >= 1) for (int i = 1; i <= steps; i++) path.Add(Post(1, i / (float)steps * 1.04f));
        m.Push(place);
        m.With(KitMaterial.Timber);
        Timber([.. path], thick, thick, Vector3.UnitY, 5);
        m.Pop();
    }

    /// <summary>A timber along the hull: a rail, a wale, a stringer.</summary>
    public void Along(float h, float from, float to, float side, float inset, float thick)
    {
        int n = Math.Max(2, (int)((to - from) * (lod == 0 ? 6 : 4)));
        var path = new Vector3[n + 1];
        for (int i = 0; i <= n; i++) path[i] = On(from + (to - from) * i / n, h, side, inset);
        m.Push(place);
        m.With(KitMaterial.Timber);
        Timber(path, thick, thick, Vector3.UnitY, 4);
        m.Pop();
    }

    /// <summary>A deck of which part has fallen in: beams from side to side, and planks along them.</summary>
    /// <param name="left">Share of the planks that still lie there.</param>
    /// <param name="through">How far the beams stick out of the hull.</param>
    public void Deck(float y, float from, float to, float left, int beams, float through = 0)
    {
        if (lod == 2 && left < 0.6f) return;
        m.Push(place);
        m.With(KitMaterial.Timber);
        if (lod == 1) beams = (beams + 1) / 2;
        for (int i = 0; i < beams && lod < 2; i++)
        {
            Vector3 p = form.AtHeight(from + (to - from) * (i + 0.5f) / beams, y);
            if (p.X < 0.3f) continue;
            float x = p.X + (through > 0 ? through : -Thick - 0.08f);
            m.Bar(p with { X = x }, p with { X = -x }, new Vector3(0, 0, 0.10f), new Vector3(0, 0.11f, 0), Aged(p with { X = 0 }, Vector3.UnitY), 1, lod == 0 || through > 0 ? 2 : 0);
        }
        m.With(KitMaterial.Planks);
        float half = Math.Max(form.AtHeight(from, y).X, form.AtHeight(to, y).X), wide = lod == 0 ? 0.44f : lod == 1 ? 0.9f : 1.6f;
        for (float side = -half; side < half; side += wide)
        {
            float x = side + wide / 2, a = float.NaN;
            const int cells = 12;
            for (int i = 0; i <= cells; i++)
            {
                float u = from + (to - from) * (i + 0.5f) / cells;
                bool there = i < cells && form.AtHeight(u, y).X > MathF.Abs(x) + wide * 0.5f + Thick + 0.12f && Growing.Noise(new Vector3(x * 1.9f, u * 7, y), salt + 21) < 0.25f + 0.5f * left;
                if (there && float.IsNaN(a)) a = u;
                if (there || float.IsNaN(a)) continue;
                Vector3 p = form.AtHeight(a, y) with { X = x }, q = form.AtHeight(u, y) with { X = x };
                float sag = 0.10f * (Growing.Noise(new Vector3(x * 3, a * 5, 1), salt + 22) - 0.5f);
                if (q.Z - p.Z > 0.5f)
                    m.Bar(p + new Vector3(0, 0.14f + sag, 0), q + new Vector3(0, 0.14f - sag, 0), new Vector3(wide * 0.47f, 0, 0), new Vector3(0, 0.03f, 0), Aged(p, Vector3.UnitY));
                a = float.NaN;
            }
        }
        m.Pop();
    }
}
