// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The streets of an English town: jettied oak and red tile first, then brick, coloured plaster, and the golden or grey stone of the hills.
public static partial class Architecture
{
    /// <summary>What a front is made of.</summary>
    private enum EnglishFace
    {
        /// <summary>An oak frame with daub between.</summary>
        Timber,
        /// <summary>A frame plastered over from top to bottom, the plaster worked into panels and washed pink, ochre or cream.</summary>
        Plaster,
        /// <summary>A frame with brick between.</summary>
        Nogged,
        Brick,
        /// <summary>The golden stone of the Cotswolds.</summary>
        Gold,
        /// <summary>The grey stone of the north.</summary>
        Grey,
        /// <summary>Knapped flint between corners of cut stone.</summary>
        Flint,
        /// <summary>Weatherboards over brick.</summary>
        Boarded,
        /// <summary>Hung with tiles above a street floor of brick.</summary>
        Hung
    }

    /// <summary>One house as it is drawn from the deck.</summary>
    /// <param name="Bay">0 none, 1 an oriel under the first jetty, 2 one two storeys high, 3 a bay that stands on the ground, 4 two oriels side by side.</param>
    private readonly record struct EnglishPlan(EnglishFace Face, int Floors, EnglishTop Top, int Cover, EnglishTimber Frame = EnglishTimber.Studs, int Bay = 0);

    /// <summary>A house in one of the English manners.</summary>
    /// <param name="cover">0 red tiles, 1 old ones brown with moss, 2 slabs of stone, 3 grey slate, 4 thatch, 5 oak shingles.</param>
    /// <param name="paint">Which oak and which wash, by turns.</param>
    /// <param name="wealth">0 poor, 1 a craftsman's, 2 a merchant's.</param>
    /// <param name="posts">Whether the street floor is timber as well, rather than brick or stone.</param>
    private static EnglishLook EnglishLookOf(int seed, EnglishFace face, int cover, int paint, int wealth = 1, EnglishTimber frame = EnglishTimber.Studs, bool posts = false)
    {
        var rng = new Rng(seed * 71 + 19);
        float light = Draw(rng, 0.92f, 1);
        var (of, slab) = cover switch
        {
            1 => (KitMaterial.RoofTile, Choose(rng, [Rgb(0.60f, 0.54f, 0.42f), Rgb(0.66f, 0.56f, 0.46f), Rgb(0.54f, 0.52f, 0.42f)])),
            2 => (KitMaterial.Rubble, face == EnglishFace.Gold ? Rgb(0.90f, 0.82f, 0.66f) : Choose(rng, [Rgb(0.78f, 0.76f, 0.72f), Rgb(0.84f, 0.78f, 0.68f)])),
            3 => (KitMaterial.Slate, Choose(rng, [Rgb(0.82f, 0.80f, 0.76f), Rgb(0.74f, 0.74f, 0.74f), Rgb(0.80f, 0.78f, 0.84f)])),
            4 => (KitMaterial.Thatch, Reed(rng)),
            5 => (KitMaterial.Slate, Choose(rng, [Rgb(0.86f, 0.70f, 0.52f), Rgb(0.78f, 0.72f, 0.64f)])),
            _ => (KitMaterial.RoofTile, Choose(rng, [White, Rgb(1.00f, 0.90f, 0.78f), Rgb(0.90f, 0.78f, 0.72f), Rgb(1.00f, 0.84f, 0.70f)]))
        };
        uint oak = (paint % 5) switch { 0 => Rgb(0.36f, 0.32f, 0.30f), 1 => Rgb(0.90f, 0.87f, 0.82f), 2 => Rgb(0.56f, 0.46f, 0.39f), 3 => Rgb(0.42f, 0.35f, 0.31f), _ => Rgb(0.74f, 0.60f, 0.48f) };
        uint daub = (paint % 7) switch { 0 or 3 => Rgb(1.00f, 0.99f, 0.96f), 1 => Rgb(1.00f, 0.94f, 0.82f), 2 => Rgb(0.98f, 0.84f, 0.60f), 4 => Rgb(1.00f, 0.95f, 0.86f), 5 => Rgb(0.97f, 0.78f, 0.68f), _ => Rgb(0.90f, 0.90f, 0.84f) };
        uint brick = Times(Choose(rng, [Rgb(1.00f, 0.82f, 0.74f), Rgb(0.88f, 0.72f, 0.66f), Rgb(1.00f, 0.90f, 0.80f)]), light), stone = face == EnglishFace.Gold ? Rgb(1.00f, 0.86f, 0.62f) : Rgb(0.88f, 0.89f, 0.90f);
        // The base of a framed house keeps the damp off the oak.
        var (low, lowTint) = paint % 3 == 1 ? (KitMaterial.Brick, brick) : (KitMaterial.Rubble, paint % 2 == 0 ? Rgb(0.90f, 0.90f, 0.88f) : Rgb(1.00f, 0.93f, 0.80f));
        var (high, tint) = face switch
        {
            EnglishFace.Timber => (KitMaterial.Plaster, daub),
            EnglishFace.Plaster => (KitMaterial.Plaster, (paint % 6) switch { 0 => Rgb(0.98f, 0.72f, 0.62f), 1 => Rgb(1.00f, 0.86f, 0.56f), 2 => Rgb(1.00f, 0.97f, 0.88f), 3 => Rgb(0.96f, 0.64f, 0.48f), 4 => Rgb(0.84f, 0.90f, 0.78f), _ => Rgb(1.00f, 0.92f, 0.74f) }),
            EnglishFace.Nogged or EnglishFace.Brick => (KitMaterial.Brick, brick),
            EnglishFace.Gold => (paint % 2 == 0 ? KitMaterial.Rubble : KitMaterial.Ashlar, stone),
            EnglishFace.Grey => (KitMaterial.Rubble, paint % 2 == 0 ? stone : Rgb(0.78f, 0.79f, 0.80f)),
            EnglishFace.Flint => (KitMaterial.Cobble, Rgb(0.96f, 0.98f, 1.00f)),
            EnglishFace.Boarded => (KitMaterial.Planks, (paint % 3) switch { 0 => Rgb(0.40f, 0.37f, 0.36f), 1 => Rgb(1.00f, 0.98f, 0.94f), _ => Rgb(0.80f, 0.78f, 0.76f) }),
            _ => (KitMaterial.RoofTile, (paint & 1) == 0 ? Rgb(1.00f, 0.84f, 0.74f) : Rgb(0.84f, 0.72f, 0.66f))
        };
        bool framed = face is EnglishFace.Timber or EnglishFace.Nogged, masonry = face is EnglishFace.Brick or EnglishFace.Gold or EnglishFace.Grey or EnglishFace.Flint;
        if (masonry || posts) (low, lowTint) = (high, tint);
        else if (face is EnglishFace.Boarded or EnglishFace.Hung || face == EnglishFace.Plaster && wealth > 1) (low, lowTint) = (KitMaterial.Brick, brick);
        else if (face == EnglishFace.Plaster) (low, lowTint) = (high, tint);
        if (face is EnglishFace.Boarded or EnglishFace.Hung) oak = paint % 3 == 2 ? oak : Rgb(1.00f, 0.98f, 0.94f);
        return new()
        {
            Low = low, High = high, LowTint = Times(lowTint, light), HighTint = Times(tint, light), Frame = framed ? frame : EnglishTimber.None, Cover = of, CoverTint = Times(slab, light), Oak = oak,
            Dressed = face == EnglishFace.Gold ? Rgb(1.00f, 0.92f, 0.74f) : Rgb(0.96f, 0.93f, 0.86f), Cut = masonry, LowCut = masonry || !posts && !framed && face != EnglishFace.Plaster || !posts && framed && paint % 3 != 1,
            Paint = Choose(rng, [Rgb(0.52f, 0.20f, 0.17f), Rgb(0.26f, 0.42f, 0.32f), Rgb(0.24f, 0.34f, 0.50f), Rgb(0.70f, 0.56f, 0.42f), Rgb(0.44f, 0.38f, 0.34f), Rgb(0.80f, 0.62f, 0.28f)]),
            Cloth = Choose(rng, [Rgb(0.74f, 0.18f, 0.16f), Rgb(0.20f, 0.42f, 0.30f), Rgb(0.88f, 0.66f, 0.22f), Rgb(0.22f, 0.34f, 0.58f)]), Shut = !framed && !masonry && paint % 2 == 1, Wealth = wealth,
            Pitch = cover == 4 ? 1.35f : cover is 2 or 3 ? 1.2f + 0.05f * (paint % 3) : 1.32f + 0.08f * (paint % 4),
            Stack = face is EnglishFace.Gold or EnglishFace.Grey ? KitMaterial.Ashlar : KitMaterial.Brick, StackTint = face is EnglishFace.Gold or EnglishFace.Grey ? stone : brick
        };
    }

    /// <summary>A house in an English street, its front to +z.</summary>
    /// <param name="free">With windows and eaves on its sides, which then keep clear of the plot next door.</param>
    /// <param name="gate">Whether a cart can get through to the yard.</param>
    private static KitMesh EnglishStreetHouse(string name, int seed, int lod, EnglishLook k, in EnglishPlan p, float w, float d, int bays, bool free, EnglishShop shop, bool gate = false)
    {
        int n = seed & 0xFFFF, floors = p.Floors, bay = p.Bay, bayless = bays;
        var rng = new Rng(seed * 67 + 41);
        var m = new Mason(name, seed, lod);
        EnglishFace face = p.Face;
        EnglishTop top = p.Top;
        bool masonry = k.Cut, jettied = !masonry && (k.Framed || n % 2 == 0);
        float s = Chance(rng, 0.5f) ? 1 : -1, hw = w / 2 - (free ? k.Cover == KitMaterial.Thatch ? 0.45f : 0.33f : 0.066f), z0 = -d / 2 + 0.1f;
        // An oriel two storeys high needs them flush; otherwise the carpenter gains a foot on every floor.
        int steps = !jettied ? 0 : bay is 2 or 3 ? bay == 3 ? 0 : 1 : n % 3 == 1 ? 1 : floors - 1;
        float reach = steps == 0 ? 0 : Math.Min(0.4f, 0.6f / steps), front = d / 2 - (jettied ? 0.3f : 0.02f) - (bay == 3 ? 0.1f : 0), ground = Draw(rng, 2.75f, 3.05f) + (k.Wealth > 1 ? 0.25f : 0);
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++)
            storeys[i] = k.Floor(i, i == 0 ? ground : Draw(rng, 2.4f, 2.7f) - 0.06f * i + (k.Wealth > 1 && i == 1 ? 0.3f : 0), bays) with { Reach = i > 0 && i <= steps ? reach : 0 };
        EnglishTrade trade = (EnglishTrade)rng.NextInt(12);
        if (bay == 3) shop = EnglishShop.Rooms;
        int shelter = shop is EnglishShop.Arch or EnglishShop.Rooms ? 0 : rng.NextInt(4), style = (n / 2 + bays) % 4;
        float bw = Math.Min(2.1f, w * 0.34f), bx = bay == 4 ? w * 0.24f : bay == 3 || bays == 2 && bay > 0 && w > 5 ? -s * (hw - bw / 2 - 0.35f) : 0;
        var house = new EnglishHouse
        {
            X0 = -hw, X1 = hw, Z0 = z0, Z1 = front, Storeys = storeys, Free = free, Top = top, Oak = k.Oak, Dressed = k.Dressed, Cover = k.Cover, CoverTint = k.CoverTint,
            Pitch = k.Pitch * (top == EnglishTop.Eaves ? 0.8f : 1), Clip = Draw(rng, 0.35f, 0.6f), Lean = 0.6f, Sag = k.Wealth == 2 ? 0 : Draw(rng, 0.03f, 0.15f), Brackets = bays + 1, Verge = masonry ? 0.1f : 0.34f, Holes = Openings
        };
        house.Raise(m);
        if (masonry || k.LowCut && face != EnglishFace.Plaster) FrenchQuoins(m, k.Town, hw, front, masonry ? house.Eaves - (house.Across ? 0.05f : 0.3f) : ground - 0.03f, free);

        if (!masonry && !k.Framed && !m.Far)
            // Corner posts, or the boards that close a corner.
            for (int i = k.LowCut ? 1 : 0; i < floors; i++)
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    m.Slab(Facade.Around(0, -hw, hw, z0, house.Face[i], house.Foot[i]), KitMaterial.Timber, k.Oak, t > 0 ? hw - 0.17f : 0.004f - hw, t > 0 ? hw - 0.004f : 0.17f - hw, i > 0 && steps >= i ? 0.2f : 0, storeys[i].High - 0.01f, 0.045f, Vector3.UnitY);

        // Bays, oriels.
        var trim = k.Cut ? KitMaterial.Ashlar : KitMaterial.Timber;
        uint edge = k.Cut ? k.Dressed : k.Oak;
        if (bay > 0)
        {
            int from = bay == 3 ? 0 : 1, upto = bay is 2 or 3 && floors > 2 ? 2 : 1;
            Span<float> highs = stackalloc float[upto - from + 1];
            for (int i = from; i <= upto; i++) highs[i - from] = storeys[i].High;
            float foot = bay == 3 ? 0 : house.Foot[1] + 0.42f;
            if (bay != 3) highs[0] -= 0.42f;
            highs[^1] -= upto == floors - 1 ? 0.62f : 0.36f;
            foreach (int t in bay == 4 ? (ReadOnlySpan<int>)[-1, 1] : [1])
                EnglishBayWindow(m, Facade.Around(0, -hw, hw, z0, house.Face[from]), bx * t, foot, bw, 0.5f, highs, n % 2 == 0, k.High, k.HighTint, trim, edge, k.Cover == KitMaterial.Thatch ? KitMaterial.RoofTile : k.Cover, k.CoverTint, bay == 3, t > 0 && w > 10);
        }
        if (face == EnglishFace.Plaster) for (int i = 1; i < floors; i++) EnglishPargeting(m, Facade.Around(0, -hw, hw, z0, house.Face[i], house.Foot[i]), 2 * hw, storeys[i].High, k.HighTint, n + i, Openings(i, 0, 2 * hw, storeys[i].High));

        OnRoof();
        float sign = -s * (hw - (bay == 2 ? 0.17f : 0.35f));
        if (shop != EnglishShop.Rooms && k.Wealth > 0) EnglishSign(m, sign, steps > 0 ? ground + 0.7f : ground + 0.25f, steps > 0 ? house.Face[1] : front, trade, n % 3 == 0 ? 0 : Choose(rng, [k.Cloth, k.Paint, Rgb(0.95f, 0.90f, 0.80f)]), k.Gilt, 0.95f);
        m.Mesh.Footprint = new(w / 2, d / 2);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float high)
        {
            if (at == 0 && i == 0)
            {
                List<Opening> holes = EnglishStreetFloor(m, k, Facade.Around(0, -hw, hw, z0, front), wide, high, s, shop, trade, shelter, 0, 0, gate ? 2.5f : 0);
                if (bay == 3) holes.RemoveAll(o => MathF.Abs(o.X - bx) < bw / 2 + o.W / 2 + 0.2f && o.Fill == Fill.Glass);
                return holes;
            }
            if (at == 0)
            {
                List<Opening> holes = Lights(i, wide, high);
                if (bay is 1 or 4 && i == 1 || bay is 2 or 3 && i <= 2)
                {
                    // What wall the bays leave gets windows of its own.
                    Opening like = holes[0];
                    holes = [];
                    float from = -wide / 2;
                    foreach (float x in bay == 4 ? (ReadOnlySpan<float>)[-bx, bx, wide] : [bx, wide])
                    {
                        float to = x == wide ? wide / 2 : x - bw / 2, room = to - from;
                        int count = Math.Max(1, (int)MathF.Round(room / 2.2f));
                        if (room > 0.95f) holes.AddRange(Row(count, room, k.Window(0, like.Y, Math.Min(k.Shut ? 0.8f : 1.3f, room / count - 0.5f), like.H)).ConvertAll(o => o with { X = o.X + (from + to) / 2, Shutters = 0 }));
                        from = x + bw / 2;
                    }
                }
                if (i < floors - 1) return holes;
                float half = top == EnglishTop.Twin ? wide / 4 : 0;
                if (top is EnglishTop.Gable or EnglishTop.HalfHip or EnglishTop.Stepped or EnglishTop.Coped or EnglishTop.Twin)
                    foreach (int e in half > 0 ? (ReadOnlySpan<int>)[-1, 1] : [1]) holes.Add(k.Window(e * half, high + 0.5f, half > 0 ? 0.7f : w > 6 ? 1.2f : 0.9f, half > 0 ? 0.85f : 1.0f) with { Shutters = 0 });
                return holes;
            }
            if (i == 0 && at != 2) return [];
            return Row(at == 2 ? Math.Max(1, bays - 1) : 2, wide, k.Window(0, 0.95f, 0.75f, 1.05f, i == 0));
        }

        // Low and broad, light beside light: glass is dear, and so it is shown.
        List<Opening> Lights(int i, float wide, float high)
        {
            float tall = Math.Min(masonry ? 1.35f : 1.25f, high - 1.25f), sill = high - tall - 0.42f, each = wide / bays;
            if (k.Shut) return Row(bays, wide, k.Window(0, sill, Math.Min(0.8f, each * 0.42f), tall));
            switch (style)
            {
                case 0 when !masonry && k.Wealth > 0: return [k.Window(0, sill, wide - (bays > 2 ? each * 0.8f : 1.0f), tall)];
                case 1 when bays > 2:
                    return [.. Row(bays, wide, k.Window(0, sill, 0.7f, tall)).Select((o, j) => j == bays / 2 && bays % 2 == 1 ? o with { W = Math.Min(1.9f, each - 0.25f), Uprights = 3 } : o)];
                case 2 when i % 2 == 0 || bays < 3: return Row(Math.Max(1, bays - 1), wide, k.Window(0, sill, Math.Min(1.5f, wide / Math.Max(1, bays - 1) - 0.6f), tall));
                default: return Row(bays, wide, k.Window(0, sill, Math.Min(1.25f, each - 0.5f), tall));
            }
        }

        void OnRoof()
        {
            // A great stack of brick at the side, taller than there is need for.
            house.Stack(m, s * 0.86f, house.Across ? Draw(rng, -0.35f, -0.1f) : Draw(rng, -0.55f, -0.1f), Draw(rng, 0.8f, 1.7f), house.Across ? 0.8f : 0.66f, Draw(rng, 1.0f, 1.6f), k.Stack, k.StackTint);
            if (bayless > 3) house.Stack(m, -s * 0.86f, 0.1f, Draw(rng, 0.6f, 1.2f), 0.7f, 1.0f, k.Stack, k.StackTint);
            float width = house.Right - house.Left;
            if (!house.Across)
            {
                if (top == EnglishTop.Hip) EnglishRoofLight(m, k, 0, house.Front, house.Eaves, house.Rise / (house.Lean * width / 2), house.Rise, n, false, true);
                return;
            }
            // Gables that stand up out of the front, as wide as the rooms under them, or a few small lights.
            int look = (n / 3 + bays) % 3, count = look == 0 ? bays > 3 ? 2 : 1 : Math.Max(1, bays - 1);
            bool big = look == 0 && house.Rise > 3.2f;
            for (int i = 0; i < count; i++) EnglishRoofLight(m, k, width * ((i + 0.5f) / count - 0.5f) * 0.92f, house.Front, house.Eaves, house.Slope, house.Rise, look == 2 ? 2 : n, big, big || i == 0);
        }
    }

    /// <summary>Plaster worked in relief: a frame to every field between the windows, and a lozenge or a rose in it.</summary>
    private static void EnglishPargeting(Mason m, in Facade f, float wide, float high, uint tint, int n, List<Opening> holes)
    {
        if (!m.Near) return;
        Facade face = f;
        uint raised = Times(Mix(tint, White, 0.4f), 1);
        float below = 9;
        foreach (Opening o in holes) if (o.Y < high) below = Math.Min(below, o.Y);
        if (below > 8) below = high * 0.45f;
        // Under the sills there is room for a frieze from end to end.
        float y0 = 0.3f, y1 = below - 0.16f;
        if (y1 - y0 < 0.3f) return;
        int fields = Math.Max(2, (int)MathF.Round(wide / 1.3f));
        for (int i = 0; i < fields; i++)
        {
            float a = -wide / 2 + 0.2f + (wide - 0.4f) * i / fields + 0.06f, b = -wide / 2 + 0.2f + (wide - 0.4f) * (i + 1) / fields - 0.06f, x = (a + b) / 2, y = (y0 + y1) / 2, r = (y1 - y0) / 2 - 0.05f;
            void Line(float ax, float ay, float bx, float by, float w = 0.05f) => m.Bar(face, raised, ax, ay, bx, by, w, 0.025f, false, KitMaterial.Plaster);
            Line(a, y0, b, y0);
            Line(a, y1, b, y1);
            Line(a, y0 + 0.025f, a, y1 - 0.025f);
            Line(b, y0 + 0.025f, b, y1 - 0.025f);
            if ((i + n) % 2 == 0) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) { Line(x - r * 1.2f, y, x, y + t * r, 0.045f); Line(x, y - t * r, x + r * 1.2f, y, 0.045f); }
            else m.Poly(KitMaterial.Plaster, raised, [.. Enumerable.Range(0, 8).Select(j => face.At(x + r * 0.7f * MathF.Cos(j * MathF.PI / 4), y + r * 0.7f * MathF.Sin(j * MathF.PI / 4), 0.02f))]);
        }
    }

    // ---- The houses in rows -------------------------------------------------------------------------

    private static EnglishShop EnglishShopOf(int n) => (n % 5) switch { 0 => EnglishShop.Hatch, 1 => EnglishShop.Rooms, 2 => EnglishShop.Twin, 3 => EnglishShop.Hatch, _ => EnglishShop.Arch };

    /// <summary>One room wide, and as high as the carpenter dared.</summary>
    private static KitMesh EnglishNarrowHouse(int seed, int lod)
    {
        ReadOnlySpan<EnglishPlan> deck =
        [
            new(EnglishFace.Timber, 4, EnglishTop.Gable, 0, EnglishTimber.Studs, 1), new(EnglishFace.Brick, 3, EnglishTop.Stepped, 1), new(EnglishFace.Plaster, 3, EnglishTop.Gable, 0), new(EnglishFace.Timber, 3, EnglishTop.Eaves, 2, EnglishTimber.Panels),
            new(EnglishFace.Gold, 3, EnglishTop.Coped, 2), new(EnglishFace.Nogged, 4, EnglishTop.Gable, 0, EnglishTimber.Braces), new(EnglishFace.Boarded, 3, EnglishTop.HalfHip, 1), new(EnglishFace.Timber, 5, EnglishTop.Gable, 3, EnglishTimber.Chevrons, 2),
            new(EnglishFace.Hung, 4, EnglishTop.Eaves, 0), new(EnglishFace.Timber, 3, EnglishTop.HalfHip, 4, EnglishTimber.Braces), new(EnglishFace.Grey, 4, EnglishTop.Coped, 3), new(EnglishFace.Timber, 4, EnglishTop.Gable, 0, EnglishTimber.Lozenges),
            new(EnglishFace.Plaster, 4, EnglishTop.Eaves, 1, Bay: 2), new(EnglishFace.Timber, 3, EnglishTop.Gable, 5, EnglishTimber.Studs), new(EnglishFace.Flint, 3, EnglishTop.Eaves, 0), new(EnglishFace.Timber, 4, EnglishTop.HalfHip, 0, EnglishTimber.Saltires)
        ];
        int n = (seed & 0xFFFF) % 16;
        return EnglishStreetHouse("english narrow house", seed, lod, EnglishLookOf(seed, deck[n].Face, deck[n].Cover, n * 3 + 1, n % 5 == 3 ? 0 : 1, deck[n].Frame, n % 4 == 1), deck[n], 4.4f, 11, 2, false, EnglishShopOf(n * 3));
    }

    private static KitMesh EnglishHouseInTown(int seed, int lod)
    {
        ReadOnlySpan<EnglishPlan> deck =
        [
            new(EnglishFace.Timber, 3, EnglishTop.Gable, 0, EnglishTimber.Studs), new(EnglishFace.Brick, 2, EnglishTop.Eaves, 1), new(EnglishFace.Timber, 2, EnglishTop.Eaves, 0, EnglishTimber.Panels, 3), new(EnglishFace.Gold, 2, EnglishTop.Coped, 2),
            new(EnglishFace.Plaster, 3, EnglishTop.Twin, 0), new(EnglishFace.Timber, 3, EnglishTop.HalfHip, 3, EnglishTimber.Saltires, 1), new(EnglishFace.Hung, 2, EnglishTop.Hip, 0), new(EnglishFace.Timber, 4, EnglishTop.Gable, 1, EnglishTimber.Lozenges),
            new(EnglishFace.Grey, 2, EnglishTop.Eaves, 3), new(EnglishFace.Nogged, 3, EnglishTop.Gable, 0, EnglishTimber.Chevrons), new(EnglishFace.Timber, 2, EnglishTop.Eaves, 4, EnglishTimber.Braces), new(EnglishFace.Plaster, 2, EnglishTop.Gable, 1, Bay: 1),
            new(EnglishFace.Boarded, 3, EnglishTop.Eaves, 0), new(EnglishFace.Timber, 3, EnglishTop.Twin, 0, EnglishTimber.Studs, 2), new(EnglishFace.Flint, 2, EnglishTop.Stepped, 0), new(EnglishFace.Timber, 3, EnglishTop.Eaves, 5, EnglishTimber.Mixed)
        ];
        int n = (seed & 0xFFFF) % 16;
        return EnglishStreetHouse("english town house", seed, lod, EnglishLookOf(seed, deck[n].Face, deck[n].Cover, n * 3 + n / 4, n % 3 == 0 ? 2 : 1, deck[n].Frame, n % 5 == 2), deck[n], 6.5f, 10, n % 5 == 3 ? 2 : 3, n is 6 or 10, EnglishShopOf(n * 2 + 1));
    }

    private static KitMesh EnglishTerracedHouse(int seed, int lod)
    {
        ReadOnlySpan<EnglishPlan> deck =
        [
            new(EnglishFace.Timber, 2, EnglishTop.Eaves, 0, EnglishTimber.Braces), new(EnglishFace.Plaster, 2, EnglishTop.Gable, 1), new(EnglishFace.Timber, 3, EnglishTop.Gable, 0, EnglishTimber.Studs), new(EnglishFace.Brick, 2, EnglishTop.Eaves, 0),
            new(EnglishFace.Timber, 2, EnglishTop.HalfHip, 4, EnglishTimber.Panels), new(EnglishFace.Boarded, 2, EnglishTop.Eaves, 1), new(EnglishFace.Grey, 2, EnglishTop.Eaves, 2), new(EnglishFace.Timber, 3, EnglishTop.Eaves, 0, EnglishTimber.Saltires, 1),
            new(EnglishFace.Plaster, 3, EnglishTop.Eaves, 0), new(EnglishFace.Nogged, 2, EnglishTop.Gable, 3, EnglishTimber.Braces), new(EnglishFace.Gold, 2, EnglishTop.Eaves, 2), new(EnglishFace.Timber, 3, EnglishTop.HalfHip, 1, EnglishTimber.Mixed),
            new(EnglishFace.Hung, 2, EnglishTop.Gable, 0), new(EnglishFace.Timber, 2, EnglishTop.Eaves, 5, EnglishTimber.Studs), new(EnglishFace.Flint, 2, EnglishTop.Eaves, 0), new(EnglishFace.Timber, 3, EnglishTop.Gable, 0, EnglishTimber.Chevrons)
        ];
        int n = (seed & 0xFFFF) % 16;
        return EnglishStreetHouse("english terraced house", seed, lod, EnglishLookOf(seed, deck[n].Face, deck[n].Cover, n * 5 + 2, n % 3 == 2 ? 1 : 0, deck[n].Frame, n % 4 == 0), deck[n], 5.5f, 10, n % 4 == 3 ? 3 : 2, false, n % 3 == 0 ? EnglishShop.Rooms : EnglishShopOf(n));
    }

    /// <summary>A hall with a room at either end, turned along the street, or two houses under one owner.</summary>
    private static KitMesh EnglishWideHouse(int seed, int lod)
    {
        ReadOnlySpan<EnglishPlan> deck =
        [
            new(EnglishFace.Timber, 2, EnglishTop.Eaves, 0, EnglishTimber.Studs, 4), new(EnglishFace.Brick, 2, EnglishTop.Eaves, 1), new(EnglishFace.Timber, 3, EnglishTop.Twin, 0, EnglishTimber.Lozenges), new(EnglishFace.Gold, 2, EnglishTop.Eaves, 2, Bay: 3),
            new(EnglishFace.Plaster, 2, EnglishTop.Eaves, 0), new(EnglishFace.Timber, 2, EnglishTop.HalfHip, 4, EnglishTimber.Braces), new(EnglishFace.Nogged, 3, EnglishTop.Eaves, 0, EnglishTimber.Panels), new(EnglishFace.Timber, 3, EnglishTop.Eaves, 3, EnglishTimber.Saltires),
            new(EnglishFace.Grey, 3, EnglishTop.Twin, 2), new(EnglishFace.Plaster, 3, EnglishTop.Twin, 1, Bay: 4), new(EnglishFace.Hung, 2, EnglishTop.Hip, 0), new(EnglishFace.Timber, 2, EnglishTop.Twin, 5, EnglishTimber.Chevrons),
            new(EnglishFace.Flint, 2, EnglishTop.Eaves, 0), new(EnglishFace.Timber, 3, EnglishTop.Eaves, 1, EnglishTimber.Mixed), new(EnglishFace.Boarded, 2, EnglishTop.Eaves, 1), new(EnglishFace.Timber, 2, EnglishTop.Eaves, 0, EnglishTimber.Panels)
        ];
        int n = (seed & 0xFFFF) % 16;
        return EnglishStreetHouse("english wide house", seed, lod, EnglishLookOf(seed, deck[n].Face, deck[n].Cover, n * 3 + 2, n % 4 == 1 ? 0 : n % 4 == 0 ? 2 : 1, deck[n].Frame, n % 4 == 1), deck[n], 11, 10, n % 3 == 0 ? 5 : 4, n is 5 or 10, EnglishShopOf(n * 3 + 1), n % 2 == 1);
    }
}
