// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The houses of a Norse street: tall boarded gables shoulder to shoulder, double houses, corners, stone lofts.
public static partial class Architecture
{
    /// <summary>What one household has put on its house: walls, foot, roof and paint, dealt from its seed.</summary>
    /// <param name="Leaf">Doors and shutters.</param>
    private readonly record struct NorseHome(NorseLook Look, NorseCoat Main, NorseCoat Foot, NorseCover Roof, uint Trim, KitMaterial TrimWork, uint Leaf)
    {
        /// <summary>Of the Slavs, who end their gables and build their chimneys another way.</summary>
        public bool East { get; init; }
        /// <summary>The wall before their roofs, and the head of their windows.</summary>
        public SlavicPeak Crown { get; init; }
        public Head Arch { get; init; } = Head.Flat;
        public KitMaterial FlueWork { get; init; } = KitMaterial.Rubble;
        public uint Flue { get; init; } = Look.Stone;
        /// <summary>How its round logs are carved and painted, for the Slavs.</summary>
        public SlavicLook Carve { get; init; }

        /// <summary>The same people with little money: bare or faded walls, no paint on the frames, a roof of what there is.</summary>
        public NorseHome Poor(int seed, Rng rng)
        {
            uint worn = East ? Choose(rng, [Rgb(0.98f, 0.92f, 0.80f), Rgb(0.90f, 0.82f, 0.70f), Rgb(0.92f, 0.74f, 0.60f)]) : (seed % 4) switch { 0 => Rgb(0.90f, 0.86f, 0.82f), 1 => Rgb(0.60f, 0.49f, 0.41f), 2 => Rgb(0.84f, 0.45f, 0.36f), _ => Rgb(0.92f, 0.76f, 0.55f) };
            uint wood = Times(Look.Post, 0.9f);
            return this with { Main = Main.Stuff is NorseStuff.Round or NorseStuff.Framed or NorseStuff.FramedBrick or NorseStuff.Brick ? Main : new(East ? NorseStuff.Plaster : NorseStuff.Boards, Times(worn, Draw(rng, 0.88f, 1)), wood), Trim = seed % 3 == 1 ? Times(Trim, 0.86f) : wood, TrimWork = seed % 3 == 1 ? TrimWork : KitMaterial.Timber, Leaf = Times(Leaf, 0.85f), Roof = Roof with { Edge = wood, EdgeWork = KitMaterial.Timber }, Carve = Carve with { Plain = true, Thick = 0.4f, Paint = Times(Carve.Paint, 0.85f), Accent = Times(Carve.Accent, 0.8f) } };
        }

        /// <param name="salt">Another for every kind of house, so that they do not all hold the same cards.</param>
        public static NorseHome Of(int seed, int salt, Rng rng)
        {
            NorseLook look = NorseLook.Of(seed + salt, rng);
            uint red = Rgb(0.98f, 0.36f, 0.25f), ochre = Rgb(1, 0.80f, 0.40f), tar = Rgb(0.62f, 0.49f, 0.40f), honey = Rgb(1, 0.66f, 0.42f), blood = Rgb(0.80f, 0.27f, 0.22f), silver = Rgb(1, 0.98f, 0.95f);
            uint white = Rgb(1, 0.98f, 0.93f), straw = Rgb(0.98f, 0.84f, 0.54f), moss = Rgb(0.62f, 0.78f, 0.60f), rose = Rgb(0.86f, 0.42f, 0.32f);
            int wall = NorseDeal(seed, salt, 16), roof = NorseDeal(seed, salt + 1, 16), trims = NorseDeal(seed, salt + 2, 4), foot = NorseDeal(seed, salt + 3, 4);
            float worn = Draw(rng, 0.88f, 1);
            ReadOnlySpan<uint> paints = [red, ochre, white, tar, honey, red, straw, blood, silver, ochre, white, red, tar, rose, moss, honey];
            uint coat = Times(paints[wall], worn);
            bool pale = wall is 2 or 6 or 10 or 13;
            uint light = Rgb(1, 0.96f, 0.86f), dark = Rgb(0.50f, 0.40f, 0.33f), madder = Rgb(0.72f, 0.24f, 0.18f), gold = Rgb(0.92f, 0.70f, 0.30f), sea = Rgb(0.30f, 0.46f, 0.44f);
            uint trim = pale ? trims switch { 0 => madder, 1 => dark, 2 => sea, _ => gold } : wall is 3 or 12 or 8 ? trims switch { 0 => madder, 1 => light, 2 => gold, _ => light } : trims switch { 0 or 3 => light, 1 => dark, _ => wall is 1 or 9 ? madder : light };
            if (wall == 13) trim = light;
            var main = new NorseCoat(pale ? NorseStuff.Painted : NorseStuff.Boards, coat, pale ? Times(coat, 0.72f) : look.Post);
            NorseCoat low = foot switch
            {
                0 => new(NorseStuff.Rubble, look.Stone, look.Post), 1 => new(NorseStuff.Logs, Mix(Rgb(0.80f, 0.74f, 0.68f), coat, 0.3f), look.Post), 2 => new(NorseStuff.Plaster, Times(Rgb(0.96f, 0.94f, 0.88f), worn), look.Post), _ => main with { Tint = Times(coat, 0.8f) }
            };
            // Shingles lead, tarred or bleached; then grass, tiles from the Hansa's ships, and split boards.
            NorseCover cover = roof switch
            {
                0 or 5 or 11 => new(KitMaterial.Slate, Times(Rgb(0.80f, 0.58f, 0.44f), worn), 0.10f, trim), 1 or 7 or 13 => new(KitMaterial.Slate, Times(Rgb(1, 0.86f, 0.72f), worn), 0.10f, trim),
                2 or 6 or 9 or 14 => new(KitMaterial.Thatch, NorseTurf(rng), 0.2f, look.Post), 3 or 8 or 12 => new(KitMaterial.RoofTile, Times(Rgb(1, 0.82f, 0.74f), worn), 0.10f, trim), _ => new(KitMaterial.Planks, Times(Rgb(0.95f, 0.95f, 0.97f), worn), 0.08f, trim)
            };
            return new(look, main, low, cover with { EdgeWork = cover.Soft ? KitMaterial.Timber : KitMaterial.Plaster }, trim, KitMaterial.Plaster, Paint(rng));
        }

        public Opening Pane(float w, float h, bool shutters = false) => new(0, 0.95f, w, h, shutters || h < 1 ? Head.Flat : Arch) { FrameMaterial = TrimWork, FrameTint = Trim, Frame = 0.1f, Depth = 0.12f, Uprights = 1, Levels = 1, Shutters = shutters && Main.Stuff != NorseStuff.Round ? Leaf : 0 };
        public Opening Round(float w, float h) => new(0, 0.85f, w, h, Head.Round) { FrameMaterial = TrimWork, FrameTint = Trim, Frame = 0.12f, Depth = 0.14f, Uprights = 0, Levels = 1 };
        public Opening Hatch(float y, float w, float h) => new(0, y, w, h, Head.Flat, Fill.Boards) { FrameMaterial = TrimWork, FrameTint = Trim, Frame = 0.12f, Depth = 0.12f, Tint = Leaf };
        public Opening Door(float x, float w = 1.0f, float h = 2.0f, bool arched = false) => new(x, 0, w, h, !arched ? Head.Flat : Arch == Head.Pointed ? Arch : Head.Round, Fill.Door) { FrameMaterial = TrimWork, FrameTint = Trim, Frame = 0.16f, Depth = 0.18f, Tint = Leaf };
        public Opening Shop(float x, float w, float h = 1.25f) => new(x, 0.95f, w, h, Head.Flat, Fill.Dark) { FrameMaterial = TrimWork, FrameTint = Trim, Frame = 0.12f, Depth = 0.45f };
        /// <summary>Boards for a gable, or for what is built on to a house of stone or logs.</summary>
        public NorseCoat Boards => Main.Stuff is NorseStuff.Boards or NorseStuff.Painted ? Main : new(NorseStuff.Boards, East ? Times(Carve.Log, 0.9f) : Rgb(0.80f, 0.60f, 0.46f), Look.Post);
        public NorseFrame Frame(Mason m, float x0, float x1, float z0, float z1, Sides blank = Sides.None) => new(m, x0, x1, z0, z1) { Trim = Trim, TrimWork = TrimWork, Blank = blank, Look = Carve, East = East, Crown = Crown };
    }

    private const Sides NorseBothSides = Sides.Left | Sides.Right;

    /// <summary>The way a gable ends above the street: 0 plain, 1 crossed boards, 2 crossed boards cut into beasts, 3 a dragon, 4 a vane.</summary>
    private static void NorseFinial(Mason m, NorseFrame b, NorseHome c, int kind, float verge)
    {
        float hw = b.Width / 2;
        using var _ = m.At((b.X0 + b.X1) / 2, 0, 0);
        if (kind is 1 or 2) NorseHorns(m, b.Blank != Sides.None ? hw - 0.1f : hw, b.Y + 0.05f, b.Ridge - 0.04f, b.Z1 + verge + 0.07f, 0.5f, c.Trim, kind == 2 ? 0.7f : 0);
        else if (kind == 3 && !m.Far) using (m.At(0, b.Ridge - 0.12f, Math.Min(b.Z1 + verge - 0.1f, b.Limit - 1.3f))) NorseDragon(m, 1.0f, c.Trim);
        else if (kind == 4) using (m.At(0, 0, b.Z1 + verge - 0.25f)) NorseVane(m, b.Ridge, 0.7f, c.Look);
    }

    /// <summary>A stretch of wall that was mended with other boards.</summary>
    private static void NorseMend(Mason m, Facade f, float x, float y, float w, float h, uint tint)
    {
        if (!m.Near) return;
        for (int i = 0; i < 3; i++) m.Bar(f, Times(tint, 0.82f + 0.08f * i), x + (i - 1) * w / 3, y + i % 2 * 0.12f, x + (i - 1) * w / 3, y + h - i * 0.07f, w / 3 - 0.012f, 0.07f, false, KitMaterial.Planks, true);
    }

    /// <summary>
    /// A house of the row, its narrow side to the street: some have the gable there and some the eaves. All of its
    /// main features are dealt from the seed.
    /// </summary>
    /// <param name="floors">Storeys below the roof, for sixteen seeds.</param>
    /// <param name="party">Whether it stands between neighbours, wall to wall.</param>
    private static KitMesh NorseRowHouse(string name, int seed, float width, float depth, ReadOnlySpan<int> floors, int salt, bool party, int lod)
    {
        var rng = new Rng(seed * 97 + salt);
        var m = new Mason(name, seed, lod);
        NorseHome c = NorseHome.Of(seed, salt, rng);
        int n = floors[NorseDeal(seed, salt + 1, 16)], top = NorseDeal(seed, salt + 4, 8), front = NorseDeal(seed, salt + 2, 4), out_ = NorseDeal(seed, salt + 3, 4), extra = NorseDeal(seed, salt, 8);
        var flank = (NorseFlank)(party ? 0 : NorseDeal(seed, salt + 6, 3));
        float side = Chance(rng, 0.5f) ? 1 : -1, wing = seed / 2 % 2 == 0 ? 1 : -1, hw = party ? width / 2 - 0.02f : width / 2 - (flank == NorseFlank.None ? 0.45f : 0.95f), hd = depth / 2, ground = Draw(rng, 2.55f, 2.95f), h = Draw(rng, 2.3f, 2.55f), pitch = Draw(rng, 1.15f, 1.6f);
        bool hatches = front == 2, shop = extra % 2 == 0, shutters = front is 0 or 3 && extra % 3 != 1;
        int bays = hw > 2.4f ? 3 : 2;
        using var place = m.At(flank == NorseFlank.None ? 0 : -wing * 0.6f, 0, 0);
        float cell = 2 * hw / bays, wide = Math.Min(shutters ? cell * 0.45f : cell - 0.55f, 1.0f);
        NorseFrame b = c.Frame(m, -hw, hw, -hd + Draw(rng, 0.2f, 0.5f), hd - 0.35f - Draw(rng, 0, 0.3f), party ? NorseBothSides : Sides.None);
        b.Limit = hd + 0.9f;
        Opening pane = c.Pane(wide, Math.Min(Draw(rng, 0.95f, 1.2f), h - 1.28f), shutters), hatch = c.Hatch(0.2f, 1.0f, 1.7f), small = c.Pane(0.7f, 0.8f);
        IEnumerable<Opening> Plain(int s, float w) => s == 2 ? Row(2, w, small with { Y = 1 }).Skip(seed % 2) : Row(party ? 1 : 2, w, small with { Y = 1 });
        // The first floor has a door where the stairs come up.
        int built = flank == NorseFlank.None ? -1 : wing > 0 ? 1 : 3;
        IEnumerable<Opening> Flank(int k, float w) => k > 1 || flank != NorseFlank.Stairs ? Plain(built, w) : [c.Door(wing * (1.1f + (b.Z0 + b.Z1) / 2), 0.85f, 1.85f) with { Y = 0.03f, Fill = Fill.Boards }];
        float door = side * (hw - 0.8f), rest = -side * 0.62f;
        b.Raise(ground, c.Foot, (s, w) => s != 0 ? s == built ? [] : Plain(s, w).Take(1)
            : shop ? [c.Door(door, 1.0f, 2.0f, seed % 3 == 0), c.Shop(rest, 2 * hw - 2.1f)] : bays == 3 ? [c.Door(door, 1.05f, 2.05f, true), pane with { X = -side * hw * 0.08f, Shutters = 0 }, pane with { X = -side * hw * 0.68f, Shutters = 0 }] : [c.Door(door, 1.05f, 2.05f, true), pane with { X = rest, Shutters = 0, W = 1.0f }]);
        if (m.Near && c.Foot.Stuff != NorseStuff.Rubble) NorseFoot(m, b.Side(0), -hw + 0.01f, hw - 0.01f, 0.28f, 0.09f, c.Look.Stone);
        if (shop) NorseCounter(m, rest - hw + 1.05f, rest + hw - 1.05f, 0.93f, b.Z1, c.Look.Post, seed % 5);

        bool gallery = extra == 5 && n > 2 && top is not (3 or 5 or 6);
        for (int k = 1; k < n; k++)
        {
            bool last = k == n - 1;
            float reach = out_ switch { 0 => k == 1 ? 0.35f : 0, 1 => k <= 2 ? 0.22f : 0, 2 => last ? 0.4f : 0, _ => 0 };
            int kind = (front + (gallery && last ? 1 : 0)) % 4, floor = k;
            b.Raise(last ? h * 0.96f : h, c.Main, (s, w) => s == built ? Flank(floor, w) : s != 0 ? Plain(s, w) : gallery && last ? [c.Door(0, 0.9f, 1.85f) with { Y = 0.02f, Fill = Fill.Boards }, small with { X = hw * 0.62f }, small with { X = -hw * 0.62f }] : kind switch
            {
                // Windows in line; hatches one over the other with a light at each side; one broad window; and windows that do not line up.
                2 => bays == 3 ? [hatch, small with { X = hw * 0.66f }, small with { X = -hw * 0.66f }] : [hatch with { X = side * hw * 0.4f }, small with { X = -side * hw * 0.5f }],
                1 => [pane with { W = hw * (floor == 1 ? 1.1f : 0.8f), Shutters = 0, Uprights = 3 }],
                3 => Row(bays, w, pane).Where((_, i) => (i + floor) % bays != 0 || floor == 1),
                _ => Row(bays, w, pane)
            }, reach);
        }
        if (gallery)
        {
            NorseGallery(m, b.Side(0), 0.006f - hw, hw - 0.006f, b.Y - h * 0.96f, 0.62f, b.Y + 0.35f, b.Y - h * 0.96f, bays, seed % 3 == 0 ? NorseRail.Crosses : seed % 3 == 1 ? NorseRail.Carved : NorseRail.Bars, c.Look.Post, c.Trim, 3, c.TrimWork);
        }
        bool along = top is 3 or 6;
        float verge = gallery ? 0.75f : 0.4f, rise = along ? b.Deep / 2 * Draw(rng, 0.62f, 0.8f) : hw * pitch, clip = top switch { 2 => 0.42f, 5 => 1, _ => 0 }, eave = party ? 0.014f : 0.34f;
        Opening high = hatches || top == 1 ? c.Hatch(0.25f, 0.95f, 1.45f) : top == 4 ? c.Round(0.8f, 1.3f) with { Y = 0.35f } : small with { Y = 0.5f, W = 0.85f, H = 0.95f };
        float peak = b.Cover(along, rise, c.Roof, c.Main, s => s == 0 && !along ? [high] : s == 2 || along ? [small with { Y = 0.6f }] : [], clip, top == 5 ? 1 : 0, along ? 0.4f : eave, along && party ? 0.014f : verge, 0, clip > 0 || along ? 0 : Draw(rng, 0.03f, 0.16f));
        if (along)
        {
            NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
            if (top == 3) b.Dormer(0, 0, Math.Min(2.9f, 1.5f * hw), 1.3f, 1.5f, c.Main, little, [c.Hatch(0.1f, 1.0f, 1.6f)], false, 0.35f);
            else foreach (float x in bays == 3 ? (ReadOnlySpan<float>)[-hw * 0.5f, hw * 0.5f] : (ReadOnlySpan<float>)[0]) b.Dormer(x, 0.6f, 1.35f, 1.05f, 0.7f, c.Main, little, [small with { Y = 0.22f }], seed % 2 == 0);
            if (top == 3) NorseHoist(m, b.Y + 2.19f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Roof.Tint, false);
        }
        else if (clip == 0)
        {
            NorseFinial(m, b, c, (extra + seed / 4) % 5, verge);
            if (high.Fill == Fill.Boards) NorseHoist(m, b.Y + Math.Min(rise * 0.64f, 2.3f) + 0.075f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, extra % 2 == 1);
        }
        float stack = b.Z0 + b.Deep * Draw(rng, 0.25f, 0.45f);
        if (seed % 3 == 1 && !along && clip < 1) NorseLouvre(m, peak - 0.05f, stack, 0.7f, c.Look);
        else b.Stack(-side * hw * 0.5f, stack, 0.5f + 0.4f * (seed % 2), 0.72f, seed % 4 == 0 ? KitMaterial.Brick : KitMaterial.Rubble, seed % 4 == 0 ? White : c.Look.Stone);

        // What stands before the door is the household's own.
        float sill = hd - 0.35f;
        if (shop) NorseSign(m, side * (hw - 1.62f), ground - 0.05f, hd - 0.4f, 0.95f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Leaf == White ? c.Look.Trim : c.Leaf);
        if (extra == 2) NorseAwning(m, rest - hw + 1.0f, rest + hw - 1.0f, 2.45f, sill - 0.2f, 0.85f, Rgb(0.95f, 0.88f, 0.74f), seed % 2 == 0 ? Rgb(0.74f, 0.26f, 0.2f) : 0, c.Look.Post);
        if (extra is 1 or 4) NorseCask(m, -side * (hw - 0.45f), 0, hd + 0.2f, 0.29f, 0.8f, c.Look.Post);
        if (extra == 3) NorseBench(m, rest - 0.7f, rest + 0.7f, sill + 0.25f, c.Look.Post);
        if (extra is 6 or 7) NorseMend(m, b.Side(0, ground + (n > 2 ? h : 0)), -side * hw * 0.02f, 0.25f, 0.5f, 1.7f, Rgb(0.95f, 0.86f, 0.74f));
        NorseBesides(m, c, b, flank, wing, ground, n > 2);
        m.Anchor("torch", new(door - side * 0.75f, 2.1f, hd - 0.2f), Vector3.UnitZ);
        m.Mesh.Footprint = new(width / 2, depth / 2);
        return m.Mesh;
    }

    private static KitMesh NorseNarrowHouse(int seed, int lod) => NorseRowHouse("norse narrow house", seed, 4.4f, 11, [3, 4, 4, 5, 3, 4, 3, 5, 4, 4, 3, 5, 4, 3, 4, 4], 0, true, lod);

    private static KitMesh NorseTownHouse(int seed, int lod) => NorseRowHouse("norse town house", seed, 6.5f, 10, [2, 3, 2, 3, 3, 2, 4, 2, 3, 3, 2, 3, 2, 4, 3, 2], 10, false, lod);
    private static KitMesh NorseTerracedHouse(int seed, int lod) => NorseRowHouse("norse terraced house", seed, 5.5f, 10, [2, 3, 3, 2, 3, 4, 2, 3, 3, 2, 3, 3, 4, 2, 3, 3], 5, true, lod);

    /// <summary>The underside of what stands out over a street or a passage.</summary>
    private static void NorseSoffit(Mason m, float x0, float x1, float z0, float z1, float y, uint post)
    {
        y -= 0.004f;
        m.Quad(KitMaterial.Planks, Times(post, 0.7f), new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1), Vector3.UnitZ);
        if (!m.Near) return;
        int n = Math.Max(2, (int)((x1 - x0) / 0.85f));
        for (int i = 0; i < n; i++)
        {
            float x = x0 + 0.13f + (x1 - x0 - 0.26f) * i / (n - 1);
            m.Box(KitMaterial.Timber, post, new(x - 0.08f, y - 0.18f, z0), new(x + 0.08f, y - 0.002f, z1 - 0.03f), Sides.Top | Sides.Back, Vector3.UnitZ);
        }
    }

    /// <summary>
    /// A broad house, eaves to the street: a double house under two gables, often of two owners; one long roof with
    /// dormers; one with a hoist gable in its middle; one with a gallery under its eaves.
    /// </summary>
    private static KitMesh NorseWideHouse(int seed, int lod)
    {
        const int salt = 2;
        var rng = new Rng(seed * 131 + 7);
        var m = new Mason("norse wide house", seed, lod);
        NorseHome c = NorseHome.Of(seed, salt, rng);
        int kind = seed % 4, n = NorseDeal(seed, 7, 2) + 2;
        float hw = 5.48f, hd = 5, side = Chance(rng, 0.5f) ? 1 : -1, ground = Draw(rng, 2.7f, 3.0f), h = Draw(rng, 2.35f, 2.55f), z0 = -4.75f, z1 = 4.55f;
        bool shutters = seed % 3 != 1, passage = NorseDeal(seed, 3, 4) != 1;
        if (kind == 0)
        {
            NorseHome other = seed % 8 == 0 ? NorseHome.Of(seed + 21, salt + 3, rng) : c with { Main = c.Main with { Tint = Times(c.Main.Tint, 0.9f) } };
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                NorseHome d = s == side ? c : other;
                int floors = s == side ? n : 5 - n;
                float a = s < 0 ? -hw : 0.01f, b1 = s < 0 ? -0.01f : hw, mid = (a + b1) / 2, half = (b1 - a) / 2;
                NorseFrame b = d.Frame(m, a, b1, z0, z1 - (s == side ? 0 : 0.25f), NorseBothSides);
                b.Limit = hd + 0.9f;
                Opening pane = d.Pane(0.85f, 1.05f, shutters && s == side), hatch = d.Hatch(0.2f, 1.05f, 1.75f);
                bool gate = passage && s == side;
                b.Raise(ground, c.Foot, (q, w) => q == 2 ? [pane with { Shutters = 0 }] : q != 0 ? [] : gate ? [new Opening(0.4f * s, 0, 2.4f, 2.35f, m.Far ? Head.Flat : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = d.TrimWork, FrameTint = d.Trim, Frame = 0.2f, Depth = 1.8f, Landmark = true }]
                    : [d.Door(-s * 1.7f, 1.05f, 2.05f, true), d.Shop(s * 0.55f, 2.2f)]);
                if (gate) { NorseGateway(m, mid + 0.4f * s, b.Z1, 2.4f, 2.35f, 1.8f, d.Leaf); m.Anchor("door", new(mid + 0.4f * s, 0, b.Z1 - 1.7f), Vector3.UnitZ); }
                else NorseCounter(m, mid + s * 0.55f - 1.05f, mid + s * 0.55f + 1.05f, 0.93f, b.Z1, c.Look.Post, seed % 5);
                for (int k = 1; k < floors; k++) b.Raise(h, d.Main, (q, w) => q == 1 || q == 3 ? [pane with { Shutters = 0, W = 0.6f }] : q == 2 ? Row(2, w, pane with { Shutters = 0 }) : s == side ? [hatch, pane with { X = -1.75f }, pane with { X = 1.75f }] : Row(3, w, pane), k == 1 ? 0.32f : 0);
                float rise = half * Draw(rng, 1.15f, 1.5f), verge = 0.38f;
                b.Cover(false, rise, d.Roof, d.Main, q => q == 0 ? [s == side ? d.Hatch(0.3f, 1.0f, 1.5f) : pane with { Y = 0.7f, Shutters = 0 }] : [pane with { Y = 0.6f, Shutters = 0 }], 0, -1, 0.014f, verge, 0, 0.1f);
                NorseFinial(m, b, d, s == side ? 1 + seed / 4 % 3 : 1, verge);
                if (s == side) using (m.At(mid, 0, 0)) NorseHoist(m, b.Y + rise * 0.62f, b.Z1, b.Limit - b.Z1, d.Look.Post, d.Look.Shingle, seed % 8 < 4);
                b.Stack(mid + s * half * 0.45f, z0 + 3.2f, 0.6f, 0.8f, KitMaterial.Rubble, c.Look.Stone);
            }
        }
        else
        {
            NorseFrame b = c.Frame(m, -hw, hw, z0, kind == 3 ? 4.2f : z1, NorseBothSides);
            b.Limit = hd + 0.9f;
            Opening pane = c.Pane(0.95f, 1.1f, shutters);
            float gate = side * (hw - 2.0f), door = passage ? -side * hw * 0.12f : side * (hw - 1.1f), shop = -side * (hw - 1.75f);
            b.Raise(ground, c.Foot, (s, w) => s == 2 ? Row(3, w, pane with { Shutters = 0 }) : s != 0 ? [] :
                [c.Door(door, 1.1f, 2.05f, true), c.Shop(shop, 2.1f), .. passage ? [new Opening(gate, 0, 2.5f, 2.45f, m.Far ? Head.Flat : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.2f, Depth = 1.8f, Landmark = true }] : (IEnumerable<Opening>)[pane with { X = 0, Shutters = 0 }, c.Door(shop + side * 2.0f, 1.0f, 2.0f)]]);
            if (passage) { NorseGateway(m, gate, b.Z1, 2.5f, 2.45f, 1.8f, c.Leaf); m.Anchor("door", new(gate, 0, b.Z1 - 1.7f), Vector3.UnitZ); }
            NorseCounter(m, shop - 1.0f, shop + 1.0f, 0.93f, b.Z1, c.Look.Post, (seed + 2) % 5);
            int bays = kind == 2 ? 5 : 4;
            float rise = b.Deep / 2 * Draw(rng, 0.72f, 0.98f), loft = kind == 3 ? h + 0.55f : h;
            for (int k = 1; k < n; k++)
            {
                bool gallery = kind == 3 && k == n - 1;
                int floor = k;
                b.Raise(gallery ? loft : h, c.Main, (s, w) => s == 2 ? Row(3, w, pane with { Shutters = 0 }) : s != 0 ? [pane with { Shutters = 0, W = 0.6f }] : gallery ? [c.Door(0, 1.0f, 1.9f) with { Y = 0.02f, Fill = Fill.Boards }, .. Row(4, w, pane with { Shutters = 0 }).Where((_, i) => i is 0 or 3)]
                    : Row(bays, w, pane).Select((o, i) => kind == 2 && i == 2 ? c.Hatch(0.2f, 1.1f, 1.75f) : (i + seed) % bays == 1 && seed % 5 == 2 ? o with { W = 0.6f, Shutters = 0 } : o), k == 1 && kind != 3 ? 0.35f : 0);
            }
            if (kind == 3) NorseGallery(m, b.Side(0), 0.01f - hw, hw - 0.01f, ground + (n - 2) * h, 0.95f, b.Y - 0.86f * rise / (b.Deep / 2) + 0.06f, 0, 4, (NorseRail)(1 + seed / 4 % 3), c.Look.Post, c.Trim, 3, c.TrimWork);
            b.Cover(true, rise, c.Roof, c.Main, s => [c.Pane(0.7f, 0.9f) with { Y = 0.8f }], seed / 4 % 4 == 1 ? 0.4f : 0, -1, kind == 3 ? 1.15f : 0.45f, 0.014f, kind == 3 ? 0.2f : 0, 0);
            NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
            if (kind == 2)
            {
                b.Dormer(0, 0, 3.3f, 1.5f, 2.0f, c.Main, little, [c.Hatch(0.15f, 1.1f, 1.8f)], false, 0.4f);
                NorseHoist(m, b.Y + 2.5f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, seed % 8 == 2);
            }
            else for (int i = 0; i < 3 - seed / 4 % 2; i++) b.Dormer((i - (seed / 4 % 2 == 0 ? 1 : 0.5f)) * 3.3f, 0.7f, 1.4f, 1.05f, 0.75f, c.Main, little, [c.Pane(0.75f, 0.8f) with { Y = 0.2f }], seed / 4 % 4 == 2);
            b.Stack(-side * hw * 0.55f, b.Z0 + 3.4f, 0.6f, 0.95f, KitMaterial.Rubble, c.Look.Stone);
            b.Stack(side * hw * 0.62f, b.Z0 + 3.8f, 0.4f, 0.75f, KitMaterial.Rubble, c.Look.Stone);
            NorseSign(m, shop + side * 1.3f, ground - 0.1f, z1 - 0.05f, 0.95f, (NorseEmblem)(seed * 7 % 12), c.Trim, c.Look.Trim);
            if (seed % 3 == 0) NorseBench(m, -0.75f, 0.75f, z1 + 0.3f, c.Look.Post);
            else NorseCask(m, door + side * 1.0f, 0, z1 + 0.35f, 0.32f, 0.85f, c.Look.Post);
        }
        m.Anchor("torch", new(0, 2.3f, z1 + 0.1f), Vector3.UnitZ);
        m.Mesh.Footprint = new(5.5f, 5);
        return m.Mesh;
    }

    /// <summary>
    /// A house where two streets meet, with something to show to both: a turret on the corner, a gable each way, a corner cut
    /// back behind a carved post, or bays under a hipped roof.
    /// </summary>
    private static KitMesh NorseCornerHouse(int seed, int lod)
    {
        const int salt = 4;
        var rng = new Rng(seed * 151 + 11);
        var m = new Mason("norse corner house", seed, lod);
        NorseHome c = NorseHome.Of(seed, salt, rng);
        int kind = seed % 4, n = 2 + NorseDeal(seed, 7, 2) + (kind == 3 ? 1 : 0);
        float side = (seed / 4 & 1) == 0 ? 1 : -1, hw = 3.78f, hd = 4.2f, ground = Draw(rng, 2.8f, 3.1f), h = Draw(rng, 2.4f, 2.6f), z0 = -3.8f, z1 = 3.75f;
        int open = side > 0 ? 1 : 3;
        // Along the side the wall's x runs the other way on the right than on the left.
        float Fore(float z) => side > 0 ? -(z - (z0 + z1) / 2) : z - (z0 + z1) / 2;
        NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
        b.Limit = hd + 0.9f;
        bool shutters = seed % 3 == 0;
        Opening pane = c.Pane(0.95f, 1.15f, shutters), hatch = c.Hatch(0.2f, 1.0f, 1.75f);
        IEnumerable<Opening> Below(int s, float w) => s == 0 ? [c.Shop(side * 2.0f, 2.2f), c.Door(-side * 0.7f, 1.05f, 2.05f, true), pane with { X = -side * 2.6f, Shutters = 0 }]
            : s == open ? [c.Shop(Fore(z1 - 1.7f), 2.2f), pane with { X = Fore(z0 + 2.4f), Shutters = 0 }] : s == 2 ? Row(2, w, pane with { Shutters = 0 }) : [pane with { Shutters = 0 }];
        if (kind == 2)
        {
            // Below, the corner is left out, and a post carries it.
            const float cut = 2.3f;
            var back = c.Frame(m, -hw, hw, z0, z1 - cut);
            back.Raise(ground, c.Foot, (s, w) => s == 0 ? [] : s == open ? [pane with { Shutters = 0 }] : s == 2 ? Row(2, w, pane with { Shutters = 0 }) : [pane with { Shutters = 0 }]);
            back.Close();
            var front = c.Frame(m, side > 0 ? 0.006f - hw : -hw + cut, side > 0 ? hw - cut : hw - 0.006f, z1 - cut, z1);
            front.Skip = Sides.Back;
            front.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(-side * 0.6f, 2.4f)] : s == open ? [c.Door(0, 1.05f, 2.05f, true)] : []);
            front.Close();
            NorseSoffit(m, side > 0 ? hw - cut : -hw, side > 0 ? hw : -hw + cut, z1 - cut, z1, ground, c.Look.Post);
            NorsePillar(m, side * (hw - 0.24f), z1 - 0.24f, 0, ground, 0.34f, c.TrimWork, c.Trim, true, c.Look.Post, side > 0 ? 1 : 2);
            b.Y = ground;
        }
        else
        {
            b.Raise(ground, c.Foot, Below);
            NorseCounter(m, side * 2.0f - 1.05f, side * 2.0f + 1.05f, 0.93f, z1, c.Look.Post, seed % 5);
        }
        for (int k = 1; k < n + (kind == 3 ? 0 : seed / 8 % 2); k++)
        {
            int floor = k;
            b.Raise(h, c.Main, (s, w) => s == 0 ? Row(3, w * (kind == 0 ? 0.86f : 1), pane with { X = 0 }).Where((_, i) => kind != 0 || i != (side > 0 ? 2 : 0)) : s == 2 ? Row(2, w, pane with { Shutters = 0 })
                : s == open ? Row(3, w, kind == 1 && floor % 2 == 1 ? hatch : pane).Select((o, i) => i == 1 ? o : pane with { X = o.X }).Where((_, i) => kind != 0 || i != (side > 0 ? 0 : 2)) : [pane with { Shutters = 0 }], k == 1 && kind is 1 or 2 ? 0.25f : 0);
        }
        float rise, tall;
        if (kind == 0)
        {
            rise = hw * Draw(rng, 1.0f, 1.25f);
            tall = b.Cover(false, rise, c.Roof, c.Main, s => s == 0 ? [c.Round(0.9f, 1.4f) with { Y = 0.4f }] : [pane with { Shutters = 0, Y = 0.5f }], seed / 4 % 4 > 1 ? 0.35f : 0, -1, 0.35f, 0.4f, 0, 0);
            // The turret hangs on the corner from the first floor up and looks over the eaves.
            float t = 1.05f, x = side * (hw - 0.75f), z = z1 - 0.45f;
            var tower = c.Frame(m, x - t, x + t, z - t, z + t);
            tower.Y = ground - 0.15f;
            m.Taper(KitMaterial.Planks, c.Look.Post, x, ground - 1.0f, z, 0.5f, 0.5f, 2 * t, 2 * t, 0.85f, false, true);
            Opening light = c.Round(0.62f, 1.25f);
            for (int k = 1; k < n + seed / 8 % 2; k++) tower.Raise(h + (k == 1 ? 0.15f : 0), c.Main, (s, w) => s == 0 || s == open ? [light] : []);
            tower.Raise(2.2f, c.Main, (s, w) => [light with { Y = 0.7f, H = 1.05f }]);
            tower.Cover(false, Draw(rng, 2.8f, 4.2f), c.Roof with { Thick = 0.1f }, c.Main, null, 1, 1, 0.28f);
            using (m.At(x, 0, z)) if (seed % 8 < 4) NorseVane(m, tower.Ridge, 0.9f, c.Look); else using (m.At(0, tower.Ridge - 0.25f, 0)) NorseDragon(m, 1.1f, c.Trim);
        }
        else if (kind == 1)
        {
            rise = hw * Draw(rng, 1.1f, 1.35f);
            tall = b.Cover(false, rise, c.Roof, c.Main, s => s == 0 ? [hatch with { Y = 0.3f }] : [pane with { Shutters = 0, Y = 0.6f }]);
            var wing = c.Frame(m, side > 0 ? 0 : -hw, side > 0 ? hw : 0, z1 - 5.4f, z1 - 0.35f);
            wing.Y = b.Y; wing.Skip = side > 0 ? Sides.Left : Sides.Right;
            wing.Cover(true, rise * 0.72f, c.Roof, c.Main, s => [c.Round(0.8f, 1.2f) with { Y = 0.45f }]);
            NorseFinial(m, b, c, 1 + seed / 4 % 3, 0.4f);
            NorseHoist(m, b.Y + rise * 0.6f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, true);
        }
        else
        {
            rise = Draw(rng, 3.6f, 4.8f);
            tall = b.Cover(false, rise, c.Roof, c.Main, s => [pane with { Shutters = 0, Y = 0.35f, H = 0.8f }], kind == 3 ? 1 : 0.45f, -1, 0.35f, 0.35f);
            if (kind == 3)
            {
                // A bay on each street, one above the shop and one above the door.
                foreach (int s in (ReadOnlySpan<int>)[0, open])
                {
                    Facade f = b.Side(s);
                    NorseBay(m, new Facade(f.At(s == 0 ? side * 1.9f : Fore(z1 - 1.8f), 0), f.Right), ground + 0.3f, 1.9f, s == 0 ? 0.75f : 0.36f, (n - 2) * h - 0.35f, n - 2, c);
                }
                NorseLouvre(m, tall - 0.05f, 0, 1.05f, c.Look);
            }
        }
        b.Stack(-side * hw * 0.55f, z0 + 2.2f, kind == 3 ? 0.2f : 0.6f, 0.85f, KitMaterial.Rubble, c.Look.Stone);
        NorseSign(m, side * 0.25f, ground - 0.1f, z1 + (kind == 1 ? 0.2f : 0), 0.95f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Look.Trim);
        NorseCask(m, -side * (hw - 0.4f), 0, z1 + 0.4f, 0.3f, 0.8f, c.Look.Post);
        m.Anchor("torch", new(-side * 1.6f, 2.3f, z1 + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.2f, 4.2f);
        return m.Mesh;
    }

    /// <summary>A boxed bay of windows hung on a wall, over one or more floors, with a little roof.</summary>
    /// <param name="f">A wall whose x = 0 is the middle of the bay.</param>
    private static void NorseBay(Mason m, Facade f, float y, float w, float deep, float h, int floors, NorseHome c, bool slight = false)
    {
        float hw = w / 2;
        var face = new Facade(f.At(0, y, deep), f.Right);
        var glass = Enumerable.Range(0, floors).Select(k => new Opening(0, h * (k + 0.34f) / floors, w - 0.4f, Math.Min(1.15f, h / floors * 0.5f)) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.09f, Depth = 0.08f, Uprights = 2, Levels = 1 }).ToList();
        NorseCoat wall = c.East && c.Main.Stuff != NorseStuff.Round ? new(NorseStuff.Plaster, c.Main.Stuff == NorseStuff.Plaster ? Times(c.Main.Tint, 0.92f) : Rgb(0.98f, 0.94f, 0.84f), c.Look.Post) : c.Boards;
        // On a narrow house one does not see it from a hill.
        if (m.Far && slight) { m.Wall(face, NorseNothing, glass, wall.Material, wall.Tint, false); return; }
        NorseSurround(m, face, glass, true);
        m.Wall(face, w, h, glass, wall.Material, m.Far ? wall.Afar : wall.Tint);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            NorseSkin(m, wall.Material, wall.Tint, f.Right * s, [f.At(s * hw, y, 0), f.At(s * hw, y, deep), f.At(s * hw, y + h, deep), f.At(s * hw, y + h, 0)]);
        float rise = 0.75f + deep * 0.4f, over = m.Far ? 0 : 0.14f;
        // Three slopes falling from the wall, and three boards below that draw in to a point.
        Vector3 a = f.At(-hw - over, y + h, 0), b = f.At(-hw - over, y + h, deep + over), d = f.At(hw + over, y + h, deep + over), e = f.At(hw + over, y + h, 0), p = f.At(-hw * 0.35f, y + h + rise, 0), q = f.At(hw * 0.35f, y + h + rise, 0);
        KitMaterial roof = c.Roof.Soft ? KitMaterial.Slate : c.Roof.Material;
        uint tint = c.Roof.Soft ? c.Look.Shingle : c.Roof.Tint;
        NorseSkin(m, roof, tint, f.Out + Vector3.UnitY, [b, d, q, p]);
        NorseSkin(m, roof, tint, Vector3.UnitY - f.Right, [a, b, p]);
        NorseSkin(m, roof, tint, Vector3.UnitY + f.Right, [d, e, q]);
        if (!m.Far) NorseSkin(m, KitMaterial.Planks, c.Look.Post, -Vector3.UnitY, [a, b, d, e]);
        Vector3 low = f.At(0, y - 0.8f, 0);
        NorseSkin(m, KitMaterial.Planks, c.Look.Post, f.Out * 0.7f - Vector3.UnitY, [f.At(-hw, y, deep), f.At(hw, y, deep), low]);
        NorseSkin(m, KitMaterial.Planks, c.Look.Post, -f.Right - Vector3.UnitY * 0.5f, [f.At(-hw, y, 0), f.At(-hw, y, deep), low]);
        NorseSkin(m, KitMaterial.Planks, c.Look.Post, f.Right - Vector3.UnitY * 0.5f, [f.At(hw, y, deep), f.At(hw, y, 0), low]);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            if (m.Middle) NorseStrip(m, face, c.TrimWork, c.Trim, s * (hw - 0.09f) - 0.07f, s * (hw - 0.09f) + 0.07f, 0, h, 0.01f);
            else m.Bar(face, c.Trim, s * (hw - 0.07f), 0, s * (hw - 0.07f), h, 0.14f, 0.03f, false, c.TrimWork);
    }

    /// <summary>
    /// The tower of an old family: undressed stone with a timber loft hung round its top; stone under a steep gable; logs on
    /// logs, each stage narrower; or two floors of stone below and boards above.
    /// </summary>
    private static KitMesh NorseTowerHouse(int seed, int lod)
    {
        const int salt = 6;
        var rng = new Rng(seed * 173 + 13);
        var m = new Mason("norse tower house", seed, lod);
        NorseHome c = NorseHome.Of(seed, salt, rng);
        int kind = seed % 4, n = 4 + NorseDeal(seed, 7, 3);
        float side = Chance(rng, 0.5f) ? 1 : -1, hw = kind == 0 ? 3.2f : 3.42f, z1 = 3.6f, z0 = -3.7f, h = Draw(rng, 2.7f, 2.95f), base_ = Draw(rng, 3.1f, 3.5f);
        NorseCoat stone = new(NorseStuff.Rubble, c.Look.Stone, c.Look.Post), boards = c.Boards, logs = new(NorseStuff.Logs, Rgb(0.92f, 0.76f, 0.62f), c.Look.Post);
        Opening slit = NorseSlit(0, 0.9f, 0.5f, 1.05f, c.Look), pair = slit with { W = 0.75f, H = 1.35f }, pane = c.Pane(0.8f, 1.05f), light = c.Round(0.7f, 1.2f);
        NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
        b.Limit = 5.1f;
        if (kind == 0) { b.X0 += 0.05f; b.Z0 += 0.4f; b.Z1 -= 0.1f; }
        bool high = seed / 4 % 2 == 0;
        // Those who can afford a tower go in on the first floor.
        Opening gate = new(high ? side * 1.2f : 0, high ? base_ : 0, 1.15f, 2.1f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Look.Dressed, Frame = 0.24f, Depth = 0.4f, Tint = c.Leaf, Landmark = true };
        bool timber = kind == 2;
        NorseCoat low = timber ? logs : stone;
        int solid = kind switch { 0 => n - 1, 1 => n, _ => 2 };
        b.Raise(base_, stone, (s, w) => s == 0 ? high ? [slit with { X = -side * 1.4f }] : [gate, slit with { X = side * 2.1f, Y = 1.2f }] : [slit with { Y = 1.4f }]);
        for (int k = 1; k < solid; k++)
        {
            int floor = k;
            b.Raise(h, low, (s, w) => s == 0 && floor == 1 && high ? [gate with { Y = 0 }, slit with { X = -side * 1.2f }] : s == 0 ? floor % 2 == 0 ? Row(2, w * 0.86f, timber ? light : pair) : [(timber ? light : pair) with { X = side * 0.5f }] : (s + floor) % 2 == 0 ? [(timber ? light : slit) with { X = (floor - 2) * 0.7f }] : []);
        }
        if (m.Near && kind < 2) for (int s = 0; s < 4; s++) foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            for (int i = 0; i < (int)((b.Y - 0.3f) / 0.9f); i++)
            {
                // Dressed stones at the corners, long and short by turns.
                float w = s % 2 == 0 ? b.Width : b.Deep, long_ = (i + s) % 2 == 0 ? 0.62f : 0.34f, x = t * (w / 2 - long_ / 2 - 0.05f);
                Facade f = b.Side(s);
                m.Quad(KitMaterial.Ashlar, c.Look.Dressed, f.At(x - long_ / 2, i * 0.9f + 0.02f, 0.004f), f.At(x + long_ / 2, i * 0.9f + 0.02f, 0.004f), f.At(x + long_ / 2, i * 0.9f + 0.47f, 0.004f), f.At(x - long_ / 2, i * 0.9f + 0.47f, 0.004f));
            }
        if (high) NorseStairs(m, side * 1.2f - side * 4.2f, 0, side * 1.2f - side * 0.75f, base_, b.Z1 + (kind == 2 ? 0.08f : -0.02f), b.Z1 + 0.86f, kind == 2 ? c.Look.Post : c.Look.Stone, c.Look.Post, kind == 2 ? KitMaterial.Planks : KitMaterial.Rubble);
        if (high && !m.Far) m.Box(kind == 2 ? KitMaterial.Planks : KitMaterial.Rubble, kind == 2 ? c.Look.Post : c.Look.Stone, new(Math.Min(side * 0.45f, side * 2.0f), kind == 2 ? base_ - 0.3f : 0, b.Z1), new(Math.Max(side * 0.45f, side * 2.0f), base_ + 0.015f, b.Z1 + 0.86f), Sides.Back | (kind == 2 ? Sides.None : Sides.Bottom));
        float ridge;
        if (kind == 0)
        {
            // The loft hangs out on every side, with shutters to look down from.
            b.Reach(0.5f, 0.5f, c.Look.Post, 0.3f);
            b.Raise(2.5f, boards, (s, w) => Row(s == 0 ? 3 : 2, w * 0.9f, c.Hatch(0.95f, 0.8f, 0.95f) with { Fill = Fill.Glass, Tint = White }));
            ridge = b.Cover(false, Draw(rng, 4.2f, 6), c.Roof, boards, null, 1, 1, m.Far ? 0.02f : 0.08f);
            using (m.At(0, 0, (b.Z0 + b.Z1) / 2)) NorseVane(m, ridge - 0.1f, 1.1f, c.Look);
        }
        else if (kind == 1)
        {
            ridge = b.Cover(false, hw * Draw(rng, 1.35f, 1.7f), c.Roof, seed / 4 % 2 == 0 ? stone : boards, s => [pair with { Y = 0.7f }], 0, -1, 0.3f, 0.35f);
            NorseFinial(m, b, c, seed / 4 % 2 == 0 ? 3 : 2, 0.35f);
        }
        else if (kind == 2)
        {
            // Stage on stage, a gallery round the last.
            for (int k = 2; k < n; k++)
            {
                bool last = k == n - 1, clad = last || k > 2;
                if (last || k == 3) b.Reach(last ? 0.3f : 0.12f, last ? 0.4f : 0.15f, c.Look.Post);
                b.Raise(last ? 2.4f : h, clad ? boards : logs, (s, w) => last ? Row(s == 0 ? 3 : s == 2 ? 1 : 2, w * 0.92f, light with { Y = 0.6f }) : s == 0 ? Row(2, w * 0.8f, light) : s == 2 ? [] : [pane]);
            }
            ridge = b.Cover(false, Draw(rng, 3.4f, 4.6f), c.Roof, boards, s => [light with { Y = 0.3f, H = 0.9f }], 0.55f, -1, 0.05f, 0.35f);
            NorseLouvre(m, ridge - 0.05f, 0, 0.9f, c.Look);
        }
        else
        {
            for (int k = 2; k < n; k++) b.Raise(2.5f, boards, (s, w) => s == 0 ? Row(3, w * 0.94f, pane) : Row(2, w, pane with { W = 0.65f }), k == 2 ? 0.4f : 0);
            ridge = b.Cover(false, hw * Draw(rng, 1.2f, 1.5f), c.Roof, boards, s => [c.Hatch(0.3f, 1.0f, 1.5f)], seed / 4 % 2 == 0 ? 0 : 0.35f, 0, 0.3f, 0.4f);
            if (seed / 4 % 2 == 0) NorseFinial(m, b, c, 1 + seed / 8, 0.4f);
            NorseHoist(m, b.Y + 2.05f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, false);
        }
        b.Stack(-side * hw * 0.5f, z0 + 2.0f, kind is 0 or 2 ? -1.2f : 0.6f, 0.85f, KitMaterial.Rubble, c.Look.Stone);
        m.Anchor("torch", new(gate.X + 1.05f, gate.Y + 2.1f, z1 + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(3.8f, 4.2f);
        return m.Mesh;
    }

    /// <summary>The wall of arches that carries a house over a covered walk between two depths, open at both ends of the walk.</summary>
    private static void NorseArches(Mason m, float hw, float z0, float z1, float h, int bays, KitMaterial wall, uint wash, Head head, KitMaterial frame, uint frameTint)
    {
        const float thick = 0.45f;
        Opening arch = new(0, 0, 2 * hw / bays - 0.8f, h - 0.65f, head, Fill.Open) { FrameMaterial = frame, FrameTint = frameTint, Frame = m.Middle ? 0 : 0.2f, Depth = thick };
        var f = new Facade(new(0, 0, z1), Vector3.UnitX);
        m.Wall(f, 2 * hw, h, m.Far ? [new Opening(0, 0, 6.6f, 2.3f, Head.Flat, Fill.Dark) { Landmark = true }] : Row(bays, 2 * hw, arch), wall, wash, false);
        if (m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -hw, hw, z0, z1), z1 - z0, h, [], wall, wash, false);
            return;
        }
        m.Wall(new Facade(new(0, 0, z1 - thick), -Vector3.UnitX), 2 * hw, h, Row(bays, 2 * hw, arch with { Frame = 0, Depth = 0 }), wall, Times(wash, 0.8f), false);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Box(wall, wash, new(s > 0 ? hw - 0.35f : -hw + 0.004f, h - 0.55f, z0), new(s > 0 ? hw - 0.004f : -hw + 0.35f, h, z1 - thick), Sides.Front | Sides.Back | Sides.Top);
            m.Wall(Facade.Around(s > 0 ? 1 : 3, -hw, hw, z1 - thick, z1), thick, h, [], wall, wash, false);
        }
    }

    /// <summary>
    /// A house whose upper floors reach out over a walk along the street, on squared posts, on carved ones, on pillars of
    /// stone, or on arches; the shops are at the back of it.
    /// </summary>
    private static KitMesh NorseArcadeHouse(int seed, int lod)
    {
        const int salt = 8;
        var rng = new Rng(seed * 191 + 17);
        var m = new Mason("norse arcade house", seed, lod);
        NorseHome c = NorseHome.Of(seed, salt, rng);
        int walk = seed % 4, top = NorseDeal(seed, 3, 4), n = 2 + NorseDeal(seed, 6, 2), bays = 3;
        const float hw = 3.98f, z0 = -5.6f, z1 = 5.55f, deep = 2.5f;
        float side = Chance(rng, 0.5f) ? 1 : -1, ground = Draw(rng, 3.0f, 3.3f), h = Draw(rng, 2.45f, 2.65f);
        bool shutters = seed % 3 != 2;
        Opening pane = c.Pane(0.95f, 1.15f, shutters);
        NorseFrame shop = c.Frame(m, -hw, hw, z0, z1 - deep, NorseBothSides);
        shop.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(side * 2.0f, 2.6f, 1.4f), c.Door(-side * 0.35f, 1.1f, 2.1f, true), c.Shop(-side * 2.55f, 1.9f, 1.4f)] : s == 2 ? Row(2, w, pane with { Shutters = 0 }) : []);
        shop.Close();
        NorseCounter(m, side * 2.0f - 1.25f, side * 2.0f + 1.25f, 0.93f, shop.Z1, c.Look.Post, seed % 5);
        NorseCounter(m, -side * 2.55f - 0.9f, -side * 2.55f + 0.9f, 0.93f, shop.Z1, c.Look.Post, (seed + 2) % 5);
        NorseSoffit(m, -hw, hw, z1 - deep - 0.02f, z1, ground + 0.004f, c.Look.Post);
        if (walk == 3)
        {
            bool rough = seed % 8 < 4;
            NorseArches(m, hw, z1 - deep, z1, ground, bays, rough ? KitMaterial.Rubble : KitMaterial.Plaster, rough ? c.Look.Stone : Rgb(0.98f, 0.95f, 0.88f), Head.Round, KitMaterial.Ashlar, c.Look.Dressed);
        }
        else
        {
            for (int i = 0; i <= bays; i++)
            {
                float x = Math.Clamp(-hw + 2 * hw * i / bays, -hw + 0.3f, hw - 0.3f);
                int arms = (i > 0 ? 1 : 0) | (i < bays ? 2 : 0);
                if (walk == 2) NorsePillar(m, x, z1 - 0.32f, 0, ground - 0.22f, 0.52f, seed % 8 < 4 ? KitMaterial.Rubble : KitMaterial.Ashlar, c.Look.Stone, false, 0, 0);
                else NorsePillar(m, x, z1 - 0.26f, 0, ground - 0.22f, 0.34f, walk == 1 ? c.TrimWork : KitMaterial.Timber, walk == 1 ? c.Trim : c.Look.Post, walk == 1, c.Look.Post, arms);
            }
            if (!m.Far) m.Box(KitMaterial.Timber, c.Look.Post, new(-hw, ground - 0.24f, z1 - 0.44f), new(hw, ground - 0.01f, z1 - 0.045f), Sides.Top, Vector3.UnitX);
        }
        NorseFrame b = c.Frame(m, -hw, hw, z0, z1, NorseBothSides);
        b.Limit = 6.9f;
        b.Y = ground;
        for (int k = 1; k < n + 1; k++)
        {
            int floor = k;
            b.Raise(h, c.Main, (s, w) => s == 2 ? Row(2, w, pane with { Shutters = 0 }) : s != 0 ? [pane with { Shutters = 0, W = 0.6f, X = 1.5f }] : top == 1 && floor == n ? [c.Hatch(0.2f, 1.1f, 1.8f), pane with { X = -2.5f }, pane with { X = 2.5f }] : Row(floor == 1 ? 4 : 3, w, pane with { W = floor == 1 ? 0.8f : 0.95f }), k == 2 ? 0.25f : 0);
        }
        float rise;
        switch (top)
        {
            case 0:
                // Two gables side by side.
                rise = hw / 2 * Draw(rng, 1.3f, 1.6f);
                b.Close();
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    var half = c.Frame(m, s < 0 ? -hw : 0.02f, s < 0 ? -0.02f : hw, b.Z0, b.Z1, NorseBothSides);
                    half.Limit = b.Limit; half.Y = b.Y;
                    half.Cover(false, rise, c.Roof, c.Main, q => q == 0 ? [pane with { Y = 0.5f, W = 0.7f, H = 0.9f, Shutters = 0 }] : []);
                    NorseFinial(m, half, c, 1 + seed / 4 % 2, 0.4f);
                    if (s > 0) half.Stack(hw * 0.5f - side * 0.9f, z0 + 3.4f, 0.6f, 0.85f, KitMaterial.Rubble, c.Look.Stone);
                }
                break;
            case 2:
                rise = b.Deep / 2 * Draw(rng, 0.68f, 0.82f);
                b.Cover(true, rise, c.Roof, c.Main, s => [pane with { Shutters = 0, Y = 0.8f }], 0, -1, 0.45f, 0.4f, 0.8f);
                b.Dormer(0, 0, 3.0f, 1.3f, 1.8f, c.Main, c.Roof, [c.Hatch(0.1f, 1.05f, 1.7f)], false, 0.4f);
                NorseHoist(m, b.Y + 2.25f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, false);
                b.Stack(-side * 2.4f, z0 + 3.8f, 0.6f, 0.9f, KitMaterial.Rubble, c.Look.Stone);
                break;
            default:
                rise = hw * Draw(rng, 1.05f, 1.35f);
                b.Cover(false, rise, c.Roof, c.Main, s => s == 0 && top == 1 ? [c.Hatch(0.3f, 1.05f, 1.7f), c.Round(0.6f, 1.0f) with { X = -1.7f, Y = 0.5f }, c.Round(0.6f, 1.0f) with { X = 1.7f, Y = 0.5f }] : Row(2, 3.2f, pane with { Shutters = 0, Y = 0.5f, H = 0.95f, W = 0.8f }), top == 3 ? 0.45f : 0, 0, 0.014f, 0.42f, 0, top == 3 ? 0 : 0.12f);
                if (top == 1) { NorseFinial(m, b, c, 2 + seed / 4 % 2, 0.42f); NorseHoist(m, b.Y + 2.4f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, true); }
                b.Stack(-side * hw * 0.5f, z0 + 3.6f, 0.6f, 0.9f, KitMaterial.Rubble, c.Look.Stone);
                break;
        }
        NorseSign(m, side * 0.55f, ground - 0.3f, z1 - 0.02f, 0.9f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Look.Trim);
        NorseCask(m, -side * 3.5f, 0, z1 - deep + 0.45f, 0.3f, 0.85f, c.Look.Post);
        NorseSack(m, side * 3.55f, 0, z1 - deep + 0.75f, 0.27f, Rgb(0.95f, 0.88f, 0.74f));
        m.Anchor("torch", new(-side * 1.3f, 2.3f, z1 - deep + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4, 6);
        return m.Mesh;
    }
}
