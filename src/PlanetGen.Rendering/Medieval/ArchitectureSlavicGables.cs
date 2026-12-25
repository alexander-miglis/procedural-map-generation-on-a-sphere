// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What the houses of a Slav town have in common: walls of brick, wash or logs, and gables that stand before their roofs.
public static partial class Architecture
{
    /// <summary>How a house of brick or plaster ends above the street: its gable is a wall of its own, higher than the roof.</summary>
    private enum SlavicPeak { None, Stepped, Raked, Screen, Keel }

    /// <summary>One household's walls, foot, roof and paint, dealt from its seed: brick most of all, then coloured wash, then round logs.</summary>
    /// <param name="salt">Another for every kind of house, so that they do not all hold the same cards.</param>
    private static NorseHome SlavicHome(int seed, int salt, Rng rng)
    {
        int wall = NorseDeal(seed, salt, 16), roof = NorseDeal(seed, salt + 1, 16), trims = NorseDeal(seed, salt + 2, 4), foot = NorseDeal(seed, salt + 3, 4);
        float worn = Draw(rng, 0.9f, 1);
        uint red = Times(SlavicRed(rng), worn), timber = Times(Choose(rng, [Rgb(0.66f, 0.50f, 0.38f), Rgb(0.52f, 0.42f, 0.35f), Rgb(0.80f, 0.62f, 0.46f)]), worn), chalk = Times(Rgb(1, 0.98f, 0.93f), worn);
        SlavicLook carve = SlavicPainted(rng);
        NorseLook look = NorseLook.Of(seed + salt, rng) with { Post = timber, Trim = carve.Accent };
        NorseStuff stuff = wall switch { 1 or 5 or 8 or 13 => NorseStuff.Round, 2 or 4 or 7 or 10 or 14 => NorseStuff.Plaster, 11 => NorseStuff.FramedBrick, 15 => NorseStuff.Framed, _ => NorseStuff.Brick };
        uint wash = Times(wall switch { 2 => Rgb(1, 0.80f, 0.46f), 7 => Rgb(0.96f, 0.68f, 0.56f), 10 => Rgb(0.68f, 0.82f, 0.72f), _ => Rgb(1, 0.97f, 0.90f) }, worn);
        bool brick = stuff == NorseStuff.Brick, logs = stuff == NorseStuff.Round, white = wall is 4 or 14;
        var main = new NorseCoat(stuff, brick || stuff == NorseStuff.FramedBrick ? red : logs ? carve.Log : wash, timber);
        // On white walls the bricks about the windows are left to show, or they are painted.
        bool bare = white && trims % 2 == 0;
        uint trim = brick ? trims == 3 ? Rgb(1, 0.88f, 0.62f) : chalk : bare ? red : white ? carve.Accent : logs ? carve.Paint : stuff == NorseStuff.Framed ? timber : chalk;
        KitMaterial work = bare ? KitMaterial.Brick : stuff == NorseStuff.Framed ? KitMaterial.Timber : KitMaterial.Plaster;
        var stone = new NorseCoat(NorseStuff.Rubble, look.Stone, timber);
        var bricks = new NorseCoat(NorseStuff.Brick, red, timber);
        var washed = new NorseCoat(NorseStuff.Plaster, chalk, timber);
        NorseCoat low = foot switch { 0 => bricks, 1 => brick ? main : logs ? washed : bricks, 2 => logs ? main : stone, _ => brick ? washed : logs ? stone : main.Stuff == NorseStuff.Plaster ? main with { Tint = Times(wash, 0.86f) } : washed };
        uint edge = brick || white ? timber : trim;
        // Red tiles lead; then shingles, split boards gone silver, and a few roofs of glazed or dark tile and of straw.
        NorseCover cover = roof switch
        {
            1 or 7 or 12 => new(KitMaterial.Slate, Times(Rgb(1, 0.84f, 0.68f), worn), 0.10f, edge), 3 or 9 or 15 => new(KitMaterial.Planks, Times(Rgb(0.95f, 0.95f, 0.97f), worn), 0.08f, edge),
            6 => new(KitMaterial.Slate, Times(Rgb(0.92f, 0.96f, 1), worn), 0.09f, edge), 11 => new(KitMaterial.RoofTile, Times(Rgb(0.56f, 0.74f, 0.52f), worn), 0.10f, edge),
            14 when logs => new(KitMaterial.Thatch, Reed(rng), 0.24f, timber), 5 or 13 or 14 => new(KitMaterial.RoofTile, Times(Rgb(0.80f, 0.62f, 0.56f), worn), 0.10f, edge), 0 or 8 when logs => new(KitMaterial.Slate, Times(Rgb(0.90f, 0.72f, 0.56f), worn), 0.10f, edge),
            _ => new(KitMaterial.RoofTile, Times(Rgb(1, 0.84f, 0.76f), worn), 0.10f, edge)
        };
        SlavicPeak crown = brick ? trims switch { 0 => SlavicPeak.Stepped, 1 => SlavicPeak.Raked, 2 => SlavicPeak.Screen, _ => SlavicPeak.Stepped } : stuff == NorseStuff.Plaster ? trims switch { 0 => SlavicPeak.Keel, 1 => SlavicPeak.Stepped, 2 => SlavicPeak.None, _ => SlavicPeak.Raked } : SlavicPeak.None;
        bool pale = !brick && Chance(rng, 0.7f);
        return new(look, main, low, cover with { EdgeWork = cover.Soft || edge == timber ? KitMaterial.Timber : KitMaterial.Plaster }, trim, work, Choose(rng, [Rgb(0.26f, 0.46f, 0.36f), Rgb(0.30f, 0.46f, 0.72f), Rgb(0.74f, 0.28f, 0.20f), Rgb(0.90f, 0.70f, 0.34f), Rgb(0.60f, 0.42f, 0.30f)]))
        {
            East = true, Crown = crown, Arch = brick ? trims == 3 ? Head.Round : Head.Pointed : stuff == NorseStuff.Plaster && trims % 3 == 0 ? Head.Round : Head.Flat,
            FlueWork = pale ? KitMaterial.Plaster : KitMaterial.Brick, Flue = pale ? chalk : red, Carve = carve with { Roof = new(cover.Material, cover.Tint), Base = low.Material, BaseTint = low.Tint }
        };
    }

    /// <summary>
    /// The part of a gable that stands higher than the roof behind it, with its coping, its blind arches and its pinnacles.
    /// The wall below the slopes, with whatever windows it has, is there already.
    /// </summary>
    /// <param name="f">The gable's wall, y = 0 at the eaves.</param>
    /// <param name="hw">Half its width, past which nothing may reach.</param>
    /// <param name="rise">Of the roof.</param>
    /// <param name="open">The windows, between which the blind arches have to find room.</param>
    private static void SlavicParapet(Mason m, Facade f, float hw, float rise, SlavicPeak kind, in SlavicCoat c, IReadOnlyList<Opening> open, bool pinnacles)
    {
        const float thick = 0.36f;
        bool screen = kind == SlavicPeak.Screen;
        float high = screen ? Math.Clamp(rise * 0.5f, 1.3f, 2.3f) : rise;
        float Line(float x) => screen ? 0 : rise * (1 - MathF.Abs(x) / hw);
        SlavicCoat coat = c;
        if (m.Far)
        {
            float flat = kind == SlavicPeak.Stepped ? hw * 0.2f : 0.04f;
            Vector2[] shape = screen ? [new(-hw, 0), new(hw, 0), new(hw, high + 0.3f), new(-hw, high + 0.3f)]
                : kind == SlavicPeak.Keel ? [new(-hw, 0), new(hw, 0), new(hw * 0.88f, 0.45f * (rise + 0.9f)), new(0, rise + 0.9f), new(-hw * 0.88f, 0.45f * (rise + 0.9f))]
                : [new(-hw, 0), new(hw, 0), new(hw, 0.6f), new(flat, rise + 0.7f), new(-flat, rise + 0.7f), new(-hw, 0.6f)];
            m.Poly(c.Wall, c.Tint, shape.Select(p => f.At(p, 0.01f)).ToArray());
            m.Poly(c.Wall, c.Tint, shape.Reverse().Select(p => f.At(p, 0.01f)).ToArray());
            return;
        }

        // The outline from left to right; straight up and down between two points with the same x.
        var top = new List<Vector2>();
        int panels = hw > 3 ? 7 : 5;
        float wide = 2 * hw / panels;
        void Level(float a, float b, float y) { top.Add(new(a, y)); top.Add(new(b, y)); }
        if (kind == SlavicPeak.Stepped)
            for (int i = 0; i < panels; i++)
            {
                float a = -hw + i * wide, b = a + wide;
                Level(a, b, i == panels / 2 ? rise + 0.95f : Line(Math.Min(MathF.Abs(a), MathF.Abs(b))) + 0.5f);
            }
        else if (kind == SlavicPeak.Raked)
        {
            float shoulder = Math.Min(0.55f, hw * 0.2f), head = Math.Min(0.42f, hw * 0.16f);
            Level(-hw, -hw + shoulder, Line(hw - shoulder) + 0.75f);
            Level(-hw + shoulder, -head, 0); top[^2] = new(-hw + shoulder, Line(hw - shoulder) + 0.42f); top[^1] = new(-head, Line(head) + 0.42f);
            Level(-head, head, rise + 0.95f);
            Level(head, hw - shoulder, 0); top[^2] = new(head, Line(head) + 0.42f); top[^1] = new(hw - shoulder, Line(hw - shoulder) + 0.42f);
            Level(hw - shoulder, hw, Line(hw - shoulder) + 0.75f);
        }
        else if (screen)
        {
            int n = 2 * (int)MathF.Round(2 * hw / 1.5f) + 1;
            for (int i = 0; i < n; i++) Level(-hw + 2 * hw * i / n, -hw + 2 * hw * (i + 1) / n, high + (i % 2 == 0 ? 0.55f : 0));
        }
        else top.AddRange(SlavicCurve(SlavicArch.Keel, 2 * hw - 0.1f, rise + 0.9f, m.Pick(7, 4, 2)).Reverse());

        float proud = m.Near ? 0.022f : 0.02f, mid = (proud - thick) / 2;
        bool tiled = c.Roof.Material == KitMaterial.RoofTile;
        KitMaterial cap = tiled ? KitMaterial.RoofTile : c.TrimWork;
        uint capTint = tiled ? Times(c.Roof.Tint, 0.92f) : c.Trim;
        void Riser(float x, float a, float b)
        {
            if (b - a > 0.01f) m.Quad(coat.Wall, coat.Tint, f.At(x, a, -thick), f.At(x, a, proud), f.At(x, b, proud), f.At(x, b, -thick));
            else if (a - b > 0.01f) m.Quad(coat.Wall, coat.Tint, f.At(x, b, proud), f.At(x, b, -thick), f.At(x, a, -thick), f.At(x, a, proud));
        }
        void Piece(Vector2 a, Vector2 b)
        {
            float low = screen ? 0 : 0.06f, p = Math.Min(a.Y - 0.01f, Math.Max(screen ? 0 : -0.04f, Line(a.X) - low)), q = Math.Min(b.Y - 0.01f, Math.Max(screen ? 0 : -0.04f, Line(b.X) - low));
            m.Quad(coat.Wall, coat.Tint, f.At(a.X, p, proud), f.At(b.X, q, proud), f.At(b, proud), f.At(a, proud));
            m.Quad(coat.Wall, coat.Tint, f.At(b.X, q, -thick), f.At(a.X, p, -thick), f.At(a, -thick), f.At(b, -thick));
            if (m.Near) m.Quad(coat.Wall, coat.Tint, f.At(a.X, p, 0), f.At(b.X, q, 0), f.At(b.X, q, proud), f.At(a.X, p, proud));
            if (m.Middle || kind == SlavicPeak.Keel) m.Quad(cap, capTint, f.At(a, proud), f.At(b, proud), f.At(b, -thick), f.At(a, -thick));
        }
        Riser(top[0].X, 0, top[0].Y);
        for (int i = 0; i + 1 < top.Count; i++)
        {
            Vector2 a = top[i], b = top[i + 1];
            if (b.X - a.X < 0.005f) { Riser(a.X, a.Y, b.Y); continue; }
            if (a.X < -0.01f && b.X > 0.01f) { Vector2 half = new(0, a.Y + (b.Y - a.Y) * -a.X / (b.X - a.X)); Piece(a, half); Piece(half, b); }
            else Piece(a, b);
            if (!m.Near) continue;
            // The coping laps over where the wall steps down, but never over a neighbour's ground.
            bool l = kind != SlavicPeak.Keel && i > 0 && top[i - 1].Y < a.Y, r = kind != SlavicPeak.Keel && i + 2 < top.Count && top[i + 2].Y < b.Y;
            m.Beam(cap, capTint, f.At(a.X - (l ? 0.07f : 0), a.Y + 0.045f, mid), f.At(b.X + (r ? 0.07f : 0), b.Y + 0.045f, mid), thick + 0.2f + i % 2 * 0.02f, 0.09f, kind != SlavicPeak.Keel || a.X * b.X > -0.01f && Math.Min(MathF.Abs(a.X), MathF.Abs(b.X)) < 0.01f, Vector3.Cross(f.Out, f.At(b) - f.At(a)));
        }
        Riser(top[^1].X, top[^1].Y, 0);

        // Blind arches, in the places the windows have left.
        Facade face = new(f.At(0, 0, proud), f.Right);
        SlavicArch arch = kind == SlavicPeak.Keel ? SlavicArch.Keel : hw * 7 % 2 < 1 ? SlavicArch.Pointed : SlavicArch.Round;
        void Blind(float x, float y0, float y1, float w, SlavicArch head)
        {
            foreach (Opening o in open)
                if (MathF.Abs(o.X - x) < (o.W + w) / 2 + o.Frame + 0.12f && o.Y - o.Frame < y1) y0 = Math.Max(y0, o.Top + o.Frame + 0.22f);
            if (y1 - y0 < w * 1.15f || m.Middle && (y1 - y0) * w < 0.35f) return;
            if (m.Near && y1 - y0 > w * 5.2f)
            {
                float room = y1 - y0;
                SlavicNiche(m, face, x, y0, w, room * 0.47f, head, coat);
                SlavicNiche(m, face, x, y0 + room * 0.53f, w, room * 0.47f, head, coat);
            }
            else SlavicNiche(m, face, x, y0, w, y1 - y0, head, coat);
        }
        if (kind == SlavicPeak.Stepped)
            for (int i = 0; i < panels; i++) Blind(-hw + (i + 0.5f) * wide, 0.3f, top[2 * i].Y - 0.32f, Math.Min(0.85f, wide * 0.55f), arch);
        else if (kind == SlavicPeak.Raked)
            for (int i = -panels / 2; i <= panels / 2; i++) Blind(i * wide * 0.86f, 0.3f, Line(i * wide * 0.86f) + (i == 0 ? 0.55f : 0.02f), wide * 0.42f, arch);
        else if (screen)
            for (int i = 0; i < panels; i++) Blind(-hw + (i + 0.5f) * wide, 0.28f, high - 0.22f, wide * 0.6f, arch);
        else
            foreach (float x in (ReadOnlySpan<float>)[-0.52f, 0, 0.52f]) Blind(x * hw, 0.4f, (rise + 0.9f) * (x == 0 ? 0.74f : 0.50f), hw * 0.3f, arch);
        if (!pinnacles || kind == SlavicPeak.Keel) return;
        void Point(float x, float y) { Vector3 at = f.At(Math.Clamp(x, 0.24f - hw, hw - 0.24f), 0, mid); SlavicPinnacle(m, at.X, at.Z, 0.34f, f.Origin.Y + y - 0.05f, f.Origin.Y + y + 0.5f, 0.85f, coat); }
        if (m.Middle) Point(0, top[top.Count / 2].Y);
        else if (kind == SlavicPeak.Stepped) for (int i = 0; i < panels; i++) Point(-hw + (i + 0.5f) * wide, top[2 * i].Y);
        else foreach (int i in (ReadOnlySpan<int>)[0, top.Count / 2, top.Count - 1]) Point(i == top.Count / 2 ? 0 : top[i].X, top[i].Y);
    }

    /// <summary>
    /// The end of a boarded gable: a carved board that hangs down over the joint of the verges, and the horse's head on the
    /// log that lies along the ridge.
    /// </summary>
    private static void SlavicTowel(Mason m, NorseFrame b, NorseHome c, float verge)
    {
        if (!m.Near || b.Crowned) return;
        using var _ = m.At((b.X0 + b.X1) / 2, 0, 0);
        var f = new Facade(new(0, 0, b.Z1 + verge), Vector3.UnitX);
        SlavicBar(m, f, SlavicPaintwork, c.Carve.Accent, -0.13f, 0.13f, b.Ridge - 1.2f, b.Ridge - 0.12f, -0.02f, 0.075f);
        SlavicHorse(m, b.Ridge + 0.02f, b.Z1 + verge - 0.1f, 1, c.Look.Post);
    }

    /// <summary>A roof bent like the staves of a cask over a gable that looks at the street, instead of a straight one.</summary>
    /// <param name="kind">Barrel, or Keel between neighbours, for it keeps within the walls.</param>
    private static void SlavicBarrelTop(Mason m, NorseFrame b, NorseHome c, float rise, SlavicArch kind, uint field, bool window)
    {
        b.Close();
        float w = b.Width - (b.Blank != Sides.None && !m.Far ? 0.02f : 0);
        using (m.At((b.X0 + b.X1) / 2, 0, 0)) SlavicBarrelRoof(m, w, b.Y, b.Z0, b.Z1, rise, kind, c.Carve, field, window, 0.45f);
        (b.Ridge, b.Slope) = (b.Y + rise, rise / b.Width);
    }
}
