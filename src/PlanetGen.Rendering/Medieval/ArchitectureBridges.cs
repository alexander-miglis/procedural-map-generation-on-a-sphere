// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What a bridge is built like.</summary>
public enum BridgeStyle
{
    /// <summary>Plank deck on braced timber bents.</summary>
    Timber,
    /// <summary>Stone arches on piers with pointed cutwaters.</summary>
    Stone,
    /// <summary>The same, carrying two rows of houses and a gate tower. Needs a Width of eight metres or more.</summary>
    City
}

/// <summary>
/// A bridge to be built. The road runs along z, from z = -Span/2 to z = +Span/2; y = 0 is the water.
/// </summary>
/// <param name="Span">From abutment to abutment, metres.</param>
/// <param name="Width">Clear width of the deck between the parapets.</param>
/// <param name="Deck">Height of the road above the water in the middle.</param>
/// <param name="Start">Height of the road at the -z end. The deck meets it exactly.</param>
/// <param name="End">Height of the road at the +z end.</param>
/// <param name="Depth">How far down the piers go below the water.</param>
public readonly record struct BridgeSpec(float Span, float Width, float Deck, float Start, float End, BridgeStyle Style, float Depth = 4)
{
    /// <summary>
    /// Height of the road at a place along the bridge, for whatever drives over it.
    /// </summary>
    public float RoadAt(float z)
    {
        float s = Math.Clamp(z + Span / 2, 0, Span), up = Ramp(Start), down = Ramp(End);
        if (s < up) return Ease(Start, s / up);
        if (Span - s < down) return Ease(End, (Span - s) / down);
        return Deck;
    }

    /// <summary>Length of the climb from one end: no steeper than an ox can pull, if there is room.</summary>
    internal float Ramp(float from) => Math.Clamp(MathF.Abs(Deck - from) * 11, 0.5f, Span * 0.47f);

    private float Ease(float from, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return from + (Deck - from) * t * t * (3 - 2 * t);
    }
}

public static partial class Architecture
{
    /// <summary>
    /// A bridge. The number of arches or bents follows from the span and the height there is for them.
    /// </summary>
    public static KitMesh Bridge(int seed, BridgeSpec spec, int lod = Near)
    {
        spec = spec with { Span = Math.Max(4, spec.Span), Width = Math.Max(1.5f, spec.Width), Depth = Math.Max(0.6f, spec.Depth) };
        return spec.Style == BridgeStyle.Timber ? TimberBridge(seed, spec, lod) : StoneBridge(seed, spec, lod);
    }

    private static KitMesh TimberBridge(int seed, BridgeSpec spec, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("timber bridge", seed, lod) { Damp = false, Tidal = true };
        uint oak = Times(Choose(rng, [Rgb(0.95f, 0.93f, 0.90f), Rgb(0.80f, 0.70f, 0.60f), Rgb(0.66f, 0.56f, 0.48f)]), Draw(rng, 0.88f, 1)), under = Times(oak, 0.8f);
        float hw = spec.Width / 2, hl = spec.Span / 2, thick = 0.13f;
        int bays = Math.Max(1, (int)MathF.Round(spec.Span / 5));

        // The deck, cut finely where the road climbs and hardly at all where it is level.
        List<float> cuts = Stations(spec, m.Pick(16, 8, 5));
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            float a = cuts[i], b = cuts[i + 1], ya = spec.RoadAt(a), yb = spec.RoadAt(b);
            Vector3 drop = new(0, -thick, 0);
            Vector3 p = new(-hw, ya, a), q = new(hw, ya, a), r = new(hw, yb, b), s = new(-hw, yb, b);
            m.Quad(KitMaterial.Planks, oak, s, r, q, p, Vector3.UnitX);
            m.Quad(KitMaterial.Planks, under, p + drop, q + drop, r + drop, s + drop, Vector3.UnitX);
            m.Quad(KitMaterial.Timber, oak, r + drop, q + drop, q, r, q - r);
            m.Quad(KitMaterial.Timber, oak, p + drop, s + drop, s, p, s - p);
            if (i == 0) m.Quad(KitMaterial.Timber, oak, q + drop, p + drop, p, q, Vector3.UnitX);
            if (i == cuts.Count - 2) m.Quad(KitMaterial.Timber, oak, s + drop, r + drop, r, s, Vector3.UnitX);
        }
        int rows = spec.Width > 4.5f ? 3 : 2;
        for (int i = 0; i <= bays; i++)
        {
            float z = -hl + spec.Span * i / bays;
            // The bents at the ends stand on the bank.
            z = Math.Clamp(z, -hl + 0.2f, hl - 0.2f);
            float top = spec.RoadAt(z) - thick - 0.02f, cap = top - (m.Far ? 0 : 0.52f), spread = 0.09f;
            for (int k = 0; k < rows; k++)
            {
                float t = rows == 1 ? 0 : 2 * k / (rows - 1f) - 1, x = t * (hw - 0.25f), foot = x * (1 + spread * (cap + spec.Depth) / hw * 0.6f);
                if (cap > -spec.Depth + 0.3f)
                {
                    // Cut at the tide so that the wet part can be dark.
                    var low = new Vector3(foot, -spec.Depth, z);
                    var high = new Vector3(x, cap + 0.02f, z);
                    float w = 0.3f, at = (0.7f + spec.Depth) / (cap + spec.Depth);
                    if (!m.Far && at is > 0.1f and < 0.9f)
                    {
                        Vector3 mark = Vector3.Lerp(low, high, at);
                        m.Beam(KitMaterial.Timber, under, low, mark, w, w, false);
                        m.Beam(KitMaterial.Timber, under, mark, high, w, w, false);
                    }
                    else m.Beam(KitMaterial.Timber, under, low, high, w, w, false);
                }
                if (m.Far || i == bays) continue;
                // Stringers from bent to bent.
                float z1 = Math.Clamp(-hl + spec.Span * (i + 1) / bays, -hl + 0.2f, hl - 0.2f), y1 = spec.RoadAt(z1) - thick - 0.02f, mid = (z + z1) / 2, ym = spec.RoadAt(mid) - thick - 0.02f;
                m.Beam(KitMaterial.Timber, under, new(x, top - 0.11f, z), new(x, ym - 0.11f, mid), 0.2f, 0.24f);
                m.Beam(KitMaterial.Timber, under, new(x, ym - 0.11f, mid), new(x, y1 - 0.11f, z1), 0.19f, 0.24f);
            }
            if (m.Far) continue;
            m.Beam(KitMaterial.Timber, under, new(-hw - 0.2f, cap + 0.15f, z), new(hw + 0.2f, cap + 0.15f, z), 0.34f, 0.3f);
            if (cap < 1.3f || !m.Near) continue;
            float brace = Math.Max(-spec.Depth + 0.2f, -0.6f);
            m.Beam(KitMaterial.Timber, under, new(-hw + 0.1f, brace, z + 0.19f), new(hw - 0.3f, cap - 0.1f, z + 0.19f), 0.14f, 0.14f);
            m.Beam(KitMaterial.Timber, under, new(hw - 0.1f, brace, z - 0.19f), new(-hw + 0.3f, cap - 0.1f, z - 0.19f), 0.14f, 0.14f);
        }
        // The rail.
        int posts = Math.Max(1, (int)MathF.Round(spec.Span / (m.Near ? 2.5f : 5)));
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = side * (hw - 0.07f);
            for (int i = 0; i <= posts && !m.Far; i++)
            {
                float z = Math.Clamp(-hl + spec.Span * i / posts, -hl + 0.08f, hl - 0.08f);
                m.Block(KitMaterial.Timber, oak, x, spec.RoadAt(z) - 0.02f, z, 0.13f, 1.16f, 0.13f);
            }
            foreach (float y in m.Near ? (ReadOnlySpan<float>)[0.55f, 1.05f] : [1.0f])
                for (int i = 0; i + 1 < cuts.Count; i++)
                    m.Beam(KitMaterial.Timber, oak, new(x + side * 0.0f, spec.RoadAt(cuts[i]) + y, cuts[i]), new(x, spec.RoadAt(cuts[i + 1]) + y, cuts[i + 1]), 0.08f, 0.13f, i == 0 || i == cuts.Count - 2);
        }
        m.Mesh.Footprint = new(hw + 0.2f, hl);
        return m.Mesh;
    }

    /// <summary>Where the road's profile needs a corner, from -z to +z, both ends exact.</summary>
    private static List<float> Stations(BridgeSpec spec, int perRamp)
    {
        float hl = spec.Span / 2, up = spec.Ramp(spec.Start), down = spec.Ramp(spec.End);
        var cuts = new List<float> { -hl, hl };
        for (int i = 1; i <= perRamp; i++)
        {
            if (MathF.Abs(spec.Deck - spec.Start) > 0.01f) cuts.Add(-hl + up * i / perRamp);
            if (MathF.Abs(spec.Deck - spec.End) > 0.01f) cuts.Add(hl - down * i / perRamp);
        }
        cuts.Sort();
        for (int i = cuts.Count - 2; i > 0; i--)
            if (cuts[i + 1] - cuts[i] < 0.05f || cuts[i] - cuts[i - 1] < 0.05f) cuts.RemoveAt(i);
        return cuts;
    }

    private readonly record struct Arch(float From, float To, float Spring, float Rise)
    {
        public float Middle => (From + To) / 2;
        public float Half => (To - From) / 2;
        private float Radius => (Half * Half + Rise * Rise) / (2 * Rise);

        /// <summary>Underside of the arch, a piece of one circle.</summary>
        public float At(float z, float grow = 0)
        {
            float r = Radius + grow, d = z - Middle;
            return Spring + MathF.Sqrt(Math.Max(0, r * r - d * d)) - (Radius - Rise);
        }

        /// <summary>A point on the ring, t from 0 at one springing to 1 at the other.</summary>
        public Vector2 On(float t, float grow)
        {
            float full = MathF.Asin(Math.Clamp(Half / Radius, -1, 1));
            if (Rise > Half) full = MathF.PI - full;
            float a = -full + 2 * full * t, r = Radius + grow;
            return new(Middle + r * MathF.Sin(a), Spring - (Radius - Rise) + r * MathF.Cos(a));
        }
    }

    /// <summary>
    /// Divides a span into arches: as wide as their height allows, an odd number so that a boat finds
    /// one in the middle, and lower towards banks where the road comes down.
    /// </summary>
    private static List<Arch> Arches(BridgeSpec spec, out float pier)
    {
        const float crown = 0.62f, bank = 1.0f;
        float spring = Math.Clamp(spec.Deck * 0.14f, 0.25f, 1.6f), room = Math.Max(0.5f, spec.Deck - crown - spring);
        float open = Math.Clamp(room * 2.05f, 3.2f, 15);
        pier = Math.Clamp(open * 0.2f, 1.1f, 2.8f);
        float usable = spec.Span - 2 * bank;
        int count = Math.Max(1, (int)MathF.Round((usable + pier) / (open + pier)));
        if (count % 2 == 0) count += (usable + pier) / (open + pier) > count ? 1 : -1;
        if (count > 1 && (usable - (count - 1) * pier) / count < 2.2f) count -= 2;
        open = (usable - (count - 1) * pier) / count;
        var arches = new List<Arch>();
        for (int i = 0; i < count; i++)
        {
            float from = -usable / 2 + i * (open + pier);
            var arch = new Arch(from, from + open, spring, Math.Min(open / 2, room));
            // Under a road that is coming down, lower the arch until the whole of it is covered.
            for (int guard = 0; guard < 60; guard++)
            {
                bool covered = true;
                for (int k = 0; k <= 12; k++)
                {
                    float z = from + open * k / 12;
                    covered &= arch.At(z) + crown * 0.8f <= spec.RoadAt(z);
                }
                if (covered) break;
                arch = arch with { Rise = arch.Rise - 0.12f };
                if (arch.Rise < 0.5f) break;
            }
            if (arch.Rise >= 0.5f) arches.Add(arch);
        }
        return arches;
    }

    private static KitMesh StoneBridge(int seed, BridgeSpec spec, int lod)
    {
        var works = Works.Of(seed);
        var rng = new Rng(seed);
        bool city = spec.Style == BridgeStyle.City;
        var m = new Mason(city ? "city bridge" : "stone bridge", seed, lod) { Damp = false, Tidal = true };
        const float wall = 0.42f, rail = 1.0f;
        float hw = spec.Width / 2, x1 = hw + wall, hl = spec.Span / 2, bed = -spec.Depth;
        List<Arch> arches = Arches(spec, out float pier);
        // A small arch looks as round as a large one with fewer stones.
        float broad = arches.Count > 0 ? 2 * arches[0].Half : 0;
        int steps = m.Pick(Math.Clamp((int)(broad * 0.7f) + 3, 7, 12), Math.Clamp((int)(broad * 0.5f) + 2, 5, 8), 4);

        // Corners of the road. Everything above the arches follows these, so that a long level bridge stays cheap.
        List<float> way = Stations(spec, m.Pick(14, 8, 5));
        // The way in which piers and arches alternate decides what is under each stretch.
        Arch? Under(float z)
        {
            foreach (Arch arch in arches) if (z > arch.From && z < arch.To) return arch;
            return null;
        }

        void Side(int side, float za, float zb, Func<float, float> low, Func<float, float> high, KitMaterial material, uint tint, float x)
        {
            Vector3 P(float z, float y) => new(side * x, y, z);
            float la = low(za), lb = low(zb), ha = high(za), hb = high(zb);
            if (side > 0) m.Poly(material, tint, [P(zb, lb), P(za, la), P(za, ha), P(zb, hb)]);
            else m.Poly(material, tint, [P(za, la), P(zb, lb), P(zb, hb), P(za, ha)]);
        }

        // Where houses stand there is no parapet.
        var rows = new List<(int Side, float From, float To, KitMesh House, float Depth)>();
        float road = Math.Clamp(spec.Width * 0.5f, 3.6f, 6);
        float gate = city && spec.Span > 50 ? 5.4f : 0;
        if (city)
        {
            float from = -hl + spec.Ramp(spec.Start) * 0.82f + 0.5f, to = hl - spec.Ramp(spec.End) * 0.82f - 0.5f;
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                float z = from + Draw(rng, 0, 1.5f);
                for (int guard = 0; guard < 200; guard++)
                {
                    float wide = 4.6f + rng.NextInt(4) * 0.5f, deep = 4.4f + rng.NextInt(3) * 0.4f;
                    int house = seed * 131 + guard * 17 + side, floors = 2 + rng.NextInt(2);
                    if (gate > 0 && z < gate / 2 + 0.6f && z + wide > -gate / 2 - 0.6f) { z = gate / 2 + 0.6f; continue; }
                    if (z + wide > to) break;
                    rows.Add((side, z, z + wide, TownHouse(house, wide, floors, true, lod, deep), deep));
                    z += wide;
                    // Now and then a gap to look out over the river.
                    if (Chance(rng, 0.2f)) z += 2.2f;
                }
            }
            foreach (var row in rows)
            {
                foreach (float z in (ReadOnlySpan<float>)[row.From, row.To])
                {
                    way.RemoveAll(c => MathF.Abs(c - z) < 0.3f && MathF.Abs(c) < hl - 0.01f);
                    way.Add(z);
                }
            }
            way.Sort();
        }

        // The road as it is built, straight from corner to corner.
        float Level(float z)
        {
            int i = 0;
            while (i + 2 < way.Count && z > way[i + 1]) i++;
            return float.Lerp(spec.RoadAt(way[i]), spec.RoadAt(way[i + 1]), Math.Clamp((z - way[i]) / (way[i + 1] - way[i]), 0, 1));
        }
        // The same for an arch: evenly along the arc rather than along the road, or the haunches come out as corners.
        Vector2 Stone(in Arch arch, int k) => k == 0 ? new(arch.From, arch.Spring) : k == steps ? new(arch.To, arch.Spring) : arch.On(k / (float)steps, 0);
        float Soffit(Arch arch, float z)
        {
            for (int k = 0; k < steps; k++)
            {
                Vector2 a = Stone(arch, k), c = Stone(arch, k + 1);
                if (z <= c.X || k == steps - 1) return float.Lerp(a.Y, c.Y, Math.Clamp((z - a.X) / (c.X - a.X), 0, 1));
            }
            return arch.Spring;
        }

        // The walls below the road need the corners of both.
        var cuts = new List<float>(way);
        foreach (Arch arch in arches)
            for (int k = 0; k <= steps; k++)
            {
                float z = Stone(arch, k).X;
                cuts.RemoveAll(c => MathF.Abs(c - z) < 0.03f && !way.Contains(c));
                if (!cuts.Exists(c => MathF.Abs(c - z) < 0.002f)) cuts.Add(z);
            }
        cuts.Sort();

        bool Housed(int side, float z) { foreach (var row in rows) if (row.Side == side && z > row.From && z < row.To) return true; return false; }

        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            float za = cuts[i], zb = cuts[i + 1];
            Arch? over = Under((za + zb) / 2);
            float Low(float z) => over is { } a ? Soffit(a, z) : bed;
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                if (over is null && !m.Far && 0.7f < Math.Min(Level(za), Level(zb)))
                {
                    // Piers are cut at the tide, where they change colour.
                    Side(side, za, zb, _ => bed, _ => 0.1f, works.Wall, works.Tint, x1);
                    Side(side, za, zb, _ => 0.1f, _ => 0.7f, works.Wall, works.Tint, x1);
                    Side(side, za, zb, _ => 0.7f, Level, works.Wall, works.Tint, x1);
                }
                else Side(side, za, zb, Low, Level, works.Wall, works.Tint, x1);
            }
            // The vault.
            if (over is { })
                m.Quad(works.Wall, Times(works.Tint, 0.9f), new(-x1, Low(za), za), new(x1, Low(za), za), new(x1, Low(zb), zb), new(-x1, Low(zb), zb), Vector3.UnitX);
        }
        for (int i = 0; i + 1 < way.Count; i++)
        {
            float za = way[i], zb = way[i + 1], mid = (za + zb) / 2;
            m.Quad(KitMaterial.Cobble, White, new(-hw, spec.RoadAt(zb), zb), new(hw, spec.RoadAt(zb), zb), new(hw, spec.RoadAt(za), za), new(-hw, spec.RoadAt(za), za));
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                if (Housed(side, mid))
                {
                    // The strip the parapet would stand on is floor.
                    Vector3 p = new(side * hw, spec.RoadAt(za), za), q = new(side * x1, spec.RoadAt(za), za), r = new(side * x1, spec.RoadAt(zb), zb), s = new(side * hw, spec.RoadAt(zb), zb);
                    if (side > 0) m.Quad(KitMaterial.Cobble, White, s, r, q, p); else m.Quad(KitMaterial.Cobble, White, p, q, r, s);
                    continue;
                }
                Side(side, za, zb, spec.RoadAt, z => spec.RoadAt(z) + rail, works.Wall, works.Tint, x1);
                // The inner face looks the other way.
                {
                    Vector3 P(float z, float y) => new(side * hw, y, z);
                    float a = spec.RoadAt(za), c = spec.RoadAt(zb);
                    if (side > 0) m.Poly(works.Wall, Times(works.Tint, 0.95f), [P(za, a), P(zb, c), P(zb, c + rail), P(za, a + rail)]);
                    else m.Poly(works.Wall, Times(works.Tint, 0.95f), [P(zb, c), P(za, a), P(za, a + rail), P(zb, c + rail)]);
                    float o = m.Near ? 0.06f : 0, lift = m.Near ? 0.12f : 0, xi = hw - o, xo = x1 + o;
                    Vector3 K(float x, float z, float y) => new(side * x, y, z);
                    void Cap(Vector3 p, Vector3 q, Vector3 r, Vector3 s) { if (side > 0) m.Quad(KitMaterial.Ashlar, works.Dressed, p, q, r, s, Vector3.UnitX); else m.Quad(KitMaterial.Ashlar, works.Dressed, s, r, q, p, Vector3.UnitX); }
                    float ta = a + rail + lift, tc = c + rail + lift, la = a + rail, lc = c + rail;
                    Cap(K(xi, zb, tc), K(xo, zb, tc), K(xo, za, ta), K(xi, za, ta));
                    if (m.Near)
                    {
                        Cap(K(xo, zb, lc), K(xo, za, la), K(xo, za, ta), K(xo, zb, tc));
                        Cap(K(xi, za, la), K(xi, zb, lc), K(xi, zb, tc), K(xi, za, ta));
                        Cap(K(xi, za, la), K(xo, za, la), K(xo, zb, lc), K(xi, zb, lc));
                    }
                    // Where the parapet stops: at the bank, or against a house.
                    foreach (int end in (ReadOnlySpan<int>)[-1, 1])
                    {
                        int next = i + end;
                        bool stops = next < 0 || next + 1 >= way.Count || Housed(side, (way[next] + way[next + 1]) / 2);
                        if (!stops) continue;
                        float z = end < 0 ? za : zb, y = end < 0 ? a : c;
                        Vector3 A(float x, float h) => new(side * x, h, z);
                        Vector3[] stop = [A(hw, y), A(x1, y), A(x1, y + rail), A(hw, y + rail)], cap = [A(xi, y + rail), A(xo, y + rail), A(xo, y + rail + lift), A(xi, y + rail + lift)];
                        if (side * end < 0) { Array.Reverse(stop); Array.Reverse(cap); }
                        m.Poly(works.Wall, works.Tint, stop);
                        if (m.Near) m.Poly(KitMaterial.Ashlar, works.Dressed, cap);
                    }
                }
                // A string course at the level of the road.
                if (!m.Far)
                {
                    float o = 0.1f, up = 0.0f, dn = -0.24f;
                    Vector3 S(float z, float dy, float dx) => new(side * (x1 + dx), spec.RoadAt(z) + dy, z);
                    void Face(uint tint, Vector3 p, Vector3 q, Vector3 r, Vector3 s) { if (side > 0) m.Quad(KitMaterial.Ashlar, tint, p, q, r, s); else m.Quad(KitMaterial.Ashlar, tint, s, r, q, p); }
                    Face(works.Dressed, S(zb, dn, o), S(za, dn, o), S(za, up, o), S(zb, up, o));
                    Face(works.Dressed, S(zb, up, o), S(za, up, o), S(za, up, 0), S(zb, up, 0));
                    Face(works.Dressed, S(zb, dn, 0), S(za, dn, 0), S(za, dn, o), S(zb, dn, o));
                    if (i == 0 || i == way.Count - 2)
                    {
                        float z = i == 0 ? za : zb;
                        Vector3[] tip = [S(z, dn, 0), S(z, dn, o), S(z, up, o), S(z, up, 0)];
                        if (side * (i == 0 ? -1 : 1) < 0) Array.Reverse(tip);
                        m.Poly(KitMaterial.Ashlar, works.Dressed, tip);
                    }
                }
            }
        }
        foreach (int end in (ReadOnlySpan<int>)[-1, 1])
        {
            float z = end * hl, y = end < 0 ? spec.RoadAt(-hl) : spec.RoadAt(hl);
            var f = new Facade(new(0, 0, z), Vector3.UnitX * end);
            m.Quad(works.Wall, works.Tint, f.At(-x1, bed), f.At(x1, bed), f.At(x1, y), f.At(-x1, y));
        }
        foreach (Arch arch in arches)
        {
            foreach (int end in (ReadOnlySpan<int>)[-1, 1])
            {
                // The sides of the opening below the springing.
                var f = new Facade(new(0, 0, end < 0 ? arch.From : arch.To), Vector3.UnitX * -end);
                if (m.Far) { m.Quad(works.Wall, Times(works.Tint, 0.85f), f.At(-x1, bed), f.At(x1, bed), f.At(x1, arch.Spring), f.At(-x1, arch.Spring)); continue; }
                m.Quad(works.Wall, Times(works.Tint, 0.85f), f.At(-x1, bed), f.At(x1, bed), f.At(x1, 0.1f), f.At(-x1, 0.1f));
                m.Quad(works.Wall, Times(works.Tint, 0.85f), f.At(-x1, 0.1f), f.At(x1, 0.1f), f.At(x1, arch.Spring), f.At(-x1, arch.Spring));
            }
            if (m.Far) continue;
            // The ring of wedge-shaped stones.
            float ring = Math.Clamp(arch.Half * 0.13f, 0.32f, 0.7f), proud = m.Near ? 0.07f : 0.03f;
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                for (int k = 0; k < steps; k++)
                {
                    Vector2 a = Stone(arch, k), c = Stone(arch, k + 1), d = arch.On((k + 1) / (float)steps, ring), e = arch.On(k / (float)steps, ring);
                    Vector3 P(Vector2 p, float o) => new(side * (x1 + o), p.Y, p.X);
                    void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 grain) { if (side > 0) m.Quad(KitMaterial.Ashlar, works.Dressed, p, q, r, s, grain); else m.Quad(KitMaterial.Ashlar, works.Dressed, s, r, q, p, grain); }
                    Face(P(c, proud), P(a, proud), P(e, proud), P(d, proud), P(e, 0) - P(a, 0));
                    if (!m.Near) continue;
                    Face(P(c, 0), P(a, 0), P(a, proud), P(c, proud), default);
                    Face(P(d, proud), P(e, proud), P(e, 0), P(d, 0), default);
                }
        }
        // Cutwaters part the stream on both sides of every pier.
        for (int i = 0; i + 1 < arches.Count; i++)
        {
            float a = arches[i].To, c = arches[i + 1].From, mid = (a + c) / 2, half = (c - a) / 2;
            if (half > pier) continue;
            float high = Math.Min(spec.RoadAt(mid) - 0.35f, Math.Max(arches[i].Spring + 0.9f, spec.RoadAt(mid) * 0.62f)), nose = half * 1.25f, cap = half * 0.9f;
            high = Math.Max(high - cap, arches[i].Spring * 0.9f);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 L(float y) => new(side * x1, y, mid + side * half * 0.98f);
                Vector3 R(float y) => new(side * x1, y, mid - side * half * 0.98f);
                Vector3 N(float y) => new(side * (x1 + nose), y, mid);
                ReadOnlySpan<float> levels = m.Far || high <= 0.75f ? [bed, high] : [bed, 0.1f, 0.7f, high];
                for (int k = 0; k + 1 < levels.Length; k++)
                {
                    m.Quad(KitMaterial.Ashlar, works.Tint, L(levels[k]), N(levels[k]), N(levels[k + 1]), L(levels[k + 1]));
                    m.Quad(KitMaterial.Ashlar, works.Tint, N(levels[k]), R(levels[k]), R(levels[k + 1]), N(levels[k + 1]));
                }
                Vector3 peak = new(side * x1, high + cap, mid);
                m.Poly(KitMaterial.Ashlar, works.Dressed, [L(high), N(high), peak]);
                m.Poly(KitMaterial.Ashlar, works.Dressed, [N(high), R(high), peak]);
            }
        }

        m.Tidal = false;
        foreach (var (side, from, to, house, deep) in rows)
        {
            // The houses take the edge of the bridge for half their floor and hang the rest over the river.
            float mid = (from + to) / 2, y = Math.Min(spec.RoadAt(from), spec.RoadAt(to)), near = side * road / 2, far = side * (road / 2 + deep);
            m.Mesh.Append(house, new Vector3((near + far) / 2, y, mid), -side * QuarterTurn);
            float a = side * (x1 - 0.02f), z0 = from + 0.03f, z1 = to - 0.03f;
            m.Box(KitMaterial.Planks, works.Timber, new(Math.Min(a, far - side * 0.03f), y - 0.28f, z0), new(Math.Max(a, far - side * 0.03f), y + 0.02f, z1), Sides.None, Vector3.UnitZ);
            if (m.Far) continue;
            int struts = m.Pick(3, 2, 0);
            for (int k = 0; k < struts; k++)
            {
                float z = z0 + 0.2f + (z1 - z0 - 0.4f) * k / (struts - 1);
                // Its foot is let into the wall, so over an arch it has to stay above the ring.
                float foot = Under(z) is { } arch ? Math.Clamp(Soffit(arch, z) + 0.35f, y - 2.1f, y - 0.5f) : y - 2.1f;
                m.Beam(KitMaterial.Timber, works.Timber, new(side * (x1 - 0.05f), foot, z), new(far - side * 0.25f, y - 0.24f, z), 0.24f, 0.26f, false);
            }
        }
        if (gate > 0)
        {
            // A gate tower in the middle: whoever holds it holds the river.
            using var _ = m.At(0, spec.Deck - 0.02f, 0);
            float gx = x1 + 0.35f, gz = gate / 2, high = 9.5f, o = 0.25f;
            var arch = new Opening(0, 0, Math.Min(4.4f, spec.Width - 1.5f), 4.6f, Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.35f, Depth = gate };
            var light = new Opening(0, 6.2f, 0.7f, 1.4f, Head.Pointed) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.15f, Uprights = 0, Levels = 1 };
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -gx, gx, -gz, gz);
                float wide = 2 * (s % 2 == 0 ? gx : gz);
                m.Wall(f, wide, high, s == 0 ? [arch, light with { X = -1.4f }, light with { X = 1.4f }] : s == 2 ? [arch with { Depth = 0 }, light with { X = -1.4f }, light with { X = 1.4f }] : [light with { Y = 3 }], works.Wall, works.Tint);
                float run = s % 2 == 0 ? gx + o : gz + o - 0.45f;
                Battlement(m, Facade.Around(s, -gx - o, gx + o, -gz - o, gz + o), -run, run, high, 0.45f, works.Wall, works.Tint, works.Dressed, trim: s % 2 == 0 ? 0 : 0.051f);
                Corbels(m, f, -wide / 2, wide / 2, high, o, works.Dressed, 0.8f);
                // Corbelled out from the wall below, because it is wider than the bridge, but not down into the arch.
                if (s % 2 == 1) m.Quad(KitMaterial.Ashlar, works.Dressed, f.At(-gz, -0.5f, -0.34f), f.At(gz, -0.5f, -0.34f), f.At(gz, 0), f.At(-gz, 0));
                else
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    {
                        Vector3[] cheek = [f.At(t * x1, -0.5f), f.At(t * gx, 0), f.At(t * x1, 0)];
                        if (t < 0) Array.Reverse(cheek);
                        m.Poly(KitMaterial.Ashlar, works.Dressed, cheek);
                    }
            }
            m.Quad(KitMaterial.Ashlar, works.Dressed, new(-gx - o, high, -gz - o), new(gx + o, high, -gz - o), new(gx + o, high, gz + o), new(-gx - o, high, gz + o));
            m.Quad(KitMaterial.Cobble, works.Tint, new(-gx, high + 0.05f, gz), new(gx, high + 0.05f, gz), new(gx, high + 0.05f, -gz), new(-gx, high + 0.05f, -gz));
            m.Hip(works.Roof, works.RoofTint, 2 * gz - 1.4f, 2 * gx - 1.4f, high + 0.9f, gz * 1.3f, 0.3f, 0.12f);
            Flagpole(m, 0, high + 0.9f + gz * 1.3f, 0, 2.4f, works.Timber);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(0.5f * arch.W + 0.6f, 2.6f, s * (gz + 0.25f)), new(0, 0, s));
        }
        m.Mesh.Footprint = new(x1, hl);
        return m.Mesh;
    }
}
