// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where people live who work the land, on either side of the Channel, and where they keep what it gives.
public static partial class Architecture
{
    /// <summary>What a house in the country has besides its hall.</summary>
    private enum EnglishFarm
    {
        Plain,
        /// <summary>A shed that leans against one end.</summary>
        Outshot,
        /// <summary>A bread oven bulging out of one end.</summary>
        Oven,
        /// <summary>A porch before the door.</summary>
        Porch,
        /// <summary>One end turned with its gable to the front, a floor higher than the hall.</summary>
        Wing,
        /// <summary>A byre at the lower end, so that the cattle keep the family warm.</summary>
        Byre
    }

    /// <summary>A house in the country: a hall under one roof, its hearth, and what has been built on since.</summary>
    /// <param name="yard">What the outshot or the byre is made of.</param>
    /// <param name="breast">Whether the chimney stands outside against the end wall, rather than on the ridge.</param>
    private static KitMesh EnglishHomestead(string name, int seed, int lod, EnglishLook k, EnglishLook yard, float w, float d, int floors, EnglishTop top, EnglishFarm plan, bool breast)
    {
        var rng = new Rng(seed * 59 + 23);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        bool thatch = k.Cover == KitMaterial.Thatch, posts = k.Framed && floors == 1, wing = plan == EnglishFarm.Wing, byre = plan == EnglishFarm.Byre;
        float s = Chance(rng, 0.5f) ? 1 : -1, past = thatch ? 0.44f : 0.3f, hw = w / 2 - past, z0 = -d / 2 + (thatch ? 0.5f : 0.4f), z1 = d / 2 - (wing || plan == EnglishFarm.Porch ? 0.55f : k.Framed ? 0.12f : 0.06f);
        // Whatever is built on at the end s takes its room from the hall, and so does a chimney at the other end.
        float taken = plan switch { EnglishFarm.Outshot => w < 9 ? 1.75f : 2.3f, EnglishFarm.Oven => 1.05f, EnglishFarm.Wing => w < 9 ? 3.1f : w < 14 ? 4.0f : 4.9f, EnglishFarm.Byre => w * 0.42f, _ => 0 }, given = breast ? 0.55f : 0;
        float a = -hw + (s > 0 ? given : taken), b = hw - (s > 0 ? taken : given), wide = b - a, mid = (a + b) / 2;
        int bays = Math.Max(2, (int)MathF.Round(wide / 2.0f)), at = byre || plan == EnglishFarm.Outshot ? s > 0 ? bays - 1 : 0 : bays == 2 ? n % 2 : 1 + n % (bays - 2);
        float door = wide * ((at + 0.5f) / bays - 0.5f), ground = Draw(rng, 2.45f, 2.75f) + (floors > 1 ? 0.12f : 0);
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(posts ? 1 : i, i == 0 ? ground : Draw(rng, 2.2f, 2.45f), m.Middle ? Math.Max(2, bays / 2) : bays, 0);
        EnglishHouse hall = EnglishRange(m, k, storeys, a, b, z0, z1, top, k.Pitch * (top == EnglishTop.Hip ? 0.85f : top == EnglishTop.Eaves ? 0.8f : 0.72f), Holes, true, 0, 0.75f);
        Facade f = Facade.Around(0, a, b, z0, z1);
        if (k.Cut && !k.Framed) using (m.At(mid, 0, 0)) FrenchQuoins(m, k.Town, wide / 2, z1, hall.Eaves - (hall.Across || top == EnglishTop.Hip ? 0.06f : 0.3f), true);

        // The hearth.
        KitMaterial stone = k.Stack;
        if (breast)
        {
            float x = s > 0 ? a : b, half = 0.85f, up = hall.Across ? hall.Eaves + hall.Rise * 0.2f : hall.Eaves - 0.35f, z = hall.Middle;
            m.Box(stone, k.StackTint, new(x - (s > 0 ? 0.72f : 0.1f), 0, z - half), new(x + (s > 0 ? 0.1f : 0.72f), up, z + half), Sides.Bottom | (s > 0 ? Sides.Right : Sides.Left) | (m.Far ? 0 : Sides.Top));
            using (m.At(x - s * 0.31f, up, z)) if (!m.Far) m.Taper(stone, k.StackTint, 0, 0, 0, 0.82f, 2 * half, 0.66f, 0.86f, 0.55f, false, true);
            Chimney(m, x - s * 0.31f, z, up + (m.Far ? 0 : 0.5f), hall.Ridge + 0.75f, 0.66f, 0.86f, stone, k.StackTint);
        }
        else hall.Stack(m, hall.Across ? byre || wing ? s * 0.62f : Draw(rng, -0.5f, 0.5f) : 0.45f * s, hall.Across ? -0.14f : -0.2f, Draw(rng, 0.7f, 1.1f), 1.0f, 0.75f, stone, k.StackTint);

        if (plan == EnglishFarm.Outshot)
        {
            float reach = taken - 0.36f, up = Math.Min(hall.Eaves - 0.15f, 2.55f), deep = z1 - z0;
            EnglishLeanTo(m, Facade.Around(s > 0 ? 1 : 3, a, b, z0, z1), 0.25f - deep / 2, deep / 2 - (n % 2 == 0 ? 0.35f : 1.1f), reach, up - reach * 0.42f, up, yard.Low, yard.LowTint, yard.Cover, yard.CoverTint, yard.Oak,
                        [new Opening(0.2f, 1.0f, 0.5f, 0.5f, Head.Flat, Fill.Dark) { FrameTint = yard.Oak, Frame = 0.08f }], 3, s > 0 ? [Hatch(reach)] : [], s > 0 ? [] : [Hatch(reach)]);
        }
        else if (plan == EnglishFarm.Oven)
        {
            int sides = m.Pick(12, 8, 6);
            float x = s > 0 ? b : a, r = 1.0f, z = z0 + (z1 - z0) * 0.42f;
            m.Lathe(yard.Low, yard.LowTint, x, z, sides, [new(r, 0), new(r, 1.5f)]);
            m.Lathe(yard.Cover, yard.CoverTint, x, z, sides, m.Far ? [new(r, 1.5f), new(0.05f, 2.5f)] : [new(r - 0.1f, 1.46f), new(r + 0.2f, 1.42f), new(r + 0.2f, 1.5f), new(0.05f, 2.6f)]);
        }
        else if (plan == EnglishFarm.Porch)
        {
            float half = 0.95f, x = mid + door, back = z1 - 1.0f, front = Math.Min(z1 + 1.15f, d / 2 + 0.55f);
            EnglishRange(m, k with { Frame = EnglishTimber.None }, [k.Floor(posts ? 1 : 0, 2.15f, 1) with { Frame = EnglishTimber.None }], x - half, x + half, back, front, EnglishTop.Gable, 1.08f, (_, side, _, _) => side == 0 ? [Door(0)] : []);
            if (!m.Far && k.Framed && posts) CornerPosts(m, x - half, x + half, back, front, 0, 2.15f, k.Oak);
        }
        else if (wing)
        {
            float x0 = s > 0 ? hw - taken - 0.06f : -hw, x1 = x0 + taken + 0.06f, reach = k.Framed ? 0.28f : 0;
            EnglishHouse solar = EnglishRange(m, k, [k.Floor(posts ? 1 : 0, ground + 0.05f, 2), k.Floor(1, Draw(rng, 2.3f, 2.5f), 2, reach)], x0, x1, z0 - 0.04f, z1 + 0.5f, top == EnglishTop.Hip ? EnglishTop.HalfHip : EnglishTop.Gable, k.Pitch * 0.85f, (i, side, across, tall) =>
                side == 0 ? i == 0 ? [k.Window(0, 0.9f, 1.6f, 1.2f, !posts)] : [k.Window(0, 0.75f, 1.5f, 1.15f), EnglishAttic(k, tall, 0, 2.6f)]
                : side == 2 || side == (s > 0 ? 1 : 3) ? Row(side == 2 ? 1 : 2, across, k.Window(0, 0.95f, 0.75f, 1.0f, i == 0 && !posts) with { Shutters = 0 }) : []);
            if (floors > 1) solar.Stack(m, 0.3f * s, -0.4f, 0.7f, 0.7f, 0.9f, stone, k.StackTint);
        }
        else if (byre)
        {
            // Lower than the hall by as much as the ground falls, and with wider doors.
            float x0 = s > 0 ? b - 0.11f : -hw, x1 = s > 0 ? hw : a + 0.11f, half = (x1 - x0) / 2, cart = -s * (half - 1.5f), low = ground - 0.3f, zb = z1 - 0.12f;
            var slit = new Opening(0, 1.15f, 0.24f, 0.75f, Head.Flat, Fill.Dark) { FrameMaterial = yard.LowCut && !yard.Framed ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = yard.LowCut && !yard.Framed ? yard.Dressed : yard.Oak, Frame = 0.09f, Depth = 0.2f };
            bool open = yard.Framed;
            EnglishHouse shed = EnglishRange(m, yard, [yard.Floor(open ? 1 : 0, low, 3)], x0, x1, z0 - 0.04f, zb, EnglishTop.Eaves, yard.Pitch * 0.72f, (_, side, across, tall) => side switch
            {
                0 => [yard.Door(cart, 1.9f, 2.0f, !open) with { Tint = yard.Oak, Landmark = true }, .. Row(3, across, slit).Where(o => MathF.Abs(o.X - cart) > 1.4f)],
                2 => Row(3, across, slit),
                _ => side == (s > 0 ? 1 : 3) ? [new Opening(0, 1.0f, 0.95f, 1.2f, Head.Flat, Fill.Boards) { Tint = yard.Paint, FrameTint = yard.Oak, Frame = 0.1f, Depth = 0.12f }, slit with { X = 1.6f }, slit with { X = -1.6f }] : []
            });
            float hay = (x0 + x1) / 2 + s * half * 0.3f;
            EnglishDormer(m, hay, shed.Front - 0.03f, shed.Eaves + 0.03f * shed.Slope + 0.1f, shed.Slope, 1.7f, 1.35f, 0.95f, EnglishLucam.Gabled, KitMaterial.Planks, Times(yard.Oak, 1), yard.Oak, yard.Cover, yard.CoverTint,
                new Opening(0, 0.1f, 0.95f, 1.15f, Head.Flat, Fill.Dark) { FrameTint = yard.Oak, Frame = 0.08f, Depth = 0.2f }, EnglishTimber.None, true);
            if (m.Near)
            {
                CampHeap(m, KitMaterial.Earth, Rgb(0.66f, 0.50f, 0.32f), hay, d / 2 + 0.15f, 0.85f, 0.5f, 0.55f);
                CampHeap(m, KitMaterial.Straw, Rgb(1, 0.88f, 0.56f), hay - 0.1f, d / 2 + 0.15f, 0.55f, 0.35f, 0.66f);
            }
        }

        // Light for the loft.
        if (hall.Across && floors + n % 2 < 3)
        {
            int count = wing && k.Framed ? 1 : wide > 9 && taken < 3 ? 3 : wide > 5.5f && n % 3 != 1 ? 2 : 1;
            for (int i = 0; i < count; i++) EnglishRoofLight(m, k, mid + wide * ((i + 0.5f) / count - 0.5f) * 0.8f, hall.Front, hall.Eaves, hall.Slope, hall.Rise, thatch ? 0 : n + n / 3, count == 1 && k.Wealth > (k.French && !k.Framed ? 1 : 0) && hall.Rise > 3.2f, i == 0);
        }

        // Before the door.
        m.Anchor("torch", f.At(door + s * 0.78f, 1.95f, plan == EnglishFarm.Porch ? 0.6f : 0.12f), f.Out);
        if (plan != EnglishFarm.Porch) Step(m, mid + door, z1, 1.3f, k.Dressed);
        if (bays > 2 || n % 2 == 0)
        {
            int next = at == 0 ? 1 : at - 1;
            float x = wide * ((next + 0.5f) / bays - 0.5f);
            if (n % 3 != 1) EnglishBench(m, f, x - 0.65f, x + 0.65f, n % 2 == 0 ? k.Dressed : k.Oak, n % 2 == 0);
        }
        if (n % 3 == 1 && at > 0) EnglishFirewood(m, f, -wide / 2 + 0.25f, Math.Min(-wide / 2 + 1.5f, door - 0.75f), 0.8f, Rgb(0.62f, 0.50f, 0.40f));
        if (n % 2 == 1 && door < wide / 2 - 1.3f) EnglishTub(m, b - 0.42f, z1 + 0.42f, 0.3f, 0.72f, k.Oak, KitMaterial.Glass, Rgb(0.7f, 0.8f, 0.8f));
        m.Mesh.Footprint = new(w / 2, d / 2);
        return m.Mesh;

        Opening Door(float x) => k.Door(x, k.Wealth > 1 ? 1.05f : 0.92f, 1.95f, !posts);

        static Opening Hatch(float reach) => new(0, 0.02f, 0.72f, Math.Min(1.55f, 1.2f + reach * 0.2f), Head.Flat, Fill.Boards) { Tint = Rgb(0.7f, 0.62f, 0.54f), FrameTint = Rgb(0.6f, 0.5f, 0.42f), Frame = 0.07f, Depth = 0.08f };

        List<Opening> Holes(int i, int side, float across, float tall)
        {
            var holes = new List<Opening>();
            float light = k.Wealth == 0 ? 0.7f : k.Shut ? 0.74f : Math.Min(1.35f, across / bays - 0.75f), high = k.Wealth == 0 ? 0.8f : Math.Min(1.15f, tall - 1.4f);
            if (side == 0)
            {
                for (int j = 0; j < bays; j++)
                {
                    float x = across * ((j + 0.5f) / bays - 0.5f);
                    if (i == 0 && j == at) { if (plan != EnglishFarm.Porch) holes.Add(Door(x)); }
                    // The poor have fewer, and none for the store.
                    else if (k.Wealth > 0 || bays < 3 || (j + n) % 3 != 0) holes.Add(k.Window(x, i == 0 ? 0.98f : 0.8f, light, high, i == 0 && !posts));
                }
            }
            else if (side == 2) holes = Row(Math.Max(1, bays / 2), across, k.Window(0, 1.0f, 0.65f, 0.8f, i == 0 && !posts) with { Shutters = 0 });
            else if (side == (s > 0 ? 3 : 1) ? !breast : taken == 0 && i == 0) holes = [k.Window(0.5f, 1.0f, 0.65f, 0.85f, i == 0 && !posts) with { Shutters = 0 }];
            if (i == floors - 1 && side % 2 == (top == EnglishTop.Eaves ? 1 : 0) && side != 2 && top != EnglishTop.Hip && !(side == (s > 0 ? 3 : 1) && breast) && (taken == 0 || plan is EnglishFarm.Outshot or EnglishFarm.Oven || side != (s > 0 ? 1 : 3)))
                holes.Add(k.Window(0, tall + 0.5f, 0.6f, 0.75f) with { Shutters = 0, Levels = 0 });
            return holes;
        }
    }
}
