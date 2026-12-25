// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What hangs on the front of an Iberian house: doors, shops, balconies, latticed boxes, awnings, signs, and the marks of its age.
public static partial class Architecture
{
    private enum IberianTrade { None, Baker, Potter, Weaver, Shoemaker, Smith, Vintner, Fishmonger, Barber, Spicer, Cooper, Tanner, Carpenter, Dyer, Bather, Host }

    /// <summary>
    /// Plans the openings of one wall, and what is hung on them once the wall is there. The same calls
    /// at every level of detail, so that the anchors agree.
    /// </summary>
    /// <param name="kept">How many windows the far model may keep.</param>
    private sealed class IberianFront(Mason m, IberianBody body, uint oak, uint paint, int kept, int side = 0)
    {
        private readonly List<Action> _trim = [];
        private int _kept = kept;
        public readonly List<Opening> Holes = [];
        /// <summary>All that is in the way of what the years do to a wall, whether there is a hole at this distance or not.</summary>
        public readonly List<Opening> Taken = [];
        public uint Paint = paint;

        public IberianSkin Skin(float y) => body.Split > 0 && y < body.Split - 0.01f ? body.Below : body.Above;
        /// <summary>The plane the wall has at this height.</summary>
        public Facade Plane(float y) => side == 0 ? body.Front(y) : body.Wall(side);
        public void Later(Action trim) => _trim.Add(trim);
        public void Trim() { foreach (Action a in _trim) a(); }

        private readonly List<Vector4> _shut = [];
        /// <summary>Keeps a part of the wall free for something else: left, foot, right, top.</summary>
        public void Shut(float x0, float y0, float x1, float y1) => _shut.Add(new(x0, y0, x1, y1));
        private bool Free(float x, float y, float w, float h) => !_shut.Any(s => x + w / 2 > s.X && x - w / 2 < s.Z && y + h > s.Y && y < s.W);

        public void Add(Opening o)
        {
            if (!Free(o.X, o.Y, o.W, o.H)) return;
            if (!o.Landmark && o.Fill is Fill.Glass or Fill.Door && _kept > 0) { o = o with { Landmark = true }; _kept--; }
            Holes.Add(o);
            Taken.Add(o);
        }

        /// <summary>An ordinary window: framed, with a sill, perhaps with shutters.</summary>
        public void Window(float x, float y, float w, float h, bool shutters = false, bool bars = false, Head head = Head.Flat)
        {
            if (!Free(x, y, w, h)) return;
            IberianSkin skin = Skin(y);
            Add(skin.Glass(x, y, w, h, head) with { Sill = !bars, Shutters = shutters && head == Head.Flat ? Paint : 0 });
            if (bars) Later(() => IberianGrille(m, Plane(y), x, y - 0.05f, w + 0.12f, h + 0.1f));
        }

        /// <summary>A small hole in a thick wall, without a frame or with a mere board over it.</summary>
        public void Slit(float x, float y, float w, float h, Head head = Head.Flat) => Add(Skin(y).Glass(x, y, w, h, head) with { Frame = head == Head.Flat ? 0.07f : 0.1f, Depth = 0.3f, Uprights = 0, Levels = w > 0.5f ? 1 : 0 });

        public void Door(float x, float w, float h, Head head = Head.Round, float y = 0)
        {
            IberianSkin skin = Skin(y);
            bool brick = skin.Wall is KitMaterial.Rubble or KitMaterial.Brick;
            Add(skin.Door(x, w, h, head, Paint) with { Y = y, FrameMaterial = skin.Studs != 0 ? KitMaterial.Timber : brick ? KitMaterial.Brick : KitMaterial.Ashlar, FrameTint = skin.Studs != 0 ? skin.Studs : brick ? Rgb(1, 0.92f, 0.84f) : Rgb(1, 0.92f, 0.76f), Frame = skin.Studs != 0 ? 0.16f : 0.27f });
        }

        /// <summary>A horseshoe door in its frame, the voussoirs in two colours.</summary>
        public void Moorish(float x, float w, float h, uint field, IberianHead head = IberianHead.Horseshoe)
        {
            IberianSkin skin = Skin(0);
            var gate = new IberianPortal(x, 0, w, h, Fill.Door, new IberianOrder(head, skin.Wall, skin.Tint, White, Rgb(0.78f, 0.38f, 0.28f)) { Band = 0.24f }) { Margin = 0.14f, Alfiz = 0.12f, Frame = skin.Dress == KitMaterial.Plaster ? skin.Frame : Rgb(1, 0.92f, 0.76f), FieldTint = field, Leaf = Paint };
            Taken.Add(gate.Hole);
            if (m.Near) Holes.Add(gate.Hole);
            Later(() => { IberianGate(m, Plane(0), gate); IberianCheeks(m, Plane(0), x, w / 2, 0, 1.4f, 0.043f); });
        }

        /// <summary>Two or three small arches on slim columns.</summary>
        public void Twin(float x, float y, float w, float h, IberianHead head = IberianHead.Horseshoe, int bays = 2)
        {
            if (!Free(x, y, w, h)) return;
            IberianSkin skin = Skin(y);
            var order = new IberianOrder(head, skin.Wall == KitMaterial.Brick ? KitMaterial.Brick : KitMaterial.Plaster, skin.Wall is KitMaterial.Plaster or KitMaterial.Brick ? skin.Tint : Rgb(1, 0.94f, 0.82f), White, Rgb(0.80f, 0.44f, 0.32f)) { Band = 0.07f };
            Taken.Add(IberianPane(x, y, w, h));
            if (m.Near) Holes.Add(Taken[^1]);
            else if (m.Far && _kept-- > 0) Holes.Add(new Opening(x, y, w, h - 0.1f, Head.Flat, Fill.Dark) { Frame = 0, Landmark = true });
            Later(() => { IberianTwin(m, Plane(y), x, y, w, h, order, bays, false); IberianCheeks(m, Plane(y), x, w / 2 - 0.08f, y, y + Math.Max(h * 0.5f, h - w / bays * 0.75f)); });
        }

        /// <summary>A tall window with a balcony of its own.</summary>
        public void Balcony(float x, float floor, float h, bool iron, float half = 0.78f, float reach = 0.62f)
        {
            if (!Free(x, floor, 0.95f, h)) return;
            IberianSkin skin = Skin(floor);
            Add(skin.Glass(x, floor + 0.04f, 0.95f, h));
            Later(() => IberianBalcony(m, Plane(floor), x - half, x + half, floor + 0.02f, reach, iron ? Rgb(1, 0.95f, 0.84f) : oak, iron ? Rgb(0.62f, 0.58f, 0.56f) : oak, iron, 0.32f));
        }

        /// <summary>
        /// A shop: a wide hole one buys through, over a counter, its lower board let down and an awning over it.
        /// </summary>
        /// <param name="arch">Under a round arch of brick or stone.</param>
        /// <param name="flush">Nothing stands out over the street: the counter is in the thickness of the wall.</param>
        public void Shop(float x, float w, IberianTrade trade, uint dye, int awning, bool arch = false, bool flush = false, float deep = 1.5f)
        {
            const float sill = 0.92f;
            IberianSkin skin = Skin(0);
            float h = arch ? 1.55f + w * 0.12f : 1.45f;
            Head head = arch ? Head.Round : Head.Flat;
            if (arch) h = Math.Max(h, w / 2 + 0.45f);
            Taken.Add(new Opening(x, 0, w + 0.6f, sill + h, Head.Flat, Fill.Open));
            Holes.Add(new Opening(x, sill, w, h, head, m.Near ? Fill.Open : Fill.Dark) { Depth = 0.3f, Frame = 0.16f, FrameMaterial = arch ? skin.Wall is KitMaterial.Ashlar or KitMaterial.Plaster ? KitMaterial.Ashlar : KitMaterial.Brick : KitMaterial.Timber, FrameTint = arch ? Rgb(1, 0.92f, 0.80f) : oak, Landmark = m.Far });
            Later(() =>
            {
                Facade f = Plane(0);
                IberianRoomBehind(m, f, x, sill, w, h, deep, trade, oak);
                if (m.Far) return;
                if (flush) { IberianWares(m, new Facade(f.At(0, 0, -0.42f), f.Right), x, sill, w, trade, dye); return; }
                m.Slab(f, KitMaterial.Planks, oak, x - w / 2 - 0.1f, x + w / 2 + 0.1f, sill - 0.08f, sill + 0.02f, 0.5f, f.Right);
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, f.At(x + s * w * 0.36f, sill - 0.55f, -0.02f), f.At(x + s * w * 0.36f, sill - 0.1f, 0.4f), 0.07f, 0.07f);
                IberianWares(m, f, x, sill + 0.02f, w, trade, dye);
                float over = sill + h + (arch ? 0.24f : 0.2f);
                if (awning == 1) IberianAwning(m, f, x - w / 2 - 0.25f, x + w / 2 + 0.25f, over, dye);
                else if (awning == 2) Pentice2(f, x - w / 2 - 0.25f, x + w / 2 + 0.25f, over + 0.15f);
            });
            void Pentice2(Facade f, float x0, float x1, float y) => IberianLean(m, new(f.At(0, 0, -0.004f), f.Right), x0, x1, y + 0.05f, y - 0.24f, 0.7f, body.Cover.Clay, 0.4f);
        }

        /// <summary>The closed wooden box behind whose lattice one sees the street and is not seen.</summary>
        public void Box(float x, float floor, float w, float h, uint wood, bool tiled = true, float reach = 0.7f)
        {
            Later(() => IberianLatticeBox(m, Plane(floor), x, floor + 0.1f, w, h, reach, wood, oak, tiled ? body.Cover.Clay : 0));
        }

        /// <summary>A gallery of posts and rails along the whole floor, under a roof of its own or the eaves.</summary>
        public void Corridor(float x0, float x1, float floor, float head, bool iron, bool roofed, float reach = 0.8f)
        {
            Later(() =>
            {
                Facade f = Plane(floor);
                IberianBalcony(m, f, x0, x1, floor + 0.02f, reach, iron ? Rgb(1, 0.95f, 0.84f) : oak, iron ? Rgb(0.62f, 0.58f, 0.56f) : oak, iron, x1 - x0 > 8 ? 0.5f : 0.36f);
                if (m.Far) return;
                int bays = Math.Max(1, (int)MathF.Round((x1 - x0) / 1.9f));
                for (int i = 0; i <= bays; i++)
                {
                    float x = x0 + 0.06f + (x1 - x0 - 0.12f) * i / bays;
                    m.Beam(KitMaterial.Timber, oak, f.At(x, floor, reach - 0.087f), f.At(x, head - 0.1f, reach - 0.087f), 0.11f, 0.11f, false);
                    if (m.Near && i > 0 && i < bays) m.Beam(KitMaterial.Timber, oak, f.At(x - 0.3f, head - 0.17f, reach - 0.08f), f.At(x + 0.3f, head - 0.17f, reach - 0.08f), 0.12f, 0.1f);
                }
                m.Beam(KitMaterial.Timber, oak, f.At(x0, head - 0.06f, reach - 0.08f), f.At(x1, head - 0.06f, reach - 0.08f), 0.14f, 0.13f);
                if (roofed) IberianLean(m, f, x0 - (x1 - x0 > 2 * body.X1 - 0.3f ? 0.01f : 0.1f), x1 + (x1 - x0 > 2 * body.X1 - 0.3f ? 0.01f : 0.1f), head + 0.24f, head - 0.02f, reach + 0.08f, body.Cover.Clay, 0.44f);
            });
        }
    }

    /// <summary>At the middle distance what is painted on a wall stands a little off it; this closes its two sides, for whoever looks along the wall.</summary>
    private static void IberianCheeks(Mason m, in Facade f, float x, float half, float y0, float y1, float proud = 0.033f)
    {
        if (!m.Middle) return;
        m.Quad(KitMaterial.Plaster, IberianDim, f.At(x - half, y0), f.At(x - half, y0, proud), f.At(x - half, y1, proud), f.At(x - half, y1));
        m.Quad(KitMaterial.Plaster, IberianDim, f.At(x + half, y0, proud), f.At(x + half, y0), f.At(x + half, y1), f.At(x + half, y1, proud));
    }

    /// <summary>What one sees through the hole of a shop: a dim room with a shelf along its back.</summary>
    private static void IberianRoomBehind(Mason m, in Facade f, float x, float y, float w, float h, float deep, IberianTrade trade, uint oak)
    {
        if (!m.Near) return;
        const float front = 0.3f;
        float a = x - w / 2, b = x + w / 2, top = y + h, low = y - 0.2f;
        uint dim = Rgb(0.36f, 0.31f, 0.27f);
        Facade rear = new(f.At(0, 0, -deep), f.Right);
        m.Quad(KitMaterial.Plaster, dim, rear.At(a, low), rear.At(b, low), rear.At(b, top), rear.At(a, top));
        m.Quad(KitMaterial.Plaster, Times(dim, 0.8f), f.At(a, low, -front), f.At(a, low, -deep), f.At(a, top, -deep), f.At(a, top, -front));
        m.Quad(KitMaterial.Plaster, Times(dim, 0.8f), f.At(b, low, -deep), f.At(b, low, -front), f.At(b, top, -front), f.At(b, top, -deep));
        m.Quad(KitMaterial.Planks, Rgb(0.45f, 0.4f, 0.36f), f.At(a, low, -front), f.At(b, low, -front), f.At(b, low, -deep), f.At(a, low, -deep), f.Right);
        m.Quad(KitMaterial.Planks, Rgb(0.4f, 0.35f, 0.3f), f.At(a, top, -deep), f.At(b, top, -deep), f.At(b, top, -front), f.At(a, top, -front), f.Right);
        float shelf = deep > 1 ? 0.3f : 0.16f;
        m.Slab(rear, KitMaterial.Planks, Times(oak, 0.6f), a + 0.05f, b - 0.05f, y + 0.55f, y + 0.6f, shelf);
        int things = Math.Max(2, (int)(w / 0.45f));
        for (int i = 0; i < things; i++)
        {
            float u = a + 0.15f + (w - 0.3f) * (i + 0.5f) / things, tall = 0.16f + 0.1f * ((i * 7) % 3);
            uint tint = Times(IberianGood(trade, i), 0.6f);
            m.Slab(rear, KitMaterial.Plaster, tint, u - 0.11f, u + 0.11f, y + 0.6f, y + 0.6f + tall, shelf - 0.08f);
        }
    }

    /// <summary>The colour of the things a trade sells.</summary>
    private static uint IberianGood(IberianTrade trade, int i) => trade switch
    {
        IberianTrade.Baker => (i % 2) == 0 ? Rgb(0.86f, 0.58f, 0.30f) : Rgb(0.94f, 0.70f, 0.40f),
        IberianTrade.Weaver or IberianTrade.Dyer => (i % 4) switch { 0 => Rgb(0.78f, 0.24f, 0.18f), 1 => Rgb(0.26f, 0.38f, 0.64f), 2 => Rgb(0.92f, 0.74f, 0.30f), _ => Rgb(0.36f, 0.54f, 0.36f) },
        IberianTrade.Potter => (i % 3) switch { 0 => Rgb(0.80f, 0.46f, 0.30f), 1 => Rgb(0.36f, 0.60f, 0.46f), _ => Rgb(0.96f, 0.92f, 0.84f) },
        IberianTrade.Fishmonger => (i % 2) == 0 ? Rgb(0.62f, 0.70f, 0.76f) : Rgb(0.80f, 0.62f, 0.54f),
        IberianTrade.Spicer => (i % 4) switch { 0 => Rgb(0.90f, 0.62f, 0.16f), 1 => Rgb(0.70f, 0.24f, 0.14f), 2 => Rgb(0.50f, 0.56f, 0.24f), _ => Rgb(0.94f, 0.84f, 0.60f) },
        IberianTrade.Shoemaker or IberianTrade.Tanner => (i % 2) == 0 ? Rgb(0.52f, 0.32f, 0.20f) : Rgb(0.70f, 0.42f, 0.26f),
        _ => (i % 3) switch { 0 => Rgb(0.80f, 0.56f, 0.36f), 1 => Rgb(0.90f, 0.84f, 0.70f), _ => Rgb(0.46f, 0.52f, 0.36f) }
    };

    /// <summary>A few of its goods on the counter.</summary>
    private static void IberianWares(Mason m, in Facade f, float x, float y, float w, IberianTrade trade, uint dye)
    {
        if (!m.Near || trade == IberianTrade.None) return;
        int count = Math.Max(2, (int)(w / 0.5f));
        for (int i = 0; i < count; i++)
        {
            float u = x - w / 2 + 0.2f + (w - 0.4f) * (i + 0.5f) / count;
            uint tint = IberianGood(trade, i);
            Vector3 at = f.At(u, y, 0.22f);
            switch (trade)
            {
                case IberianTrade.Weaver or IberianTrade.Barber or IberianTrade.Smith:
                    m.Slab(f, KitMaterial.Cloth, i == 0 ? dye : tint, u - 0.17f, u + 0.17f, y, y + 0.09f + 0.06f * (i % 2), 0.42f, f.Out, 0.05f);
                    break;
                case IberianTrade.Fishmonger or IberianTrade.Shoemaker or IberianTrade.Tanner:
                    m.Slab(f, KitMaterial.Hide, tint, u - 0.15f, u + 0.15f, y, y + 0.07f, 0.44f, f.Out, 0.06f);
                    break;
                case IberianTrade.Baker:
                    m.Lathe(KitMaterial.Plaster, tint, at.X, at.Z, 7, [new(0.15f, at.Y), new(0.16f, at.Y + 0.07f), new(0.01f, at.Y + 0.14f)]);
                    break;
                default: IberianJar(m, at.X, at.Z, at.Y, 0.11f, 0.26f + 0.08f * (i % 2), tint); break;
            }
        }
    }

    /// <summary>A plain pot or jar of six sides, for rows of them.</summary>
    private static void IberianJar(Mason m, float x, float z, float y, float r, float h, uint tint)
    {
        if (m.Far) return;
        // The big ones, for wine and oil, are looked at from near by.
        if (m.Near && r > 0.35f) { m.Lathe(KitMaterial.Plaster, tint, x, z, 9, [new(r * 0.45f, y), new(r * 0.86f, y + h * 0.28f), new(r, y + h * 0.52f), new(r * 0.86f, y + h * 0.74f), new(r * 0.52f, y + h * 0.9f), new(r * 0.64f, y + h), new(r * 0.5f, y + h), new(0.01f, y + h * 0.9f)]); return; }
        m.Lathe(KitMaterial.Plaster, tint, x, z, m.Pick(7, 4, 4), m.Near ? [new(r * 0.55f, y), new(r, y + h * 0.45f), new(r * 0.62f, y + h * 0.82f), new(r * 0.74f, y + h), new(0.01f, y + h * 0.96f)] : [new(r * 0.6f, y), new(r, y + h * 0.5f), new(0.01f, y + h)]);
    }

    /// <summary>A pot on a sill or by a door with something green in it.</summary>
    private static void IberianPlant(Mason m, float x, float z, float y, float r, uint bloom)
    {
        if (!m.Near) return;
        m.Lathe(KitMaterial.Plaster, Rgb(0.80f, 0.46f, 0.32f), x, z, 6, [new(r * 0.7f, y), new(r, y + r * 1.5f), new(0.01f, y + r * 1.45f)]);
        m.Lathe(KitMaterial.Thatch, Rgb(0.36f, 0.56f, 0.22f), x, z, 5, [new(r * 0.5f, y + r * 1.4f), new(r * 1.5f, y + r * 2.6f), new(0.01f, y + r * 3.6f)]);
        if (bloom != 0) m.Block(KitMaterial.Plaster, bloom, x + r * 0.5f, y + r * 2.7f, z + r * 0.8f, r * 0.5f, r * 0.5f, r * 0.5f);
    }

    /// <summary>A striped cloth stretched out over a shop on two poles.</summary>
    private static void IberianAwning(Mason m, in Facade f, float x0, float x1, float y, uint dye, float reach = 0.85f)
    {
        if (m.Far) return;
        int strips = m.Near ? Math.Max(3, (int)MathF.Round((x1 - x0) / 0.45f)) | 1 : 1;
        float drop = reach * 0.42f, w = (x1 - x0) / strips;
        for (int i = 0; i < strips; i++)
        {
            uint tint = i % 2 == 0 ? dye : Rgb(0.98f, 0.94f, 0.84f);
            float a = x0 + w * i, b = a + w;
            m.Both(KitMaterial.Cloth, tint, f.At(a, y - drop, reach), f.At(b, y - drop, reach), f.At(b, y, 0.01f), f.At(a, y, 0.01f), f.Out);
            if (m.Near) m.Both(KitMaterial.Cloth, Times(tint, 0.9f), f.At(a, y - drop - 0.17f, reach), f.At(b, y - drop - 0.17f, reach), f.At(b, y - drop, reach), f.At(a, y - drop, reach));
        }
        if (m.Near) foreach (float x in (ReadOnlySpan<float>)[x0 + 0.05f, x1 - 0.05f]) m.Beam(KitMaterial.Timber, Rgb(0.7f, 0.6f, 0.5f), f.At(x, y - drop - 0.5f, -0.02f), f.At(x, y - drop - 0.02f, reach - 0.03f), 0.05f, 0.05f, false);
    }

    /// <summary>A box of lattice on brackets (ajimez): a window that is a little room over the street.</summary>
    /// <param name="clay">Colour of its hood of tiles; 0 for a flat lid of boards.</param>
    private static void IberianLatticeBox(Mason m, in Facade f, float x, float y, float w, float h, float reach, uint wood, uint oak, uint clay)
    {
        m.Anchor("window", f.At(x, y + h * 0.62f, reach + 0.02f), f.Out);
        float a = x - w / 2, b = x + w / 2, top = y + h, rail = y + h * 0.40f, dark = 0.05f;
        if (m.Far)
        {
            m.Quad(KitMaterial.Planks, Times(wood, 0.7f), f.At(a, y, 0.03f), f.At(b, y, 0.03f), f.At(b, top, 0.03f), f.At(a, top, 0.03f));
            return;
        }
        // Three faces: boards up to the height of a sill, above them the lattice before the dark.
        Facade[] faces = [new(f.At(x, 0, reach), f.Right), new(f.At(b, 0, reach / 2), -f.Out), new(f.At(a, 0, reach / 2), f.Out)];
        for (int i = 0; i < 3; i++)
        {
            Facade g = faces[i];
            float half = i == 0 ? w / 2 : reach / 2;
            m.Quad(KitMaterial.Planks, wood, g.At(-half, y), g.At(half, y), g.At(half, rail), g.At(-half, rail));
            m.Quad(KitMaterial.Plaster, Rgb(0.16f, 0.13f, 0.12f), g.At(-half, rail, -dark * 0.2f), g.At(half, rail, -dark * 0.2f), g.At(half, top, -dark * 0.2f), g.At(-half, top, -dark * 0.2f));
            if (m.Near) IberianNet(m, g, -half + 0.05f, half - 0.05f, rail + 0.05f, top - 0.06f, Math.Max(1, (int)MathF.Round(half * 2 / 0.27f)), 0.035f, KitMaterial.Timber, wood);
            else m.Quad(KitMaterial.Planks, Times(wood, 0.75f), g.At(-half * 0.55f, rail, 0.012f), g.At(half * 0.55f, rail, 0.012f), g.At(half * 0.55f, top, 0.012f), g.At(-half * 0.55f, top, 0.012f));
            m.Bar(g, wood, -half - 0.03f, rail, half + 0.03f, rail, 0.1f, 0.03f);
            m.Bar(g, wood, -half - 0.03f, top - 0.04f, half + 0.03f, top - 0.04f, 0.1f, 0.035f);
            if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Bar(g, wood, s * (half - 0.04f), y, s * (half - 0.04f), top, 0.09f, 0.025f);
        }
        m.Quad(KitMaterial.Planks, Times(oak, 0.7f), f.At(a, y), f.At(b, y), f.At(b, y, reach), f.At(a, y, reach), f.Right);
        if (clay != 0) m.Quad(KitMaterial.Planks, Times(oak, 0.7f), f.At(a, top - 0.01f, reach), f.At(b, top - 0.01f, reach), f.At(b, top - 0.01f), f.At(a, top - 0.01f), f.Right);
        if (clay != 0) IberianLean(m, f, a - 0.1f, b + 0.1f, top + 0.26f, top - 0.02f, reach + 0.12f, clay, 0.36f);
        else m.Slab(f, KitMaterial.Planks, wood, a - 0.06f, b + 0.06f, top, top + 0.08f, reach + 0.06f, f.Right);
        if (!m.Near) return;
        int brackets = Math.Max(2, (int)MathF.Round(w / 0.9f));
        for (int i = 0; i < brackets; i++)
        {
            float u = a + 0.1f + (w - 0.2f) * i / (brackets - 1);
            m.Beam(KitMaterial.Timber, oak, f.At(u, y - 0.6f, -0.02f), f.At(u, y + 0.02f, reach - 0.06f), 0.1f, 0.12f, false);
        }
    }

    /// <summary>Plaster fallen off, and the stones or bricks under it: an uneven patch.</summary>
    private static void IberianScar(Mason m, in Facade f, float x, float y, float w, float h, KitMaterial core, uint tint, uint skin)
    {
        if (m.Far) return;
        int n = m.Near ? 11 : 5;
        uint worn = Times(Mix(skin, White, 0.3f), 0.84f);
        var edge = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = MathF.Tau * i / n, r = m.Near ? (float)m.Trim.Range(0.55, 1.05) : 0.8f;
            edge[i] = f.At(x + MathF.Cos(a) * w / 2 * r, y + MathF.Sin(a) * h / 2 * r, 0.011f);
        }
        // It is seldom convex, so it is cut like a cake. Around it the lime shows in its thickness.
        Vector3 mid = f.At(x, y, 0.011f), rim = f.Out * 0.008f;
        for (int i = 0; i < n; i++)
        {
            m.Poly(core, tint, [mid, edge[i], edge[(i + 1) % n]]);
            if (m.Near) m.Poly(KitMaterial.Plaster, worn, [mid - rim, mid + (edge[i] - mid) * (1.05f + 0.05f * (i % 3)) - rim, mid + (edge[(i + 1) % n] - mid) * (1.05f + 0.05f * ((i + 1) % n % 3)) - rim]);
        }
    }

    /// <summary>Something green that has climbed a wall from the ground, and spreads where nobody cuts it.</summary>
    /// <param name="edge">Where the wall ends, on whichever side. The stem stands by the nearer one, the leaves go the other way.</param>
    private static void IberianCreeper(Mason m, in Facade f, float x, float top, float wide, float edge, uint bloom = 0)
    {
        if (m.Far) return;
        uint green = Rgb(0.36f, 0.56f, 0.22f);
        float inward = x > 0 ? -1 : 1;
        if (m.Near) m.Beam(KitMaterial.Timber, Rgb(0.7f, 0.62f, 0.55f), f.At(x, 0, 0.043f), f.At(x + inward * 0.1f, top * 0.7f, 0.043f), 0.07f, 0.06f, false);
        int heaps = m.Near ? 16 : 5;
        for (int i = 0; i < heaps; i++)
        {
            float t = MathF.Sqrt((i + 0.5f) / heaps), r = m.Near ? (float)m.Trim.Range(0.24, 0.42) : 0.45f;
            float u = x + inward * wide * 2.2f * Math.Max(0, t - 0.55f) * (m.Near ? (float)m.Trim.Range(0, 1.6) : i % 2 == 0 ? 0.3f : 1.4f), v = top * (0.10f + 0.84f * t) + (m.Near ? (float)m.Trim.Range(-0.15, 0.15) : 0);
            u = Math.Clamp(u, r - edge, edge - r);
            var rim = new Vector3[6];
            for (int k = 0; k < 6; k++) { float a = MathF.Tau * (k + 0.3f * (i % 3)) / 6, q = r * (k % 2 == 0 ? 1 : 0.72f); rim[k] = f.At(u + MathF.Cos(a) * q, v + MathF.Sin(a) * q, 0.012f + 0.004f * (i % 4)); }
            Vector3 mid = f.At(u, v + r * 0.15f, 0.08f + 0.03f * (i % 4));
            for (int k = 0; k < 6; k++) m.Poly(KitMaterial.Thatch, Times(green, 0.74f + 0.13f * ((k + i) % 3)), [rim[k], rim[(k + 1) % 6], mid]);
            if (m.Near && bloom != 0 && i % 2 == 0) m.Taper(KitMaterial.Plaster, bloom, mid.X, mid.Y - 0.05f, mid.Z, 0.12f, 0.12f, 0.06f, 0.06f, 0.1f, true, true);
        }
    }

    /// <summary>
    /// A sign on an iron arm, square to the wall, so that it is read from down the street: the thing
    /// itself, cut out of a board and painted. Nobody here can read.
    /// </summary>
    private static void IberianSign(Mason m, in Facade f, float x, float y, IberianTrade trade, uint dye)
    {
        if (m.Far || trade == IberianTrade.None) return;
        const float reach = 0.8f, drop = 0.14f;
        m.Beam(KitMaterial.Iron, Rgb(0.8f, 0.76f, 0.72f), f.At(x, y, 0), f.At(x, y, reach), 0.04f, 0.05f);
        if (m.Near) m.Beam(KitMaterial.Iron, Rgb(0.8f, 0.76f, 0.72f), f.At(x, y - 0.36f, 0), f.At(x, y - 0.03f, reach * 0.55f), 0.03f, 0.03f, false);
        var g = new Facade(f.At(x, y - drop, reach * 0.54f), f.Out);
        void Cut(uint tint, float at, params Vector2[] p)
        {
            var a = new Vector3[p.Length];
            at *= 0.2f;
            for (int i = 0; i < p.Length; i++) a[i] = g.At(p[i], at);
            m.Poly(KitMaterial.Plaster, tint, a);
            for (int i = 0; i < p.Length; i++) a[i] = g.At(p[^(i + 1)], -at);
            m.Poly(KitMaterial.Plaster, tint, a);
        }
        void Disc(uint tint, float at, float cx, float cy, float rx, float ry, int n = 8)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) p[i] = new(cx + MathF.Cos(MathF.Tau * i / n) * rx, cy + MathF.Sin(MathF.Tau * i / n) * ry);
            Cut(tint, at, p);
        }
        void Bar(uint tint, float at, float x0, float y0, float x1, float y1, float w)
        {
            Vector2 a = new(x0, y0), b = new(x1, y1), n = Vector2.Normalize(new(-(b - a).Y, (b - a).X)) * (w / 2);
            Cut(tint, at, a - n, b - n, b + n, a + n);
        }
        if (m.Middle) { Disc(IberianGood(trade, 0), 0.012f, 0, -0.26f, 0.25f, 0.24f, 6); return; }
        uint pale = Rgb(0.98f, 0.92f, 0.78f), iron = Rgb(0.34f, 0.34f, 0.36f), red = Rgb(0.74f, 0.22f, 0.16f);
        switch (trade)
        {
            case IberianTrade.Baker:
                Disc(Rgb(0.88f, 0.60f, 0.30f), 0.02f, 0, -0.27f, 0.29f, 0.24f, 10);
                Bar(Rgb(0.62f, 0.36f, 0.16f), 0.03f, -0.18f, -0.27f, 0.18f, -0.27f, 0.045f);
                Bar(Rgb(0.62f, 0.36f, 0.16f), 0.034f, 0, -0.43f, 0, -0.11f, 0.045f);
                break;
            case IberianTrade.Potter or IberianTrade.Spicer:
                Cut(trade == IberianTrade.Potter ? Rgb(0.80f, 0.44f, 0.28f) : Rgb(0.90f, 0.70f, 0.24f), 0.02f, new(-0.10f, -0.52f), new(0.10f, -0.52f), new(0.24f, -0.30f), new(0.12f, -0.10f), new(-0.12f, -0.10f), new(-0.24f, -0.30f));
                Bar(pale, 0.03f, -0.16f, -0.30f, 0.16f, -0.30f, 0.06f);
                Bar(Rgb(0.80f, 0.44f, 0.28f), 0.026f, -0.15f, -0.07f, 0.15f, -0.07f, 0.06f);
                break;
            case IberianTrade.Weaver:
                Cut(dye, 0.02f, new(-0.2f, -0.55f), new(0.2f, -0.55f), new(0.2f, -0.03f), new(-0.2f, -0.03f));
                Bar(pale, 0.03f, -0.2f, -0.16f, 0.2f, -0.16f, 0.07f);
                Bar(pale, 0.03f, -0.2f, -0.42f, 0.2f, -0.42f, 0.07f);
                break;
            case IberianTrade.Shoemaker or IberianTrade.Tanner:
                Cut(Rgb(0.50f, 0.28f, 0.16f), 0.02f, new(-0.16f, -0.52f), new(0.24f, -0.52f), new(0.25f, -0.42f), new(0.02f, -0.34f), new(-0.16f, -0.34f));
                Cut(Rgb(0.50f, 0.28f, 0.16f), 0.021f, new(-0.16f, -0.34f), new(0.02f, -0.34f), new(0.04f, -0.05f), new(-0.17f, -0.05f));
                break;
            case IberianTrade.Dyer:
                // Three hanks of yarn.
                for (int i = 0; i < 3; i++) Cut(IberianDyed(i, trade), 0.02f, new(-0.24f + i * 0.17f, -0.50f), new(-0.10f + i * 0.17f, -0.50f), new(-0.13f + i * 0.17f, -0.05f), new(-0.21f + i * 0.17f, -0.05f));
                break;
            case IberianTrade.Bather:
                // A copper tub, and the steam over it.
                Cut(Rgb(0.92f, 0.56f, 0.34f), 0.02f, new(-0.17f, -0.52f), new(0.17f, -0.52f), new(0.26f, -0.26f), new(-0.26f, -0.26f));
                Bar(Rgb(1, 0.76f, 0.50f), 0.03f, -0.28f, -0.27f, 0.28f, -0.27f, 0.05f);
                for (int i = -1; i <= 1; i++) Bar(pale, 0.02f, i * 0.14f - 0.03f, -0.22f, i * 0.14f + 0.03f, -0.06f, 0.05f);
                break;
            case IberianTrade.Host:
                // The sun or the moon, on a board of the innkeeper's colour.
                Disc(dye, 0.02f, 0, -0.29f, 0.3f, 0.3f, 10);
                if (x > 0)
                {
                    for (int i = 0; i < 4; i++) { float a = MathF.PI * i / 4, c = MathF.Cos(a) * 0.24f, d = MathF.Sin(a) * 0.24f; Bar(Rgb(1, 0.80f, 0.30f), 0.03f + i * 0.004f, -c, -0.29f - d, c, -0.29f + d, 0.05f); }
                    Disc(Rgb(1, 0.86f, 0.40f), 0.05f, 0, -0.29f, 0.14f, 0.14f);
                }
                else { Disc(Rgb(0.98f, 0.94f, 0.80f), 0.03f, 0, -0.29f, 0.21f, 0.21f, 10); Disc(dye, 0.04f, 0.09f, -0.25f, 0.17f, 0.17f, 9); }
                break;
            case IberianTrade.Carpenter:
                // A saw.
                Cut(iron, 0.02f, new(-0.26f, -0.22f), new(0.12f, -0.38f), new(0.12f, -0.14f), new(-0.26f, -0.14f));
                Cut(Rgb(0.60f, 0.38f, 0.22f), 0.03f, new(0.10f, -0.42f), new(0.27f, -0.42f), new(0.27f, -0.10f), new(0.10f, -0.10f));
                break;
            case IberianTrade.Smith:
                Bar(iron, 0.02f, -0.2f, -0.48f, 0.12f, -0.12f, 0.07f);
                Bar(iron, 0.03f, 0.0f, -0.05f, 0.24f, -0.24f, 0.16f);
                break;
            case IberianTrade.Fishmonger:
                Disc(Rgb(0.46f, 0.58f, 0.66f), 0.02f, 0.03f, -0.25f, 0.24f, 0.11f);
                Cut(Rgb(0.40f, 0.52f, 0.60f), 0.021f, new(-0.16f, -0.25f), new(-0.32f, -0.13f), new(-0.32f, -0.37f));
                Disc(pale, 0.03f, 0.17f, -0.22f, 0.025f, 0.025f, 5);
                break;
            case IberianTrade.Barber:
                Disc(Rgb(0.92f, 0.76f, 0.40f), 0.02f, 0, -0.27f, 0.25f, 0.25f, 10);
                Disc(Rgb(0.70f, 0.54f, 0.26f), 0.03f, 0, -0.27f, 0.16f, 0.16f, 8);
                break;
            case IberianTrade.Cooper or IberianTrade.Vintner:
                Cut(Rgb(0.66f, 0.42f, 0.26f), 0.02f, new(-0.15f, -0.52f), new(0.15f, -0.52f), new(0.21f, -0.28f), new(0.15f, -0.05f), new(-0.15f, -0.05f), new(-0.21f, -0.28f));
                Bar(iron, 0.03f, -0.19f, -0.18f, 0.19f, -0.18f, 0.035f);
                Bar(iron, 0.03f, -0.19f, -0.39f, 0.19f, -0.39f, 0.035f);
                break;
        }
        if (trade == IberianTrade.Vintner) Disc(red, 0.034f, 0, -0.285f, 0.07f, 0.07f, 6);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Iron, iron, f.At(x, y, reach * 0.54f + s * 0.1f), f.At(x, y - drop - 0.08f, reach * 0.54f + s * 0.1f), 0.015f, 0.015f, false);
    }

    /// <summary>Washing on a line between two points, whatever the household has.</summary>
    private static void IberianWashing(Mason m, Vector3 a, Vector3 b, uint dye, int count)
    {
        if (!m.Near) return;
        Vector3 along = Vector3.Normalize(b - a), sink = new(0, -0.12f, 0);
        m.Beam(KitMaterial.Rope, White, a, (a + b) / 2 + sink, 0.02f, 0.02f, false);
        m.Beam(KitMaterial.Rope, White, (a + b) / 2 + sink, b, 0.02f, 0.02f, false);
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count, w = Vector3.Distance(a, b) / count * (float)m.Trim.Range(0.3, 0.44), h = (float)m.Trim.Range(0.5, 0.95);
            Vector3 p = Vector3.Lerp(a, b, t) + sink * (1 - MathF.Abs(2 * t - 1)), l = p - along * w, r = p + along * w, d = new(0, -h, 0);
            m.Both(KitMaterial.Cloth, i % 3 == 1 ? dye : i % 3 == 2 ? Rgb(0.86f, 0.80f, 0.68f) : Rgb(1, 0.98f, 0.94f), l + d, r + d, r, l);
        }
    }

    /// <summary>What takes the smoke out: 0 the white one with a hood of tiles, 1 a round one with a cap like a pepper pot, 2 a stack of brick.</summary>
    private static void IberianSmoke(Mason m, int kind, float x, float z, float foot, float top, uint lime, uint clay)
    {
        if (kind == 0) { IberianFlue(m, x, z, foot, top, lime, clay); return; }
        if (kind == 2)
        {
            m.Anchor("chimney", new(x, top + 0.25f, z), Vector3.UnitY);
            m.Block(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), x, foot, z, 0.6f, top - foot, 0.5f);
            if (m.Far) return;
            m.Block(KitMaterial.Brick, Rgb(0.9f, 0.82f, 0.74f), x, top - 0.3f, z, 0.74f, 0.12f, 0.64f, Sides.None);
            if (m.Near) m.Block(KitMaterial.Plaster, IberianDark, x, top, z, 0.34f, 0.02f, 0.26f);
            return;
        }
        m.Anchor("chimney", new(x, top + 0.25f, z), Vector3.UnitY);
        if (m.Far) { m.Block(KitMaterial.Plaster, lime, x, foot, z, 0.6f, top - foot, 0.6f); return; }
        m.Lathe(KitMaterial.Plaster, lime, x, z, m.Pick(9, 6, 4), m.Near ? [new(0.36f, foot), new(0.31f, top - 0.5f), new(0.38f, top - 0.47f), new(0.38f, top - 0.40f), new(0.29f, top - 0.37f), new(0.29f, top - 0.18f)] : [new(0.36f, foot), new(0.32f, top - 0.18f)]);
        m.Lathe(KitMaterial.Plaster, Times(lime, 0.94f), x, z, m.Pick(9, 6, 4), [new(0.27f, top - 0.20f), new(0.36f, top - 0.20f), new(0.30f, top - 0.02f), new(0.01f, top + 0.24f)]);
    }
}
