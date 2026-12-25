// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Mills, and what stands in the fields.
public static partial class Architecture
{
    // ---- Windmills --------------------------------------------------------------------------------

    /// <summary>What a windmill and its sails have to agree on.</summary>
    private readonly record struct MillPlan(bool Post, float Hub, float Reach, float Foot, float Top, uint Oak, uint Cloth)
    {
        public static MillPlan Of(int seed)
        {
            var rng = new Rng(seed ^ 0x77A1);
            bool post = Chance(rng, 0.45f);
            float hub = Draw(rng, 9.6f, 11.4f), foot = Draw(rng, 3.2f, 3.8f);
            uint oak = Choose(rng, [Rgb(0.92f, 0.90f, 0.88f), Rgb(0.70f, 0.60f, 0.52f), Rgb(0.52f, 0.45f, 0.40f)]);
            return new MillPlan(post, hub, hub - 1.7f, foot, foot * 0.68f, oak, Choose(rng, [Rgb(0.98f, 0.95f, 0.88f), Rgb(0.86f, 0.62f, 0.44f), Rgb(0.96f, 0.90f, 0.78f)]));
        }
    }

    /// <summary>
    /// A windmill without its sails: a stone tower mill with a turning cap, or a timber post mill on its
    /// trestle. The "sail" anchor is the nose of the windshaft; hang <see cref="WindmillSails"/> of the
    /// same seed there with its +z along the anchor's direction, and turn it about that axis.
    /// </summary>
    public static KitMesh Windmill(int seed, int lod = Near)
    {
        MillPlan plan = MillPlan.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("windmill", seed, lod);
        uint stone = Stone(rng), oak = plan.Oak, lime = Limewash(rng), paint = Paint(rng);
        bool limed = Chance(rng, 0.6f);
        float hub = plan.Hub, nose;
        if (plan.Post)
        {
            // Everything above the trestle turns on one great post to face the wind.
            float w = 3.3f, d = 4.6f, foot = 2.5f, h = hub - foot - 0.6f, rise = 1.5f;
            foreach (int k in (ReadOnlySpan<int>)[0, 1])
                using (m.At(0, 0, 0, QuarterTurn * (k + 0.5f)))
                {
                    m.Beam(KitMaterial.Timber, oak, new(-2.7f, 0.52f + 0.3f * k, 0), new(2.7f, 0.52f + 0.3f * k, 0), 0.34f, 0.34f);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        m.Block(KitMaterial.Rubble, stone, s * 2.4f, 0, 0, 0.8f, 0.36f + 0.3f * k, 0.8f);
                        m.Beam(KitMaterial.Timber, oak, new(s * 2.3f, 0.6f + 0.3f * k, 0), new(s * 0.22f, foot + 0.1f, 0), 0.28f, 0.3f, false);
                    }
                }
            m.Lathe(KitMaterial.Timber, oak, 0, 0, m.Pick(10, 6, 4), [new(0.38f, 0.5f), new(0.33f, foot + 0.2f)]);
            m.Block(KitMaterial.Planks, Times(oak, 0.8f), 0, foot, 0, w + 0.12f, 0.22f, d + 0.12f, Sides.None);
            Shell(m, w / 2, d / 2, h, rise, false, KitMaterial.Planks, oak, s => s switch
            {
                0 => [new Opening(0, 1.3f, 0.6f, 0.6f) { FrameTint = Times(oak, 0.8f), Uprights = 0, Levels = 0 }],
                2 => [new Opening(0, 0.24f, 0.9f, 1.9f, Head.Flat, Fill.Door) { Tint = paint, FrameTint = Times(oak, 0.8f) }, new Opening(0, 3.6f, 0.55f, 0.6f) { FrameTint = Times(oak, 0.8f), Uprights = 0, Levels = 0 }],
                _ => [new Opening(0.6f, 3.2f, 0.5f, 0.55f) { FrameTint = Times(oak, 0.8f), Uprights = 0, Levels = 0 }]
            }, foot);
            m.Roof(new RoofPlan(w, -d / 2, d / 2, foot + h, rise) { Material = KitMaterial.Planks, Tint = Times(oak, 0.85f), EdgeTint = oak, Eave = 0.16f, VergeFront = 0.2f, VergeBack = 0.2f, Thick = 0.08f, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = oak });
            nose = d / 2 + 0.75f;
            if (!m.Far)
            {
                // The tail pole to push it round by, and the stair hung from the back.
                m.Beam(KitMaterial.Timber, oak, new(0.0f, foot + 0.2f, -d / 2 + 0.3f), new(0.0f, 0.75f, -d / 2 - 5.0f), 0.2f, 0.22f);
                float run = 3.1f;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(s * 0.45f, -0.1f, -d / 2 - run), new(s * 0.45f, foot + 0.2f, -d / 2 - 0.05f), 0.08f, 0.24f);
                int treads = m.Pick(9, 0, 0);
                for (int i = 0; i < treads; i++)
                {
                    float t = (i + 0.5f) / treads;
                    m.Block(KitMaterial.Planks, oak, 0, foot * t + 0.02f, -d / 2 - run + (run - 0.1f) * t, 0.84f, 0.05f, 0.26f, Sides.None, Vector3.UnitX);
                }
            }
            m.Mesh.Footprint = new(2.8f, 2.8f);
        }
        else
        {
            float eave = hub - 0.9f, r0 = plan.Foot, r1 = plan.Top;
            int sides = m.Pick(18, 10, 6);
            KitMaterial wall = limed ? KitMaterial.Plaster : KitMaterial.Rubble;
            uint tint = limed ? lime : stone;
            float R(float y) => r0 + (r1 - r0) * y / eave;
            m.Lathe(KitMaterial.Rubble, stone, 0, 0, sides, [new(r0 + 0.16f, 0), new(R(0.9f) + 0.12f, 0.9f), new(R(0.95f), 0.98f)]);
            m.Lathe(wall, tint, 0, 0, sides, [new(R(0.9f), 0.9f), new(R(eave * 0.5f), eave * 0.5f), new(r1, eave)]);
            void Hole(float angle, float y, float w, float high, bool door)
            {
                Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
                float r = door ? r0 + 0.14f : R(y);
                var f = new Facade(way * (r * MathF.Cos(MathF.PI / sides) - 0.12f), new(way.Z, 0, -way.X));
                m.Anchor(door ? "door" : "window", way * (r + 0.2f) + Vector3.UnitY * (door ? 0 : y + high / 2), way);
                if (m.Far) return;
                float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.19f;
                m.Slab(f, KitMaterial.Timber, oak, -w / 2 - 0.13f, w / 2 + 0.13f, door ? 0 : y - 0.13f, y + high + 0.13f, proud, Vector3.UnitY, -0.7f);
                m.Quad(door ? KitMaterial.Planks : KitMaterial.Glass, door ? paint : White, f.At(-w / 2, y, proud + 0.015f), f.At(w / 2, y, proud + 0.015f), f.At(w / 2, y + high, proud + 0.015f), f.At(-w / 2, y + high, proud + 0.015f));
            }
            Hole(0.5f, 0.02f, 1.1f, Door, true);
            Hole(-0.7f, 1.5f, 0.6f, 0.8f, false);
            Hole(0.4f, eave * 0.45f, 0.6f, 0.8f, false);
            Hole(2.4f, eave * 0.5f, 0.6f, 0.8f, false);
            Hole(-0.35f, eave * 0.72f, 0.55f, 0.7f, false);
            // The cap: a boarded dome like an upturned boat, turned from the tail pole.
            var dome = new List<Vector2> { new(r1 * 0.7f, eave - 0.1f), new(r1 + 0.3f, eave - 0.1f), new(r1 + 0.3f, eave + 0.12f) };
            int cuts = m.Pick(5, 3, 2);
            for (int i = 1; i <= cuts; i++)
            {
                float t = i / (float)cuts;
                dome.Add(new(Math.Max(0.03f, (r1 + 0.22f) * MathF.Pow(1 - MathF.Pow(t, 1.7f), 0.62f)), eave + 0.12f + t * r1 * 1.25f));
            }
            m.Lathe(KitMaterial.Planks, Times(oak, 0.9f), 0, 0, sides, dome.ToArray());
            m.Block(KitMaterial.Planks, oak, 0, hub - 0.55f, r1 * 0.72f, 1.15f, 1.15f, r1 * 0.95f, Sides.Back);
            nose = r1 * 0.72f + r1 * 0.475f + 0.75f;
            if (!m.Far)
            {
                m.Beam(KitMaterial.Timber, oak, new(0, eave + 0.5f, -r1 * 0.6f), new(0, 0.9f, -r0 - 2.6f), 0.18f, 0.2f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    m.Beam(KitMaterial.Timber, oak, new(s * (r1 + 0.2f), eave + 0.05f, -0.3f), new(s * 0.08f, 1.6f, -r0 - 2.2f), 0.12f, 0.14f, false);
            }
            m.Mesh.Footprint = new(r0 + 0.2f, r0 + 0.2f);
        }
        // The windshaft.
        using (m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, hub, 0)))
            m.Lathe(KitMaterial.Timber, Times(oak, 0.8f), 0, 0, m.Pick(8, 6, 4), [new(0.24f, nose - 1.6f), new(0.2f, nose + 0.02f), new(0.02f, nose + 0.02f)]);
        m.Anchor("sail", new(0, hub, nose), Vector3.UnitZ);
        return m.Mesh;
    }

    /// <summary>
    /// The four sails of the windmill of the same seed, about the origin in the xy plane, front to +z.
    /// They turn about z; seen from the front, against the clock.
    /// </summary>
    public static KitMesh WindmillSails(int seed, int lod = Near)
    {
        MillPlan plan = MillPlan.Of(seed);
        var m = new Mason("windmill sails", seed, lod) { Damp = false };
        float reach = plan.Reach, inner = reach * 0.17f, wide = reach * 0.235f;
        uint oak = plan.Oak;
        // Two stocks cross in front of the shaft.
        m.Beam(KitMaterial.Timber, Times(oak, 0.85f), new(-reach * 0.98f, 0, 0.14f), new(reach * 0.98f, 0, 0.14f), 0.2f, 0.22f);
        m.Beam(KitMaterial.Timber, Times(oak, 0.85f), new(0, -reach * 0.98f, 0.34f), new(0, reach * 0.98f, 0.34f), 0.22f, 0.2f);
        m.Block(KitMaterial.Iron, White, 0, -0.26f, 0.24f, 0.52f, 0.52f, 0.5f, Sides.None);
        for (int k = 0; k < 4; k++)
        {
            // Each sail hangs behind its stock, twisted so that the wind slides off it sideways.
            float front = k % 2 == 0 ? 0.02f : 0.22f;
            Matrix4x4 place = Matrix4x4.CreateRotationY(-0.22f) * Matrix4x4.CreateTranslation(0, 0, front) * Matrix4x4.CreateRotationZ(-MathF.PI / 2 * k + MathF.PI / 2);
            using var _ = m.Within(place);
            Vector3 P(float x, float y, float z = 0) => new(x, y, z);
            if (!m.Far)
            {
                int bars = m.Pick(9, 4, 0);
                for (int i = 0; i <= bars; i++)
                {
                    float y = inner + (reach - inner) * i / bars;
                    m.Beam(KitMaterial.Timber, oak, P(-0.12f, y), P(wide, y), 0.05f, 0.05f, m.Near);
                }
                foreach (float x in m.Near ? (ReadOnlySpan<float>)[wide * 0.36f, wide * 0.68f, wide] : [wide])
                    m.Beam(KitMaterial.Timber, oak, P(x, inner - 0.05f, -0.052f), P(x, reach + 0.05f, -0.052f), 0.05f, 0.05f);
            }
            // The cloth, spread over most of the frame, bellied a little.
            float a = 0.1f, b = wide * 0.97f, y0 = inner + 0.15f, y1 = reach - 0.1f, belly = m.Far ? 0 : 0.09f;
            m.Both(KitMaterial.Canvas, plan.Cloth, P(a, y0, 0.05f), P((a + b) / 2, y0, 0.05f + belly), P((a + b) / 2, y1, 0.05f + belly), P(a, y1, 0.05f), Vector3.UnitY);
            m.Both(KitMaterial.Canvas, plan.Cloth, P((a + b) / 2, y0, 0.05f + belly), P(b, y0, 0.05f), P(b, y1, 0.05f), P((a + b) / 2, y1, 0.05f + belly), Vector3.UnitY);
        }
        m.Mesh.Footprint = new(reach, reach);
        return m.Mesh;
    }

    // ---- Watermill --------------------------------------------------------------------------------

    /// <summary>Radius of a mill wheel, its width, and the height of its axle above the ground.</summary>
    public const float WheelRadius = 2.3f, WheelWidth = 1.25f, WheelAxle = 1.7f;

    /// <summary>
    /// A watermill. The stream runs along z past its +x side; the "wheel" anchor is the middle of the
    /// wheel, its direction the axle. Hang <see cref="WatermillWheel"/> there with its +z along the
    /// direction. The wheel dips to 0.6 m below the ground the house stands on, so the water should lie
    /// about 0.3 m below that ground.
    /// </summary>
    public static KitMesh Watermill(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("watermill", seed, lod);
        float w = Draw(rng, 6.4f, 7.8f), d = Draw(rng, 8, 10), h0 = 2.9f, h1 = 2.5f, rise = w / 2 * Draw(rng, 1.15f, 1.35f);
        uint lime = Limewash(rng), oak = Oak(rng), stone = Stone(rng), paint = Paint(rng);
        bool thatch = Chance(rng, 0.45f), boards = Chance(rng, 0.4f);
        uint cover = thatch ? Reed(rng) : Tiles(rng);
        float hw = w / 2, hd = d / 2;
        KitMaterial upper = boards ? KitMaterial.Planks : KitMaterial.Plaster;
        uint upperTint = boards ? oak : m.Far ? Distant(lime, oak) : lime;
        var glass = new Opening(0, 1.0f, 0.8f, 0.95f) { FrameTint = oak };
        Shell(m, hw, hd, h0, 0, false, KitMaterial.Rubble, stone, s => s switch
        {
            0 => [new Opening(-w * 0.18f, 0, 1.15f, Door, Head.Flat, Fill.Door) { Tint = paint, FrameTint = oak }, glass with { X = w * 0.25f }],
            1 => [glass with { X = -d * 0.36f }, glass with { X = d * 0.36f }],
            _ => Row(2, s == 2 ? w : d, glass)
        });
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, hd, h0);
            float wide = s % 2 == 0 ? w : d;
            int bays = s % 2 == 0 ? 3 : 4;
            var holes = new List<Opening>();
            for (int i = 0; i < bays; i++) if (i % 2 == (s % 2 == 0 ? 0 : 1)) holes.Add(glass with { X = wide * ((i + 0.5f) / bays - 0.5f), Y = 0.85f });
            if (s % 2 == 0)
            {
                if (s == 0) holes.Add(new Opening(0, h1 + 0.25f, 0.8f, 1.35f, Head.Flat, Fill.Door) { Tint = paint, FrameTint = oak });
                m.Gable(f, wide, h1, rise, holes, upper, upperTint);
                if (!boards) GableFraming(m, f, wide, h1, rise, oak);
            }
            else m.Wall(f, wide, h1, holes, upper, upperTint);
            if (!boards) Framing(m, f, wide, h1, holes, bays, 1, oak, false, s > 1);
        }
        CornerPosts(m, -hw, hw, -hd, hd, h0, h1, oak);
        m.Roof(new RoofPlan(w, -hd, hd, h0 + h1, rise)
        {
            Material = thatch ? KitMaterial.Thatch : KitMaterial.RoofTile, Tint = cover, EdgeTint = oak, Eave = 0.4f, Thick = thatch ? 0.32f : 0.12f, Undercut = thatch ? 0.12f : 0, Sag = 0.12f, Along = 5, Up = thatch ? 3 : 2,
            VergeFront = 0.5f, GableMaterial = upper, GableTint = upperTint
        });
        // The lucam: a hoist under the ridge, for the sacks.
        if (!m.Far)
        {
            float y = h0 + h1 + rise * 0.68f;
            m.Beam(KitMaterial.Timber, oak, new(0, y, hd - 0.1f), new(0, y, hd + 1.25f), 0.18f, 0.2f);
            if (m.Near) m.Beam(KitMaterial.Rope, White, new(0, y - 0.1f, hd + 1.1f), new(0, 1.6f, hd + 1.1f), 0.035f, 0.035f, false);
            if (m.Near) m.Lathe(KitMaterial.Canvas, White, 0, hd + 1.1f, 7, [new(0.01f, 0.9f), new(0.22f, 0.9f), new(0.28f, 1.1f), new(0.22f, 1.45f), new(0.06f, 1.62f), new(0.01f, 1.62f)]);
        }
        Chimney(m, -hw * 0.5f, -hd * 0.5f, h0 + h1, h0 + h1 + rise + 0.8f, 0.7f, 0.7f, KitMaterial.Rubble, stone);
        // The pier that carries the outer end of the axle.
        float gap = 0.35f, wx = hw + gap + WheelWidth / 2, px = hw + 2 * gap + WheelWidth + 0.35f;
        m.Taper(KitMaterial.Rubble, stone, px, 0, 0, 0.9f, 2.2f, 0.7f, 1.0f, WheelAxle - 0.18f);
        m.Block(KitMaterial.Timber, oak, px, WheelAxle - 0.18f, 0, 0.5f, 0.34f, 0.7f);
        if (m.Near) m.Slab(Facade.Around(1, -hw, hw, -hd, hd), KitMaterial.Ashlar, stone, -0.45f, 0.45f, WheelAxle - 0.45f, WheelAxle + 0.45f, 0.08f);
        m.Anchor("wheel", new(wx, WheelAxle, 0), Vector3.UnitX);
        m.Mesh.Footprint = new(px + 0.45f, hd);
        return m.Mesh;
    }

    /// <summary>The wheel of a watermill, about the origin, its axle along z. Turn it about z.</summary>
    public static KitMesh WatermillWheel(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("watermill wheel", seed, lod) { Damp = false };
        uint oak = Times(Rgb(0.62f, 0.56f, 0.48f), Draw(rng, 0.85f, 1));
        int paddles = m.Pick(20, 12, 8), sides = m.Pick(20, 12, 8);
        float r = WheelRadius, half = WheelWidth / 2;
        using (m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2)))
        {
            m.Lathe(KitMaterial.Timber, oak, 0, 0, m.Pick(8, 6, 4), [new(0.02f, -half - 0.75f), new(0.16f, -half - 0.75f), new(0.16f, half + 0.75f), new(0.02f, half + 0.75f)]);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float a = s * half - 0.06f, b = s * half + 0.06f;
                m.Lathe(KitMaterial.Planks, oak, 0, 0, sides, [new(r - 0.12f, a), new(r - 0.12f, b), new(r - 0.52f, b), new(r - 0.52f, a), new(r - 0.12f, a)]);
                int spokes = m.Pick(4, 3, 2);
                for (int k = 0; k < spokes; k++)
                {
                    float t = MathF.PI * (k + 0.25f) / spokes;
                    Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t)), at = Vector3.UnitY * (s * (half - 0.004f * k));
                    m.Beam(KitMaterial.Timber, Times(oak, 0.92f), at - way * (r - 0.45f), at + way * (r - 0.45f), 0.14f, 0.1f, false);
                }
            }
            for (int i = 0; i < paddles; i++)
                using (m.At(0, 0, 0, MathF.Tau * (i + 0.5f) / paddles))
                    m.Box(KitMaterial.Planks, Times(oak, 0.9f), new(-0.025f, -half + 0.07f, r - 0.62f), new(0.025f, half - 0.07f, r), Sides.None, Vector3.UnitY);
        }
        m.Mesh.Footprint = new(r, r);
        return m.Mesh;
    }

    // ---- In the fields ----------------------------------------------------------------------------

    /// <summary>
    /// A field well: a ring of rough stone and a sweep, a long pole on a forked post with a stone at its
    /// short end and the bucket at the other.
    /// </summary>
    public static KitMesh StoneWell(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("stone well", seed, lod);
        float r = Draw(rng, 0.8f, 1.0f), h = Draw(rng, 0.7f, 0.9f);
        uint stone = Stone(rng), oak = Oak(rng);
        WellRing(m, r, h, KitMaterial.Rubble, stone);
        float px = -r - 1.35f, fork = 2.5f;
        Vector3 pivot = new(px, fork, 0), tip = new(0, fork + 1.15f, 0), way = tip - pivot, tail = pivot - way * 0.72f;
        m.Beam(KitMaterial.Timber, oak, new(px, 0, 0), new(px, fork - 0.35f, 0), 0.2f, 0.2f);
        if (!m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(px + s * 0.004f, fork - 0.5f, 0), new(px + s * 0.004f, fork + 0.2f, s * 0.2f), 0.11f, 0.11f);
            m.Beam(KitMaterial.Rope, White, tip, new(0, h + 0.62f, 0), 0.03f, 0.03f, false);
            m.Lathe(KitMaterial.Planks, oak, 0, 0, m.Pick(8, 5, 0), [new(0.01f, h + 0.28f), new(0.12f, h + 0.28f), new(0.155f, h + 0.58f), new(0.13f, h + 0.58f), new(0.11f, h + 0.45f), new(0.01f, h + 0.45f)]);
            if (m.Near) m.Beam(KitMaterial.Timber, oak, new(px, fork, -0.24f), new(px, fork, 0.24f), 0.06f, 0.06f);
        }
        m.Beam(KitMaterial.Timber, oak, tail, tip, 0.12f, 0.12f);
        m.Block(KitMaterial.Rubble, stone, tail.X + 0.1f, tail.Y - 0.42f, 0, 0.42f, 0.38f, 0.36f, Sides.None);
        m.Mesh.Footprint = new(-tail.X, r + 0.1f);
        return m.Mesh;
    }

    /// <summary>A haystack: round about a pole, or a long rick with a thatched top.</summary>
    public static KitMesh Haystack(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("haystack", seed, lod);
        bool rick = Chance(rng, 0.35f);
        float r = Draw(rng, 1.5f, 2.2f), h = Draw(rng, 2.6f, 3.6f);
        uint straw = Times(Choose(rng, [White, Rgb(0.95f, 0.93f, 0.80f), Rgb(0.84f, 0.84f, 0.66f)]), Draw(rng, 0.9f, 1));
        if (rick)
        {
            float w = r * 1.5f, l = r * 2.6f, wall = h * 0.52f;
            m.Taper(KitMaterial.Straw, straw, 0, 0, 0, w * 0.88f, l * 0.94f, w, l, wall, false);
            m.Hip(KitMaterial.Thatch, Times(straw, 0.96f), w, l, wall, w * 0.55f, 0.16f, 0.16f);
            m.Mesh.Footprint = new(w / 2, l / 2);
            return m.Mesh;
        }
        // Not quite round: a stack leans and slumps as it dries.
        int sides = m.Pick(14, 8, 6), cuts = m.Pick(7, 4, 2);
        float p1 = Draw(rng, 0, 6), p2 = Draw(rng, 0, 6), lean = Draw(rng, 0, 0.18f), to = Draw(rng, 0, 6);
        var skin = new Vector3[sides + 1, cuts + 1];
        for (int i = 0; i <= sides; i++)
            for (int j = 0; j <= cuts; j++)
            {
                float t = j / (float)cuts, a = MathF.Tau * (i % sides) / sides;
                float bulge = t < 0.35f ? 0.90f + 0.12f * MathF.Sin(t / 0.35f * MathF.PI / 2) : 1.02f * MathF.Pow(Math.Max(0, 1 - MathF.Pow((t - 0.35f) / 0.65f, 1.55f)), 0.72f);
                float uneven = 1 + 0.045f * MathF.Sin(2 * a + p1) + 0.03f * MathF.Sin(3 * a + p2 + 4 * t);
                float radius = Math.Max(0.02f, r * bulge * uneven);
                skin[i, j] = new(MathF.Sin(a) * radius + lean * t * MathF.Sin(to), h * t, MathF.Cos(a) * radius + lean * t * MathF.Cos(to));
            }
        m.Sheet(KitMaterial.Straw, straw, skin, true, true);
        if (m.Near) m.Beam(KitMaterial.Timber, White, new(lean * MathF.Sin(to), h - 0.3f, lean * MathF.Cos(to)), new(lean * MathF.Sin(to), h + 0.55f, lean * MathF.Cos(to)), 0.07f, 0.07f);
        m.Mesh.Footprint = new(r, r);
        return m.Mesh;
    }

    /// <summary>A field fence along x: posts and rails, or a wattle hurdle, as the seed says.</summary>
    public static KitMesh Fence(int seed, float length, int lod = Near)
    {
        length = Math.Max(0.5f, length);
        var rng = new Rng(seed);
        var m = new Mason("fence", seed, lod);
        bool wattle = Chance(rng, 0.4f);
        uint oak = Times(Choose(rng, [Rgb(0.95f, 0.93f, 0.90f), Rgb(0.80f, 0.70f, 0.60f)]), Draw(rng, 0.85f, 1));
        float half = length / 2, h = wattle ? 1.15f : 1.2f;
        int bays = Math.Max(1, (int)MathF.Round(length / (wattle ? 1.0f : 2.2f)));
        m.Mesh.Footprint = new(half, 0.12f);
        if (m.Far)
        {
            if (wattle) m.Box(KitMaterial.Thatch, Rgb(0.6f, 0.5f, 0.42f), new(-half, 0, -0.04f), new(half, 0.95f, 0.04f));
            else foreach (float y in (ReadOnlySpan<float>)[0.45f, 0.95f]) m.Beam(KitMaterial.Timber, oak, new(-half, y, 0), new(half, y, 0), 0.07f, 0.13f);
            if (!wattle) m.Block(KitMaterial.Timber, oak, 0, 0, 0, 0.12f, h, 0.12f);
            return m.Mesh;
        }
        for (int i = 0; i <= bays; i++)
        {
            // The post at the end belongs to the next length.
            if (i == bays && length > 1) break;
            float x = -half + length * i / bays + 0.06f, top = h + (float)m.Trim.Range(-0.07, 0.07);
            m.Block(KitMaterial.Timber, Times(oak, 0.9f), x, 0, 0, wattle ? 0.07f : 0.12f, top, wattle ? 0.07f : 0.12f);
        }
        if (wattle)
        {
            // Woven bands, each in front of one post and behind the next.
            int rows = m.Pick(7, 1, 0);
            for (int k = 0; k < rows; k++)
            {
                float y0 = 0.06f + k * 0.95f / rows, y1 = y0 + 0.95f / rows - (m.Near ? 0.02f : 0);
                if (!m.Near) { m.Box(KitMaterial.Thatch, Rgb(0.62f, 0.52f, 0.44f), new(-half, y0, -0.04f), new(half, y1, 0.04f), Sides.None, Vector3.UnitX); break; }
                for (int i = 0; i < bays; i++)
                {
                    float x0 = -half + length * i / bays, x1 = -half + length * (i + 1) / bays, a = (i + k) % 2 == 0 ? 0.05f : -0.05f;
                    m.Beam(KitMaterial.Thatch, Times(Rgb(0.66f, 0.55f, 0.46f), 0.85f + 0.15f * ((i * 7 + k * 3) % 5) / 4), new(x0, (y0 + y1) / 2, a), new(x1, (y0 + y1) / 2, -a), 0.045f, y1 - y0);
                }
            }
        }
        else
            for (int i = 0; i < bays; i++)
                foreach (float y in (ReadOnlySpan<float>)[0.38f, 0.72f, 1.04f])
                {
                    float x0 = -half + length * i / bays, x1 = -half + length * (i + 1) / bays;
                    float a = (float)m.Trim.Range(-0.03, 0.03), b = (float)m.Trim.Range(-0.03, 0.03);
                    m.Beam(KitMaterial.Timber, oak, new(x0, y + a, 0.085f), new(x1, y + b, 0.085f), 0.045f, 0.11f);
                }
        return m.Mesh;
    }

    /// <summary>
    /// A clipped hedge along x. Its ends have the plain cross-section, so lengths join without a step.
    /// </summary>
    public static KitMesh Hedge(int seed, float length, int lod = Near)
    {
        length = Math.Max(0.5f, length);
        var rng = new Rng(seed);
        var m = new Mason("hedge", seed, lod);
        float half = length / 2, h = 1.35f, w = 0.5f;
        // There is no leaf in the set: thatch dyed green has the same broken surface.
        uint green = Times(Choose(rng, [Rgb(0.34f, 0.50f, 0.22f), Rgb(0.40f, 0.52f, 0.24f), Rgb(0.30f, 0.44f, 0.24f)]), Draw(rng, 0.9f, 1));
        Vector2[] section = m.Far ? [new(w, 0), new(w * 0.8f, h), new(-w * 0.8f, h), new(-w, 0)]
            : [new(w * 0.86f, 0), new(w * 1.05f, h * 0.35f), new(w * 0.95f, h * 0.8f), new(w * 0.55f, h), new(-w * 0.55f, h), new(-w * 0.95f, h * 0.8f), new(-w * 1.05f, h * 0.35f), new(-w * 0.86f, 0)];
        int along = m.Far ? 1 : Math.Max(1, (int)MathF.Round(length / (m.Near ? 0.6f : 1.6f)));
        var skin = new Vector3[along + 1, section.Length];
        for (int i = 0; i <= along; i++)
            for (int j = 0; j < section.Length; j++)
            {
                Vector2 p = section[j];
                bool free = i > 0 && i < along && !m.Far;
                float bump = free ? (float)m.Trim.Range(-0.09, 0.09) : 0, lift = free && p.Y > 0 ? (float)m.Trim.Range(-0.08, 0.08) : 0;
                skin[i, j] = new(-half + length * i / along, p.Y + lift, p.X + MathF.Sign(p.X) * bump);
            }
        m.Sheet(KitMaterial.Thatch, green, skin);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            var end = new Vector3[section.Length];
            for (int j = 0; j < end.Length; j++) end[j] = new(s * half, section[j].Y, section[j].X);
            if (s > 0) Array.Reverse(end);
            m.Poly(KitMaterial.Thatch, Times(green, 0.8f), end);
        }
        m.Mesh.Footprint = new(half, w);
        return m.Mesh;
    }

    /// <summary>A dry-stone wall along x, broad at the foot, with a row of stones on edge along the top.</summary>
    public static KitMesh DryStoneWall(int seed, float length, int lod = Near)
    {
        length = Math.Max(0.5f, length);
        var rng = new Rng(seed ^ 0x51);
        var m = new Mason("dry-stone wall", seed, lod);
        uint stone = Stone(rng);
        float half = length / 2, h = 1.05f, foot = 0.36f, top = 0.21f;
        int along = m.Near ? Math.Max(1, (int)MathF.Round(length / 1.1f)) : 1;
        for (int side = -1; side <= 1; side += 2)
        {
            // The face waves a little; no line in a field is quite straight.
            var skin = new Vector3[along + 1, 3];
            for (int i = 0; i <= along; i++)
            {
                float x = -half + length * i / along, off = i > 0 && i < along ? (float)m.Trim.Range(-0.03, 0.03) : 0;
                int at = side > 0 ? i : along - i;
                skin[at, 0] = new(x, 0, side * foot + off);
                skin[at, 1] = new(x, h * 0.5f, side * (foot + top) / 2 * 1.04f + off);
                skin[at, 2] = new(x, h, side * top);
            }
            m.Sheet(KitMaterial.Rubble, stone, skin);
        }
        m.Quad(KitMaterial.Rubble, stone, new(-half, h, top), new(half, h, top), new(half, h, -top), new(-half, h, -top));
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            float mid = (foot + top) / 2 * 1.04f;
            Vector3[] end = [new(s * half, 0, foot), new(s * half, 0, -foot), new(s * half, h * 0.5f, -mid), new(s * half, h, -top), new(s * half, h, top), new(s * half, h * 0.5f, mid)];
            if (s < 0) Array.Reverse(end);
            m.Poly(KitMaterial.Rubble, stone, end);
        }
        if (m.Near)
        {
            int stones = Math.Max(1, (int)MathF.Round(length / 0.24f));
            float step = length / stones;
            for (int i = 0; i < stones; i++)
            {
                float x = -half + step * (i + 0.5f), up = (float)m.Trim.Range(0.17, 0.27), wide = (float)m.Trim.Range(0.19, 0.25), lean = (float)m.Trim.Range(-0.03, 0.03);
                uint shade = Times(stone, (float)m.Trim.Range(0.8, 1));
                m.Taper(KitMaterial.Rubble, shade, x, h - 0.01f, lean, step * 0.98f, 2 * wide, step * 0.8f, 1.5f * wide, up);
            }
        }
        else m.Box(KitMaterial.Rubble, Times(stone, 0.92f), new(-half, h, -top - 0.02f), new(half, h + 0.2f, top + 0.02f), Sides.None);
        m.Mesh.Footprint = new(half, foot);
        return m.Mesh;
    }
}
