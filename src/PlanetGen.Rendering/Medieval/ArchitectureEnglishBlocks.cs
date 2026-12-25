// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The houses that stand out in a street on either side of the Channel: on the corner, over an arcade, as high as a tower.
public static partial class Architecture
{
    /// <summary>What one house is built of, and how its windows are cut: all that tells a house in York from one in Troyes.</summary>
    private sealed record EnglishLook
    {
        /// <summary>The walls of the street floor, and those above it.</summary>
        public required KitMaterial Low, High;
        public required uint LowTint, HighTint;
        public required KitMaterial Cover;
        public required uint CoverTint, Oak, Dressed, Paint;
        /// <summary>The frame of the upper floors, or None for walls of masonry or boards.</summary>
        public EnglishTimber Frame;
        /// <summary>Cross windows, pointed doors and stone lucarnes; otherwise mullions side by side under a level head.</summary>
        public bool French;
        /// <summary>Windows upstairs are framed with cut stone, in the colour Dressed; otherwise with oak.</summary>
        public bool Cut;
        /// <summary>The same on the street floor.</summary>
        public bool LowCut = true;
        /// <summary>Whether its windows have shutters in the colour of its door.</summary>
        public bool Shut;
        public KitMaterial Stack = KitMaterial.Brick;
        public uint StackTint = Rgb(1, 0.86f, 0.78f), Cloth = Rgb(0.74f, 0.18f, 0.16f), Gilt = Rgb(1, 0.80f, 0.34f);
        public float Pitch = 1.5f;
        /// <summary>0 poor, 1 a craftsman's, 2 a merchant's.</summary>
        public int Wealth = 1;

        public bool Framed => Frame != EnglishTimber.None;
        /// <summary>The same as the French towers and lucarnes know it.</summary>
        public FrenchTown Town => new(HighTint, LowTint, Dressed, CoverTint, Oak, Paint, Cloth) { Cover = Cover };

        public Opening Window(float x, float y, float w, float h, bool low = false)
        {
            if (!(low ? LowCut : Cut))
                return new Opening(x, y, w, h) { FrameTint = Oak, Frame = 0.1f, Depth = 0.1f, Uprights = Math.Max(w > 0.7f ? 1 : 0, (int)MathF.Round(w / 0.55f) - 1), Levels = h > 0.9f ? 1 : 0, Shutters = Shut && w < 1.1f ? Paint : 0 };
            if (French) return FrenchCroisee(x, y, w, h, Town) with { Frame = 0.15f, Levels = h > 1 ? 1 : 0, Shutters = Shut && w < 1.1f ? Paint : 0 };
            return new Opening(x, y, w, h) { FrameMaterial = KitMaterial.Ashlar, FrameTint = Dressed, Frame = 0.13f, Depth = 0.2f, Uprights = Math.Max(0, (int)MathF.Round(w / 0.5f) - 1), Levels = h > 1.45f ? 1 : 0, Shutters = Shut && w < 1.1f ? Paint : 0 };
        }

        public Opening Door(float x, float w, float h, bool low = true) => (low ? LowCut : Cut)
            ? new(x, 0, w, h, French && w < 1.6f ? Head.Pointed : Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = Dressed, Frame = w > 1.6f ? 0.22f : 0.17f, Tint = Paint, Depth = 0.25f }
            : new(x, 0, w, h, Head.Flat, Fill.Door) { FrameTint = Oak, Frame = 0.13f, Tint = Paint, Depth = 0.16f };

        /// <summary>One of its storeys; the street floor is number 0.</summary>
        public EnglishStorey Floor(int k, float high, int bays = 3, float reach = 0, float side = 0) => k == 0
            ? new(high, Low, LowTint) { Bays = bays, Frame = Low == High && Framed ? EnglishTimber.Braces : EnglishTimber.None }
            : new(high, High, HighTint) { Bays = bays, Frame = Frame, Reach = Framed ? reach : 0, Side = Framed ? side : 0 };
    }

    /// <summary>The opening in the point of a gable whose storey is so high.</summary>
    private static Opening EnglishAttic(EnglishLook k, float high, float x = 0, float rise = 4) => k.Window(x, high + rise * 0.14f, 0.8f, Math.Min(1.25f, rise * 0.34f)) with { Shutters = 0 };

    /// <summary>
    /// The street floor of a front: the door with its step and lamp at one end, and beside it a shop or the windows of a room.
    /// </summary>
    /// <param name="side">1 with the door at the right end, -1 at the left.</param>
    /// <param name="sign">Height of the sign over the street, 0 for none.</param>
    /// <param name="gate">Breadth of a cart gate at the end away from the door, 0 for none.</param>
    private static List<Opening> EnglishStreetFloor(Mason m, EnglishLook k, in Facade f, float wide, float high, float side, EnglishShop shop, EnglishTrade trade, int shelter, float sign = 0, float reach = 0, float gate = 0)
    {
        float hw = wide / 2, dw = 1.0f, dx = side * (hw - 0.62f - dw / 2);
        var holes = new List<Opening> { k.Door(dx, dw, 2.25f) };
        float a = side > 0 ? -hw + 0.32f : dx + dw / 2 + 0.34f, b = side > 0 ? dx - dw / 2 - 0.34f : hw - 0.32f;
        if (gate > 0)
        {
            float gx = -side * (hw - 0.45f - gate / 2);
            holes.Add(k.Door(gx, gate, Math.Min(2.75f, high - 0.3f)) with { Landmark = true, Tint = k.Oak, Depth = 0.4f });
            if (side > 0) a = gx + gate / 2 + 0.35f; else b = gx - gate / 2 - 0.35f;
        }
        if (shop == EnglishShop.Rooms)
        {
            int count = Math.Max(1, (int)((b - a) / 1.9f));
            for (int i = 0; i < count; i++) holes.Add(k.Window(a + (b - a) * (i + 0.5f) / count, 0.95f, 1.0f, 1.4f, true));
        }
        else EnglishShopFront(m, f, holes, a, b, high, shop, trade, shelter, k.Oak, k.LowCut ? KitMaterial.Ashlar : KitMaterial.Timber, k.LowCut ? k.Dressed : k.Oak, k.Cloth);
        m.Anchor("torch", f.At(dx - side * (dw / 2 + 0.26f), 2.15f, 0.12f), f.Out);
        using (m.Within(MonumentFrameOf(f, 0, 0))) Step(m, dx, 0, 1.4f, k.Dressed);
        if (sign > 0 && shop != EnglishShop.Rooms)
            using (m.Within(MonumentFrameOf(f, 0, 0))) EnglishSign(m, -side * (hw - 0.4f), sign, reach, trade, trade is EnglishTrade.Pretzel or EnglishTrade.Loaf or EnglishTrade.Horseshoe ? 0 : k.Paint, k.Gilt, 0.9f);
        return holes;
    }

    /// <summary>A dormer as the house would have it: a lucarne of cut stone, or one of oak.</summary>
    /// <param name="most">Height of the ridge above the eaves.</param>
    /// <param name="big">One that goes up from the wall itself, with a face as wide as a room.</param>
    private static void EnglishRoofLight(Mason m, EnglishLook k, float x, float front, float eaves, float slope, float most, int n, bool big = false, bool shown = false)
    {
        if (big && k.French && !k.Framed)
        {
            float part = Math.Min(1, most * 0.2f);
            FrenchLucarne(m, k.Town, x, eaves + 0.03f, front + 0.06f, 0, slope, 1.4f + 0.6f * part, 2.4f * part, 1.8f * part, k.Wealth > 0, k.Wealth > 1 ? 0.8f * part : 0, !shown);
            return;
        }
        big &= most > 3.2f;
        float w = big ? 2.3f : 1.35f, high = big ? 1.9f : 1.2f, set = big ? 0.03f : Math.Min(0.7f, most * 0.18f / slope), fit = Math.Min(1, (most - set * slope - 0.35f) / (high + w * 0.7f));
        EnglishLucam kind = big ? EnglishLucam.Gabled : (EnglishLucam)(n % 3);
        EnglishDormer(m, x, front - set, eaves + set * slope + 0.1f, slope, kind == EnglishLucam.Shed ? 1.7f : w, high * fit, w * fit * (big ? 0.75f : 0.6f), kind, k.High, k.HighTint, k.Oak, k.Cover, k.CoverTint,
            big ? k.Window(0, 0.6f * fit, 1.2f, 1.15f * fit) : null, big ? k.Frame : EnglishTimber.None, shown);
    }

    // ---- On the corner ------------------------------------------------------------------------------

    /// <summary>What marks the corner of two streets.</summary>
    private enum EnglishCorner
    {
        /// <summary>A round or eight-sided turret that hangs on the corner, under a pointed roof.</summary>
        Turret,
        /// <summary>A bay set across the corner.</summary>
        Bay,
        /// <summary>A gable to each street.</summary>
        Gables,
        /// <summary>A square lookout that rises out of the roof.</summary>
        Lookout
    }

    /// <summary>A house where two streets meet, with windows and a shop to both.</summary>
    private static KitMesh EnglishCornerHouse(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, EnglishCorner mark, EnglishTrade trade)
    {
        var rng = new Rng(seed * 17 + 3);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1, side = k.Framed ? 0.1f : 0;
        int steps = Math.Min(2, floors - 1), shelter = n % 3 + 1;
        float hw = (mark == EnglishCorner.Turret ? 3.55f : mark == EnglishCorner.Bay ? 3.5f : 3.86f) - side * steps, z1 = 4.18f - (k.Framed ? 0.3f : 0.05f), z0 = -3.95f;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(i, i == 0 ? Draw(rng, 3.0f, 3.35f) : Draw(rng, 2.6f, 2.9f), 3, i <= steps ? 0.3f : 0, i <= steps ? side : 0);
        var house = new EnglishHouse
        {
            X0 = -hw, X1 = hw, Z0 = z0, Z1 = z1, Storeys = storeys, Free = true, Top = top, Cover = k.Cover, CoverTint = k.CoverTint, Oak = k.Oak, Dressed = k.Dressed, Pitch = k.Pitch * (top == EnglishTop.Eaves ? 0.8f : 0.86f), Lean = 0.65f,
            Clip = 0.45f, Sag = k.Wealth == 2 ? 0 : 0.07f, Verge = 0.28f, Holes = Openings
        };
        house.Raise(m);
        bool dressed = k.Cut && !k.Framed;
        if (k.LowCut || k.Low != k.High) FrenchQuoins(m, k.Town, hw, z1, dressed ? house.Eaves - 0.05f : storeys[0].High - 0.03f, true);
        if (dressed && !m.Far) for (int i = 1; i < floors; i++) FrenchGirdle(m, -hw, hw, z0, z1, house.Foot[i] - 0.1f, 0.18f, 0.08f, k.Dressed, m.Middle ? 1 : 11);
        // The openings into the roof keep away from whatever marks the corner.
        float slope = house.Slope;
        if (mark == EnglishCorner.Gables)
            foreach (int t in (ReadOnlySpan<int>)[1, -1])
                using (m.At(0, 0, house.Middle, t * QuarterTurn))
                {
                    if (house.Across) continue;
                    // One behind the other they would meet above the ridge.
                    float fit = Math.Min(1, (house.Rise - 0.42f * slope) / 4.1f);
                    EnglishDormer(m, t * -0.3f, house.Right - 0.03f, house.Eaves + 0.02f, slope, 3.3f, 1.5f * fit, 2.6f * fit, EnglishLucam.Gabled, k.High, k.HighTint, k.Oak, k.Cover, k.CoverTint, k.Window(0, 0.7f * fit, 1.4f, 1.15f * fit), k.Frame, true);
                }
        if (house.Across) EnglishRoofLight(m, k, mark == EnglishCorner.Gables ? 0 : -s * 1.2f, house.Front, house.Eaves, slope, house.Rise, n, mark == EnglishCorner.Gables || n % 2 == 0, true);
        else if (mark != EnglishCorner.Gables)
            using (m.At(0, 0, house.Middle, -s * QuarterTurn)) EnglishRoofLight(m, k, s * 1.2f, house.Right, house.Eaves, slope, house.Rise, n, n % 3 == 0, true);

        float x = s * house.Right, z = house.Front;
        switch (mark)
        {
            case EnglishCorner.Turret:
            {
                float r = 0.98f, foot = house.Foot[1] + 0.15f, rise = Draw(rng, 0.9f, 1.7f);
                EnglishCornerTurret(m, k, x - s * 0.45f, z - 0.45f, r, foot, floors > 2 ? house.Foot[2] : 0, house.Eaves + rise, Draw(rng, 2.6f, 3.6f), s * MathF.PI / 4);
                break;
            }
            case EnglishCorner.Bay:
            {
                Vector3 way = Vector3.Normalize(new Vector3(s, 0, 1));
                var f = new Facade(new Vector3(s * (hw + side), 0, house.Face[1]) - way * 0.87f, new(way.Z, 0, -way.X));
                Span<float> highs = floors > 3 ? [storeys[1].High - 0.1f, storeys[2].High] : [storeys[1].High - 0.35f];
                EnglishBayWindow(m, f, 0, house.Foot[1] + 0.2f, 1.7f, 1.22f, highs, true, k.High, k.HighTint, k.Cut ? KitMaterial.Ashlar : KitMaterial.Timber, k.Cut ? k.Dressed : k.Oak, k.Cover, k.CoverTint, false, true, 0.5f);
                break;
            }
            case EnglishCorner.Lookout:
            {
                const float w = 2.5f;
                float cx = x - s * (w / 2 + 0.08f), cz = z - w / 2 - 0.08f, up = house.Eaves + Draw(rng, 2.2f, 3.0f), over = 0.24f;
                for (int e = 0; e < 4; e++)
                {
                    Facade f = Facade.Around(e, cx - w / 2, cx + w / 2, cz - w / 2, cz + w / 2, house.Eaves - 0.4f);
                    float high = up - house.Eaves + 0.4f;
                    List<Opening> holes = [k.Window(0, high - 1.55f, 1.2f, 1.15f) with { Shutters = 0 }];
                    if (m.Far) EnglishFar(m, f, holes);
                    m.Wall(f, w, high, m.Far ? [] : holes, k.High, m.Far && k.Framed ? Distant(k.HighTint, k.Oak) : k.HighTint);
                    if (k.Framed && !m.Far) EnglishTimbers(m, f, w, high, holes, 2, k.Frame, k.Oak, true);
                }
                using (m.At(cx, 0, cz)) m.Hip(k.Cover, k.CoverTint, w, w, up, w * 0.85f, m.Far ? 0.02f : over, 0.1f, 0.05f);
                FrenchEpi(m, cx, up + w * 0.85f, cz, k.Wealth > 0 ? 1.2f : 0);
                m.Anchor("flag", new(cx, up + w * 0.85f, cz), Vector3.UnitY);
                break;
            }
        }
        house.Stack(m, house.Top == EnglishTop.Hip ? -s * 0.7f : -s * 0.55f, -0.55f, Draw(rng, 0.6f, 1.1f), 0.75f, 0.95f, k.Stack, k.StackTint);
        m.Mesh.Footprint = new(4.2f, 4.2f);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float high)
        {
            Facade f = Facade.Around(at, -hw, hw, z0, z1);
            if (i == 0 && at == 0) return EnglishStreetFloor(m, k, f, wide, high, -s, (n / 2 % 3) switch { 0 => EnglishShop.Arches, 1 => EnglishShop.Twin, _ => EnglishShop.Hatch }, trade, shelter, mark == EnglishCorner.Bay ? 0 : high + (k.Framed ? 0.75f : 0.35f), k.Framed ? 0.3f : 0);
            bool street = at == (s > 0 ? 1 : 3);
            if (i == 0 && at == 2) return [k.Door(1.6f, 0.95f, 2.1f), k.Window(-1.4f, 1, 0.8f, 1.1f, true)];
            // Along the side the front lies at the right end of the left wall and at the left end of the right one.
            float ahead = at == 1 ? -1 : 1;
            if (i == 0)
            {
                var row = new List<Opening>();
                Opening hatch = new(ahead * (wide / 2 - 1.6f), 0.85f, 1.9f, 1.5f, n / 2 % 3 == 0 ? Head.Round : Head.Flat, Fill.Dark) { FrameMaterial = k.LowCut ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = k.LowCut ? k.Dressed : k.Oak, Frame = 0.14f, Depth = 0.45f, Landmark = true };
                if (street)
                {
                    row.Add(hatch);
                    if (m.Near) EnglishWares(m, new Facade(f.At(0, 0.85f, -0.22f), f.Right), hatch.Left + 0.1f, hatch.Right - 0.1f, trade, 0.3f);
                }
                else row.Add(k.Window(ahead * (wide / 2 - 1.5f), 0.95f, 1.0f, 1.35f, true));
                row.Add(k.Window(0, 0.95f, 1.0f, 1.35f, true));
                row.Add(street ? k.Door(-ahead * (wide / 2 - 1.2f), 0.95f, 2.15f) : k.Window(-ahead * (wide / 2 - 1.5f), 0.95f, 1.0f, 1.35f, true));
                return row;
            }
            bool ground = !k.Framed;
            float w = at == 2 ? 0.8f : ground ? 1.15f : 1.35f;
            List<Opening> holes = Row(at == 2 ? 2 : 3, wide, k.Window(0, 0.85f, k.Shut ? 0.95f : w, Math.Min(1.6f, high - 1.25f)));
            // None behind the bay or in the turret.
            if (mark is EnglishCorner.Turret or EnglishCorner.Bay)
            {
                float edge = wide / 2 - (mark == EnglishCorner.Turret ? 1.45f : 1.4f);
                if (at == 0) holes.RemoveAll(o => s * o.X + o.W / 2 > edge);
                if (street) holes.RemoveAll(o => ahead * o.X + o.W / 2 > edge);
            }
            if (i == floors - 1 && top != EnglishTop.Hip && at % 2 == (top == EnglishTop.Eaves ? 1 : 0)) holes.Add(EnglishAttic(k, high, 0, 3.5f));
            return holes;
        }
    }

    /// <summary>An eight-sided turret that hangs on the corner of a house, with a light in every side that looks out.</summary>
    /// <param name="foot">Where it leaves the wall, on corbels.</param>
    /// <param name="belt">Height of a course round its middle, or 0.</param>
    /// <param name="way">The direction it looks in.</param>
    private static void EnglishCornerTurret(Mason m, EnglishLook k, float x, float z, float r, float foot, float belt, float top, float hat, float way, int sides = 8)
    {
        uint wall = m.Far && k.Framed ? Distant(k.HighTint, k.Oak) : k.HighTint, trim = k.Cut ? k.Dressed : k.Oak;
        KitMaterial cut = k.Cut ? KitMaterial.Ashlar : KitMaterial.Timber;
        // Down to a point under the corner.
        if (foot > 0) m.Lathe(cut, Times(trim, 0.9f), x, z, sides, m.Near ? [new(0.05f, foot - 1.35f), new(r * 0.5f, foot - 0.75f), new(r * 0.5f, foot - 0.7f), new(r * 0.8f, foot - 0.3f), new(r * 0.8f, foot - 0.25f), new(r, foot)] : [new(0.05f, foot - 1.35f), new(r, foot)], false, 0.5f);
        m.Lathe(k.High, wall, x, z, sides, [new(r, foot), new(r, top)], false, 0.5f);
        FrenchTown t = k.Town with { Dressed = trim };
        int floors = belt > 0 ? 2 : 1;
        for (int i = 0; i < floors; i++)
        {
            float a = i == 0 ? Math.Max(foot, 0.2f) : belt, b = i == 0 && belt > 0 ? belt : top, high = Math.Min(1.5f, b - a - 1.0f);
            for (int e = -1; e <= 1; e++) FrenchTowerLight(m, t, x, z, r, sides, way + e * MathF.PI / 4, a + (b - a - high) * 0.55f, r * 0.46f, high);
        }
        if (m.Near)
        {
            foreach (float y in (ReadOnlySpan<float>)[foot + 0.02f, belt, top - 0.2f])
                if (y > 0.1f) m.Lathe(cut, trim, x, z, sides, [new(r - 0.01f, y), new(r + 0.07f, y + 0.02f), new(r + 0.07f, y + 0.15f), new(r - 0.01f, y + 0.17f)], false, 0.5f);
        }
        if (k.Framed && !m.Far)
            for (int e = 0; e < sides; e++)
            {
                float a = MathF.Tau * (e + 0.5f) / sides;
                if (MathF.Cos(a - way) < -0.4f) continue;
                Vector3 c = new Vector3(x, 0, z) + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * (r - 0.035f);
                m.Beam(KitMaterial.Timber, k.Oak, c with { Y = foot }, c with { Y = top }, 0.14f, 0.14f, false, new Vector3(MathF.Sin(a), 0, MathF.Cos(a)));
            }
        FrenchHat(m, x, z, r, top, hat, k.CoverTint, sides, false, 0.2f, k.Wealth > 0 ? 1.1f : 0.7f, k.Cover);
    }

    // ---- Towers -------------------------------------------------------------------------------------

    /// <summary>What a family puts on top of its tower.</summary>
    private enum EnglishKeepTop
    {
        /// <summary>A steep roof with four slopes.</summary>
        Hip,
        /// <summary>A walk behind battlements, and a low roof inside them.</summary>
        Battlements,
        /// <summary>An open loggia for summer evenings, under a flat hipped roof.</summary>
        Loggia,
        /// <summary>One storey of timber that stands out on all sides.</summary>
        Timber,
        /// <summary>Gables with copings, or steps, front and back.</summary>
        Gables,
        /// <summary>The steep roof between four little turrets.</summary>
        Turrets
    }

    /// <summary>The tower of an old family: few windows below, better ones above, a stair in a turret of its own.</summary>
    /// <param name="stair">0 none to be seen, 1 a round turret at the front, 2 one at the back that goes higher than the roof's foot.</param>
    /// <param name="wing">A low part beside it, where the kitchen and the servants are.</param>
    private static KitMesh EnglishTowerHouse(string name, int seed, int lod, EnglishLook k, int floors, EnglishKeepTop crest, int stair, bool wing)
    {
        var rng = new Rng(seed * 29 + 11);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1;
        bool loft = crest == EnglishKeepTop.Timber;
        float w = wing ? 4.7f : 5.7f + 0.3f * (n % 3), d = 6.6f + 0.3f * (n % 2), cx = wing ? s * (3.76f - w / 2 - (loft ? 0.7f : 0.3f)) : stair == 0 ? 0 : -s * (3.78f - w / 2 - (loft ? 0.7f : 0.28f)), z1 = loft ? 3.5f : 3.85f, z0 = z1 - d;
        float x0 = cx - w / 2, x1 = cx + w / 2;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++)
        {
            bool last = i == floors - 1;
            storeys[i] = loft && last ? new(2.7f, FrenchWall, k.HighTint) { Frame = k.Frame == EnglishTimber.None ? EnglishTimber.Braces : k.Frame, Reach = 0.42f, Side = 0.42f, Bays = 3 }
                                      : new(i == 0 ? 3.4f : Draw(rng, 2.9f, 3.3f), i == 0 ? k.Low : k.High, i == 0 ? k.LowTint : k.HighTint);
        }
        var house = new EnglishHouse
        {
            X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, Storeys = storeys, Free = true, Cover = k.Cover, CoverTint = k.CoverTint, Oak = k.Oak, Dressed = k.Dressed, Pitch = crest == EnglishKeepTop.Gables ? 1.35f : k.Pitch, Lean = 0.8f,
            Top = crest switch { EnglishKeepTop.Battlements or EnglishKeepTop.Loggia => EnglishTop.Open, EnglishKeepTop.Gables => n % 3 == 0 ? EnglishTop.Stepped : EnglishTop.Coped, _ => EnglishTop.Hip }, Holes = Openings, Verge = 0.2f, Brackets = 4
        };
        house.Raise(m);
        float top = house.Eaves, stone = loft ? house.Foot[floors - 1] : top, midZ = (z0 + z1) / 2;
        if (m.Near) using (m.At(cx, 0, 0)) FrenchQuoins(m, k.Town, w / 2, z1, stone - 0.4f, true);
        if (!m.Far)
        {
            m.Box(KitMaterial.Ashlar, Times(k.Dressed, 0.94f), new(x0 - 0.1f, 0, z0 - 0.1f), new(x1 + 0.1f, 0.7f, z1 + 0.1f), Sides.Bottom | (m.Near ? 0 : Sides.Top));
            FrenchGirdle(m, x0, x1, z0, z1, house.Foot[1 + n % 2] - 0.08f, 0.2f, 0.09f, k.Dressed, m.Middle ? 1 : 15);
            if (!loft) FrenchGirdle(m, x0, x1, z0, z1, top - 0.32f, 0.26f, 0.13f, k.Dressed, 15);
        }
        switch (crest)
        {
            case EnglishKeepTop.Battlements:
            {
                float r = m.Far ? 0 : 0.18f, up = top + 0.75f;
                for (int e = 0; e < 4; e++)
                {
                    Facade f = Facade.Around(e, x0 - r, x1 + r, z0 - r, z1 + r, top);
                    float wide = (e % 2 == 0 ? x1 - x0 : z1 - z0) + 2 * r;
                    EnglishParapet(m, f, wide, k.High, k.HighTint, k.Dressed);
                    if (!m.Far) m.Quad(KitMaterial.Ashlar, Times(k.Dressed, 0.8f), f.At(r - wide / 2, -0.4f, -r), f.At(wide / 2 - r, -0.4f, -r), f.At(wide / 2, 0), f.At(-wide / 2, 0));
                }
                // The floor of the walk, and the roof inside it.
                m.Quad(KitMaterial.Cobble, k.LowTint, new(x0 - r, top + 0.05f, z1 + r), new(x1 + r, top + 0.05f, z1 + r), new(x1 + r, top + 0.05f, z0 - r), new(x0 - r, top + 0.05f, z0 - r));
                using (m.At(cx, 0, midZ)) m.Hip(k.Cover, k.CoverTint, w - 1.7f, d - 1.7f, up, (w - 1.7f) * 0.42f, 0.1f, 0.08f);
                for (int e = 0; e < 4; e++) m.Wall(Facade.Around(e, x0 + 0.85f, x1 - 0.85f, z0 + 0.85f, z1 - 0.85f, top), (e % 2 == 0 ? w : d) - 1.7f, 0.76f, [], k.High, Times(k.HighTint, 0.9f));
                m.Anchor("flag", new(cx, up + (w - 1.7f) * 0.42f, midZ), Vector3.UnitY);
                break;
            }
            case EnglishKeepTop.Loggia:
            {
                const float high = 2.3f;
                for (int e = 0; e < 4; e++)
                {
                    Facade f = Facade.Around(e, x0, x1, z0, z1, top);
                    float wide = e % 2 == 0 ? w : d;
                    int arches = e % 2 == 0 ? 3 : 4;
                    if (m.Middle)
                    {
                        // Posts between a sill and a lintel; the arches are too far off to be round.
                        using var _ = m.Within(MonumentFrameOf(f, 0, 0));
                        float half = wide / 2 - (e % 2 == 0 ? 0 : 0.32f);
                        m.Box(k.High, k.HighTint, new(-half, 0, -0.32f), new(half, 0.75f, 0), Sides.Bottom | (e % 2 == 0 ? 0 : Sides.Left | Sides.Right));
                        m.Box(k.High, k.HighTint, new(-half, 1.95f, -0.32f), new(half, high, 0), Sides.Top | (e % 2 == 0 ? 0 : Sides.Left | Sides.Right));
                        for (int i = e % 2 == 0 ? 0 : 1; i <= arches - e % 2; i++)
                        {
                            float at = Math.Clamp((i / (float)arches - 0.5f) * (wide - 0.5f), 0.2f - wide / 2, wide / 2 - 0.2f);
                            m.Box(k.High, k.HighTint, new(at - 0.2f, 0.75f, -0.32f), new(at + 0.2f, 1.95f, 0), Sides.Bottom | Sides.Top);
                        }
                        continue;
                    }
                    List<Opening> open = Row(arches, wide - 0.5f, new Opening(0, 0.75f, (wide - 0.5f) / arches - 0.34f, 1.3f, Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0, Depth = 0.3f, Landmark = e != 2 });
                    if (m.Far) EnglishFar(m, f, open);
                    m.Wall(f, wide, high, m.Far ? [] : open, k.High, k.HighTint);
                    if (m.Far) continue;
                    // And from within, where the same arches are seen against the sky.
                    Facade b = Facade.Around((e + 2) % 4, x0, x1, z0, z1, top);
                    var inner = new Facade(f.At(0, 0, -0.32f), -f.Right);
                    m.Wall(inner, wide - 0.64f, high, open.ConvertAll(o => o with { X = -o.X, Depth = 0.02f }), k.High, Times(k.HighTint, 0.8f));
                    if (m.Near) foreach (Opening o in open) m.Slab(f, KitMaterial.Ashlar, k.Dressed, o.Left - 0.1f, o.Right + 0.1f, 0.63f, 0.75f, 0.08f);
                }
                if (!m.Far)
                {
                    m.Quad(KitMaterial.Planks, Times(k.Oak, 0.8f), new(x0, top + 0.02f, z1), new(x1, top + 0.02f, z1), new(x1, top + 0.02f, z0), new(x0, top + 0.02f, z0));
                    m.Quad(KitMaterial.Planks, Times(k.Oak, 0.6f), new(x0, top + high - 0.02f, z0), new(x1, top + high - 0.02f, z0), new(x1, top + high - 0.02f, z1), new(x0, top + high - 0.02f, z1));
                }
                using (m.At(cx, 0, midZ)) m.Hip(k.Cover, k.CoverTint, w, d, top + high, w * 0.3f, m.Far ? 0.02f : 0.28f, 0.1f);
                break;
            }
            case EnglishKeepTop.Turrets:
                foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float tx = a > 0 ? x1 - 0.2f : x0 + 0.2f, tz = b > 0 ? z1 - 0.1f : z0 + 0.1f, r = 0.55f;
                        if (m.Far && b < 0) continue;
                        m.Lathe(KitMaterial.Ashlar, k.Dressed, tx, tz, m.Pick(8, 6, 5), [new(0.05f, top - 1.9f), new(r, top - 1.1f)], true, 0.5f);
                        m.Lathe(k.High, k.HighTint, tx, tz, m.Pick(8, 6, 5), [new(r, top - 1.1f), new(r, top + 0.7f)], true, 0.5f);
                        FrenchHat(m, tx, tz, r, top + 0.7f, 1.7f, k.CoverTint, m.Pick(8, 6, 5), true, 0.12f, 0.7f, k.Cover);
                    }
                break;
        }
        if (stair > 0)
        {
            float r = 0.92f, tx = wing ? cx + s * (w / 2 - 0.1f) : cx + s * (w / 2 + 0.05f), tz = stair == 1 ? z1 - 0.6f : z0 + 1.0f, high = stair == 1 ? top - 1.2f : top + 1.4f;
            if (wing) tx = cx - s * (w / 2 - 0.05f);
            tx = Math.Clamp(tx, -3.62f + r, 3.62f - r);
            int sides = m.Pick(10, 8, 6);
            m.Lathe(k.High, Times(k.HighTint, 0.97f), tx, tz, sides, [new(r, 0), new(r, high)], true, 0.5f);
            for (int i = 0; i < 3 && !m.Far; i++) FrenchTowerLight(m, k.Town, tx, tz, r, sides, wing ? 0 : s * MathF.PI * 0.3f, 2.4f + i * (high - 3.4f) / 2.4f, 0.24f, 0.9f, Fill.Dark);
            FrenchHat(m, tx, tz, r, high, 2.4f, k.CoverTint, sides, true, 0.14f, k.Wealth > 0 ? 1.1f : 0, k.Cover);
        }
        if (wing)
        {
            // Against the tower it needs no wall; its roof leans on it.
            float a = cx - s * w / 2, b = -s * 3.72f, zf = z1 - 0.7f, zb = z0 + 0.4f, high = 2.9f, up = high + MathF.Abs(a - b) * 0.8f;
            float l = Math.Min(a, b), r = Math.Max(a, b), wide = r - l;
            for (int e = 0; e < 4; e++)
            {
                if (e == (s > 0 ? 1 : 3)) continue;
                Facade f = Facade.Around(e, l, r, zb, zf);
                List<Opening> holes = e == 0 ? [k.Door(-0.3f * s, 0.95f, 2.1f)] : [];
                if (m.Far) EnglishFar(m, f, holes);
                bool gable = e % 2 == 0;
                float hl = f.Right.X * s > 0 ? high : up, hr = f.Right.X * s > 0 ? up : high;
                Vector2[] shape = gable ? [new(-wide / 2, 0), new(wide / 2, 0), new(wide / 2, hr), new(-wide / 2, hl)] : [new(-(zf - zb) / 2, 0), new((zf - zb) / 2, 0), new((zf - zb) / 2, high), new(-(zf - zb) / 2, high)];
                m.Wall(f, shape, m.Far ? [] : holes, k.Low, k.LowTint, false);
            }
            float o = m.Far ? 0 : 0.2f, t = m.Far ? 0 : 0.12f, drop = m.Far ? 0 : 0.8f * 0.03f;
            Vector3 P(float x, float y, float z) => new(x, y, z);
            float eaveX = m.Far ? b : b - s * 0.03f, y0 = high - drop;
            Vector3 lf = P(eaveX, y0 + t, zf + o), rf = P(a, up + t, zf + o), lb = P(eaveX, y0 + t, zb - o), rb = P(a, up + t, zb - o), down = new(0, -t - 0.01f, 0);
            void Q(KitMaterial mat, uint tint, Vector3 p, Vector3 q, Vector3 u, Vector3 v, Vector3 grain = default) { if (s > 0) m.Quad(mat, tint, p, q, u, v, grain); else m.Quad(mat, tint, v, u, q, p, grain); }
            Q(k.Cover, k.CoverTint, lf, rf, rb, lb, rf - lf);
            if (!m.Far)
            {
                Q(KitMaterial.Planks, Times(k.Oak, 0.7f), lb + down, rb + down, rf + down, lf + down, rf - lf);
                Q(KitMaterial.Timber, k.Oak, lf + down, rf + down, rf, lf, rf - lf);
                Q(KitMaterial.Timber, k.Oak, rb + down, lb + down, lb, rb, rf - lf);
                Q(KitMaterial.Timber, k.Oak, lb + down, lf + down, lf, lb, Vector3.UnitZ);
            }
            m.Anchor("torch", new((l + r) / 2 + 0.35f * s, 2.1f, zf + 0.12f), Vector3.UnitZ);
        }
        var (sx, sz, _) = house.Spot(0, 0);
        float ridge = crest == EnglishKeepTop.Loggia ? top + 2.3f + w * 0.3f : crest == EnglishKeepTop.Battlements ? top + 1.6f : house.Ridge;
        if (house.Top == EnglishTop.Open) Chimney(m, cx + s * w * 0.28f, z0 + 1.35f, top, ridge + 0.9f, 0.8f, 0.7f, k.Stack, k.StackTint);
        else house.Stack(m, crest == EnglishKeepTop.Gables ? s * 0.6f : 0, crest == EnglishKeepTop.Gables ? -0.3f : -0.8f, 0.9f, 0.75f, 0.8f, k.Stack, k.StackTint);
        m.Mesh.Footprint = new(3.8f, 4.2f);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float high)
        {
            Facade f = Facade.Around(at, x0, x1, z0, z1);
            bool last = i == floors - 1;
            // The wing hides the lower half of one side.
            if (i == 0 && at == 0 && !wing)
            {
                m.Anchor("torch", f.At(0.95f - 0.6f * s, 2.3f, 0.12f), f.Out);
                Step(m, cx - 0.6f * s, z1 + 0.08f, 1.6f, k.Dressed);
                return [k.Door(-0.6f * s, 1.15f, 2.5f)];
            }
            Opening slit = new(0.9f * s, high * 0.4f, 0.26f, 1.05f, Head.Flat, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0.13f, Depth = 0.3f };
            if (i == 0) return at == 0 ? [slit] : [];
            if (i == 1) return at == 2 ? [slit] : [slit with { X = -0.7f * s }, slit with { X = 1.1f * s }];
            if (loft && last) return Row(at == 2 ? 2 : 3, wide, new Opening(0, 0.9f, 0.95f, 1.05f) { FrameTint = k.Oak, Frame = 0.1f, Depth = 0.1f });
            float tall = last ? 1.75f : 1.4f;
            Opening light = i == 2 && n % 3 == 1 && k.French ? FrenchOgive(0, 0.75f, 1.2f, 1.7f, k.Town, 1) with { Frame = 0.16f, Levels = 1 } : k.Window(0, 0.8f, last ? 1.15f : 0.95f, tall);
            List<Opening> holes = at == 2 ? [light with { W = 0.7f, Uprights = 0 }] : last || at == 0 && i > 2 ? Row(2, wide, light) : [light with { X = at == 0 ? 0.35f * s : 0 }];
            if (last && at % 2 == 0 && crest == EnglishKeepTop.Gables) holes.Add(EnglishAttic(k, high, 0, 3.4f) with { W = 0.6f });
            return holes;
        }
    }

    /// <summary>A parapet with merlons, seen from the street and from the roofs around.</summary>
    private static void EnglishParapet(Mason m, in Facade f, float wide, KitMaterial wall, uint tint, uint cap)
    {
        const float breast = 0.8f, merlon = 0.62f, thick = 0.34f;
        int count = Math.Max(3, (int)MathF.Round(wide / 1.35f));
        if (m.Far)
        {
            using (m.Within(MonumentFrameOf(f, 0, 0))) { float end = wide / 2 - (MathF.Abs(f.Right.Z) > 0.5f ? 0 : 0.25f); m.Box(wall, tint, new(-end, 0, -0.25f), new(end, breast + merlon * 0.6f, 0), Sides.Bottom | (end < wide / 2 ? Sides.Left | Sides.Right : 0)); }
            return;
        }
        using var _ = m.Within(MonumentFrameOf(f, 0, 0));
        // Mitred by leaving the corners to the sides that run from back to front.
        bool through = MathF.Abs(f.Right.Z) > 0.5f;
        float half = wide / 2 - (through ? 0 : thick);
        m.Box(wall, tint, new(-half, 0, -thick), new(half, breast, 0), Sides.Bottom | (through ? 0 : Sides.Left | Sides.Right));
        float step = wide / count;
        for (int i = 0; i < count; i++)
        {
            float a = -wide / 2 + step * (i + 0.2f), b = a + step * 0.6f;
            if (i == 0) a = -wide / 2;
            if (i == count - 1) b = wide / 2;
            if (!through) { a = Math.Max(a, -half); b = Math.Min(b, half); }
            if (b - a < 0.15f) continue;
            m.Box(wall, tint, new(a, breast, -thick), new(b, breast + merlon, 0), Sides.Bottom | (m.Near ? Sides.Top : 0));
            if (m.Near) m.Box(KitMaterial.Ashlar, cap, new(a - (i > 0 ? 0.04f : through ? 0 : -0.05f), breast + merlon, -thick - 0.04f), new(b + (i < count - 1 ? 0.04f : through ? 0 : -0.05f), breast + merlon + 0.1f, 0.04f), Sides.None);
        }
    }
}
