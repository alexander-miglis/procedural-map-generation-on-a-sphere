// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using D = PlanetGen.Rendering.Medieval.Architecture.IberianDoor;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// The baths of the south: hot rooms under domes and vaults full of little stars, and a cool porch before them.
public static partial class Architecture
{
    /// <summary>A hole for light and steam: a square of glass in a collar of clay.</summary>
    /// <param name="n">Out of the vault.</param>
    private static void IberianStar(Mason m, Vector3 p, Vector3 n)
    {
        if (!m.Near) return;
        m.Beam(KitMaterial.Plaster, Rgb(0.84f, 0.56f, 0.40f), p - n * 0.1f, p + n * 0.1f, 0.24f, 0.24f);
        Vector3 u = Vector3.Normalize(Vector3.Cross(MathF.Abs(n.Y) > 0.98f ? Vector3.UnitZ : Vector3.UnitY, n)) * 0.075f, v = Vector3.Cross(n, u), c = p + n * 0.106f;
        m.Quad(KitMaterial.Glass, White, c - u - v, c + u - v, c + u + v, c - u + v);
    }

    /// <summary>A smooth low dome, as over a bath or a public oven, with rows of stars.</summary>
    /// <param name="flat">Its height as a part of its radius.</param>
    /// <param name="rows">Rows of holes near by; 0 for none.</param>
    private static void IberianVault(Mason m, float x, float z, float r, float y, float flat, KitMaterial coat, uint tint, int rows)
    {
        bool small = r < 1.5f;
        int sides = m.Pick(small ? 10 : 14, small ? 6 : 8, small ? 4 : 6), steps = m.Pick(small ? 4 : 5, small ? 2 : 3, 2);
        var cap = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++) { float a = QuarterTurn * i / steps; cap[i] = new(Math.Max(0.02f, r * MathF.Cos(a)), y + r * flat * MathF.Sin(a)); }
        m.Lathe(coat, tint, x, z, sides, cap, true, small && m.Far ? 0.5f : 0);
        if (!m.Near) return;
        int first = small ? 4 : 8;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < first - j * 3; i++)
            {
                float t = MathF.Tau * (i + 0.5f * j) / (first - j * 3), a = 0.62f + 0.42f * j;
                IberianStar(m, new(x + MathF.Sin(t) * r * MathF.Cos(a), y + r * flat * MathF.Sin(a), z + MathF.Cos(t) * r * MathF.Cos(a)), Vector3.Normalize(new(MathF.Sin(t) * MathF.Cos(a) * flat, MathF.Sin(a), MathF.Cos(t) * MathF.Cos(a) * flat)));
            }
        m.Lathe(coat, Times(tint, 0.94f), x, z, 7, [new(0.16f, y + r * flat - 0.04f), new(0.13f, y + r * flat + 0.18f), new(0.01f, y + r * flat + 0.26f)]);
    }

    /// <summary>A round vault along z over two walls, seen from outside, with its ends closed.</summary>
    /// <param name="stars">Holes in a row; there are two rows.</param>
    private static void IberianTunnel(Mason m, float x, float r, float z0, float z1, float y, float flat, KitMaterial coat, uint tint, KitMaterial wall, uint stone, int stars)
    {
        int n = m.Pick(8, 5, 3);
        var rim = new Vector2[n + 1];
        for (int i = 0; i <= n; i++) { float a = MathF.PI * i / n; rim[i] = new(r * MathF.Cos(a), r * flat * MathF.Sin(a)); }
        Vector3 At(Vector2 p, float z) => new(x + p.X, y + p.Y, z);
        for (int i = 0; i < n; i++) m.Quad(coat, tint, At(rim[i], z1), At(rim[i], z0), At(rim[i + 1], z0), At(rim[i + 1], z1), Vector3.UnitZ);
        m.Poly(wall, stone, [.. rim.Select(p => At(p, z1))]);
        m.Poly(wall, stone, [.. rim.Reverse().Select(p => At(p, z0))]);
        for (int k = 0; k < stars; k++)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float a = 0.85f + 0.2f * (k % 2);
                IberianStar(m, new(x + s * r * MathF.Cos(a), y + r * flat * MathF.Sin(a), z0 + (z1 - z0) * (k + 0.5f) / stars), Vector3.Normalize(new(s * MathF.Cos(a) * flat, MathF.Sin(a), 0)));
            }
    }

    /// <param name="Plan">0 five domes behind a porch, 1 three vaults, 2 a high hall among low roofs, 3 one great dome on eight sides, 4 a pool in a court.</param>
    private readonly record struct IberianBathCard(int Plan, C Coat, int Clay, S Stand);

    private static readonly IberianBathCard[] IberianBathPack =
    [
        new(0, C.White, 0, S.Moorish),
        new(3, C.Brick, 0, S.Pointed),
        new(1, C.White, 0, S.None),
        new(2, C.Gold, 1, S.Columns),
        new(4, C.Ochre, 1, S.Moorish),
        new(1, C.Toledo, 1, S.None),
        new(3, C.White, 4, S.Moorish),
        new(2, C.Rose, 0, S.Piers),
        new(0, C.Earth, 0, S.Piers),
        new(4, C.White, 0, S.Columns)
    ];

    private static KitMesh IberianBathhouse(int seed, int lod)
    {
        const float hw = 5.85f, z0 = -6.85f, z1 = 6.4f;
        const Sides both = Sides.Left | Sides.Right;
        var rng = new Rng(seed * 43 + 11);
        var m = new Mason("iberian bathhouse", seed, lod);
        IberianBathCard card = IberianBathPack[(seed & 0x7fffffff) % IberianBathPack.Length];
        IberianMakings of = IberianMakings.Of(card.Coat, card.Coat, card.Clay, rng);
        float way = of.Side, signX = way * 2.2f, signZ = z1;
        IberianSkin skin = of.Low, plain = of.Plain;
        uint field = Choose(rng, [Rgb(0.42f, 0.60f, 0.66f), Rgb(0.46f, 0.66f, 0.52f), Rgb(0.96f, 0.74f, 0.46f)]), shell = skin.Wall == KitMaterial.Plaster ? Mix(skin.Tint, White, 0.4f) : Rgb(0.98f, 0.95f, 0.88f);
        KitMaterial coat = card.Coat == C.Brick ? KitMaterial.Brick : KitMaterial.Plaster;
        void Flues(float x, float z, float top, int count)
        {
            // The fire is under the floor, and its smoke goes up inside the walls.
            for (int i = 0; i < count; i++)
            {
                if (m.Far && i > 0) m.Anchor("chimney", new(x - way * 1.15f * i, top - 0.35f * i + 0.25f, z), Vector3.UnitY);
                else IberianSmoke(m, i == 0 ? 0 : 2, x - way * 1.15f * i, z, 2, top - 0.35f * i, of.Lime, of.Cover.Clay);
            }
        }
        // What a dome stands on.
        void Ring(float x, float z, float r, float more, float y0, float y1)
        {
            bool small = r < 1.5f;
            m.Lathe(skin.Wall, skin.Tint, x, z, m.Pick(small ? 10 : 14, small ? 6 : 8, small ? 4 : 6), !m.Near ? [new(r, y0), new(r, y1)] : [new(r + more, y0), new(r + more, y1), new(r, y1)], true, small && m.Far ? 0.5f : 0);
        }
        void Furnace(float x0, float x1, float z, float high)
        {
            IberianRaise(m, new IberianBody(x0, x1, z0, z, high) { Top = IberianCap.Fore, Rise = 0.7f, Above = plain with { Bands = false }, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front }, s => s == 2 ? [new Opening(0, 0.0f, 1.2f, 1.7f, Head.Round, Fill.Dark) { FrameMaterial = KitMaterial.Brick, FrameTint = White, Frame = 0.2f }] : []);
        }
        switch (card.Plan)
        {
            case 0:
            {
                const float mid = 2.7f, back = z0 + 1.7f;
                IberianHouseOn(m, of, new(-hw, hw, mid, z1, 1, 3.3f, 0, R.Terrace, null, U.Slits) { Kept = 0, Party = both, Hidden = Sides.Back, Bare = true, Open = new(card.Stand, -hw, hw, 2.6f, card.Stand == S.Moorish ? 5 : 3) }, inside: rear =>
                {
                    rear.Moorish(0, 1.4f, 2.45f, field);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) rear.Slit(s * 3.4f, 1.3f, 0.5f, 0.8f, Head.Round);
                });
                var hot = new IberianBody(-hw, hw, back, mid, 4.6f) { Top = IberianCap.Flat, Parapet = 0.35f, Above = skin, Cover = of.Cover, Oak = of.Oak, Party = both, Paving = KitMaterial.Plaster, PavingTint = Rgb(0.95f, 0.90f, 0.82f) };
                IberianRaise(m, hot, s => s == 2 ? [plain.Glass(-3, 2.6f, 0.6f, 0.6f), plain.Glass(3, 2.6f, 0.6f, 0.6f)] : []);
                float cz = (back + mid) / 2, foot = m.Far ? hot.High : hot.Deck;
                Ring(0, cz, 2.4f, 0.15f, foot, hot.High + 0.7f);
                IberianVault(m, 0, cz, 2.4f, hot.High + 0.7f, 0.86f, coat, shell, 2);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        IberianVault(m, s * 4.3f, cz + t * 2.6f, 1.25f, foot, 0.95f, coat, shell, 1);
                Furnace(-hw + 0.8f, hw - 0.8f, back, 2.5f);
                Flues(way * 3.4f, back + 0.45f, 7.6f, 3);
                (signX, signZ) = (way * 1.95f, z1);
                break;
            }
            case 1:
            {
                float third = 2 * hw / 3, r = third / 2, high = 3.5f;
                for (int k = -1; k <= 1; k++)
                {
                    float front = k == 0 ? 3.2f : z1 - 0.9f, x = k * third;
                    var room = new IberianBody(x - r, x + r, z0 + 1.5f, front, high) { Top = IberianCap.None, Above = skin, Cover = of.Cover, Oak = of.Oak, Hidden = k < 0 ? Sides.Right : k > 0 ? Sides.Left : both, Party = k < 0 ? Sides.Left : Sides.Right };
                    if (k == 0) room = room with { Hidden = both | Sides.Front };
                    float q = k;
                    IberianRaise(m, room, s => s == 0 ? [plain.Glass(0, 1.5f, 0.8f, 1.2f, Head.Round) with { Landmark = true }] : s == 2 ? [plain.Glass(0, 2.3f, 0.6f, 0.6f)] : []);
                    IberianTunnel(m, x, r, room.Z0, front, high, 0.8f, coat, shell, skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall, skin.Tint, 4);
                    if (!m.Far && k != 0) IberianLight(m, new(new(x, 0, front), Vector3.UnitX), 0, high + r * 0.32f, 0.36f);
                }
                // The gate is higher than what is behind it, as befits the only thing one sees from the street.
                var gate = new IberianBody(-2.35f, 2.35f, 3.2f, z1 - 0.1f, 5.9f) { Top = card.Coat == C.White ? IberianCap.Merlons : IberianCap.Hip, Rise = 1.0f, Eave = 0.3f, Verge = 0.3f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [4.2f] };
                var plan = new IberianFront(m, gate, of.Oak, of.Paint, 1);
                plan.Moorish(0, 1.6f, 3.1f, field);
                foreach (int s in (ReadOnlySpan<int>)[-1, 0, 1]) plan.Slit(s * 1.1f, 4.55f, 0.4f, 0.65f, Head.Round);
                IberianRaise(m, gate, s => s == 0 ? plan.Holes : []);
                plan.Trim();
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far) m.Box(KitMaterial.Ashlar, Rgb(1, 0.94f, 0.82f), new(s * 4.1f - 1.3f, 0, z1 - 0.9f), new(s * 4.1f + 1.3f, 0.45f, z1 - 0.45f), Sides.Bottom | Sides.Back);
                Furnace(-hw + 1.5f, hw - 1.5f, z0 + 1.5f, 2.4f);
                Flues(way * 4.0f, z0 + 2.0f, 7.4f, 3);
                (signX, signZ) = (way * 1.75f, z1 - 0.1f);
                break;
            }
            case 2:
            {
                const float mid = 2.4f, half = 3.3f, back = z0 + 1.4f;
                IberianHouseOn(m, of, new(-hw, hw, mid, z1, 1, 3.2f, 0, R.Shed, null, U.Slits) { Kept = 0, Party = both, Bare = true, Slope = 0.3f, Open = new(card.Stand, -hw, hw, 3.2f, 5) }, inside: rear =>
                {
                    rear.Door(0, 1.5f, 2.4f, Head.Round);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { rear.Window(s * 2.3f, 1.2f, 0.8f, 1.1f, false, false, Head.Round); rear.Slit(s * 4.4f, 1.4f, 0.5f, 0.8f, Head.Round); }
                });
                var hall = new IberianBody(-half, half, back, mid, 6.1f) { Top = IberianCap.Hip, Rise = 1.5f, Eave = 0.36f, Verge = 0.3f, Above = skin, Cover = of.Cover, Oak = of.Oak, Skirt = 0 };
                IberianRaise(m, hall with { Foot = m.Far ? 3 : 0 }, s => s % 2 == 0 ? [.. ((float[])[-2, 0, 2]).Select(x => skin.Glass(x, 4.9f, 0.7f, 0.9f, Head.Round))] : [.. ((float[])[-1.9f, 1.9f]).Select(x => skin.Glass(x, 4.9f, 0.7f, 0.9f, Head.Round))]);
                IberianLouvre(m, 0, (hall.Z0 + hall.Z1) / 2, hall.High + 0.8f, hall.Peak - 0.1f, 2.0f, 1.6f, 0.95f, of.Oak, of.Cover, true);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    var aisle = new IberianBody(s < 0 ? -hw : half, s < 0 ? -half : hw, back, mid, 3.1f) { Top = s < 0 ? IberianCap.Left : IberianCap.Right, Rise = 1.1f, Above = skin, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front | (s < 0 ? Sides.Right : Sides.Left), Party = s < 0 ? Sides.Left : Sides.Right };
                    IberianRaise(m, aisle, k => k == 2 ? [plain.Glass(0, 1.5f, 0.8f, 0.9f)] : []);
                }
                Furnace(-half, half, back, 2.6f);
                Flues(way * 4.3f, back + 0.7f, 8.0f, 2);
                (signX, signZ) = (way * 1.2f, z1);
                break;
            }
            case 3:
            {
                const float back = z0 + 1.6f, front = 4.5f, r = 3.25f;
                var block = new IberianBody(-hw, hw, back, front, 4.4f) { Top = IberianCap.Flat, Parapet = 0.45f, Above = skin, Cover = of.Cover, Oak = of.Oak, Party = both, Paving = KitMaterial.Brick };
                var plan = new IberianFront(m, block, of.Oak, of.Paint, 2);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) plan.Twin(s * 3.9f, 1.5f, 1.3f, 1.7f, card.Stand == S.Pointed ? IberianHead.Keel : IberianHead.Horseshoe);
                IberianRaise(m, block, s => s == 0 ? plan.Holes : s == 2 ? [plain.Glass(-4.4f, 2.4f, 0.7f, 0.7f), plain.Glass(4.4f, 2.4f, 0.7f, 0.7f)] : []);
                plan.Trim();
                float cz = (back + front) / 2;
                bool glazed = card.Clay == 4;
                IberianDome(m, 0, cz, r, m.Far ? block.High : block.Deck, 2.5f, skin.Wall, skin.Tint, glazed ? of.Cover.Pan : KitMaterial.RoofTile, glazed ? of.Cover.Under : of.Cover.Clay, skin.Frame, 0.72f, true, true);
                var gate = new IberianBody(-1.75f, 1.75f, front, z1 - 0.5f, 5.0f) { Top = IberianCap.Gable, Rise = 0.8f, Eave = 0.2f, Verge = 0.2f, Above = skin, Cover = of.Cover, Oak = of.Oak };
                var way0 = new IberianFront(m, gate, of.Oak, of.Paint, 1);
                if (card.Stand == S.Pointed) way0.Door(0, 1.7f, 3.0f, Head.Pointed); else way0.Moorish(0, 1.55f, 2.8f, field);
                way0.Add(way0.Skin(4).Glass(0, 4.0f, 0.8f, 0.8f, Head.Circle));
                IberianRaise(m, gate, s => s == 0 ? way0.Holes : []);
                way0.Trim();
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far) m.Box(KitMaterial.Ashlar, Rgb(1, 0.94f, 0.82f), new(s * 3.9f - 1.4f, 0, front), new(s * 3.9f + 1.4f, 0.45f, front + 0.45f), Sides.Bottom | Sides.Back);
                Furnace(-hw + 1.2f, hw - 1.2f, back, 2.5f);
                Flues(way * 5.1f, back + 0.45f, 7.0f, 2);
                (signX, signZ) = (way * 2.6f, front);
                break;
            }
            default:
            {
                // One undresses in the front wing, swims in the open air, and sweats at the back.
                const float yard0 = -2.85f, yard1 = 3.3f;
                IberianHouseOn(m, of, new(-hw, hw, yard1, z1, 1, 3.3f, 0, R.Eaves, D.Moorish, U.Slits) { Kept = 1, Party = both, Bare = true, Slope = 0.4f }, more: s => s == 2 ? [plain.Door(0, 1.4f, 2.4f, Head.Round, of.Paint), plain.Glass(-3, 1.3f, 0.8f, 1), plain.Glass(3, 1.3f, 0.8f, 1)] : []);
                IberianBody hot = IberianHouseOn(m, of, new(-hw, hw, z0 + 0.1f, yard0, 1, 3.4f, 0, R.Terrace, null, U.Slits) { Kept = 0, Party = both, Bare = true, Open = new(card.Stand, -hw, hw, 1.7f, 4) }, inside: rear =>
                {
                    rear.Moorish(way * 1.46f, 1.2f, 2.4f, field);
                    foreach (int s in (ReadOnlySpan<int>)[-3, 3]) rear.Slit(way * s * 1.46f, 1.3f, 0.5f, 0.8f, Head.Round);
                }, more: s => s == 2 ? [new Opening(way * 2, 0, 1.2f, 1.7f, Head.Round, Fill.Dark) { FrameMaterial = KitMaterial.Brick, FrameTint = White, Frame = 0.2f }, plain.Glass(-way * 2, 2.4f, 0.6f, 0.6f)] : []);
                float foot = m.Far ? hot.High : hot.Deck, cz = (hot.Z0 + hot.Z1) / 2;
                foreach (int s in (ReadOnlySpan<int>)[-1, 0, 1])
                {
                    float r = s == 0 ? 1.75f : 1.3f;
                    float up = hot.High + (s == 0 ? 0.8f : m.Far ? 0 : 0.3f);
                    if (s == 0 || !m.Far) Ring(s * 3.6f, cz, r, 0.1f, foot, up);
                    IberianVault(m, s * 3.6f, cz, r, up, 0.9f, coat, shell, 1);
                }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) IberianBound(m, skin, of.Cover.Clay, s < 0 ? -hw : hw - 0.34f, s < 0 ? -hw + 0.34f : hw, yard0, yard1, 2.9f, Sides.Front);
                if (!m.Far) m.Quad(KitMaterial.Ashlar, Rgb(1, 0.95f, 0.86f), new(-hw + 0.1f, 0.02f, yard1), new(hw - 0.1f, 0.02f, yard1), new(hw - 0.1f, 0.02f, yard0), new(-hw + 0.1f, 0.02f, yard0));
                IberianPool(m, -2.3f, 2.3f, -1.4f, 1.9f, 0.02f, 0.4f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (m.Near || m.Middle && s == (int)way) IberianTree(m, s * 4.1f, 1.6f, 0, 2.9f);
                Flues(way * 4.9f, z0 + 0.6f, 7.2f, 2);
                (signX, signZ) = (-way * 2.6f, z1);
                break;
            }
        }
        IberianSign(m, new(new(0, 0, signZ), Vector3.UnitX), signX, 2.95f, IberianTrade.Bather, of.Dye);
        // Whoever has no copper for the hot room washes at the tub by the door.
        CampCask(m, Rgb(0.95f, 0.76f, 0.56f), signX + way * 0.75f, card.Plan is 0 or 2 ? 0.03f : 0, signZ - (card.Plan is 0 or 2 ? 1.6f : -0.5f), 0.5f, 0.62f, true, false, IberianWater);
        m.Mesh.Footprint = new(6, 7);
        return m.Mesh;
    }

    /// <summary>A round light without glass bars, high in a gable.</summary>
    private static void IberianLight(Mason m, in Facade f, float x, float y, float r)
    {
        int n = m.Pick(8, 6, 4);
        var ring = new Vector3[n];
        var pane = new Vector3[n];
        for (int i = 0; i < n; i++) { float a = MathF.Tau * i / n; Vector2 p = new(MathF.Cos(a), MathF.Sin(a)); ring[i] = f.At(new Vector2(x, y) + p * (r + 0.13f), 0.012f); pane[i] = f.At(new Vector2(x, y) + p * r, 0.024f); }
        m.Poly(KitMaterial.Brick, White, ring);
        m.Poly(KitMaterial.Glass, White, pane);
    }
}
