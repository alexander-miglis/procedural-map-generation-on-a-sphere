// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// What the south keeps for the winter: grain on legs, behind buttresses or in round towers, and horses under their hay.
public static partial class Architecture
{
    // ---- The granary --------------------------------------------------------------------------------

    /// <param name="Plan">0 a chest on legs, 1 a tall hall with doors above each other, 2 floors over an arcade, 3 three round towers, 4 a tower before a long low hall.</param>
    private readonly record struct IberianGrainCard(int Plan, C Low, C High, int Clay, S Stand = S.None);

    private static readonly IberianGrainCard[] IberianGrainPack =
    [
        new(0, C.Rubble, C.Adobe, 1),
        new(1, C.Rubble, C.Rubble, 0),
        new(3, C.White, C.White, 0),
        new(2, C.Brick, C.Brick, 0, S.Pointed),
        new(4, C.Ochre, C.Ochre, 2),
        new(0, C.Gold, C.Gold, 0),
        new(1, C.White, C.White, 3),
        new(3, C.Toledo, C.Toledo, 1),
        new(2, C.Rubble, C.White, 0, S.Piers),
        new(4, C.Toledo, C.Toledo, 0)
    ];

    private static KitMesh IberianGranary(int seed, int lod)
    {
        const float hw = 4.35f, z0 = -8.3f, z1 = 7.9f;
        var rng = new Rng(seed * 47 + 3);
        var m = new Mason("iberian granary", seed, lod);
        IberianGrainCard card = IberianGrainPack[(seed & 0x7fffffff) % IberianGrainPack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float way = of.Side;
        IberianSkin skin = of.Low;
        // Air must get in, and rain and birds must not.
        Opening Vent(in IberianSkin s, float x, float y, float w = 0.5f, float h = 0.55f, Head head = Head.Flat) => s.Glass(x, y, w, h, head) with { Fill = Fill.Boards, Tint = of.Paint, Frame = 0.09f, Depth = 0.12f };
        List<Opening> Vents(IberianSkin s, float[] xs, float[] ys, float w = 0.5f, float h = 0.55f, Head head = Head.Flat) => [.. ys.SelectMany(y => xs.Select(x => Vent(s, x, y, w, h, head)))];
        void Loft(IberianFront front, float x, float y, float w = 1.15f, float h = 1.6f, bool hoist = false)
        {
            front.Add(front.Skin(y).Door(x, w, h, Head.Flat, of.Paint) with { Y = y, Fill = Fill.Boards, Frame = 0.13f, Landmark = hoist });
            if (hoist) front.Later(() => IberianHoist(m, front.Plane(y), x, y + h + 0.42f, 0.85f, 3.0f, of.Oak));
        }
        void Sacks(float x, float z, float y, int count)
        {
            if (!m.Near) return;
            for (int i = 0; i < count; i++) CampFullSack(m, Times(Rgb(0.98f, 0.90f, 0.76f), 0.9f + 0.05f * (i % 3)), x + way * 0.52f * i, y, z - 0.14f * (i % 2), 0.26f, 0.76f, i == 1, IberianStraw);
        }
        switch (card.Plan)
        {
            case 0:
            {
                // No mouse climbs past the flat stones on top of the legs.
                const float deck = 2.25f, front = 6.3f, back = -7.6f, half = 3.05f;
                bool wood = card.High == C.Adobe;
                int rows = m.Pick(5, 5, 3);
                uint stone = Mix(skin.Tint, White, 0.4f);
                for (int i = 0; i < rows; i++)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float z = back + 0.5f + (front - back - 1.0f) * i / (rows - 1);
                        m.Taper(KitMaterial.Ashlar, stone, s * (half - 0.45f), 0, z, 0.66f, 0.66f, 0.42f, 0.42f, m.Far ? deck : 1.72f, false);
                        if (!m.Far) m.Block(KitMaterial.Ashlar, stone, s * (half - 0.45f), 1.72f, z, 1.02f, 0.16f, 1.02f, Sides.None);
                    }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far) m.Beam(KitMaterial.Timber, of.Oak, new(s * (half - 0.45f), 2.0f, back + 0.05f), new(s * (half - 0.45f), 2.0f, front - 0.05f), 0.3f, 0.24f);
                m.Quad(KitMaterial.Planks, Times(of.Oak, 0.7f), new(-half, deck - 0.1f, back), new(half, deck - 0.1f, back), new(half, deck - 0.1f, front), new(-half, deck - 0.1f, front), Vector3.UnitX);
                IberianSkin chest = wood ? new(KitMaterial.Planks, Times(of.Oak, 1.05f), 0, KitMaterial.Timber, of.Oak, false) : skin with { Quoins = false };
                var body = new IberianBody(-half, half, back, front, 4.85f) { Foot = deck - 0.1f, Top = IberianCap.Hip, Rise = 1.5f, Eave = 0.55f, Verge = 0.5f, Above = chest, Cover = of.Cover, Oak = of.Oak, Skirt = 0 };
                float[] along = [-5.6f, -3.4f, -1.2f, 1.2f, 3.4f, 5.6f];
                var face = new IberianFront(m, body, of.Oak, of.Paint, 1);
                face.Add(chest.Door(0, 1.0f, 1.85f, Head.Flat, of.Paint) with { Y = deck + 0.1f, Frame = 0.12f });
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) face.Add(Vent(chest, s * 1.9f, 3.3f));
                IberianRaise(m, body, s => s == 0 ? face.Holes : s == 2 ? Vents(chest, [-1.6f, 0, 1.6f], [3.4f]) : m.Middle ? [] : Vents(chest, along, [3.1f, 4.0f], 0.6f, 0.35f));
                face.Trim();
                if (!m.Far)
                {
                    foreach (int s in (ReadOnlySpan<int>)[1, 2, 3])
                    {
                        // The posts between which the boards or the stones are set.
                        Facade f = body.Wall(s);
                        float h2 = s % 2 == 0 ? half : (front - back) / 2;
                        int posts = m.Pick(s % 2 == 0 ? 3 : 7, 2, 0);
                        for (int i = 0; i <= posts; i++) { float x = Math.Clamp(-h2 + 2 * h2 * i / posts, -h2 + 0.1f, h2 - 0.1f); m.Slab(f, wood ? KitMaterial.Timber : KitMaterial.Ashlar, wood ? of.Oak : stone, x - 0.1f, x + 0.1f, deck - 0.1f, 4.75f, 0.06f + 0.01f * (s % 2), Vector3.UnitY); }
                    }
                    IberianBalcony(m, body.Front(0), -half, half, deck + 0.08f, 0.8f, of.Oak, of.Oak, false, 0.3f);
                }
                // A stair that ends a step short, for the same reason.
                int steps = m.Pick(7, 1, 0);
                for (int i = 0; i < steps; i++) { float d = 1.4f / steps; m.Box(KitMaterial.Ashlar, stone, new(-0.75f, 0, 7.3f + d * i), new(0.75f, 1.95f * (steps - i) / steps, 7.3f + d * (i + 1)), Sides.Bottom | (i > 0 ? Sides.Back : 0)); }
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { float z = (front + back) / 2 + s * ((front - back) / 2 - half); m.Taper(KitMaterial.Ashlar, stone, 0, body.Peak - 0.05f, z, 0.34f, 0.34f, 0.26f, 0.26f, 0.35f); m.Taper(KitMaterial.Ashlar, stone, 0, body.Peak + 0.3f, z, 0.42f, 0.42f, 0.02f, 0.02f, 0.75f, false, true); }
                Sacks(-way * 1.9f, front - 1.2f, 0, 4);
                IberianLogs(m, way * 0.4f, back + 2.0f, 0, 12, 5, Rgb(0.9f, 0.76f, 0.62f));
                CampBasket(m, Rgb(0.95f, 0.82f, 0.6f), way * 1.9f, 0, front - 1.6f, 0.36f, 0.46f, KitMaterial.Straw, IberianStraw, 6);
                break;
            }
            case 1:
            {
                const float half = 3.85f;
                float high = Draw(rng, 8.2f, 8.7f);
                var body = new IberianBody(-half, half, z0, z1, high) { Top = IberianCap.Gable, Rise = 1.75f, Eave = 0.3f, Verge = 0.3f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [3.5f, 6.0f], Sag = 0.12f };
                var front = new IberianFront(m, body, of.Oak, of.Paint, 2);
                front.Door(0, 2.2f, 2.8f, Head.Round);
                Loft(front, 0, 3.75f);
                Loft(front, 0, 6.3f, hoist: true);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (float y in (ReadOnlySpan<float>)[1.6f, 4.3f, 6.7f]) front.Add(Vent(skin, s * 2.45f, y));
                IberianRaise(m, body, s => s == 0 ? front.Holes : s == 2 ? Vents(skin, [-2, 0, 2], [4.2f, 6.6f]) : Vents(skin, [-6.2f, -2.1f, 2.1f, 6.2f], m.Near ? [1.6f, 4.2f, 6.6f] : [4.2f]));
                front.Trim();
                bool white = skin.Wall == KitMaterial.Plaster;
                foreach (int s in (ReadOnlySpan<int>)[1, 3]) foreach (float x in (ReadOnlySpan<float>)[-7.7f, -4.1f, 0, 4.1f, 7.7f]) Buttress(m, body.Wall(s), x, high * 0.74f, 0.7f, 0.52f, white ? KitMaterial.Plaster : KitMaterial.Ashlar, white ? skin.Tint : skin.Frame, skin.Frame);
                Sacks(way * 1.75f, z1 + 0.45f, 0, 4);
                break;
            }
            case 2:
            {
                // Under the arches the grain is weighed, and over them it lies on four floors of nothing but air holes.
                IberianBody body = IberianHouseOn(m, of, new(-hw, hw, z0, z1, 3, 3.7f, 2.5f, R.Hip, null, U.Slits) { Bare = true, Kept = 3, Open = new(card.Stand, -hw, hw, 3.4f, 2), Slope = 0.42f, Eave = 0.4f, Verge = 0.3f }, front =>
                {
                    Loft(front, 0, 6.5f, hoist: true);
                    foreach (float y in (ReadOnlySpan<float>)[4.6f, 7.0f])
                        for (int i = 0; i < 5; i++) if (i != 2 || y < 6) front.Add(Vent(front.Skin(y), (i - 2) * 1.55f, y, 0.55f, 0.8f, Head.Round));
                }, rear => { rear.Door(way * 1.6f, 1.6f, 2.5f, Head.Round); rear.Slit(-way * 1.8f, 1.4f, 0.6f, 0.8f); },
                    s => s == 2 ? Vents(of.High, [-2.4f, 0, 2.4f], [4.6f, 7.0f], 0.55f, 0.8f, Head.Round) : m.Far ? [] : Vents(of.High, m.Near ? [-6, -3, 0, 3, 6] : [-5.5f, 0, 5.5f], [4.6f, 7.0f], 0.55f, 0.7f));
                IberianLouvre(m, 0, -0.2f, body.High + 1.0f, body.Peak - 0.05f, 2.4f, 1.5f, 1.0f, of.Oak, of.Cover, true);
                Sacks(-way * 2.6f, z1 - 1.6f, 0.03f, 3);
                CampBasket(m, Rgb(0.95f, 0.82f, 0.6f), way * 0.6f, 0.03f, z1 - 0.8f, 0.38f, 0.5f, KitMaterial.Straw, IberianStraw, 6);
                break;
            }
            case 3:
            {
                // Round, so that the grain presses evenly. Each harvest has a tower.
                float[] at = [5.2f, -0.15f, -5.5f], tall = [Draw(rng, 6.6f, 7.0f), Draw(rng, 7.6f, 8.0f), Draw(rng, 6.9f, 7.3f)];
                const float r = 2.62f;
                int sides = m.Pick(14, 8, 6);
                KitMaterial wall = skin.Wall;
                for (int k = 0; k < 3; k++)
                {
                    float z = at[k], h = tall[k], rise = 2.4f, eave = m.Far ? 0 : 0.28f;
                    if (m.Far) m.Lathe(wall, skin.Tint, 0, z, sides, [new(r, 0), new(r * 0.95f, h)], true, 0.5f);
                    else
                    {
                        m.Lathe(skin.Skirt != 0 ? wall : KitMaterial.Ashlar, skin.Skirt != 0 ? skin.Skirt : Mix(skin.Frame, White, 0.3f), 0, z, sides, [new(r + 0.02f, 0), new(r + 0.01f, 0.8f), new(r - 0.03f, 0.82f)], true, 0.5f);
                        m.Lathe(wall, skin.Tint, 0, z, sides, [new(r, 0.8f), new(r * 0.95f, h)], true, 0.5f);
                        m.Lathe(skin.Skirt != 0 ? KitMaterial.Plaster : KitMaterial.Brick, skin.Skirt != 0 ? skin.Skirt : Rgb(1, 0.92f, 0.84f), 0, z, sides, [new(r * 0.95f, h - 0.4f), new(r * 0.95f + 0.05f, h - 0.36f), new(r * 0.95f + 0.05f, h - 0.1f)], true, 0.5f);
                    }
                    float brim = r * 0.95f + eave;
                    m.Lathe(of.Cover.Pan, of.Cover.Under, 0, z, sides, m.Far ? [new(brim, h), new(0.02f, h + rise)] : [new(r * 0.9f, h - 0.1f), new(brim, h - 0.12f), new(brim, h), new(brim * 0.52f, h + rise * 0.46f), new(0.02f, h + rise)], true, 0.5f);
                    if (m.Near)
                    {
                        // Tiles laid down the cone, each row to its own eave.
                        for (int i = 0; i < sides; i++)
                        {
                            float a = MathF.Tau * i / sides;
                            Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a));
                            m.Beam(of.Cover.Pipe, of.Cover.Over, new Vector3(0, h + 0.03f, z) + o * (brim * MathF.Cos(MathF.PI / sides) + 0.02f), new Vector3(0, h + rise * 0.46f + 0.03f, z) + o * brim * 0.52f, 0.2f, 0.12f);
                            if (i % 2 == 0) m.Beam(of.Cover.Pipe, of.Cover.Over, new Vector3(0, h + rise * 0.46f + 0.03f, z) + o * brim * 0.52f, new Vector3(0, h + rise - 0.1f, z) + o * 0.14f, 0.2f, 0.13f, false);
                        }
                        m.Lathe(KitMaterial.Plaster, of.Lime, 0, z, 7, [new(0.24f, h + rise - 0.28f), new(0.2f, h + rise + 0.1f), new(0.01f, h + rise + 0.5f)]);
                    }
                    // Holes all the way round, one row for each floor of boards.
                    if (!m.Far)
                        for (int j = 0; j < m.Pick(3, 2, 0); j++)
                            for (int i = 0; i < m.Pick(7, 4, 0); i++)
                            {
                                float a = MathF.Tau * (i + 0.5f * (j % 2) + 0.25f) / m.Pick(7, 4, 1), y = 2.4f + (h - 3.6f) * j / m.Pick(2, 1, 1), flat = r * (1 - 0.05f * y / h) * (m.Near ? 0.999f : 0.985f);
                                Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a));
                                if (k == 0 && o.Z > 0.8f || MathF.Abs(o.Z) > 0.9f && y < 3) continue;
                                var f = new Facade(new Vector3(0, 0, z) + o * flat, new(o.Z, 0, -o.X));
                                m.Slab(f, KitMaterial.Planks, of.Paint, -0.24f, 0.24f, y, y + 0.55f, 0.06f, default, -0.08f);
                                if (m.Near) m.Slab(f, KitMaterial.Timber, of.Oak, -0.34f, 0.34f, y + 0.55f, y + 0.67f, 0.12f, default, -0.08f);
                            }
                }
                for (int k = 0; k < 2; k++)
                {
                    float mid = (at[k] + at[k + 1]) / 2;
                    IberianRaise(m, new IberianBody(-1.5f, 1.5f, mid - 1.6f, mid + 1.6f, 2.7f) { Top = IberianCap.Gable, Rise = 0.8f, Eave = 0.2f, Verge = 0.02f, Above = skin with { Quoins = false }, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front | Sides.Back }, s => s == (way > 0 ? 1 : 3) ? [of.Plain.Door(0, 1.0f, 2.0f, Head.Round, of.Paint)] : []);
                }
                // The porch before the first of them, flat where a tower is round.
                var porch = new IberianBody(-1.35f, 1.35f, at[0] + 1.6f, z1 + 0.25f, 5.6f) { Top = IberianCap.Gable, Rise = 0.75f, Eave = 0.2f, Verge = 0.2f, Above = skin with { Quoins = false }, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Back };
                var gate = new IberianFront(m, porch, of.Oak, of.Paint, 1);
                gate.Door(0, 1.5f, 2.5f, Head.Round);
                Loft(gate, 0, 3.6f, 1.05f, 1.55f, true);
                IberianRaise(m, porch, s => s == 0 ? gate.Holes : []);
                gate.Trim();
                Sacks(way * 1.7f, z1 + 0.1f, 0, 3);
                break;
            }
            default:
            {
                const float zt = 3.3f;
                float t0 = way > 0 ? -hw + 0.03f : hw - 4.73f, high = Draw(rng, 9.6f, 10.2f);
                var nave = new IberianBody(-hw, hw, z0, zt + 1.2f, 4.7f) { Top = IberianCap.Gable, Rise = 1.75f, Eave = 0.02f, Verge = 0.006f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [3.0f], Sag = 0.12f };
                var gable = new IberianFront(m, nave, of.Oak, of.Paint, 1);
                gable.Door(way * 2.6f, 1.6f, 2.5f, Head.Round);
                gable.Add(Vent(skin, way * 2.6f, 3.7f));
                IberianRaise(m, nave, s => s == 0 ? gable.Holes : s == 2 ? [.. Vents(skin, [-2.4f, 0, 2.4f], [3.4f]), Vent(skin, 0, 4.9f)] : Vents(skin, m.Near ? [-5, -3, -1, 1, 3, 5] : [-4, 0, 4], [3.4f]));
                gable.Trim();
                var tower = new IberianBody(t0, t0 + 4.7f, zt, z1, high) { Top = IberianCap.Hip, Rise = 1.4f, Eave = 0.12f, Verge = 0.03f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [3.4f, 6.4f] };
                var front = new IberianFront(m, tower, of.Oak, of.Paint, 2);
                front.Door(0, 1.5f, 2.4f, Head.Round);
                Loft(front, 0, 7.0f, 1.1f, 1.55f, true);
                Loft(front, 0, 4.0f, 1.1f, 1.55f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (float y in (ReadOnlySpan<float>)[4.4f, 7.4f]) front.Add(Vent(skin, s * 1.55f, y));
                IberianRaise(m, tower, s => s == 0 ? front.Holes : s == 2 ? Vents(skin, [-1.2f, 1.2f], [7.4f]) : Vents(skin, [-1.4f, 0, 1.4f], m.Near ? [4.4f, 7.4f, 8.6f] : [7.4f]));
                front.Trim();
                Sacks(tower.Middle - way * 0.6f + way * 1.8f, z1 + 0.4f, 0, 3);
                CampBasket(m, Rgb(0.95f, 0.82f, 0.6f), way * 3.6f, 0, zt + 1.7f, 0.38f, 0.5f, KitMaterial.Straw, IberianStraw, 6);
                IberianLogs(m, way * 1.2f, zt + 2.1f, 0, 6, 4, Rgb(0.9f, 0.76f, 0.62f));
                break;
            }
        }
        m.Mesh.Footprint = new(4.5f, 8.5f);
        return m.Mesh;
    }

    private static readonly uint IberianStraw = Rgb(1, 0.92f, 0.74f);

    // ---- The stables --------------------------------------------------------------------------------

    /// <param name="Plan">0 a gate in the middle, 1 a porch on posts, 2 the hay in an open loft, 3 a yard, 4 two pavilions and an arcade.</param>
    private readonly record struct IberianHorseCard(int Plan, C Low, C High, int Clay);

    private static readonly IberianHorseCard[] IberianHorsePack =
    [
        new(0, C.White, C.White, 0),
        new(1, C.Rubble, C.Studs, 1),
        new(3, C.Ochre, C.Ochre, 0),
        new(4, C.Brick, C.Brick, 0),
        new(2, C.Toledo, C.Toledo, 2),
        new(1, C.White, C.White, 0),
        new(0, C.Rubble, C.Rubble, 3),
        new(4, C.White, C.White, 1),
        new(2, C.Adobe, C.Adobe, 0),
        new(3, C.Gold, C.Gold, 1)
    ];

    /// <summary>A door in two halves, the upper one open, and straw behind it.</summary>
    private static void IberianStall(Mason m, IberianFront front, float x, float w, float h, uint paint, uint oak, Head head = Head.Flat)
    {
        IberianSkin skin = front.Skin(0);
        bool brick = skin.Wall is KitMaterial.Rubble or KitMaterial.Brick or KitMaterial.Ashlar;
        front.Add(skin.Door(x, w, h, head, paint) with { Fill = m.Near ? Fill.Open : Fill.Dark, Depth = 0.3f, Frame = 0.15f, FrameMaterial = skin.Studs != 0 ? KitMaterial.Timber : brick ? KitMaterial.Brick : skin.Dress, FrameTint = skin.Studs != 0 ? skin.Studs : brick ? Rgb(1, 0.92f, 0.84f) : skin.Frame });
        front.Later(() =>
        {
            Facade f = front.Plane(0);
            // It counts as a door at any distance, whatever is drawn.
            m.Anchor("door", f.At(x, 0, 0.02f), f.Out);
            if (m.Far) return;
            float a = x - w / 2, b = x + w / 2;
            if (!m.Near) { m.Quad(KitMaterial.Planks, paint, f.At(a, 0, 0.03f), f.At(b, 0, 0.03f), f.At(b, 1.2f, 0.03f), f.At(a, 1.2f, 0.03f)); return; }
            const float deep = 1.9f, wall = 0.3f;
            uint dim = Rgb(0.34f, 0.29f, 0.25f);
            m.Quad(KitMaterial.Plaster, dim, f.At(a, 0, -deep), f.At(b, 0, -deep), f.At(b, h, -deep), f.At(a, h, -deep));
            m.Quad(KitMaterial.Plaster, Times(dim, 0.8f), f.At(a, 0, -wall), f.At(a, 0, -deep), f.At(a, h, -deep), f.At(a, h, -wall));
            m.Quad(KitMaterial.Plaster, Times(dim, 0.8f), f.At(b, 0, -deep), f.At(b, 0, -wall), f.At(b, h, -wall), f.At(b, h, -deep));
            m.Quad(KitMaterial.Planks, Times(dim, 0.8f), f.At(a, h, -deep), f.At(b, h, -deep), f.At(b, h, -wall), f.At(a, h, -wall), f.Right);
            m.Quad(KitMaterial.Straw, Rgb(0.80f, 0.72f, 0.56f), f.At(a, 0.02f, 0), f.At(b, 0.02f, 0), f.At(b, 0.02f, -deep), f.At(a, 0.02f, -deep));
            // The hay in the rack at the back.
            m.Poly(KitMaterial.Straw, Rgb(0.86f, 0.78f, 0.58f), [f.At(a, 1.0f, -deep + 0.4f), f.At(b, 1.0f, -deep + 0.4f), f.At(b, 1.75f, -deep), f.At(a, 1.75f, -deep)]);
            Facade leaf = new(f.At(0, 0, -0.16f), f.Right);
            m.Slab(leaf, KitMaterial.Planks, paint, a, b, 0.06f, 1.18f, 0.06f, default, -0.02f);
            foreach (float y in (ReadOnlySpan<float>)[0.26f, 0.92f]) m.Slab(leaf, KitMaterial.Timber, Times(paint, 0.8f), a + 0.03f, b - 0.03f, y, y + 0.12f, 0.09f);
            if (head == Head.Flat) m.Slab(f, KitMaterial.Planks, paint, b + 0.17f, b + 0.17f + w * 0.5f, 1.24f, h - 0.03f, 0.07f, Vector3.UnitY);
        });
    }

    /// <summary>A long basin of stone, full to a hand below its rim.</summary>
    private static void IberianTrough(Mason m, float x, float z, float length, uint stone)
    {
        if (m.Far) return;
        const float w = 0.62f, h = 0.58f, t = 0.11f;
        float a = x - length / 2, b = x + length / 2, c = z - w / 2, d = z + w / 2, y = h - 0.1f;
        m.Box(KitMaterial.Ashlar, stone, new(a, 0, c), new(b, h, d), m.Near ? Sides.Bottom | Sides.Top : Sides.Bottom);
        if (!m.Near) { m.Quad(KitMaterial.Glass, IberianWater, new(a + t, h + 0.01f, d - t), new(b - t, h + 0.01f, d - t), new(b - t, h + 0.01f, c + t), new(a + t, h + 0.01f, c + t)); return; }
        void Rim(float x0, float x1, float z0, float z1) => m.Quad(KitMaterial.Ashlar, stone, new(x0, h, z1), new(x1, h, z1), new(x1, h, z0), new(x0, h, z0));
        Rim(a, b, d - t, d); Rim(a, b, c, c + t); Rim(a, a + t, c + t, d - t); Rim(b - t, b, c + t, d - t);
        m.Quad(KitMaterial.Glass, IberianWater, new(a + t, y, d - t), new(b - t, y, d - t), new(b - t, y, c + t), new(a + t, y, c + t));
        m.Quad(KitMaterial.Ashlar, stone, new(a + t, y, c + t), new(b - t, y, c + t), new(b - t, h, c + t), new(a + t, h, c + t));
        m.Quad(KitMaterial.Ashlar, stone, new(b - t, y, d - t), new(a + t, y, d - t), new(a + t, h, d - t), new(b - t, h, d - t));
        m.Quad(KitMaterial.Ashlar, stone, new(a + t, y, d - t), new(a + t, y, c + t), new(a + t, h, c + t), new(a + t, h, d - t));
        m.Quad(KitMaterial.Ashlar, stone, new(b - t, y, c + t), new(b - t, y, d - t), new(b - t, h, d - t), new(b - t, h, c + t));
    }

    /// <summary>A rail to tie horses to.</summary>
    private static void IberianRail(Mason m, float x0, float x1, float z, uint oak)
    {
        if (m.Far) return;
        int posts = Math.Max(1, (int)MathF.Round((x1 - x0) / 1.8f));
        for (int i = 0; i <= posts; i++) m.Block(KitMaterial.Timber, oak, x0 + (x1 - x0) * i / posts, 0, z, 0.14f, 1.08f, 0.14f);
        m.Beam(KitMaterial.Timber, oak, new(x0 - 0.2f, 1.0f, z), new(x1 + 0.2f, 1.0f, z), 0.1f, 0.12f);
    }

    private static KitMesh IberianStables(int seed, int lod)
    {
        const float hw = 8.35f, z0 = -4.35f, z1 = 3.7f;
        const Sides both = Sides.Left | Sides.Right;
        var rng = new Rng(seed * 53 + 9);
        var m = new Mason("iberian stables", seed, lod);
        IberianHorseCard card = IberianHorsePack[(seed & 0x7fffffff) % IberianHorsePack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float way = of.Side;
        IberianSkin skin = of.Low, plain = of.Plain;
        uint stone = Mix(IberianGold(rng), White, 0.6f);
        Opening Hatch(in IberianSkin s, float x, float y, float w = 0.9f, float h = 0.9f) => s.Glass(x, y, w, h) with { Fill = Fill.Boards, Tint = of.Paint, Frame = 0.1f, Depth = 0.12f };
        void Hay(float x, float z, float y, float r)
        {
            if (!m.Far) CampHeap(m, KitMaterial.Straw, IberianStraw, x, z, r, r * 0.75f, r * 0.8f, 0.14f, y);
        }
        switch (card.Plan)
        {
            case 0:
            {
                var range = new IberianBody(-hw, hw, z0, z1 - 0.75f, 4.5f) { Top = IberianCap.Eaves, Rise = 1.75f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [3.1f], Party = both, Sag = 0.12f };
                var front = new IberianFront(m, range, of.Oak, of.Paint, 4);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    foreach (float x in (ReadOnlySpan<float>)[3.4f, 5.2f, 7.0f]) { IberianStall(m, front, s * x - 0.2f, 1.15f, 2.15f, of.Paint, of.Oak); if (x != 5.2f) front.Add(Hatch(skin, s * x - 0.2f, 3.2f, 0.7f, 0.65f)); }
                IberianRaise(m, range, s => s == 0 ? front.Holes : s == 2 ? [.. ((float[])[-6, -3, 0, 3, 6]).Select(x => Hatch(skin, x, 2.2f, 0.8f, 0.5f))] : []);
                front.Trim();
                // Through the gate the carts go into the yard behind; over it the hay goes up.
                var gate = new IberianBody(-2.15f, 2.15f, z0 + 2.4f, z1, 5.6f) { Top = IberianCap.Gable, Rise = 1.05f, Eave = 0.26f, Verge = 0.2f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [3.6f] };
                var arch = new IberianFront(m, gate, of.Oak, of.Paint, 2);
                if (skin.Wall == KitMaterial.Plaster) arch.Moorish(0, 2.0f, 3.1f, Rgb(0.96f, 0.74f, 0.46f)); else arch.Door(0, 2.2f, 2.9f, Head.Round);
                arch.Add(skin.Door(0, 1.15f, 1.5f, Head.Flat, of.Paint) with { Y = 3.95f, Fill = Fill.Boards, Frame = 0.13f, Landmark = true });
                arch.Later(() => IberianHoist(m, gate.Front(4), 0, 5.85f, 0.8f, 1.6f, of.Oak));
                IberianRaise(m, gate, s => s == 0 ? arch.Holes : []);
                arch.Trim();
                IberianTrough(m, way * 5.2f, z1 + 0.25f, 2.6f, stone);
                IberianRail(m, way > 0 ? -7.4f : 3.6f, way > 0 ? -3.6f : 7.4f, z1 + 0.5f, of.Oak);
                Hay(-way * 2.75f, z1 - 0.1f, 0, 0.5f);
                break;
            }
            case 1:
            {
                IberianHouseOn(m, of, new(-hw, hw, z0, z1, 2, 3.0f, 1.75f, R.Eaves, null, U.Slits) { Bare = true, Kept = 2, Party = both, Open = new(S.Posts, -hw, hw, 2.7f, 6), Slope = 0.36f }, front =>
                {
                    front.Add(front.Skin(4).Door(way * 1.4f, 1.3f, 1.45f, Head.Flat, of.Paint) with { Y = 3.05f, Fill = Fill.Boards, Frame = 0.13f, Landmark = true });
                    foreach (float x in (ReadOnlySpan<float>)[-6.9f, -4.1f, -1.4f, 4.1f, 6.9f]) front.Add(Hatch(front.Skin(4), way * x, 3.55f, 0.8f, 0.75f));
                }, rear =>
                {
                    for (int i = 0; i < 5; i++) IberianStall(m, rear, (i - 2) * 2.8f - 0.2f + (i > 2 ? 0.2f : 0), 1.2f, 2.15f, of.Paint, of.Oak);
                }, s => s == 2 ? [.. ((float[])[-6, -3, 0, 3, 6]).Select(x => Hatch(plain, x, 2.0f, 0.8f, 0.5f))] : []);
                IberianTrough(m, -way * 5.6f, z1 + 0.35f, 2.4f, stone);
                IberianRail(m, way > 0 ? 3.0f : -7.0f, way > 0 ? 7.0f : -3.0f, z1 + 0.45f, of.Oak);
                Hay(way * 7.5f, z1 - 1.7f, 0.03f, 0.6f);
                if (!m.Far) CampBasket(m, Rgb(0.95f, 0.82f, 0.6f), way * 0.2f, 0.03f, z1 - 2.1f, 0.34f, 0.42f, KitMaterial.Straw, IberianStraw, 5);
                break;
            }
            case 2:
            {
                // The hay lies in the wind under the eaves, and is thrown down through a hole over each manger.
                IberianBody body = IberianHouseOn(m, of, new(-hw, hw, z0, z1, 1, 3.3f, 0, R.Posts, null, U.Slits) { Bare = true, Kept = 5, Party = both, Slope = 0.34f }, front =>
                {
                    for (int i = 0; i < 6; i++) IberianStall(m, front, (i - 2.5f) * 2.65f - 0.15f, 1.25f, 2.25f, of.Paint, of.Oak, Head.Round);
                }, more: s => s == 2 ? [.. ((float[])[-6, -3, 0, 3, 6]).Select(x => Hatch(plain, x, 2.0f, 0.8f, 0.5f))] : []);
                for (int i = 0; i < 6; i++) Hay((i - 2.5f) * 2.7f, z1 - 1.05f, body.Sill - 0.7f, 0.95f + 0.12f * (i % 2));
                IberianTrough(m, way * 2.6f, z1 + 0.38f, 1.1f, stone);
                IberianTrough(m, -way * 5.3f, z1 + 0.38f, 1.1f, stone);
                if (m.Near)
                {
                    // The ladder to the hay.
                    float x = way * 5.27f;
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, of.Oak, new(x + s * 0.22f, 0, z1 + 0.85f), new(x + s * 0.22f, body.Sill + 0.5f, z1 + 0.06f), 0.07f, 0.07f);
                    for (int i = 0; i < 9; i++) { float t = (i + 1) / 10.2f; m.Beam(KitMaterial.Timber, of.Oak, new(x - 0.2f, (body.Sill + 0.5f) * t, z1 + 0.85f - 0.79f * t), new(x + 0.2f, (body.Sill + 0.5f) * t, z1 + 0.85f - 0.79f * t), 0.05f, 0.05f, false); }
                }
                break;
            }
            case 3:
            {
                const float mid = -0.35f;
                (float, float) Span(float a, float b) => way > 0 ? (a, b) : (-b, -a);
                var (a, b) = Span(-hw, -3.9f);
                var (c, d) = Span(-3.9f, hw);
                var range = new IberianBody(c, d, z0, mid, 4.0f) { Top = IberianCap.Eaves, Rise = 1.0f, Above = skin, Cover = of.Cover, Oak = of.Oak, Hidden = way > 0 ? Sides.Left : Sides.Right, Party = way > 0 ? Sides.Right : Sides.Left };
                var front = new IberianFront(m, range, of.Oak, of.Paint, 4);
                for (int i = 0; i < 4; i++) { IberianStall(m, front, (i - 1.5f) * 2.9f - 0.2f, 1.2f, 2.15f, of.Paint, of.Oak); front.Add(Hatch(skin, (i - 1.5f) * 2.9f + 1.25f, 2.85f, 0.6f, 0.55f)); }
                IberianRaise(m, range, s => s == 0 ? front.Holes : s == 2 ? [.. ((float[])[-4.5f, -1.5f, 1.5f, 4.5f]).Select(x => Hatch(skin, x, 2.2f, 0.8f, 0.5f))] : []);
                front.Trim();
                var barn = new IberianBody(a, b, z0, z1, 5.4f) { Top = IberianCap.Gable, Rise = 1.0f, Above = skin, Cover = of.Cover, Oak = of.Oak, Floors = [3.3f], Party = way > 0 ? Sides.Left : Sides.Right };
                var gable = new IberianFront(m, barn, of.Oak, of.Paint, 1);
                gable.Door(0, 2.2f, 2.8f, Head.Round);
                // The mouth of the hay loft stands open.
                gable.Add(skin.Door(0, 1.7f, 1.5f, Head.Flat, of.Paint) with { Y = 3.75f, Fill = m.Near ? Fill.Open : Fill.Dark, Depth = 0.25f, Frame = 0.13f });
                gable.Later(() =>
                {
                    if (!m.Near) return;
                    Facade f = barn.Front(4);
                    m.Quad(KitMaterial.Straw, IberianStraw, f.At(-0.85f, 3.75f, -0.2f), f.At(0.85f, 3.75f, -0.2f), f.At(0.85f, 5.25f, -0.55f), f.At(-0.85f, 5.25f, -0.55f));
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Both(KitMaterial.Plaster, Rgb(0.34f, 0.29f, 0.25f), f.At(s * 0.85f, 3.75f, -0.25f), f.At(s * 0.85f, 3.75f, -0.6f), f.At(s * 0.85f, 5.25f, -0.6f), f.At(s * 0.85f, 5.25f, -0.25f));
                    m.Quad(KitMaterial.Planks, Rgb(0.34f, 0.29f, 0.25f), f.At(-0.85f, 5.25f, -0.6f), f.At(0.85f, 5.25f, -0.6f), f.At(0.85f, 5.25f, -0.25f), f.At(-0.85f, 5.25f, -0.25f));
                    IberianHoist(m, f, 0, 5.62f, 0.8f, 1.1f, of.Oak);
                });
                IberianRaise(m, barn, s => s == 0 ? gable.Holes : s == 2 ? [Hatch(skin, 0, 3.8f)] : s == (way > 0 ? 1 : 3) ? [plain.Door(way * -2.0f, 1.2f, 2.2f, Head.Flat, of.Paint)] : []);
                gable.Trim();
                float gate = way * 1.4f;
                IberianBound(m, skin, of.Cover.Clay, way > 0 ? c : gate + 1.5f, way > 0 ? gate - 1.5f : d, z1 - 0.32f, z1, 1.6f, way > 0 ? Sides.Left : Sides.Right);
                IberianBound(m, skin, of.Cover.Clay, way > 0 ? gate + 1.5f : c, way > 0 ? d : gate - 1.5f, z1 - 0.32f, z1, 1.6f);
                IberianBound(m, skin, of.Cover.Clay, way > 0 ? d - 0.32f : c, way > 0 ? d : c + 0.32f, mid, z1 - 0.32f, 1.6f, Sides.Front | Sides.Back);
                if (!m.Far) m.Quad(KitMaterial.Cobble, Rgb(1, 0.94f, 0.84f), new(c, 0.02f, z1), new(d, 0.02f, z1), new(d, 0.02f, mid), new(c, 0.02f, mid));
                IberianTrough(m, way * 6.2f, 1.6f, 2.6f, stone);
                IberianRail(m, way > 0 ? -2.6f : -1.0f, way > 0 ? 1.0f : 2.6f, 1.2f, of.Oak);
                Hay(way * 7.0f, 0.5f, 0.02f, 0.75f);
                break;
            }
            default:
            {
                // Built for somebody who rides on purpose: arches between two pavilions.
                const float edge = 4.75f;
                IberianHouseOn(m, of, new(-edge, edge, z0, z1 - 0.5f, 1, 3.4f, 0, R.Eaves, null, U.Slits) { Bare = true, Kept = 0, Hidden = both, Open = new(card.Low == C.Brick ? S.Piers : S.Moorish, -edge, edge, 2.5f, 4), Slope = 0.4f }, inside: rear =>
                {
                    for (int i = 0; i < 4; i++) IberianStall(m, rear, (i - 1.5f) * 2.37f - 0.15f, 1.15f, 2.15f, of.Paint, of.Oak);
                }, more: s => s == 2 ? [.. ((float[])[-3, 0, 3]).Select(x => Hatch(plain, x, 2.0f, 0.8f, 0.5f))] : []);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    var tower = new IberianBody(s < 0 ? -hw : edge, s < 0 ? -edge : hw, z0, z1, 5.6f) { Top = IberianCap.Hip, Rise = 1.5f, Eave = 0.12f, Verge = 0.03f, Above = of.High, Cover = of.Cover, Oak = of.Oak, Floors = [3.3f] };
                    var front = new IberianFront(m, tower, of.Oak, of.Paint, 2);
                    if (s == (int)way) front.Moorish(0, 1.7f, 2.7f, Rgb(0.96f, 0.74f, 0.46f), card.Low == C.Brick ? IberianHead.Round : IberianHead.Horseshoe);
                    else IberianStall(m, front, 0, 1.4f, 2.3f, of.Paint, of.Oak, Head.Round);
                    front.Twin(0, 3.85f, 1.3f, 1.25f, card.Low == C.Brick ? IberianHead.Round : IberianHead.Horseshoe);
                    IberianRaise(m, tower, k => k == 0 ? front.Holes : k == 2 ? [Hatch(of.High, 0, 3.8f)] : k == (s < 0 ? 1 : 3) ? [] : [Hatch(of.High, 0, 3.9f, 0.7f, 0.7f)]);
                    front.Trim();
                }
                IberianTrough(m, 0, z1 + 0.1f, 2.6f, stone);
                IberianRail(m, way > 0 ? -4.2f : 2.0f, way > 0 ? -2.0f : 4.2f, z1 + 0.2f, of.Oak);
                Hay(-way * 3.9f, z1 - 1.6f, 0.03f, 0.6f);
                break;
            }
        }
        m.Mesh.Footprint = new(8.5f, 4.5f);
        return m.Mesh;
    }
}
