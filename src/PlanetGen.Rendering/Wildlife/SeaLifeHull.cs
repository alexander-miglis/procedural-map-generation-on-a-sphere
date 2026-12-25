using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// The shape of a body that lies along Z: its line above, its line below and half its width, all in lengths of the animal
/// and measured from the snout, 0, to the tip of the tail, 1.
/// </summary>
internal sealed class Hull
{
    public required float Length { get; init; }
    public required Line Top { get; init; }
    public required Line Bottom { get; init; }
    public required Line Wide { get; init; }

    /// <summary>How sharp the back and the belly are: 1 is round, 1.5 a keel, 0.6 a box.</summary>
    public float Ridge { get; init; } = 1;
    public float Keel { get; init; } = 1;

    /// <summary>Where it is widest, from the belly, 0, to the back, 1.</summary>
    public Line Waist { get; init; } = new(0, 0.5);

    /// <summary>
    /// How far back the corners of an open mouth are. The lines above and below then begin at the tips of the jaws, apart from each other.
    /// </summary>
    public float Gape { get; init; }

    /// <summary>Which place along it stands at z = 0.</summary>
    public float Centre { get; init; } = 0.5f;

    public float Z(float s) => (Centre - s) * Length;

    public float Along(float z) => Centre - z / Length;

    public float Middle(float s) => Bottom[s] + (Top[s] - Bottom[s]) * Waist[s];

    /// <param name="turn">0 is the back, 1 the belly down the left side, -1 the belly down the right.</param>
    public Vector3 At(float s, float turn)
    {
        float a = MathF.PI * MathF.Abs(turn), c = MathF.Cos(a), middle = Middle(s), edge = c >= 0 ? Ridge : Keel;
        float x = MathF.Pow(MathF.Max(0, MathF.Sin(a)), edge), y = MathF.Pow(MathF.Abs(c), edge);
        return new Vector3(MathF.Sign(turn) * Wide[s] * x, c >= 0 ? middle + (Top[s] - middle) * y : middle - (middle - Bottom[s]) * y,
                           Centre - s) * Length;
    }

    /// <summary>How high up the body that is, as in <see cref="Spot.H"/>.</summary>
    public float High(float turn)
    {
        float c = MathF.Cos(MathF.PI * turn);
        return MathF.Sign(c) * MathF.Pow(MathF.Abs(c), c >= 0 ? Ridge : Keel);
    }

    private float Turn(float h)
    {
        h = Math.Clamp(h, -1, 1);
        return MathF.Acos(MathF.Sign(h) * MathF.Pow(MathF.Abs(h), 1 / (h >= 0 ? Ridge : Keel))) / MathF.PI;
    }

    /// <param name="side">1 left, -1 right.</param>
    public Vector3 On(float s, float h, float side) => At(s, MathF.Max(Turn(h), 1e-4f) * side);

    public Vector3 Normal(float s, float h, float side)
    {
        float turn = Math.Clamp(Turn(h), 0.03f, 0.97f);
        Vector3 along = At(s + 0.01f, turn * side) - At(MathF.Max(s - 0.01f, 0), turn * side),
                round = At(s, (turn + 0.02f) * side) - At(s, (turn - 0.02f) * side);
        return Vector3.Normalize(Vector3.Cross(round, along)) * side;
    }

    /// <summary>How far the jaws push back what is at a height on the head.</summary>
    private float Jaw(float s, float h) => Gape <= 0 ? 0 : Gape * (1 - MathF.Pow(MathF.Abs(h), 1.5f)) * (1 - Ink.Smooth(0, Gape * 2.6f, s));

    /// <summary>A place on the rim of an open mouth: 0 is the middle of the upper jaw, 1 of the lower one.</summary>
    public Vector3 Lip(float turn) => At(0.006f + Jaw(0, High(turn)), turn);

    /// <summary>The skin from the snout to <paramref name="end"/>, closed at the snout; at the end it is as wide as the line says.</summary>
    /// <param name="scale">Repeats of the skin's texture against its true size.</param>
    /// <param name="crowd">How much closer the rows are at the head: 1 is evenly.</param>
    /// <param name="stations">Where the rows are, when they have to lie along the edges of a pattern. The snout and the end are added.</param>
    /// <param name="skew">How far back a row is bent at a height on the body.</param>
    /// <param name="pinch">How high the end is, against what the lines say. Under 1 it is an edge without any width, for a tail fin to hide.</param>
    /// <param name="level">That edge lies level.</param>
    /// <param name="shoulder">Where the row before the end is.</param>
    public void Draw(Flesh m, float end, int rows, int sides, float scale = 1, float crowd = 1.6f, float[]? stations = null,
                     Func<float, float, float>? skew = null, float pinch = 1, float? shoulder = null, bool level = false)
    {
        if (stations != null) rows = stations.Length + 4;
        // The last row but one still has the full height, or the tail fin would stand off the flesh.
        float before = shoulder ?? end - 0.02f;
        float girth = 0;
        for (int i = 0; i <= 10; i++) girth = MathF.Max(girth, (Top[i * 0.1f] - Bottom[i * 0.1f] + 2 * Wide[i * 0.1f]) * 0.8f * Length);
        float S(int r)
        {
            if (r <= 1) return r * 0.006f;
            if (r == rows - 1) return end;
            if (r == rows - 2) return before;
            if (stations != null) return stations[r - 2];
            float t = (r - 1f) / (rows - 3);
            return 0.006f + (before - 0.006f) * (0.4f * t + 0.6f * MathF.Pow(t, crowd));
        }
        float Bent(int r, int c)
        {
            float s = S(r), h = High(Round(c));
            return r == 0 ? Gape * 1.3f : s + (r == 1 ? Jaw(0, h) : Jaw(s, h)) + (r == 1 || r == rows - 1 || skew is null ? 0 : skew(s, h));
        }
        Vector3 Corner(int r, int c)
        {
            if (r == 0) return new Vector3(0, Middle(0), Centre - Gape * 1.3f) * Length;
            Vector3 p = At(Bent(r, c), Round(c));
            if (r == rows - 1 && pinch < 1)
                (p.X, p.Y) = (level ? p.X * pinch : 0, Middle(end) * Length + (level ? 0 : (p.Y - Middle(end) * Length) * pinch));
            return p;
        }
        float Round(int c) => c <= sides / 2 ? 2f * c / sides : 2f * c / sides - 2;
        m.Grid(rows, sides, Corner, (r, c) => new Vector2(Bent(r, c) * Length, MathF.Abs(Round(c)) * girth) * scale,
               (r, c) => new Vector2(Bent(r, c), High(Round(c))), wrap: true, flip: true, row: S);
    }
}

/// <summary>What is laid on a body rather than cut out of it: threads and spots, which would cost too many corners otherwise.</summary>
internal static class Inlay
{
    /// <summary>How far it stands off the skin, in lengths.</summary>
    private const float Off = 0.0019f;

    /// <summary>An oval that follows the skin, on both sides.</summary>
    /// <param name="tilt">How much higher its hind end lies, for each length along.</param>
    public static void Oval(Flesh m, Hull hull, float s, float h, float along, float high, float tilt, Vector4 ink, int sides = 16)
    {
        if (m.Lod == 2) return;
        if (m.Lod == 1) sides /= 2;
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            Vector3 Place(int r, int c)
            {
                float a = MathF.Tau * c / sides, q = r / 2f, ds = MathF.Cos(a) * along * q, at = s + ds, up = h + MathF.Sin(a) * high * q + tilt * ds;
                return hull.On(at, up, side) + hull.Normal(at, up, side) * (Off * 0.8f * hull.Length);
            }
            m.Grid(3, sides, Place, (r, c) => new(r * 0.02f, c * 0.01f), (r, _) => new(0, r / 2f), wrap: true, flip: side < 0);
            m.Paint(ink);
        }
    }

    /// <summary>A stripe along both sides.</summary>
    /// <param name="high">How high up the body it runs, along the body.</param>
    /// <param name="half">Half its width in lengths, from where it begins, 0, to where it ends, 1.</param>
    /// <param name="off">How far it stands off the skin, in lengths.</param>
    public static void Stripe(Flesh m, Hull hull, Line high, float from, float to, Line half, Vector4 ink, int pieces = 8, float off = Off)
    {
        if (m.Lod == 2) return;
        if (m.Lod == 1) pieces = Math.Max(2, pieces / 2);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            m.Grid(pieces + 1, 2, (r, c) =>
                   {
                       float t = r / (float)pieces, s = from + (to - from) * t, h = high[s];
                       Vector3 p = hull.On(s, h, side), n = hull.Normal(s, h, side), down = Vector3.Normalize(Vector3.Cross(n, Vector3.UnitZ)) * -side;
                       if (down.Y > 0) down = -down;
                       return p + (n * (r == 0 || r == pieces ? 0.45f * off : off) + down * ((c == 0 ? -1 : 1) * half[t])) * hull.Length;
                   },
                   (r, c) => new(r * 0.02f, c * 0.01f), (r, c) => new(r / (float)pieces, c), flip: side > 0);
            m.Paint(ink);
        }
    }

    /// <summary>Slits side by side down both flanks: the gills of a shark.</summary>
    public static void Slits(Flesh m, Hull hull, int count, float first, float step, float low, float high, float half, Vector4 ink, float bend = 0.007f)
    {
        if (m.Lod > 0) return;
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            for (int i = 0; i < count; i++)
            {
                float s = first + step * i;
                m.Begin(KitMaterial.Skin);
                m.Grid(4, 2, (r, c) =>
                       {
                           float t = r / 3f, h = high + (low - high) * t, at = s + bend * (1 - 4 * (t - 0.5f) * (t - 0.5f));
                           float wide = (c - 0.5f) * 2 * half * (r is 0 or 3 ? 0.3f : 1);
                           return hull.On(at + wide, h, side) + hull.Normal(at, h, side) * (Off * hull.Length);
                       },
                       (r, c) => new(r * 0.02f, c * 0.01f), (r, c) => new(r / 3f, c), flip: side < 0);
                m.Paint(ink);
            }
    }

    /// <summary>Spots strewn over both sides.</summary>
    /// <param name="where">Whether there is one at this place, s and h, and how large against the others.</param>
    /// <param name="side">1 only on the left, -1 only on the right.</param>
    public static void Spots(Flesh m, Hull hull, int count, float size, Vector4 ink, Func<float, float, float> where, int seed = 1, int sides = 5,
                             float uneven = 0.3f, int side = 0, float off = 0.5f * Off)
    {
        if (m.Lod > 0) return;
        m.Begin(KitMaterial.Skin);
        for (int i = 0; i < count; i++)
        {
            // Spread evenly without being a pattern.
            float a = 0.5f + seed * 0.317f + i * 0.7548777f, b = 0.5f + seed * 0.713f + i * 0.5698403f;
            float s = a - MathF.Floor(a), h = (b - MathF.Floor(b)) * 2 - 1, r = where(s, h) * size;
            if (r <= 0) continue;
            int on = side != 0 ? side : (i & 1) == 0 ? 1 : -1;
            r *= 1 + uneven * 2 * (Ink.Noise(new Vector3(i * 1.7f, seed, 0.5f)) - 0.5f);
            m.Patch(hull.On(s, h, on) + hull.Normal(s, h, on) * (off * hull.Length), hull.Normal(s, h, on), Vector3.UnitZ, r * hull.Length,
                    r * 0.85f * hull.Length, sides, uneven);
        }
        m.Paint(ink);
    }
}

/// <summary>The wave that runs down a body as it swims, and what it does to every point of it.</summary>
internal sealed class Wave
{
    private const int Steps = 64;
    private const float First = -0.6f, Last = 1.6f;
    private readonly Vector2[] _at = new Vector2[Steps + 1];
    private readonly float[] _turn = new float[Steps + 1];
    private readonly float _length, _centre;
    private readonly bool _upright;

    /// <param name="swing">How far each place swings to one side, in lengths.</param>
    /// <param name="waves">Waves on the body at a time.</param>
    /// <param name="upright">Up and down, as a whale's, instead of from side to side.</param>
    public Wave(float length, float centre, float phase, Func<float, float> swing, float waves, bool upright = false)
        : this(length, centre, s => swing(Math.Clamp(s, 0, 1)) * MathF.Sin(MathF.Tau * (waves * s - phase)), upright)
    {
    }

    /// <summary>Any curve that the middle of the body is to follow.</summary>
    /// <param name="aside">How far to the left of its line, or above it, each place is, in lengths.</param>
    /// <param name="skull">Ahead of here nothing bends.</param>
    public Wave(float length, float centre, Func<float, float> aside, bool upright, float skull = -1)
    {
        (_length, _centre, _upright) = (length, centre, upright);
        // Ahead of the snout and behind the tail it goes on straight.
        float X(float s) => s < 0 ? aside(0) + s * (aside(0.02f) - aside(0)) / 0.02f : s > 1 ? aside(1) + (s - 1) * (aside(1) - aside(0.98f)) / 0.02f : aside(s);
        float step = (Last - First) / Steps;
        for (int i = 0; i <= Steps; i++)
        {
            float s = MathF.Max(First + step * i, skull);
            _turn[i] = MathF.Atan((X(s + 0.01f) - X(s - 0.01f)) / 0.02f);
        }
        // Laid out along its own length, so that a body does not get longer as it bends.
        for (int i = 1; i <= Steps; i++)
        {
            float a = (_turn[i] + _turn[i - 1]) / 2;
            _at[i] = _at[i - 1] + new Vector2(MathF.Sin(a), MathF.Cos(a)) * step;
        }
        Vector2 middle = Place(0.4f).At;
        Vector2 shift = new Vector2(X(0.4f), 0.4f) - middle;
        for (int i = 0; i <= Steps; i++) _at[i] += shift;
    }

    private (Vector2 At, float Turn) Place(float s)
    {
        float f = Math.Clamp((s - First) / (Last - First) * Steps, 0, Steps - 0.001f);
        int i = (int)f;
        return (Vector2.Lerp(_at[i], _at[i + 1], f - i), _turn[i] + (_turn[i + 1] - _turn[i]) * (f - i));
    }

    public Vector3 Bend(Vector3 p)
    {
        var (at, turn) = Place(_centre - p.Z / _length);
        float aside = _upright ? p.Y : p.X, x = at.X * _length + aside * MathF.Cos(turn),
              z = (_centre - at.Y) * _length + aside * MathF.Sin(turn);
        return _upright ? new Vector3(p.X, x, z) : new Vector3(x, p.Y, z);
    }
}
