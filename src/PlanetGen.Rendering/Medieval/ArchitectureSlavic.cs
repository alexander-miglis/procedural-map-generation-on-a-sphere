// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What the Slavs build their own way: log houses, red brick, tent roofs and onion domes.</summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> Slavic() =>
    [
        new(Structure.Cathedral, (s, _, l) => SlavicCathedral(s, l), 16000, 3200, 600),
        new(Structure.Palace, (s, _, l) => SlavicPalace(s, l), 14000, 3000, 500),
        new(Structure.TownHall, (s, _, l) => SlavicTownHall(s, l), 9000, 2000, 350),
        new(Structure.Keep, (s, _, l) => SlavicKeep(s, l), 7000, 1500, 300),
        new(Structure.RoundTower, (s, _, l) => SlavicRoundTower(s, l), 1600, 600, 100),
        new(Structure.SquareTower, (s, _, l) => SlavicSquareTower(s, l), 1600, 600, 100),
        new(Structure.Gatehouse, (s, _, l) => SlavicGatehouse(s, l), 3000, 1150, 290),
        new(Structure.CurtainWall, (s, length, l) => SlavicCurtainWall(s, length, l), 900, 200, 30),
        new(Structure.Church, (s, _, l) => SlavicChurch(s, l), 4500, 950, 200),
        new(Structure.Chapel, (s, _, l) => SlavicChapel(s, l), 2800, 700, 120),
        new(Structure.Abbey, (s, _, l) => SlavicAbbey(s, l), 14000, 3000, 500),
        new(Structure.College, (s, _, l) => SlavicCollege(s, l), 14000, 3000, 500),
        new(Structure.WaysideCross, (s, _, l) => SlavicWaysideCross(s, l), 1500, 440, 140),
        new(Structure.TriumphalArch, (s, _, l) => SlavicTriumphalArch(s, l), 5000, 1200, 290),
        new(Structure.Pavilion, (s, _, l) => SlavicPavilion(s, l), 4500, 1200, 300),
        new(Structure.BellTower, (s, _, l) => SlavicBellTower(s, l), 5000, 1100, 200),
        new(Structure.Lighthouse, (s, _, l) => SlavicLighthouse(s, l), 4000, 1000, 200),
        new(Structure.TownHouse, (s, _, l) => SlavicTownHouse(s, l), 2700, 600, 60),
        new(Structure.TerracedHouse, (s, _, l) => SlavicTerracedHouse(s, l), 2700, 600, 60),
        new(Structure.NarrowHouse, (s, _, l) => SlavicNarrowHouse(s, l), 2200, 450, 50),
        new(Structure.WideHouse, (s, _, l) => SlavicWideHouse(s, l), 3600, 700, 110),
        new(Structure.ArcadeHouse, (s, _, l) => SlavicArcadeHouse(s, l), 3600, 700, 110),
        new(Structure.CornerHouse, (s, _, l) => SlavicCornerHouse(s, l), 3600, 700, 110),
        new(Structure.TowerHouse, (s, _, l) => SlavicTowerHouse(s, l), 3600, 700, 110),
        new(Structure.Tenement, (s, _, l) => SlavicTenement(s, l), 3600, 700, 110),
        new(Structure.CourtyardHouse, (s, _, l) => SlavicCourtyardHouse(s, l), 7000, 1500, 260),
        new(Structure.Bakery, (s, _, l) => SlavicBakery(s, l), 3600, 700, 110),
        new(Structure.Workshop, (s, _, l) => SlavicWorkshop(s, l), 3600, 700, 110),
        new(Structure.Brewery, (s, _, l) => SlavicBrewery(s, l), 4200, 900, 160),
        new(Structure.Bathhouse, (s, _, l) => SlavicBathhouse(s, l), 4200, 900, 160),
        new(Structure.Granary, (s, _, l) => SlavicGranary(s, l), 4200, 900, 160),
        new(Structure.Almshouse, (s, _, l) => SlavicAlmshouse(s, l), 4200, 900, 160),
        new(Structure.Stables, (s, _, l) => SlavicStables(s, l), 4200, 900, 160),
        new(Structure.MerchantHouse, (s, _, l) => SlavicMerchantHouse(s, l), 4200, 720, 160),
        new(Structure.Cottage, (s, _, l) => SlavicCottage(s, l), 2700, 600, 60),
        new(Structure.Farmhouse, (s, _, l) => SlavicFarmhouse(s, l), 2700, 600, 60),
        new(Structure.Barn, (s, _, l) => SlavicBarn(s, l), 2700, 600, 110),
        new(Structure.Inn, (s, _, l) => SlavicInn(s, l), 4200, 1000, 160),
        new(Structure.Smithy, (s, _, l) => SlavicSmithy(s, l), 2700, 600, 110),
        new(Structure.Warehouse, (s, _, l) => SlavicWarehouse(s, l), 4200, 1000, 160),
        new(Structure.Longhouse, (s, _, l) => SlavicLonghouse(s, l), 2700, 600, 60)
    ];

    // ---- Paint and gold ---------------------------------------------------------------------------

    /// <summary>What a dome or a roof is covered with.</summary>
    /// <param name="Gilt">Shaded as metal: pale where it looks at the sky, brown where it looks at the ground.</param>
    /// <param name="Stars">Colour of the stars nailed on it, 0 for none.</param>
    private readonly record struct SlavicSkin(KitMaterial Material, uint Tint, bool Gilt = false, uint Stars = 0);

    /// <summary>The materials of one building, so that its parts agree.</summary>
    private readonly record struct SlavicCoat(KitMaterial Wall, uint Tint, KitMaterial TrimWork, uint Trim, SlavicSkin Roof, SlavicSkin Dome, SlavicSkin Great)
    {
        public bool Brick => Wall == KitMaterial.Brick;
    }

    private static readonly uint SlavicGoldTint = Rgb(1, 0.75f, 0.27f);
    private static SlavicSkin SlavicGold => new(KitMaterial.Plaster, SlavicGoldTint, true);

    /// <summary>Red brick as the kilns of the east burn it, redder than the photograph.</summary>
    private static uint SlavicRed(Rng rng) => Choose(rng, [Rgb(1, 0.78f, 0.70f), Rgb(1, 0.72f, 0.62f), Rgb(0.96f, 0.80f, 0.72f)]);
    /// <summary>Chalk white, for walls and for the trim on brick.</summary>
    private static readonly uint SlavicWhite = Rgb(1, 1, 1);

    /// <summary>Painted copper, glazed tile or aspen shingles gone silver.</summary>
    private static SlavicSkin SlavicPaintedDome(Rng rng) => rng.NextInt(4) switch
    {
        0 => new(KitMaterial.Plaster, Rgb(0.22f, 0.50f, 0.34f)),
        1 => new(KitMaterial.Plaster, Rgb(0.16f, 0.30f, 0.62f), false, SlavicGoldTint),
        2 => new(KitMaterial.Plaster, Rgb(0.30f, 0.56f, 0.50f)),
        _ => new(KitMaterial.Plaster, Rgb(0.50f, 0.54f, 0.58f))
    };

    /// <summary>
    /// Metal takes its colour from what it faces. The renderer knows no reflections on a kit model, so the
    /// sky and the ground are painted into the corners of what was just drawn.
    /// </summary>
    private static void SlavicSheen(Mason m, int from)
    {
        List<KitVertex> all = m.Mesh.Vertices;
        for (int i = from; i < all.Count; i++)
        {
            KitVertex v = all[i];
            float up = v.Normal.Y;
            Vector3 c = Unpack(v.Tint);
            c *= up > 0 ? Vector3.Lerp(new(0.96f, 0.90f, 0.78f), new(1.0f, 1.18f, 1.9f), Smooth(up * 1.15f)) : Vector3.Lerp(new(0.96f, 0.90f, 0.78f), new(0.50f, 0.40f, 0.34f), Math.Min(1, -up * 1.6f));
            all[i] = v with { Tint = Pack(c) };
        }
    }

    // ---- Curves -----------------------------------------------------------------------------------

    /// <summary>The heads of gables: a half round, a keel turned up to a point, the barrel that bellies out before it closes; and the pointed arch of the brick towns to the west.</summary>
    private enum SlavicArch { Round, Keel, Barrel, Pointed }

    private static Vector2 SlavicThrough(ReadOnlySpan<Vector2> p, float t)
    {
        float at = Math.Clamp(t, 0, 1) * (p.Length - 1);
        int i = Math.Min((int)at, p.Length - 2);
        float s = at - i;
        Vector2 a = i > 0 ? p[i - 1] : 2 * p[0] - p[1], b = p[i], c = p[i + 1], d = i + 2 < p.Length ? p[i + 2] : 2 * p[^1] - p[^2];
        return 0.5f * (2 * b + (c - a) * s + (2 * a - 5 * b + 4 * c - d) * s * s + (3 * b - a - 3 * c + d) * s * s * s);
    }

    /// <summary>
    /// The head of an arch over the middle of its springing line, from the right foot over the crown
    /// (which is point number <paramref name="steps"/>) to the left.
    /// </summary>
    private static Vector2[] SlavicCurve(SlavicArch kind, float w, float rise, int steps)
    {
        ReadOnlySpan<Vector2> keel = [new(1, 0), new(0.985f, 0.22f), new(0.88f, 0.45f), new(0.64f, 0.65f), new(0.34f, 0.79f), new(0.12f, 0.90f), new(0, 1)];
        ReadOnlySpan<Vector2> barrel = [new(1, 0), new(1.12f, 0.13f), new(1.15f, 0.29f), new(0.99f, 0.47f), new(0.68f, 0.62f), new(0.35f, 0.75f), new(0.12f, 0.88f), new(0, 1)];
        var all = new Vector2[2 * steps + 1];
        float reach = (rise * rise + w * w / 4) / w, end = MathF.Asin(Math.Min(1, rise / reach));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 p = kind switch
            {
                SlavicArch.Round => new(MathF.Cos(t * MathF.PI / 2), MathF.Sin(t * MathF.PI / 2)),
                SlavicArch.Keel => SlavicThrough(keel, t),
                SlavicArch.Pointed => new(1 + (MathF.Cos(t * end) - 1) * reach * 2 / w, MathF.Sin(t * end) * reach / rise),
                _ => SlavicThrough(barrel, t)
            };
            if (i == steps) p.X = 0;
            all[i] = new(p.X * w / 2, p.Y * rise);
            all[2 * steps - i] = new(-p.X * w / 2, p.Y * rise);
        }
        return all;
    }

    /// <summary>A curve moved up, with straight legs down to <paramref name="foot"/>.</summary>
    private static Vector2[] SlavicLegs(Vector2[] curve, float x, float spring, float foot) =>
        [new(x + curve[0].X, foot), .. curve.Select(p => new Vector2(x + p.X, spring + p.Y)), new(x + curve[^1].X, foot)];

    /// <summary>The same open curve farther out; its ends move level, so that it still stands on its feet.</summary>
    private static Vector2[] SlavicOutside(Vector2[] curve, float by)
    {
        int n = curve.Length;
        var grown = new Vector2[n];
        grown[0] = curve[0] + new Vector2(by, 0);
        grown[^1] = curve[^1] - new Vector2(by, 0);
        for (int i = 1; i < n - 1; i++)
        {
            Vector2 a = Vector2.Normalize(curve[i] - curve[i - 1]), b = Vector2.Normalize(curve[i + 1] - curve[i]);
            Vector2 m = new Vector2(a.Y, -a.X) + new Vector2(b.Y, -b.X);
            grown[i] = curve[i] + m * (2 * by / Math.Max(1.1f, m.LengthSquared()));
        }
        return grown;
    }

    /// <summary>The field under an arch, drawn as a fan from the middle of its foot, so that a keel or a barrel may fill it too.</summary>
    private static void SlavicField(Mason m, in Facade f, float x, float y, Vector2[] curve, KitMaterial material, uint tint, float proud = 0)
    {
        for (int i = 0; i + 1 < curve.Length; i++)
            m.Poly(material, tint, [f.At(x, y, proud), f.At(x + curve[i].X, y + curve[i].Y, proud), f.At(x + curve[i + 1].X, y + curve[i + 1].Y, proud)]);
    }

    /// <summary>
    /// A moulding along an open curve on a wall: an archivolt, the edge of a kokoshnik, the frame of a niche.
    /// </summary>
    /// <param name="inner">In the wall's coordinates, from the right foot to the left.</param>
    /// <param name="back">How far into the wall its sides run; less than 0 where the wall curves away behind it.</param>
    /// <param name="edges">3 for a square section, 2 for one whose outer side is hidden, 1 for a roll of two sloping faces, 0 for a flat band of paint.</param>
    private static void SlavicMould(Mason m, in Facade f, Vector2[] inner, float wide, float proud, KitMaterial material, uint tint, float back = 0, int edges = 3)
    {
        if (m.Far) return;
        // Flat paint must not reach past the edge of a gable that is coarser than the curve.
        Vector2[] outer = SlavicOutside(inner, m.Near ? wide : wide * 0.85f);
        float z = m.Near ? proud : Math.Min(proud, 0.019f);
        Vector2[] crest = m.Near && edges == 1 ? SlavicOutside(inner, wide * 0.4f) : inner;
        for (int i = 0; i + 1 < inner.Length; i++)
        {
            Vector2 a = outer[i], b = outer[i + 1], c = inner[i + 1], d = inner[i];
            if (m.Near && edges == 1)
            {
                // There are hundreds of these; two faces are enough to catch the light and leave no open edge.
                m.Quad(material, tint, f.At(a, back), f.At(b, back), f.At(crest[i + 1], z), f.At(crest[i], z));
                m.Quad(material, Times(tint, 0.9f), f.At(crest[i], z), f.At(crest[i + 1], z), f.At(c, back), f.At(d, back));
                continue;
            }
            m.Quad(material, tint, f.At(a, z), f.At(b, z), f.At(c, z), f.At(d, z));
            if (!m.Near) continue;
            if (edges == 3) m.Quad(material, tint, f.At(a, back), f.At(b, back), f.At(b, z), f.At(a, z));
            if (edges >= 2) m.Quad(material, Times(tint, 0.86f), f.At(d, z), f.At(c, z), f.At(c, back), f.At(d, back));
        }
        if (!m.Near || f.Origin.Y + inner[0].Y < 0.05f) return;
        if (edges == 1 && back > -0.1f)
        {
            m.Poly(material, tint, [f.At(inner[0], back), f.At(outer[0], back), f.At(crest[0], z)]);
            m.Poly(material, tint, [f.At(outer[^1], back), f.At(inner[^1], back), f.At(crest[^1], z)]);
        }
        if (edges < 3 || proud < 0.2f) return;
        // The feet, seen from below where the moulding does not stand on anything.
        m.Quad(material, tint, f.At(inner[0], back), f.At(outer[0], back), f.At(outer[0], z), f.At(inner[0], z));
        m.Quad(material, tint, f.At(outer[^1], back), f.At(inner[^1], back), f.At(inner[^1], z), f.At(outer[^1], z));
    }

    /// <summary>
    /// A roof bent over a curve, running along local z: the vault over a rounded gable, the barrel over a
    /// boyar's porch. The walls below carry it; the gables under its ends are drawn by whoever wants them.
    /// </summary>
    /// <param name="over">How far it reaches beyond z1, <paramref name="overBack"/> beyond z0.</param>
    /// <param name="falls">Whether it sinks to nothing at the back, as behind a gable that stands free.</param>
    /// <param name="feet">Whether its lower edges hang over a wall and show from below.</param>
    /// <param name="thin">Whether it thins out to nothing at its feet, so that it does not stand out from the wall below them.</param>
    private static void SlavicVault(Mason m, Vector2[] curve, float y, float z0, float z1, float over, float overBack, float thick, SlavicSkin skin,
                                    KitMaterial rim, uint rimTint, bool keel, bool soffit = true, bool falls = false, bool feet = false, bool thin = false)
    {
        Vector2[] outer = SlavicOutside(curve, thick);
        // The little ones thin out to nothing at their feet, so that they show no underside.
        if (falls || thin) { outer[0] = curve[0]; outer[^1] = curve[^1]; }
        int n = curve.Length, mid = n / 2, from = m.Mesh.Vertices.Count;
        float a = z0 - overBack, b = z1 + over;
        Vector2 Back(Vector2 p) => !falls ? p : new(MathF.Abs(p.X) > curve[0].X * 0.96f ? MathF.CopySign(curve[0].X, p.X) : p.X, 0);
        if (falls && mid == 1)
        {
            // Folded so that no half of it lies flat on what is below.
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 foot = new(s * outer[0].X, y, b), crown = new(0, y + outer[1].Y, b), end = new(s * curve[0].X, y, a), rear = new(0, y, a);
                Vector3[] low = [foot, end, crown], high = [end, rear, crown];
                if (s < 0) { Array.Reverse(low); Array.Reverse(high); }
                m.Poly(skin.Material, skin.Tint, low);
                m.Poly(skin.Material, skin.Tint, high);
            }
        }
        else if (keel)
        {
            var right = new Vector3[2, mid + 1];
            var left = new Vector3[2, mid + 1];
            for (int j = 0; j <= mid; j++)
            {
                Vector2 p = outer[j], q = Back(p);
                right[0, j] = new(p.X, y + p.Y, b); right[1, j] = new(q.X, y + q.Y, a);
                left[0, j] = new(-q.X, y + q.Y, a); left[1, j] = new(-p.X, y + p.Y, b);
            }
            m.Sheet(skin.Material, skin.Tint, right);
            m.Sheet(skin.Material, skin.Tint, left);
        }
        else
        {
            var all = new Vector3[2, n];
            for (int j = 0; j < n; j++) { Vector2 p = outer[j], q = Back(p); all[0, j] = new(p.X, y + p.Y, b); all[1, j] = new(q.X, y + q.Y, a); }
            m.Sheet(skin.Material, skin.Tint, all);
        }
        if (skin.Gilt) SlavicSheen(m, from);
        for (int i = 0; i + 1 < n; i++)
        {
            Vector3 P(Vector2 p, float z) => new(p.X, y + p.Y, z);
            Vector2 p0 = curve[i], p1 = curve[i + 1], o0 = outer[i], o1 = outer[i + 1];
            if (over > 0 && falls && (i == 0 || i == n - 2)) m.Poly(rim, rimTint, i == 0 ? [P(p0, b), P(o1, b), P(p1, b)] : [P(o0, b), P(p1, b), P(p0, b)]);
            else if (over > 0) m.Quad(rim, rimTint, P(o0, b), P(o1, b), P(p1, b), P(p0, b));
            if (overBack > 0) m.Quad(rim, rimTint, P(o1, a), P(o0, a), P(p0, a), P(p1, a));
            if (over > 0 && soffit && !m.Far) m.Quad(rim, Times(rimTint, 0.8f), P(p0, b), P(p1, b), P(p1, z1 - 0.02f), P(p0, z1 - 0.02f));
            if (overBack > 0 && soffit && !m.Far) m.Quad(rim, Times(rimTint, 0.8f), P(p0, z0 + 0.02f), P(p1, z0 + 0.02f), P(p1, a), P(p0, a));
        }
        // Nor does anybody see that the little ones have none.
        if (m.Far || !feet || m.Middle && falls) return;
        float hw = curve[0].X, ow = outer[0].X;
        m.Quad(rim, rimTint, new(ow, y, b), new(hw, y, b), new(hw, y, a), new(ow, y, a));
        m.Quad(rim, rimTint, new(-hw, y, b), new(-ow, y, b), new(-ow, y, a), new(-hw, y, a));
    }

    /// <summary>
    /// A kokoshnik: a gable that carries nothing, one of the rows that lead the eye from a wall to a dome.
    /// It stands on the wall's plane and its little vault runs back from it.
    /// </summary>
    private static void SlavicKokoshnik(Mason m, in Facade f, float x, float y, float w, float rise, SlavicArch kind, float deep, in SlavicCoat coat, uint field)
    {
        int steps = m.Pick(w > 3.9f ? 5 : w > 2.6f ? 4 : 3, 2, 1);
        if (kind == SlavicArch.Round && m.Near) steps = 3;
        Vector2[] curve = SlavicCurve(kind, w, rise, steps);
        // The moulding hides the edge of the little vault, so that needs no soffit; the smallest have only that edge.
        bool plain = w < 2.2f || m.Middle;
        float band = w * 0.1f;
        // The vault sinks as soon as it leaves the moulding's face, so the field must end below its crown.
        SlavicField(m, f, x, y, m.Far || plain ? curve : SlavicOutside(curve, -band * 0.9f), coat.Wall, field);
        if (!m.Far && !plain)
        {
            Vector2[] inner = SlavicOutside(curve, -band);
            for (int i = 0; i < inner.Length; i++) inner[i] += new Vector2(x, y);
            SlavicMould(m, f, inner, band, 0.17f, coat.TrimWork, coat.Trim, 0, 2);
        }
        // Its own frame: +z out of the wall.
        using (m.Within(new Matrix4x4(f.Right.X, 0, f.Right.Z, 0, 0, 1, 0, 0, f.Out.X, 0, f.Out.Z, 0, f.At(x, y).X, f.At(x, y).Y, f.At(x, y).Z, 1)))
            SlavicVault(m, curve, 0, -deep, 0, m.Near ? plain ? 0.001f : 0.171f : 0, 0, m.Near ? plain ? w * 0.04f : 0.1f : 0.001f, coat.Roof, coat.TrimWork, Times(coat.Trim, 0.9f), kind != SlavicArch.Round, false, true);
    }

    // ---- Domes ------------------------------------------------------------------------------------

    private enum SlavicHat { Helmet, Onion }

    /// <summary>One side of a tower with any number of sides, by the way it looks.</summary>
    private static Facade SlavicFacet(float x, float y, float z, float flat, float angle)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        return new(new Vector3(x, y, z) + way * flat, new(way.Z, 0, -way.X));
    }

    /// <summary>A body turned about the vertical and lit smoothly along its section too, which a dome needs and a lathe does not give.</summary>
    private static void SlavicTurned(Mason m, SlavicSkin skin, float x, float y, float z, int sides, ReadOnlySpan<Vector2> profile)
    {
        int from = m.Mesh.Vertices.Count;
        var p = new Vector3[sides + 1, profile.Length];
        for (int i = 0; i <= sides; i++)
        {
            float a = MathF.Tau * (i % sides) / sides;
            for (int j = 0; j < profile.Length; j++) p[i, j] = new(x + MathF.Sin(a) * profile[j].X, y + profile[j].Y, z + MathF.Cos(a) * profile[j].X);
        }
        m.Sheet(skin.Material, skin.Tint, p, true, true);
        if (skin.Gilt) SlavicSheen(m, from);
    }

    /// <summary>The cross of the eastern church, its foot-bar slanting, on an apple. Arms along x.</summary>
    private static void SlavicCross(Mason m, float x, float y, float z, float h, bool grand = false)
    {
        if (m.Far || m.Middle && !grand) return;
        float t = h * (m.Near ? 0.055f : 0.08f);
        int from = m.Mesh.Vertices.Count;
        m.Beam(KitMaterial.Plaster, SlavicGoldTint, new(x, y, z), new(x, y + h, z), t, t, m.Near && h > 1.2f);
        m.Beam(KitMaterial.Plaster, SlavicGoldTint, new(x - h * 0.27f, y + h * 0.66f, z), new(x + h * 0.27f, y + h * 0.66f, z), t * 0.9f, t * 0.9f, m.Near && h > 1.2f);
        if (m.Near && h > 1.2f)
        {
            m.Beam(KitMaterial.Plaster, SlavicGoldTint, new(x - h * 0.12f, y + h * 0.83f, z), new(x + h * 0.12f, y + h * 0.83f, z), t * 0.8f, t * 0.8f);
            m.Beam(KitMaterial.Plaster, SlavicGoldTint, new(x - h * 0.15f, y + h * 0.42f, z), new(x + h * 0.15f, y + h * 0.33f, z), t * 0.8f, t * 0.8f);
            float r = h * 0.1f;
            m.Lathe(KitMaterial.Plaster, SlavicGoldTint, x, z, 6, [new(0.03f, y - r * 0.8f), new(r * 0.95f, y), new(0.03f, y + r * 0.9f)]);
        }
        SlavicSheen(m, from);
    }

    /// <summary>A dome on the top of a drum of radius r, with its cross. Returns the height of its tip.</summary>
    private static float SlavicCupola(Mason m, float x, float y, float z, float r, SlavicHat hat, SlavicSkin skin, bool grand = false)
    {
        ReadOnlySpan<Vector2> helmet = [new(0.98f, 0), new(1.13f, 0.16f), new(1.17f, 0.42f), new(1.06f, 0.74f), new(0.82f, 1.03f), new(0.51f, 1.28f), new(0.25f, 1.50f)];
        ReadOnlySpan<Vector2> onion = [new(0.80f, 0), new(1.12f, 0.17f), new(1.29f, 0.48f), new(1.24f, 0.84f), new(0.98f, 1.18f), new(0.60f, 1.48f), new(0.32f, 1.76f), new(0.18f, 2.02f)];
        ReadOnlySpan<Vector2> shape = hat == SlavicHat.Onion ? onion : helmet;
        float tip = hat == SlavicHat.Onion ? 2.55f : 1.85f;
        if (m.Far)
        {
            // Four rings are the fewest that still belly out: neck, belly, shoulder, tip.
            ReadOnlySpan<Vector2> far = hat == SlavicHat.Onion ? [new(1, 0), new(1.32f, 0.55f), new(0.80f, 1.38f), new(0, tip)] : [new(1, 0), new(1.18f, 0.45f), new(0.72f, 1.14f), new(0, tip)];
            var low = new Vector2[far.Length];
            for (int i = 0; i < low.Length; i++) low[i] = far[i] * r;
            SlavicTurned(m, skin, x, y, z, r > 3 ? 8 : r > 2 ? 5 : 4, r > 2.55f ? low : [low[0], low[1], low[3]]);
            return y + tip * r;
        }
        if (m.Middle && r < 1.1f)
        {
            SlavicTurned(m, skin, x, y, z, 6, [new(r, 0), new(r * 1.28f, r * 0.6f), new(r * 0.68f, r * 1.4f), new(0, tip * r)]);
            return y + tip * r;
        }
        int rows = m.Near ? r > 3 ? 9 : r > 1.9f ? 7 : r > 0.7f ? 6 : 4 : r > 2.6f ? 5 : r > 1.9f ? 4 : 3, sides = m.Near ? r > 3 ? 20 : r > 2.3f ? 14 : r > 0.9f ? 10 : 8 : r > 2.6f ? 12 : r > 1.9f ? 8 : 6;
        var p = new Vector2[rows + 1];
        for (int i = 0; i <= rows; i++) p[i] = SlavicThrough(shape, i / (float)rows) * r;
        SlavicTurned(m, skin, x, y, z, sides, p);
        int from = m.Mesh.Vertices.Count;
        Vector2 last = shape[^1];
        m.Lathe(skin.Material, skin.Tint, x, z, m.Pick(r > 1.6f ? 8 : 6, 4, 0),
                m.Near && r > 0.7f ? [new(last.X * r * 1.09f, y + last.Y * r - 0.03f), new(last.X * r * 0.42f, y + (last.Y * 0.5f + tip * 0.5f) * r), new(0.03f, y + tip * r)] : [new(last.X * r * 1.2f, y + last.Y * r - 0.05f), new(0.03f, y + tip * r)]);
        if (skin.Gilt) SlavicSheen(m, from);
        if (skin.Stars != 0 && m.Near && r > 1)
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 9; i++)
                {
                    float t = 0.24f + j * 0.15f, a = MathF.Tau * (i + (j % 2) * 0.5f) / 9, size = r * (0.12f - j * 0.014f);
                    Vector2 q = SlavicThrough(shape, t) * r, q1 = SlavicThrough(shape, t + 0.02f) * r, up = Vector2.Normalize(q1 - q);
                    Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), side = new(way.Z, 0, -way.X), rise = way * up.X + Vector3.UnitY * up.Y, outward = Vector3.Cross(side, rise);
                    Vector3 c = new Vector3(x, y + q.Y, z) + way * q.X + outward * (r * 0.012f + 0.02f);
                    m.Quad(KitMaterial.Plaster, skin.Stars, c - rise * size, c + side * size * 0.7f, c + rise * size, c - side * size * 0.7f);
                }
        SlavicCross(m, x, y + tip * r - 0.05f, z, Math.Clamp(r * 1.05f, 0.7f, 3.2f), grand);
        return y + tip * r;
    }

    /// <summary>
    /// The lantern under a dome: a round drum with tall narrow windows between half-columns, and a cornice.
    /// </summary>
    private static void SlavicDrum(Mason m, float x, float y, float z, float r, float h, int windows, in SlavicCoat coat, bool grand = false, float foot = 0)
    {
        int sides = m.Pick(windows * 2, r < 1.1f ? 6 : windows, r > 3 ? 8 : r > 2 ? 5 : 4);
        bool bare = m.Middle && r < 1.1f;
        m.Lathe(coat.Wall, coat.Tint, x, z, sides, m.Far || bare ? [new(r, y - foot), new(r, y + h)] : [new(r, y), new(r, y + h - 0.1f)], true, m.Far || bare ? 0 : 0.5f);
        float lip = 0.08f + r * 0.07f, top = y + h;
        if (!m.Far && !bare)
            m.Lathe(coat.TrimWork, coat.Trim, x, z, sides,
                    m.Near && grand ? [new(r - 0.02f, top - lip * 3), new(r + lip * 0.5f, top - lip * 2.6f), new(r + lip * 0.5f, top - lip * 1.4f), new(r + lip * 1.25f, top - lip), new(r + lip * 1.25f, top), new(r * 0.75f, top + 0.04f)]
                           : m.Near ? [new(r - 0.02f, top - lip * 2.4f), new(r + lip, top - lip), new(r + lip, top), new(r * 0.75f, top + 0.04f)] : [new(r - 0.02f, top - lip * 2.4f), new(r + lip, top), new(r * 0.75f, top + 0.04f)], true, 0.5f);
        float flat = r * MathF.Cos(MathF.PI / sides), wide = Math.Min(r * 0.24f, 0.95f), low = y + h * 0.16f, tall = h * 0.56f;
        for (int k = 0; k < windows; k++)
        {
            float a = MathF.Tau * k / windows;
            Facade f = SlavicFacet(x, 0, z, flat, a);
            m.Anchor("window", SlavicFacet(x, 0, z, r + 0.15f, a).At(0, low + tall / 2), f.Out);
            if (m.Far || bare && (k % 2 == 1 || r < 0.95f)) continue;
            Vector2[] arch = SlavicCurve(SlavicArch.Round, wide, wide / 2, m.Pick(grand ? 3 : 2, 1, 1));
            Vector2[] pane = SlavicLegs(arch, 0, low + tall - wide / 2, low);
            var corners = new Vector3[pane.Length];
            for (int i = 0; i < corners.Length; i++) corners[i] = f.At(pane[i], r < 1.9f ? 0.006f : 0.02f);
            m.Poly(KitMaterial.Glass, White, corners);
            if (!m.Near || r < 1.9f) continue;
            SlavicMould(m, f, pane, wide * 0.3f, 0.09f + r * 0.012f, coat.TrimWork, coat.Trim, -0.03f, 1);
            if (!grand) continue;
            // Half-columns carrying a round of blind arches.
            float proud = 0.13f + r * 0.02f, between = 2 * (flat + proud) * MathF.Tan(MathF.PI / windows), post = between * 0.075f;
            Vector2[] blind = SlavicLegs(SlavicCurve(SlavicArch.Round, between - post * 2, (between - post * 2) * 0.42f, 3), 0, y + h * 0.70f, y + 0.02f);
            SlavicMould(m, f, blind, post, proud, coat.TrimWork, coat.Trim, -r * 0.14f, 1);
        }
    }

    // ---- Tents and bells --------------------------------------------------------------------------

    /// <summary>
    /// A shatyor: a steep eight-sided tent with ribs, small dormers that let the sound of the bells out, and
    /// a little onion on a neck at its top. Returns the height of the tip.
    /// </summary>
    /// <param name="flat">From the axis to the middle of a side of the wall it stands on.</param>
    private static float SlavicTent(Mason m, float x, float y, float z, float flat, float h, in SlavicCoat coat, SlavicSkin skin, int dormers, bool ribs, SlavicSkin top, float eave = 0.45f)
    {
        float k = 1 / MathF.Cos(MathF.PI / 8), foot = flat + eave, neck = Math.Max(0.32f, flat * 0.15f);
        // The lower edge is laid flatter, to throw the rain clear of the wall.
        float knee = flat * 0.88f, kneeAt = y + h * 0.09f;
        m.Lathe(skin.Material, skin.Tint, x, z, 8, m.Far ? [new(0.05f, y - 0.05f), new(foot * k, y - 0.05f), new(neck * k, y + h)]
            : [new((flat - 0.3f) * k, y - 0.12f), new(foot * k, y - 0.12f), new(foot * k, y + 0.06f), new(knee * k, kneeAt), new(neck * k, y + h)], false, 0.5f);
        float Flat(float at) => knee + (neck - knee) * (at - kneeAt) / (y + h - kneeAt);
        if (m.Near && ribs)
            for (int i = 0; i < 8; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / 8;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                // It begins under the flatter edge, which hides its foot.
                Vector3 from = new Vector3(x, kneeAt, z) + way * knee * k, to = new Vector3(x, y + h - 0.05f, z) + way * neck * k;
                m.Beam(coat.TrimWork, coat.Trim, from + (from - to) * 0.05f, to, 0.09f + flat * 0.025f, 0.10f + flat * 0.02f, false);
            }
        if (!m.Far)
            for (int row = 0; row < dormers; row++)
                for (int i = 0; i < (row == 0 ? 8 : 4); i += m.Near && (row > 0 || flat > 4.6f) ? 1 : 2)
                {
                    float a = MathF.Tau * (row == 0 ? i / 8f : i / 4f), size = flat * (0.30f - row * 0.07f), low = kneeAt + (y + h - kneeAt) * (0.03f + row * 0.27f);
                    if (m.Middle && row > 0) continue;
                    SlavicLucarne(m, SlavicFacet(x, low, z, Flat(low) + 0.03f, a), size, size * 1.5f, (knee - neck) / (y + h - kneeAt), coat, skin);
                }
        float r = neck * 1.12f, drum = r * 1.5f, at0 = y + h - 0.1f;
        if (m.Far)
        {
            SlavicTurned(m, top, x, at0, z, 5, [new(r, 0), new(r * 1.35f, r * 1.4f), new(0, r * 3.6f)]);
            return at0 + r * 3.6f;
        }
        int sides = m.Pick(10, 6, 0);
        m.Lathe(coat.TrimWork, coat.Trim, x, z, sides, [new(r, at0), new(r, at0 + drum * 0.8f), new(r * 1.22f, at0 + drum), new(r * 0.7f, at0 + drum + 0.03f)]);
        return SlavicCupola(m, x, at0 + drum, z, r, SlavicHat.Onion, top, true);
    }

    /// <summary>A small gabled window on a leaning roof. The facade stands where its sill meets the roof.</summary>
    /// <param name="lean">How far the roof falls back per metre of height.</param>
    private static void SlavicLucarne(Mason m, in Facade f, float w, float h, float lean, in SlavicCoat coat, SlavicSkin skin)
    {
        float hw = w / 2, rise = w * 0.75f, eaves = h - rise * 0.55f;
        Vector3 L(float x, float y, float z) => new(x, y, z);
        Facade g = f;
        Vector3 P(Vector3 p) => g.At(p.X, p.Y, p.Z);
        float back = -(eaves * lean) - 0.05f, deep = -((eaves + rise) * lean) - 0.05f;
        m.Poly(coat.TrimWork, coat.Trim, [P(L(-hw, 0, 0)), P(L(hw, 0, 0)), P(L(hw, eaves, 0)), P(L(0, eaves + rise, 0)), P(L(-hw, eaves, 0))]);
        float d = w * 0.23f;
        m.Quad(KitMaterial.Iron, Rgb(0.22f, 0.20f, 0.19f), P(L(-d, h * 0.12f, 0.018f)), P(L(d, h * 0.12f, 0.018f)), P(L(d, eaves + rise * 0.25f, 0.018f)), P(L(-d, eaves + rise * 0.25f, 0.018f)));
        m.Poly(coat.TrimWork, coat.Trim, [P(L(hw, 0, 0)), P(L(hw, eaves, back)), P(L(hw, eaves, 0))]);
        m.Poly(coat.TrimWork, coat.Trim, [P(L(-hw, 0, 0)), P(L(-hw, eaves, 0)), P(L(-hw, eaves, back))]);
        uint roof = Times(skin.Tint, 0.9f);
        m.Poly(skin.Material, roof, [P(L(hw, eaves, 0)), P(L(hw, eaves, back)), P(L(0, eaves + rise, deep)), P(L(0, eaves + rise, 0))], g.At(-hw, rise) - g.At(0, 0));
        m.Poly(skin.Material, roof, [P(L(-hw, eaves, back)), P(L(-hw, eaves, 0)), P(L(0, eaves + rise, 0)), P(L(0, eaves + rise, deep))], g.At(hw, rise) - g.At(0, 0));
    }

    /// <summary>
    /// The open stage where the bells hang: eight piers joined by arches, a floor, a ceiling and the bells.
    /// From across the square the openings are dark patches.
    /// </summary>
    private static void SlavicBellStage(Mason m, float x, float y, float z, float flat, float h, in SlavicCoat coat)
    {
        float thick = Math.Min(0.55f, flat * 0.18f), face = 2 * flat * MathF.Tan(MathF.PI / 8), inner = 2 * (flat - thick) * MathF.Tan(MathF.PI / 8), k = 1 / MathF.Cos(MathF.PI / 8);
        float w = Math.Min(inner * 0.86f, face * 0.62f), sill = h * 0.17f;
        for (int i = 0; i < 8; i++)
        {
            float a = MathF.Tau * i / 8;
            Facade f = SlavicFacet(x, y, z, flat, a);
            if (!m.Near)
            {
                m.Quad(coat.Wall, coat.Tint, f.At(-face / 2, 0), f.At(face / 2, 0), f.At(face / 2, h), f.At(-face / 2, h));
                Vector2[] dark = SlavicLegs(SlavicCurve(SlavicArch.Round, w, w / 2, m.Pick(2, 2, 1)), 0, sill + h * 0.70f - w / 2, sill);
                var patch = new Vector3[dark.Length];
                for (int j = 0; j < patch.Length; j++) patch[j] = f.At(dark[j], 0.018f);
                m.Poly(KitMaterial.Iron, Rgb(0.20f, 0.18f, 0.17f), patch);
                continue;
            }
            var arch = new Opening(0, sill, w, h * 0.70f, Head.Round, Fill.Open) { Frame = 0, Depth = thick };
            m.Wall(f, face, h, [arch], coat.Wall, coat.Tint, false);
            // On brick the arch has a white edge.
            if (coat.Brick) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Round, w, w / 2, w < 1.05f ? 3 : w > 2.6f ? 6 : 4), 0, arch.Spring, sill), 0.15f, 0.05f, coat.TrimWork, coat.Trim, 0, 1);
            m.Wall(new Facade(f.At(0, 0, -thick), -f.Right), inner, h, [arch with { Depth = 0, Frame = 0 }], coat.Wall, Times(coat.Tint, 0.8f), false);
        }
        if (!m.Near) return;
        m.Lathe(KitMaterial.Planks, White, x, z, 8, [new((flat - thick * 0.5f) * k, y + 0.03f), new(0.05f, y + 0.04f)], false, 0.5f);
        m.Lathe(KitMaterial.Planks, Rgb(0.6f, 0.55f, 0.5f), x, z, 8, [new(0.05f, y + h - 0.21f), new((flat - thick * 0.5f) * k, y + h - 0.2f)], false, 0.5f);
        // One great bell and a peal of smaller ones round it.
        int from = m.Mesh.Vertices.Count;
        uint bronze = Rgb(0.62f, 0.44f, 0.20f);
        void Bell(float bx, float bz, float r)
        {
            float t = y + h * 0.80f;
            m.Lathe(KitMaterial.Plaster, bronze, bx, bz, r > 0.5f ? 10 : 7, [new(0.02f, t - r * 1.75f), new(r, t - r * 1.8f), new(r * 0.62f, t - r * 0.9f), new(0.02f, t)]);
            m.Beam(KitMaterial.Timber, Rgb(0.6f, 0.5f, 0.42f), new(bx, t - 0.1f, bz), new(bx, y + h - 0.05f, bz), 0.1f, 0.1f, false);
        }
        Bell(x, z, flat * 0.30f);
        for (int i = 0; i < 3; i++) Bell(x + MathF.Sin(MathF.Tau * (i + 0.5f) / 3) * flat * 0.58f, z + MathF.Cos(MathF.Tau * (i + 0.5f) / 3) * flat * 0.58f, flat * 0.14f);
        SlavicSheen(m, from);
    }

    /// <summary>A flat strip up a wall. Its ends are hidden under a cornice and in the ground, so they are left out.</summary>
    /// <param name="corner">1 or -1 where it runs along the right or the left corner of the wall: past that its back would show.</param>
    private static void SlavicStrip(Mason m, in Facade f, float x0, float x1, float y0, float y1, float proud, in SlavicCoat c, int corner = 0)
    {
        if (m.Far) return;
        if (m.Middle) proud = 0.03f;
        m.Quad(c.TrimWork, c.Trim, f.At(x0, y0, proud), f.At(x1, y0, proud), f.At(x1, y1, proud), f.At(x0, y1, proud));
        if (m.Near || corner > 0) m.Quad(c.TrimWork, c.Trim, f.At(x1, y0, proud), f.At(x1, y0), f.At(x1, y1), f.At(x1, y1, proud));
        if (m.Near || corner < 0) m.Quad(c.TrimWork, c.Trim, f.At(x0, y0), f.At(x0, y0, proud), f.At(x0, y1, proud), f.At(x0, y1));
    }

    /// <summary>A moulded string course round a rectangle or along a wall.</summary>
    private static void SlavicCourse(Mason m, in Facade f, float half, float y, float h, float proud, in SlavicCoat coat, bool corner)
    {
        if (m.Far) return;
        // Of the two that meet at a corner, one runs past and the other stops against it.
        m.Slab(f, coat.TrimWork, coat.Trim, -half - (corner ? proud : 0), half + (corner ? proud : 0), y, y + h, proud, f.Right);
    }

    /// <summary>A row of dog-tooth brick under a cornice.</summary>
    private static void SlavicTeeth(Mason m, in Facade f, float x0, float x1, float y, float size, KitMaterial material, uint tint)
    {
        if (!m.Near) return;
        int count = Math.Max(1, (int)((x1 - x0) / (size * 2.3f)));
        for (int i = 0; i < count; i++)
        {
            float x = x0 + (x1 - x0) * (i + 0.5f) / count, a = size * 0.6f;
            // Bricks set on edge: two faces of each show.
            m.Quad(material, tint, f.At(x - a, y), f.At(x, y, a), f.At(x, y + size, a), f.At(x - a, y + size));
            m.Quad(material, tint, f.At(x, y, a), f.At(x + a, y), f.At(x + a, y + size), f.At(x, y + size, a));
            m.Poly(material, tint, [f.At(x - a, y), f.At(x + a, y), f.At(x, y, a)]);
        }
    }

    /// <summary>
    /// A bell tower: a square foot in one or two stages, an eight-sided shaft on it, the open bell stage
    /// and a tent. The street side is +z.
    /// </summary>
    /// <param name="square">Height of the square part.</param>
    /// <param name="shaft">Height of the blind eight-sided part, 0 for none.</param>
    private static float SlavicBelfry(Mason m, float x, float z, float half, float square, float shaft, float bells, float tent, in SlavicCoat coat, SlavicSkin roof, bool keel, bool ribs, bool blind = false)
    {
        SlavicCoat c = coat;
        float mid = square * 0.52f, w = 2 * half;
        SlavicArch head = keel ? SlavicArch.Keel : SlavicArch.Round;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
            var holes = new List<Opening>();
            var light = new Opening(0, mid + (square - mid) * 0.26f, w * 0.12f, (square - mid) * 0.42f, Head.Round) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.35f, Uprights = 0, Levels = 2 };
            light = light with { W = Math.Min(light.W, 1.0f) };
            if (s == 0) holes.Add(new Opening(0, 0, w * 0.3f, mid * 0.62f, Head.Round, Fill.Door) { Frame = 0.32f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.7f, Tint = Rgb(0.8f, 0.5f, 0.38f), Landmark = true });
            else if (s != 2) holes.Add(light with { Y = mid * 0.38f, H = mid * 0.34f });
            // Drawn in two stages, so that the openings of the one do not cut up the other.
            m.Wall(f, w, mid, holes, c.Wall, c.Tint, false);
            bool hidden = blind && s == 2;
            m.Wall(new Facade(f.At(0, mid), f.Right), w, square - mid, hidden ? [] : Row(2, w * 0.76f, light with { Y = light.Y - mid }), c.Wall, c.Tint);
            if (m.Far) continue;
            // Corner strips and courses divide every face into panels.
            float strip = w * 0.1f;
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                float at = t * (half - strip / 2 - 0.01f);
                SlavicStrip(m, f, at - strip / 2, at + strip / 2, 0, square - 0.4f, 0.12f, c, t);
            }
            SlavicCourse(m, f, half, mid - 0.2f, 0.4f, 0.2f, c, s % 2 == 0);
            SlavicCourse(m, f, half, square - 0.4f, 0.4f, 0.3f, c, s % 2 == 0);
            SlavicTeeth(m, f, -half + strip, half - strip, square - 0.76f, 0.32f, c.TrimWork, c.Trim);
            if (m.Near && !hidden)
            {
                float top = square - 1.0f;
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    // Each upper window sits in a niche with a keeled or a round head.
                    Vector2[] niche = SlavicLegs(SlavicCurve(head, w * 0.25f, w * 0.15f, 4), t * w * 0.19f, Math.Min(top - w * 0.15f, mid + (square - mid) * 0.72f), mid + 0.45f);
                    SlavicMould(m, f, niche, w * 0.03f, 0.11f, c.TrimWork, c.Trim, 0, 1);
                }
                if (s == 0)
                {
                    Vector2[] porch = SlavicLegs(SlavicCurve(SlavicArch.Keel, w * 0.3f + 1.1f, w * 0.26f + 0.5f, 6), 0, mid * 0.62f - w * 0.15f, 0);
                    SlavicMould(m, f, porch, 0.3f, 0.32f, c.TrimWork, c.Trim);
                }
            }
        }
        float o = half;
        if (!m.Far) m.Quad(roof.Material, roof.Tint, new(x - o, square, z + o), new(x + o, square, z + o), new(x + o, square, z - o), new(x - o, square, z - o));

        float flat = half * 0.88f, y = square, k = 1 / MathF.Cos(MathF.PI / 8);
        // Kokoshniki hide the step from four sides to eight.
        if (m.Far) m.Taper(c.Roof.Material, c.Roof.Tint, x, square, z, w, w, w * 0.6f, w * 0.6f, w * 0.24f, false);
        for (int s = 0; s < 4 && !m.Far; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half, square + 0.02f);
            for (int i = 0; i < 3; i++) SlavicKokoshnik(m, f, (i - 1) * w * 0.325f, 0, w * 0.30f, w * (i == 1 ? 0.27f : 0.22f), head, half * (i == 1 ? 0.3f : 0.55f), c, c.Tint);
        }
        if (shaft > 0)
        {
            m.Lathe(c.Wall, c.Tint, x, z, 8, [new(flat * k, y), new(flat * k, y + shaft)], false, 0.5f);
            float face = 2 * flat * MathF.Tan(MathF.PI / 8);
            for (int i = 0; i < 8 && !m.Far; i++)
            {
                Facade f = SlavicFacet(x, y, z, flat, MathF.Tau * i / 8);
                float deep = Math.Min(shaft * 0.42f, 2.2f);
                if (m.Near) SlavicMould(m, f, SlavicLegs(SlavicCurve(head, face * 0.62f, face * 0.36f, 4), 0, shaft - 0.7f - face * 0.36f, Math.Min(shaft - 1 - face * 0.36f, Math.Max(w * 0.2f, shaft * 0.3f))), face * 0.07f, 0.12f, c.TrimWork, c.Trim, 0, 1);
                m.Quad(KitMaterial.Iron, Rgb(0.24f, 0.22f, 0.21f), f.At(-face * 0.09f, shaft * 0.9f - deep, 0.03f), f.At(face * 0.09f, shaft * 0.9f - deep, 0.03f), f.At(face * 0.09f, shaft * 0.76f, 0.03f), f.At(-face * 0.09f, shaft * 0.76f, 0.03f));
            }
            y += shaft;
            if (!m.Far) m.Lathe(c.TrimWork, c.Trim, x, z, 8, [new(flat * k, y - 0.45f), new((flat + 0.22f) * k, y - 0.32f), new((flat + 0.22f) * k, y), new((flat - 0.2f) * k, y + 0.02f)], false, 0.5f);
        }
        using (m.At(0, y, 0)) SlavicBellStage(m, x, 0, z, flat - (m.Far ? 0 : 0.02f), bells, c);
        y += bells;
        if (!m.Far) m.Lathe(c.TrimWork, c.Trim, x, z, 8, [new(flat * k - 0.03f, y - 0.5f), new((flat + 0.16f) * k, y - 0.4f), new((flat + 0.16f) * k, y - 0.2f), new((flat + 0.32f) * k, y - 0.15f), new((flat + 0.32f) * k, y), new((flat - 0.2f) * k, y + 0.02f)], false, 0.5f);
        return SlavicTent(m, x, y + 0.1f, z, flat, tent, c, roof, tent > 7 ? 3 : 2, ribs, c.Great, 0.5f);
    }

    /// <summary>A bell tower that stands by itself beside a church or on a market.</summary>
    private static KitMesh SlavicBellTower(int seed, int lod)
    {
        var rng = new Rng(seed * 977 + 41);
        var m = new Mason("slavic bell tower", seed, lod);
        SlavicCoat coat = SlavicChurchCoat(rng, seed % 5 is 1 or 4 or 2 ? true : false);
        float half = Draw(rng, 3.8f, 4.3f);
        bool slim = seed % 5 is 2 or 3;
        SlavicSkin roof = (seed % 5) switch
        {
            0 => new(KitMaterial.Planks, Rgb(0.80f, 0.82f, 0.86f)), 1 => new(KitMaterial.RoofTile, Rgb(0.42f, 0.80f, 0.60f)),
            2 => new(KitMaterial.Brick, SlavicRed(rng)), 3 => new(KitMaterial.Plaster, SlavicWhite), _ => new(KitMaterial.Planks, Rgb(1, 0.80f, 0.62f))
        };
        SlavicBelfry(m, 0, 0, half, Draw(rng, 8.5f, 11.5f), slim ? Draw(rng, 5, 8) : Chance(rng, 0.4f) ? 3.2f : 0, Draw(rng, 4.2f, 5.2f), half * Draw(rng, 2.6f, 3.5f), coat, roof, Chance(rng, 0.6f), roof.Material is KitMaterial.Brick or KitMaterial.Plaster);
        m.Mesh.Footprint = new(half + 0.4f, half + 0.4f);
        return m.Mesh;
    }

    /// <summary>White limewash or red brick with white trim; gold on the great dome, gold or paint on the others.</summary>
    private static SlavicCoat SlavicChurchCoat(Rng rng, bool brick)
    {
        SlavicSkin dome = Chance(rng, 0.35f) ? SlavicGold : SlavicPaintedDome(rng);
        SlavicSkin roof = Chance(rng, 0.5f) ? new(KitMaterial.Plaster, Rgb(0.38f, 0.56f, 0.46f)) : new(KitMaterial.Slate, Rgb(0.95f, 1, 1));
        uint white = Times(SlavicWhite, Draw(rng, 0.95f, 1));
        return brick ? new(KitMaterial.Brick, SlavicRed(rng), KitMaterial.Plaster, white, roof, dome, SlavicGold)
                     : new(KitMaterial.Plaster, white, KitMaterial.Plaster, Rgb(1, 0.97f, 0.92f), roof, dome, SlavicGold);
    }
}
