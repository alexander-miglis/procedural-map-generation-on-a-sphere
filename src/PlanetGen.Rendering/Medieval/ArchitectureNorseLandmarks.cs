// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What stands alone in a Norse town or on its shore: beacons, bell towers, runestones and carved gateways.
public static partial class Architecture
{
    /// <summary>
    /// A square boarded stage whose four walls lean in, with stout posts up its corners. Centred on the
    /// local origin.
    /// </summary>
    private static void NorseBatter(Mason m, float half0, float half1, float y0, float y1, uint board, uint post, float thick = 0.3f)
    {
        m.Taper(KitMaterial.Planks, board, 0, y0, 0, 2 * half0, 2 * half0, 2 * half1, 2 * half1, y1 - y0, false);
        if (m.Far) return;
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                m.Beam(KitMaterial.Timber, post, new(sx * half0, y0, sz * half0), new(sx * half1, y1, sz * half1), thick, thick, false, new(sx, 0, 0));
    }

    /// <summary>A breastwork round a square platform, its floor at y: outside, inside and the rail on top.</summary>
    private static void NorseBreast(Mason m, float half, float y, float high, float thick, KitMaterial material, uint tint, uint rail)
    {
        float inner = half - thick;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half, y);
            m.Quad(material, tint, f.At(-half, 0), f.At(half, 0), f.At(half, high), f.At(-half, high));
            m.Quad(material, Times(tint, 0.8f), f.At(inner, 0, -thick), f.At(-inner, 0, -thick), f.At(-inner, high, -thick), f.At(inner, high, -thick));
            m.Quad(material == KitMaterial.Planks ? KitMaterial.Timber : material, rail, f.At(-half, high), f.At(half, high), f.At(inner, high, -thick), f.At(-inner, high, -thick), f.Right);
        }
    }

    /// <summary>A shuttered light in a wall that leans or bends: a small upright box let into it.</summary>
    /// <param name="f">Where the wall is at the foot of the light.</param>
    /// <param name="sunk">How far the wall falls back from there over the height of the light.</param>
    private static void NorseLucarne(Mason m, Facade f, float y, float w, float h, float sunk, KitMaterial frame, uint trim)
    {
        m.Anchor("window", f.At(0, y + h / 2, 0.15f), f.Out);
        if (m.Far) return;
        m.Slab(f, frame, trim, -w / 2 - 0.12f, w / 2 + 0.12f, y - 0.12f, y + h + 0.12f, 0.08f, Vector3.UnitY, -sunk - 0.15f);
        m.Quad(KitMaterial.Glass, White, f.At(-w / 2, y, 0.095f), f.At(w / 2, y, 0.095f), f.At(w / 2, y + h, 0.095f), f.At(-w / 2, y + h, 0.095f));
    }

    /// <summary>
    /// An iron fire basket full of burning pine, its foot at the local origin, and the anchor where its
    /// flames stand.
    /// </summary>
    private static void NorseBasket(Mason m, float r, float h)
    {
        m.Anchor("beacon", new(0, h * 0.95f, 0), Vector3.UnitY);
        uint iron = Rgb(0.62f, 0.56f, 0.52f), ember = Rgb(0.52f, 0.24f, 0.15f);
        if (!m.Near)
        {
            m.Lathe(KitMaterial.Iron, iron, 0, 0, m.Pick(8, 6, 4), [new(0.04f, 0), new(r * 0.62f, 0), new(r, h), new(0.04f, h * 1.12f)], false);
            return;
        }
        m.Lathe(KitMaterial.Iron, iron, 0, 0, 8, [new(0.04f, 0), new(r * 0.62f, 0), new(r * 0.62f, 0.06f), new(0.04f, 0.06f)], false);
        foreach (float t in (ReadOnlySpan<float>)[0.5f, 1])
        {
            float at = r * (0.62f + 0.38f * t) + 0.02f, y = h * t;
            m.Lathe(KitMaterial.Iron, iron, 0, 0, 8, [new(at - 0.05f, y - 0.06f), new(at, y - 0.06f), new(at, y), new(at - 0.05f, y), new(at - 0.05f, y - 0.06f)], false);
        }
        for (int i = 0; i < 8; i++)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * (i + 0.5f) / 8);
            float a = r * 0.56f, b = r * 0.93f;
            m.Beam(KitMaterial.Iron, iron, new(sin * a, 0.03f, cos * a), new(sin * b, h + 0.12f, cos * b), 0.045f, 0.045f, true, new(cos, 0, -sin));
        }
        // Logs charred through, heaped over the rim.
        m.Lathe(KitMaterial.Timber, ember, 0, 0, 7, [new(r * 0.5f, 0.05f), new(r * 0.8f, h * 0.85f), new(0.04f, h * 1.12f)], false);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 0.8f + 0.3f;
            m.Beam(KitMaterial.Timber, ember, new(MathF.Sin(a) * r * 0.75f, h * 0.88f, MathF.Cos(a) * r * 0.75f), new(-MathF.Sin(a) * r * 0.35f, h * (1.15f + 0.04f * i), -MathF.Cos(a) * r * 0.35f), 0.11f, 0.11f);
        }
    }

    /// <summary>
    /// A light for ships. Either a bascule, as at Skagen: a fire basket on the end of a long lever, swung
    /// up over the shore from a timber trestle, with a crate of stones to balance it. Or a beacon tower of
    /// tarred boards or of round rubble, as at Falsterbo, with the fire open to all winds under a small canopy.
    /// </summary>
    private static KitMesh NorseBeacon(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse lighthouse", seed, lod);
        NorseLook c = NorseLook.Of(seed + (seed >> 2) + 2, rng);
        uint turf = NorseTurf(rng), leaf = Times(c.Trim, 0.85f);
        switch (seed & 3)
        {
            case 0: Bascule(false); break;
            case 1: Boarded(); break;
            case 2: Bascule(true); break;
            default: Round(); break;
        }
        m.Mesh.Footprint = new(4.5f, 4.5f);
        return m.Mesh;

        void Bascule(bool mound)
        {
            float side = Chance(rng, 0.5f) ? 1 : -1, foot = mound ? 1.9f : Draw(rng, 2.1f, 2.6f), px = -side * 0.6f, py = foot + Draw(rng, 6.0f, 7.0f), slope = Draw(rng, 1.15f, 1.45f);
            if (mound)
            {
                // A mound of turf in a kerb of boulders, with the fuel kept dry in a cellar under it.
                m.Lathe(KitMaterial.Thatch, turf, 0, 0, m.Pick(16, 10, 7), [new(4.2f, 0), new(3.95f, 0.9f), new(3.3f, 1.65f), new(2.7f, foot), new(0.04f, foot + 0.02f)]);
                if (!m.Far) m.Lathe(KitMaterial.Rubble, c.Stone, 0, 0, m.Pick(16, 10, 7), [new(4.45f, 0), new(4.38f, 0.42f), new(4.0f, 0.55f)]);
                m.Gable(new Facade(new(0, 0, 4.4f), Vector3.UnitX), 2.0f, 1.75f, 0.75f, [new Opening(0, 0, 0.95f, 1.62f, Head.Flat, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.2f, Depth = 0.25f, Tint = leaf, Landmark = true }], KitMaterial.Rubble, c.Stone);
                foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -1, 1, 1.6f, 4.4f), 2.8f, 1.75f, [], KitMaterial.Rubble, c.Stone);
                m.Gable(new Facade(new(0, 0, 1.63f), -Vector3.UnitX), 2.0f, 1.75f, 0.75f, [], KitMaterial.Rubble, c.Stone);
                m.Roof(new RoofPlan(2.0f, 1.6f, 4.4f, 1.75f, 0.75f) { Material = KitMaterial.Thatch, Tint = turf, Thick = 0.2f, Eave = 0.2f, VergeFront = 0.2f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = KitMaterial.Rubble, GableTint = c.Stone });
            }
            else
            {
                const float half = 3.3f;
                for (int s = 0; s < 4; s++)
                    m.Wall(Facade.Around(s, -half, half, -half, half), 2 * half, foot, s != 0 ? [] :
                        [new Opening(0, 0, 1.1f, 1.8f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.24f, Depth = 0.35f, Tint = leaf, Landmark = true }], KitMaterial.Rubble, c.Stone, false);
                m.Block(KitMaterial.Ashlar, c.Dressed, 0, foot, 0, 2 * half + 0.24f, 0.2f, 2 * half + 0.24f, Sides.None);
                foot += 0.2f;
            }

            // Two frames of four legs lean together over it and carry the axle.
            Vector3 Leg(int sx, int sz, float t) => new(px + sx * float.Lerp(2.1f, 0.34f, t), float.Lerp(foot - 0.05f, py + 0.45f, t), sz * float.Lerp(1.7f, 0.6f, t));
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
            {
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, c.Post, Leg(sx, sz, 0), Leg(sx, sz, 1), 0.3f, 0.3f);
                if (m.Far) continue;
                foreach (float t in (ReadOnlySpan<float>)[0.3f, 0.66f]) m.Beam(KitMaterial.Timber, c.Post, Leg(-1, sz, t) - new Vector3(0.22f, 0, 0), Leg(1, sz, t) + new Vector3(0.22f, 0, 0), 0.2f, 0.24f);
                if (!m.Near) continue;
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    m.Beam(KitMaterial.Timber, c.Board, Leg(sx, sz, 0.03f) + new Vector3(0, 0, sz * (0.16f + sx * 0.02f)), Leg(-sx, sz, 0.64f) + new Vector3(0, 0, sz * (0.16f + sx * 0.02f)), 0.1f, 0.16f);
            }
            if (!m.Far)
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (float t in (ReadOnlySpan<float>)[0.36f, 0.72f]) m.Beam(KitMaterial.Timber, c.Post, Leg(sx, -1, t) - new Vector3(0, 0, 0.2f), Leg(sx, 1, t) + new Vector3(0, 0, 0.2f), 0.2f, 0.22f);
            if (!m.Far) m.Beam(KitMaterial.Timber, c.Trim, new(px, py, -1.05f), new(px, py, 1.05f), 0.24f, 0.24f);

            // The lever: a pine trunk, spliced twice, thinner towards the fire.
            Vector3 way = Vector3.Normalize(new Vector3(side, slope, 0)), hub = new(px, py, 0), tip = hub + way * ((3.95f + 0.6f) / MathF.Abs(way.X)), tail = hub - way * (2.7f / MathF.Abs(way.X));
            if (m.Far) m.Beam(KitMaterial.Timber, c.Post, tail, tip, 0.3f, 0.3f);
            else
            {
                Vector3 one = Vector3.Lerp(tail, tip, 0.5f), two = Vector3.Lerp(tail, tip, 0.76f);
                m.Beam(KitMaterial.Timber, c.Trim, tail - way * 0.4f, one + way * 0.5f, 0.36f, 0.36f);
                m.Beam(KitMaterial.Timber, c.Trim, one, two + way * 0.4f, 0.27f, 0.27f);
                m.Beam(KitMaterial.Timber, c.Trim, two, tip + way * 0.25f, 0.18f, 0.18f);
                if (m.Near)
                    foreach (var (at, wide) in ((Vector3, float)[])[(one + way * 0.12f, 0.42f), (one + way * 0.4f, 0.42f), (two + way * 0.1f, 0.33f), (two + way * 0.3f, 0.33f)])
                        m.Beam(KitMaterial.Rope, White, at - way * 0.06f, at + way * 0.06f, wide, wide);
            }

            // The crate of ballast swings under the tail.
            float crate = m.Near ? 1.05f : 1.0f, low = tail.Y - 1.75f;
            m.Block(KitMaterial.Planks, c.Board, tail.X, low, 0, crate, 0.8f, crate, Sides.None);
            if (!m.Far)
            {
                m.Lathe(KitMaterial.Cobble, c.Stone, tail.X, 0, m.Pick(7, 5, 4), [new(0.46f, low + 0.78f), new(0.4f, low + 0.95f), new(0.04f, low + 1.08f)], false);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Rope, White, new(tail.X + sx * 0.46f, low + 0.78f, sz * 0.46f), new(tail.X, tail.Y - 0.1f, sz * 0.12f), 0.05f, 0.05f, false);
            }
            if (m.Near)
                foreach (float y in (ReadOnlySpan<float>)[0.1f, 0.62f]) m.Block(KitMaterial.Timber, c.Post, tail.X, low + y, 0, crate + 0.1f, 0.12f, crate + 0.1f, Sides.None, Vector3.UnitX);

            // The basket hangs plumb from the tip, clear of the pole.
            const float r = 0.44f, high = 0.75f;
            float hang = tip.Y - 2.1f;
            using (m.At(tip.X, hang, 0)) NorseBasket(m, r, high);
            if (!m.Far)
            {
                m.Beam(KitMaterial.Iron, White, new(tip.X, tip.Y, 0), new(tip.X, hang + high + 0.75f, 0), 0.05f, 0.05f, false);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Iron, White, new(tip.X, hang + high + 0.78f, 0), new(tip.X, hang + high - 0.03f, s * (r - 0.01f)), 0.045f, 0.045f, false, Vector3.UnitX);
                // The line it is hauled down by when it wants fuel, made fast to a winch at the foot.
                Vector3 pull = Vector3.Lerp(hub, tip, 0.72f), winch = new(side * 2.45f, foot + 0.6f, 0);
                m.Beam(KitMaterial.Rope, White, winch, pull, 0.045f, 0.045f, false);
                m.Beam(KitMaterial.Timber, c.Board, winch - new Vector3(0, 0, 0.62f), winch + new Vector3(0, 0, 0.62f), 0.26f, 0.26f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, c.Post, winch.X, foot - 0.05f, s * 0.45f, 0.24f, 0.95f, 0.16f, Sides.Bottom);
                if (m.Near) m.Beam(KitMaterial.Timber, c.Post, winch + new Vector3(-0.42f, 0.3f, 0.5f * -side), winch + new Vector3(0.42f, -0.3f, 0.5f * -side), 0.07f, 0.07f);
            }
            if (m.Near)
            {
                // A ladder up the back for whoever greases the axle.
                Vector3 a = new(px, foot, -2.55f), b = new(px, py - 0.2f, -0.95f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, c.Board, a + new Vector3(s * 0.24f, 0, 0), b + new Vector3(s * 0.24f, 0, 0), 0.07f, 0.1f);
                for (int i = 1; i < 14; i++) { Vector3 at = Vector3.Lerp(a, b, i / 14f); m.Beam(KitMaterial.Timber, c.Board, at - new Vector3(0.23f, 0, 0), at + new Vector3(0.23f, 0, 0), 0.05f, 0.05f, false); }
                for (int i = 0; i < 6; i++)
                    m.Beam(KitMaterial.Timber, Times(White, (float)m.Trim.Range(0.7, 1)), new(-side * 2.75f, foot + 0.12f + i / 3 * 0.21f, -1.9f + i % 3 * 0.25f + i / 3 * 0.12f), new(-side * 1.75f, foot + 0.12f + i / 3 * 0.21f, -1.9f + i % 3 * 0.25f + i / 3 * 0.12f), 0.2f, 0.2f);
                Barrel(m, side * 1.85f, foot - 0.02f, 1.75f, 0.3f, 0.8f, c.Post);
            }
        }

        void Boarded()
        {
            float foot = Draw(rng, 2.3f, 3.0f), h = Draw(rng, 11.0f, 13.2f), half = 3.35f, up = Draw(rng, 1.7f, 2.0f), belt = foot + (h - foot) * Draw(rng, 0.45f, 0.6f);
            bool stages = (seed & 4) == 0;
            for (int s = 0; s < 4; s++)
                m.Wall(Facade.Around(s, -half - 0.2f, half + 0.2f, -half - 0.2f, half + 0.2f), 2 * half + 0.4f, foot, s != 0 ? [] :
                    [new Opening(0, 0, 1.15f, 1.95f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.26f, Depth = 0.4f, Tint = leaf, Landmark = true }], KitMaterial.Rubble, c.Stone, false);
            m.Block(KitMaterial.Ashlar, c.Dressed, 0, foot, 0, 2 * half + 0.6f, 0.18f, 2 * half + 0.6f, Sides.None);
            float Half(float y) => float.Lerp(half, up, (y - foot) / (h - foot));
            if (stages)
            {
                // A skirt of shingles halfway keeps the rain off the lower boards.
                float wide = Half(belt), next = wide - 0.45f;
                NorseBatter(m, half, wide, foot + 0.1f, belt, c.Board, c.Post);
                NorseSkirt(m, wide, wide, belt, next, next, belt + 0.75f, 0.4f, c.Shingle, c.Post);
                NorseBatter(m, next, up, belt + 0.45f, h, c.Board, c.Post, 0.26f);
            }
            else NorseBatter(m, half, up, foot + 0.1f, h, c.Board, c.Post);
            for (int s = 0; s < 4; s++)
            {
                float y = s % 2 == 0 ? foot + (belt - foot) * 0.45f : belt + (h - belt) * 0.4f, at = Half(y) - (stages && y > belt ? 0.42f * (h - y) / (h - belt) : 0), lean = (half - up) / (h - foot);
                NorseLucarne(m, Facade.Around(s, -at, at, -at, at), y, 0.55f, 0.85f, lean, KitMaterial.Timber, c.Trim);
                if (!m.Near || stages) continue;
                // Braces let into the boards cross on each face.
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    float y0 = belt - 0.6f, y1 = h - 0.7f, o = 0.03f + t * 0.012f;
                    Vector3 P(float x, float yy) { Facade f = Facade.Around(s, -Half(yy), Half(yy), -Half(yy), Half(yy)); return f.At(x * (Half(yy) - 0.1f), yy, o); }
                    m.Beam(KitMaterial.Timber, c.Post, P(-t, y0), P(t, y1), 0.1f, 0.2f, false);
                }
            }
            Platform(h, up + 0.75f, true);
        }

        void Round()
        {
            float h = Draw(rng, 10.2f, 12.6f), r0 = Draw(rng, 3.5f, 3.8f), r1 = Draw(rng, 2.6f, 2.9f);
            int sides = m.Pick(18, 12, 8);
            float R(float y) => float.Lerp(r0, r1, MathF.Pow(y / h, 0.75f));
            m.Lathe(KitMaterial.Rubble, c.Stone, 0, 0, sides, m.Far ? [new(r0 + 0.3f, 0), new(r1, h)] : [new(r0 + 0.35f, 0), new(r0 + 0.25f, 0.9f), new(R(1.05f), 1.05f), new(R(h * 0.5f), h * 0.5f), new(r1, h)]);
            for (int i = 0; i < 5; i++)
            {
                // The door, and slits that climb round the tower with the stair inside.
                bool door = i == 0;
                float a = i == 0 ? 0 : 0.5f + i * 1.25f, y = door ? 0 : h * (0.2f + 0.15f * i), rr = door ? r0 + 0.35f : R(y);
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                float flat = rr * MathF.Cos(MathF.PI / 18) - 0.02f;
                var f = new Facade(way * flat, new(way.Z, 0, -way.X));
                if (!door) { NorseLucarne(m, f, y, 0.42f, 0.95f, 0.3f, KitMaterial.Ashlar, c.Dressed); continue; }
                m.Anchor("door", way * (rr + 0.1f), way);
                if (m.Far) continue;
                m.Slab(f, KitMaterial.Ashlar, c.Dressed, -0.9f, 0.9f, 0, 2.35f, 0.14f, Vector3.UnitY, -0.9f);
                m.Quad(KitMaterial.Planks, leaf, f.At(-0.55f, 0.02f, 0.155f), f.At(0.55f, 0.02f, 0.155f), f.At(0.55f, 2.0f, 0.155f), f.At(-0.55f, 2.0f, 0.155f), Vector3.UnitY);
                if (m.Near) foreach (float hinge in (ReadOnlySpan<float>)[0.4f, 1.55f]) m.Quad(KitMaterial.Iron, White, f.At(-0.53f, hinge, 0.165f), f.At(0.3f, hinge, 0.165f), f.At(0.3f, hinge + 0.08f, 0.165f), f.At(-0.53f, hinge + 0.08f, 0.165f));
            }
            float mid = h * 0.5f;
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, c.Dressed, 0, 0, sides, [new(R(mid) - 0.02f, mid), new(R(mid) + 0.13f, mid + 0.02f), new(R(mid) + 0.13f, mid + 0.22f), new(R(mid) - 0.05f, mid + 0.26f)]);
            Platform(h, r1 + 0.55f, false);
        }

        // The open platform: a hearth in the middle, a breastwork, and a canopy on posts to keep the rain off the fire.
        void Platform(float y, float half, bool square)
        {
            int posts = square ? 4 : 6;
            float clear = 2.75f, inner = half - 0.22f;
            if (square)
            {
                m.Box(KitMaterial.Planks, c.Post, new(-half - 0.1f, y - 0.22f, -half - 0.1f), new(half + 0.1f, y, half + 0.1f), Sides.None, Vector3.UnitX);
                NorseBreast(m, half, y, 0.95f, 0.12f, KitMaterial.Planks, c.Board, c.Trim);
                if (m.Near)
                    for (int s = 0; s < 4; s++)
                        for (int i = 0; i < 4; i++)
                        {
                            // Struts from the leaning wall carry the edge.
                            Facade f = Facade.Around(s, -half, half, -half, half);
                            float x = (i - 1.5f) * half * 0.5f;
                            m.Beam(KitMaterial.Timber, c.Post, f.At(x, y - 0.95f, -0.78f), f.At(x, y - 0.2f, -0.06f), 0.12f, 0.12f, false);
                        }
            }
            else
            {
                int sides = m.Pick(18, 12, 8);
                // Some towers have their breastwork of timber, standing out over the stone on struts.
                bool boards = (seed & 4) != 0;
                m.Lathe(boards ? KitMaterial.Planks : KitMaterial.Rubble, boards ? c.Board : c.Stone, 0, 0, sides, m.Far ? [new(half - 0.6f, y - 0.6f), new(half, y), new(half, y + 0.95f), new(0.05f, y + 0.95f)]
                    : [new(half - 0.6f, y - 0.7f), new(half, y - 0.05f), new(half, y + 0.95f), new(half - 0.3f, y + 0.95f), new(half - 0.3f, y), new(0.05f, y + 0.02f)]);
                if (boards && m.Near)
                    for (int i = 0; i < sides; i += 2)
                    {
                        var (sin, cos) = MathF.SinCos(MathF.Tau * i / sides);
                        m.Beam(KitMaterial.Timber, c.Trim, new(sin * (half + 0.02f), y - 0.12f, cos * (half + 0.02f)), new(sin * (half + 0.02f), y + 1.02f, cos * (half + 0.02f)), 0.12f, 0.12f, true, new(cos, 0, -sin));
                        m.Beam(KitMaterial.Timber, c.Post, new(sin * (half - 0.62f), y - 1.25f, cos * (half - 0.62f)), new(sin * (half - 0.04f), y - 0.1f, cos * (half - 0.04f)), 0.13f, 0.13f, false);
                    }
                inner = half - 0.15f;
            }
            float floor = m.Far && !square ? y + 0.95f : y;
            m.Block(KitMaterial.Rubble, c.Stone, 0, floor - 0.01f, 0, 1.3f, y + 0.55f - floor, 1.3f);
            using (m.At(0, y + 0.5f, 0)) NorseBasket(m, 0.6f, 0.85f);
            float roof = y + clear;
            for (int i = 0; i < posts; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / posts, away = square ? inner * MathF.Sqrt(2) - 0.12f : inner - 0.02f;
                Vector3 at = new(MathF.Sin(a) * away, 0, MathF.Cos(a) * away);
                float from = square ? y : y + 0.94f;
                if (square) m.Block(KitMaterial.Timber, c.Post, at.X, from - 0.01f, at.Z, 0.22f, roof - from + 0.05f, 0.22f, Sides.Bottom | Sides.Top);
                else m.Lathe(KitMaterial.Timber, c.Post, at.X, at.Z, m.Pick(6, 4, 3), [new(0.13f, from), new(0.12f, roof + 0.05f)], false);
                if (!m.Near || !square) continue;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    Vector3 way = s > 0 ? new(-MathF.Sign(at.X), 0, 0) : new(0, 0, -MathF.Sign(at.Z));
                    m.Beam(KitMaterial.Timber, c.Trim, at + new Vector3(0, roof - 0.75f, 0), at + way * 0.7f + new Vector3(0, roof + 0.02f, 0), 0.1f, 0.12f, false);
                }
            }
            float reach = square ? half + 0.1f : half - 0.05f, rise = Draw(rng, 1.7f, 2.4f);
            if (square)
            {
                m.Hip(KitMaterial.Slate, c.Shingle, 2 * reach - 0.4f, 2 * reach - 0.4f, roof, rise, 0.35f, 0.12f, rise * 0.2f);
                NorseVane(m, roof + rise, 0.8f, c);
                return;
            }
            m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, m.Pick(12, 9, 6), [new(0.05f, roof + 0.02f), new(reach + 0.35f, roof - 0.12f), new(reach + 0.35f, roof + 0.02f), new(0.05f, roof + rise)], false);
            NorseVane(m, roof + rise, 0.8f, c);
        }
    }

    /// <summary>A bronze bell under its headstock, the lip at the local origin.</summary>
    private static void NorseBell(Mason m, float x, float y, float z, float r, uint post)
    {
        if (!m.Near) return;
        m.Lathe(KitMaterial.Plaster, Rgb(0.56f, 0.42f, 0.24f), x, z, 9, [new(r * 0.86f, y), new(r, y), new(r * 0.72f, y + r * 0.7f), new(r * 0.56f, y + r * 1.5f), new(0.03f, y + r * 1.75f)]);
        m.Beam(KitMaterial.Timber, post, new(x, y + r * 1.95f, z - r * 1.3f), new(x, y + r * 1.95f, z + r * 1.3f), r * 0.4f, r * 0.55f);
    }

    /// <summary>
    /// A bell tower that stands by itself, as beside the stave churches: a leaning boarded body with an open
    /// belfry, a slim shaft on raking props, or timber over a stone foot. From 17 to 24 m to the vane.
    /// </summary>
    private static KitMesh NorseBelfry(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse bell tower", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3 + 1, rng);
        int plan = (int)((uint)seed % 3);
        uint leaf = Times(c.Trim, 0.8f);
        float half = plan switch { 0 => 3.1f, 1 => 2.5f, _ => 3.35f }, y, high = Draw(rng, 2.9f, 3.4f);
        if (plan == 0)
        {
            float low = 4.15f, belt = Draw(rng, 4.4f, 5.2f), wide = 3.55f;
            y = belt + Draw(rng, 4.2f, 5.4f);
            m.Block(KitMaterial.Rubble, c.Stone, 0, 0, 0, 2 * low + 0.3f, 0.5f, 2 * low + 0.3f);
            NorseBatter(m, low, wide, 0.48f, belt, c.Board, c.Post, 0.34f);
            NorseSkirt(m, wide, wide, belt, 3.0f, 3.0f, belt + 0.85f, 0.45f, c.Shingle, c.Post);
            NorseBatter(m, 3.0f, 2.65f, belt + 0.5f, y, c.Board, c.Post, 0.3f);
            NorseOutreach(m, 2.65f, 2.65f, y, half - 2.65f, c);
            for (int s = 1; s < 4; s++) NorseLucarne(m, Facade.Around(s, -3.9f, 3.9f, -3.9f, 3.9f), 2.0f, 0.55f, 0.95f, 0.16f, KitMaterial.Timber, c.Trim);
            using (m.At(0, 0, 4.0f)) NorsePortal(m, 2.3f, 2.9f, 2.1f, 0.65f, c, 0.8f);
        }
        else if (plan == 1)
        {
            y = Draw(rng, 9.0f, 10.5f);
            const float shaft = 1.8f, skirt = 5.4f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -shaft, shaft, -shaft, shaft);
                m.Wall(f, 2 * shaft, y, s == 0 ? [new Opening(0, 0, 1.15f, 2.1f, Head.Round, Fill.Door) { FrameTint = c.Trim, Frame = 0.24f, Tint = leaf, Landmark = true }, NorseLight(0, skirt + 2.0f, 0.6f, 1.2f, c.Trim)] : [NorseLight(0, skirt + 2.0f, 0.6f, 1.2f, c.Trim)], KitMaterial.Planks, c.Board);
                if (!m.Far) m.Block(KitMaterial.Timber, c.Post, (s < 2 ? 1 : -1) * (shaft - 0.08f), 0, (s % 3 == 0 ? 1 : -1) * (shaft - 0.08f), 0.36f, y, 0.36f, Sides.Bottom | Sides.Top, Vector3.UnitY);
            }
            // The props: one to each corner and one to the middle of each side but the front, on stones of their own.
            for (int k = 0; k < 8; k++)
            {
                if (k == 0 || (m.Far && k % 2 == 0)) continue;
                var (sin, cos) = MathF.SinCos(MathF.Tau * k / 8);
                float far = k % 2 == 1 ? 4.35f * 1.36f : 4.3f, near = k % 2 == 1 ? shaft * 1.36f : shaft;
                Vector3 foot = new(sin * far, 0.35f, cos * far), head = new(sin * near, skirt - 0.05f, cos * near);
                m.Beam(KitMaterial.Timber, c.Post, foot, head, 0.36f, 0.36f, true, new(sin, 0, cos));
                if (m.Far) continue;
                m.Block(KitMaterial.Rubble, c.Stone, foot.X, 0, foot.Z, 0.9f, 0.45f, 0.9f);
                if (!m.Near) continue;
                // A tie from each prop back to the shaft.
                Vector3 mid = Vector3.Lerp(foot, head, 0.42f);
                m.Beam(KitMaterial.Timber, c.Post, mid + new Vector3(sin, 0, cos) * 0.35f, new(sin * near, mid.Y, cos * near), 0.18f, 0.22f, true, Vector3.UnitY);
            }
            NorseSkirt(m, 2.65f, 2.65f, skirt + 0.28f, shaft, shaft, skirt + 1.7f, 0.5f, c.Shingle, c.Post);
            NorseOutreach(m, shaft, shaft, y, half - shaft, c, 1.5f);
        }
        else
        {
            y = Draw(rng, 7.4f, 9.0f);
            const float body = 2.95f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -body, body, -body, body);
                m.Wall(f, 2 * body, y, s == 0 ? [new Opening(0, 0, 1.5f, 2.5f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.4f, Depth = 0.6f, Tint = leaf, Landmark = true }, NorseSlit(0, y - 3.0f, 0.55f, 1.4f, c)] : [NorseSlit(0, y - 3.0f, 0.55f, 1.4f, c)], KitMaterial.Rubble, c.Stone);
                if (m.Far) continue;
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, KitMaterial.Ashlar, c.Dressed, t > 0 ? body - 0.75f : -body - (s % 2 == 0 ? 0.13f : 0), t > 0 ? body + (s % 2 == 0 ? 0.13f : 0) : -body + 0.75f, 0, y - 0.02f, 0.13f);
            }
            NorseOutreach(m, body, body, y, half - body, c);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.3f, 2.2f, plan switch { 0 => 5.0f, 1 => 2.1f, _ => 3.3f }), Vector3.UnitZ);

        // The belfry: open arches on all four sides, so that the bells carry, and are seen.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half, y);
            NorseArcade(m, f, 2 * half, high, plan == 1 ? 2.4f : 2.0f, high * 0.28f, c, true);
            if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Bar(f, c.Post, t * (half - 0.11f), 0, t * (half - 0.11f), high, 0.22f, s % 2 == 0 ? 0.09f : 0.08f, true);
        }
        m.Quad(KitMaterial.Planks, c.Post, new(-half + 0.1f, y + 0.02f, half - 0.1f), new(half - 0.1f, y + 0.02f, half - 0.1f), new(half - 0.1f, y + 0.02f, -half + 0.1f), new(-half + 0.1f, y + 0.02f, -half + 0.1f), Vector3.UnitX);
        if (m.Near) m.Quad(KitMaterial.Planks, Times(c.Board, 0.6f), new(-half + 0.1f, y + high - 0.02f, -half + 0.1f), new(half - 0.1f, y + high - 0.02f, -half + 0.1f), new(half - 0.1f, y + high - 0.02f, half - 0.1f), new(-half + 0.1f, y + high - 0.02f, half - 0.1f), Vector3.UnitX);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) NorseBell(m, s * half * 0.42f, y + high * 0.36f, 0, s > 0 ? 0.62f : 0.5f, c.Post);

        float top = y + high;
        bool gabled = plan == 0 || (plan == 1 && Chance(rng, 0.4f));
        if (gabled)
        {
            // Gables to front and back, as at Borgund, and a small spire astride.
            float ridge = NorseHall(m, half, half, top, 0.35f, half * Draw(rng, 1.3f, 1.6f), 0, NorseWall.Boards, c, s => s % 2 == 0 ? [NorseLight(0, 1.0f, 0.6f, 1.1f, c.Trim)] : [], 1.4f, 0, 0.55f, 0.6f, true);
            NorseTurret(m, ridge - 1.5f, ridge + 0.2f, [new(0.8f, ridge + 1.7f)], Draw(rng, 2.6f, 3.6f), 0, c, 0);
        }
        else
        {
            float next = half * 0.62f, up = top + (half - next) * 1.3f;
            NorseSkirt(m, half, half, top, next, next, up, 0.5f, c.Shingle, c.Post);
            NorseTurret(m, up - 0.25f, up, [new(next, up + Draw(rng, 1.7f, 2.3f))], Draw(rng, 5.0f, 7.5f), -1, c, 0.7f);
        }
        m.Mesh.Footprint = new(5, 5);
        return m.Mesh;
    }

    // ---- Stones and pillars by the road ---------------------------------------------------------------

    /// <summary>A flat stone set on edge: a convex outline drawn front and back and closed all round. Its middle plane is z = 0 of the local frame.</summary>
    /// <param name="open">Index of an edge that another stone covers, or -1.</param>
    private static void NorseSlabStone(Mason m, ReadOnlySpan<Vector2> outline, float thick, uint tint, int open = -1)
    {
        Span<Vector3> front = stackalloc Vector3[outline.Length], back = stackalloc Vector3[outline.Length];
        for (int i = 0; i < outline.Length; i++)
        {
            front[i] = new(outline[i].X, outline[i].Y, thick / 2);
            back[outline.Length - 1 - i] = new(outline[i].X, outline[i].Y, -thick / 2);
        }
        m.Poly(KitMaterial.Plaster, tint, front);
        m.Poly(KitMaterial.Plaster, Times(tint, 0.9f), back);
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
            if (i == open || (a.Y < 0.01f && b.Y < 0.01f)) continue;
            m.Quad(KitMaterial.Plaster, Times(tint, 0.86f), new(a.X, a.Y, thick / 2), new(a.X, a.Y, -thick / 2), new(b.X, b.Y, -thick / 2), new(b.X, b.Y, thick / 2));
        }
    }

    /// <summary>
    /// The band of runes on a stone: a serpent that runs up one side, over the top and down the other, its
    /// two outlines and the staves of the runes between them painted red.
    /// </summary>
    /// <param name="way">The middle of the band from tail to head.</param>
    private static void NorseRunes(Mason m, Facade f, ReadOnlySpan<Vector2> way, float width, uint red)
    {
        if (m.Far) return;
        if (m.Middle)
        {
            for (int i = 0; i + 1 < way.Length; i++) m.Bar(f, red, way[i].X, way[i].Y, way[i + 1].X, way[i + 1].Y, width * 0.55f, 0.018f + (i & 1) * 0.004f, false, KitMaterial.Plaster);
            return;
        }
        float length = 0;
        int n = way.Length;
        for (int i = 0; i + 1 < n; i++) length += Vector2.Distance(way[i], way[i + 1]);
        Span<Vector2> side = stackalloc Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 along = Vector2.Normalize(way[Math.Min(n - 1, i + 1)] - way[Math.Max(0, i - 1)]);
            side[i] = new Vector2(-along.Y, along.X) * (width / 2);
        }
        for (int i = 0; i + 1 < n; i++)
        {
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector2 a = way[i] + side[i] * s, b = way[i + 1] + side[i + 1] * s;
                m.Bar(f, red, a.X, a.Y, b.X, b.Y, 0.035f, 0.016f + (i & 1) * 0.005f, false, KitMaterial.Plaster, true);
            }
            // Runes: a stave each, and on most of them a twig or two.
            int runes = (int)(Vector2.Distance(way[i], way[i + 1]) / (width * 0.62f));
            for (int k = 0; k < runes; k++)
            {
                float t = (k + 0.5f) / runes;
                Vector2 at = Vector2.Lerp(way[i], way[i + 1], t), up = Vector2.Normalize(Vector2.Lerp(side[i], side[i + 1], t)) * (width * 0.34f), on = new Vector2(up.Y, -up.X);
                m.Bar(f, red, (at - up).X, (at - up).Y, (at + up).X, (at + up).Y, 0.022f, 0.012f, false, KitMaterial.Plaster, true);
                int kind = m.Trim.NextInt(4);
                if (kind == 0) continue;
                Vector2 from = at + up * (kind == 1 ? 0.9f : 0.2f), to = from + on * 0.55f - up * 0.5f;
                m.Bar(f, red, from.X, from.Y, to.X, to.Y, 0.02f, 0.02f, false, KitMaterial.Plaster, true);
            }
        }
        // The serpent's head bites inwards at the end.
        Vector2 last = way[n - 1], dir = Vector2.Normalize(way[n - 1] - way[n - 2]), across = new(-dir.Y, dir.X);
        Vector2[] head = [last - across * width * 0.62f, last + dir * width * 1.25f, last + across * width * 0.62f, last - dir * width * 0.3f];
        var corners = new Vector3[4];
        for (int i = 0; i < 4; i++) corners[i] = f.At(head[i], 0.0145f);
        NorseSkin(m, KitMaterial.Plaster, red, f.Out, corners);
    }

    /// <summary>
    /// What stands at a Norse crossroads: a runestone with its red serpent, a picture stone, a tall stone
    /// cross, or a carved pillar under a little roof.
    /// </summary>
    private static KitMesh NorseWayside(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse wayside stone", seed, lod);
        NorseLook c = NorseLook.Of(seed + (seed >> 2), rng);
        uint granite = Times(Choose(rng, [Rgb(0.60f, 0.59f, 0.58f), Rgb(0.66f, 0.60f, 0.56f), Rgb(0.54f, 0.56f, 0.58f)]), Draw(rng, 0.92f, 1)), red = Rgb(0.72f, 0.17f, 0.12f), black = Rgb(0.20f, 0.18f, 0.18f);
        float side = Chance(rng, 0.5f) ? 1 : -1, scale = Draw(rng, 1.15f, 1.4f), lean = Draw(rng, -0.05f, 0.05f);
        int kind = seed & 3;

        // A low cairn, so that snow and wheels leave the foot of it alone.
        int sides = m.Pick(12, 8, 4);
        m.Lathe(KitMaterial.Cobble, c.Stone, 0, 0, sides, m.Far ? [new(1.65f, 0), new(1.4f, 0.25f), new(0.04f, 0.36f)] : [new(1.65f, 0), new(1.5f, 0.22f), new(0.9f, 0.34f), new(0.04f, 0.36f)]);
        for (int i = 0; i < 9 && m.Near; i++)
        {
            float a = i * MathF.Tau / 9 + (float)m.Trim.Range(-0.2, 0.2), r = (float)m.Trim.Range(0.17, 0.27);
            m.Lathe(KitMaterial.Rubble, Times(c.Stone, (float)m.Trim.Range(0.8, 1)), MathF.Sin(a) * 1.62f, MathF.Cos(a) * 1.62f, 6, [new(r, 0), new(r * 0.95f, r * 0.7f), new(r * 0.5f, r * 1.2f), new(0.02f, r * 1.3f)]);
        }

        if (kind is 0 or 1)
        {
            using var _ = m.Within(Matrix4x4.CreateRotationZ(lean) * Matrix4x4.CreateTranslation(0, 0.1f, 0));
            float thick = 0.34f;
            var f = new Facade(new(0, 0, thick / 2), Vector3.UnitX);
            Vector2 S(float x, float y) => new(x * scale * side, y * scale);
            if (kind == 0)
            {
                // A raised stone, no two edges alike.
                Vector2[] shape = [S(-0.72f, 0), S(0.70f, 0), S(0.78f, 0.9f), S(0.66f, 1.7f), S(0.30f, 2.28f), S(-0.12f, 2.38f), S(-0.55f, 2.02f), S(-0.76f, 1.1f)];
                if (side < 0) Array.Reverse(shape);
                NorseSlabStone(m, shape, thick, granite);
                ReadOnlySpan<Vector2> way = [S(-0.36f, 0.36f), S(-0.56f, 0.55f), S(-0.57f, 1.1f), S(-0.42f, 1.78f), S(-0.08f, 2.14f), S(0.24f, 2.04f), S(0.50f, 1.6f), S(0.59f, 0.95f), S(0.52f, 0.52f), S(0.30f, 0.37f), S(0.10f, 0.41f)];
                NorseRunes(m, f, way, 0.24f * scale, red);
                // A cross with split ends within the coils.
                if (!m.Far)
                {
                    Vector2 mid = S(0.02f, 1.35f);
                    m.Bar(f, red, mid.X, mid.Y - 0.42f * scale, mid.X, mid.Y + 0.36f * scale, 0.075f, 0.02f, false, KitMaterial.Plaster);
                    m.Bar(f, red, mid.X - 0.27f * scale, mid.Y + 0.08f, mid.X + 0.27f * scale, mid.Y + 0.08f, 0.075f, 0.028f, false, KitMaterial.Plaster);
                    if (m.Near) NorseSerpent(f, mid - new Vector2(0, 0.58f * scale), 0.27f * scale, red);
                }
            }
            else
            {
                // A picture stone in the shape Gotland gives them: a round head on a waisted body.
                Vector2[] body = [new(-0.66f * scale, 0), new(0.66f * scale, 0), new(0.52f * scale, 1.6f * scale), new(-0.52f * scale, 1.6f * scale)];
                Vector2[] head = [new(-0.52f * scale, 1.6f * scale), new(0.52f * scale, 1.6f * scale), new(0.76f * scale, 1.8f * scale), new(0.72f * scale, 2.15f * scale), new(0.38f * scale, 2.46f * scale), new(-0.38f * scale, 2.46f * scale), new(-0.72f * scale, 2.15f * scale), new(-0.76f * scale, 1.8f * scale)];
                NorseSlabStone(m, body, thick, granite, 2);
                NorseSlabStone(m, head, thick, granite, 0);
                if (!m.Far)
                {
                    void Line(uint tint, float x0, float y0, float x1, float y1, float w, int layer) => m.Bar(f, tint, x0 * scale, y0 * scale, x1 * scale, y1 * scale, w, 0.02f + layer * 0.006f, false, KitMaterial.Plaster, m.Near);
                    // The ship of the dead under a chequered sail, a rider above, and a plaited border.
                    Line(red, -0.40f, 0.62f, 0.40f, 0.62f, 0.12f, 0); Line(red, -0.40f, 0.62f, -0.50f, 0.94f, 0.06f, 1); Line(red, 0.40f, 0.62f, 0.50f, 0.94f, 0.06f, 1);
                    Line(black, 0, 0.66f, 0, 1.44f, 0.045f, 1);
                    m.Quad(KitMaterial.Plaster, red, f.At(-0.34f * scale, 0.86f * scale, 0.005f), f.At(0.34f * scale, 0.86f * scale, 0.005f), f.At(0.34f * scale, 1.34f * scale, 0.005f), f.At(-0.34f * scale, 1.34f * scale, 0.005f));
                    Line(black, -0.46f, 1.6f, 0.46f, 1.6f, 0.05f, 0);
                    // The rider: horse, legs, man and spear.
                    Line(black, -0.26f, 1.98f, 0.24f, 1.98f, 0.13f, 0); Line(black, 0.22f, 2.0f, 0.40f, 2.18f, 0.08f, 1); Line(red, -0.02f, 2.02f, -0.02f, 2.27f, 0.09f, 1);
                    if (m.Near)
                    {
                        foreach (float x in (ReadOnlySpan<float>)[-0.22f, -0.14f, 0.12f, 0.2f]) Line(black, x, 1.96f, x + 0.03f, 1.74f, 0.035f, 2);
                        Line(red, -0.30f, 2.22f, 0.34f, 2.30f, 0.025f, 3);
                        for (int i = 0; i < 4; i++) { Line(granite, -0.34f, 0.92f + i * 0.12f, 0.34f, 0.92f + i * 0.12f, 0.02f, 0); Line(granite, -0.255f + i * 0.17f, 0.87f, -0.255f + i * 0.17f, 1.33f, 0.02f, 1); }
                        for (int i = 0; i < 4; i++) Line(black, -0.3f + i * 0.2f, 0.66f, -0.3f + i * 0.2f, 0.78f, 0.05f, 2);
                        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) NorseKnot(m, f, s * 0.555f * scale, 0.35f, s * 0.47f * scale, 1.5f * scale, 0.05f, red, 0.003f);
                        NorseKnot(m, f, -0.5f * scale, 0.36f * scale, 0.5f * scale, 0.36f * scale, 0.05f, red, 0.004f);
                    }
                }
            }
        }
        else if (kind == 2)
        {
            // A cross of one stone, as they stand where the law was first read out.
            float h = 3.3f * scale, w = 0.27f, t = 0.13f, arm = h * 0.74f;
            m.Taper(KitMaterial.Ashlar, c.Dressed, 0, 0.2f, 0, 1.5f, 1.2f, 1.3f, 1.0f, 0.36f);
            m.Taper(KitMaterial.Plaster, granite, 0, 0.55f, 0, 0.78f, 0.36f, 2 * w, 2 * t, arm - 0.7f, false);
            m.Box(KitMaterial.Plaster, granite, new(-w, arm - 0.16f, -t), new(w, h, t), Sides.Bottom);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                m.Box(KitMaterial.Plaster, granite, new(s > 0 ? w : -0.98f, arm - 0.02f, -t), new(s > 0 ? 0.98f : -w, arm + 0.46f, t), s > 0 ? Sides.Left : Sides.Right);
                if (m.Far) continue;
                // The hollows at the crossing are round.
                foreach (int u in (ReadOnlySpan<int>)[-1, 1])
                {
                    float y0 = u > 0 ? arm + 0.46f : arm - 0.02f;
                    Vector3 a = new(s * w, y0, 0), b = new(s * (w + 0.26f), y0, 0), d = new(s * w, y0 + u * (u > 0 ? 0.24f : 0.13f), 0), z = new(0, 0, t - 0.012f);
                    NorseSkin(m, KitMaterial.Plaster, granite, Vector3.UnitZ, [a + z, b + z, d + z]);
                    NorseSkin(m, KitMaterial.Plaster, granite, -Vector3.UnitZ, [a - z, b - z, d - z]);
                    NorseSkin(m, KitMaterial.Plaster, granite, new(s, u, 0), [b + z, b - z, d - z, d + z]);
                }
            }
            if (!m.Far)
            {
                var f = new Facade(new(0, 0, t), Vector3.UnitX);
                m.Bar(f, red, -0.86f, arm + 0.22f, 0.86f, arm + 0.22f, 0.05f, 0.02f, false, KitMaterial.Plaster);
                m.Bar(f, red, 0, arm - 0.1f, 0, h - 0.12f, 0.05f, 0.028f, false, KitMaterial.Plaster);
                if (m.Near)
                {
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) NorseKnot(m, f, s * 0.34f, arm + 0.22f, s * 0.9f, arm + 0.22f, 0.1f, red, 0.03f);
                }
            }
        }
        else
        {
            // A pillar of oak carved on all four sides, with a beast above and a roof to keep the carving dry.
            float h = 3.5f * scale, w = 0.27f;
            m.Taper(KitMaterial.Ashlar, c.Dressed, 0, 0.2f, 0, 1.4f, 1.4f, 1.1f, 1.1f, 0.4f);
            m.Block(KitMaterial.Timber, c.Trim, 0, 0.58f, 0, 2 * w, h - 0.58f, 2 * w, Sides.Bottom, Vector3.UnitY);
            for (int s = 0; s < 4 && m.Near; s++)
            {
                Facade f = Facade.Around(s, -w, w, -w, w);
                NorseKnot(m, f, 0, 0.95f, 0, h - 0.75f, 0.13f, s % 2 == 0 ? c.Post : Rgb(0.9f, 0.3f, 0.2f), 0.002f);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Bar(f, c.Post, t * (w - 0.03f), 0.8f, t * (w - 0.03f), h - 0.6f, 0.06f, s % 2 == 0 ? 0.05f : 0.044f);
                foreach (float y in (ReadOnlySpan<float>)[0.72f, h - 0.62f]) m.Slab(f, KitMaterial.Timber, c.Post, -w - (s % 2 == 0 ? 0.06f : 0), w + (s % 2 == 0 ? 0.06f : 0), y, y + 0.14f, 0.06f);
            }
            m.Roof(new RoofPlan(1.15f, -0.55f, 0.55f, h - 0.1f, 0.72f)
            {
                Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.08f, Eave = 0.22f, VergeFront = 0.25f, VergeBack = 0.25f, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board
            });
            for (int e = 0; e < 2; e++)
            {
                using var _ = m.At(0, 0, 0, e * MathF.PI);
                m.Wall(new Facade(new(0, h - 0.1f, 0.55f), Vector3.UnitX), [new(-0.575f, 0), new(0.575f, 0), new(0, 0.72f)], [], KitMaterial.Planks, c.Board, false);
                if (m.Near) m.Block(KitMaterial.Timber, c.Trim, 0, h + 0.5f, 0.76f, 0.26f, 0.32f, 0.12f);
                using (m.At(0, h + 0.72f, 0.68f)) NorseDragon(m, 0.62f, c.Trim);
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, c.Post, new(s * (w - 0.02f), h - 0.62f, 0.16f), new(s * 0.52f, h - 0.12f, 0.16f), 0.1f, 0.12f, false);
            }
            m.Quad(KitMaterial.Planks, Times(c.Board, 0.7f), new(-0.575f, h - 0.1f, -0.55f), new(0.575f, h - 0.1f, -0.55f), new(0.575f, h - 0.1f, 0.55f), new(-0.575f, h - 0.1f, 0.55f), Vector3.UnitX);
        }
        m.Mesh.Footprint = new(2, 2);
        return m.Mesh;

        // A small beast knotted into a ring, below the cross.
        void NorseSerpent(Facade f, Vector2 at, float r, uint tint)
        {
            const int steps = 14;
            for (int i = 0; i < steps; i++)
            {
                Vector2 P(int k) { float a = MathF.Tau * k / steps; return at + new Vector2(MathF.Sin(a) * r, MathF.Sin(2 * a) * r * 0.5f); }
                Vector2 a = P(i), b = P(i + 1);
                m.Bar(f, tint, a.X, a.Y, b.X, b.Y, 0.05f, 0.03f + (i & 1) * 0.006f, false, KitMaterial.Plaster, true);
            }
        }
    }

    /// <summary>
    /// A gateway raised for a king's homecoming, all of timber: a broad arch between carved jambs under a
    /// steep roof with beasts on it, and a lower way for walkers at either side; or two great carved posts
    /// that carry a beam hung with shields. The road runs along z.
    /// </summary>
    private static KitMesh NorseTriumph(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse triumphal gate", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3 + 2, rng);
        int plan = (int)((uint)seed % 3);
        if (plan == 2) Posts(); else Hall();
        m.Mesh.Footprint = new(8, 4);
        return m.Mesh;

        void Hall()
        {
            float hw = 3.95f, hz = 1.9f, h = Draw(rng, 6.4f, 7.2f), rise = hw * Draw(rng, 1.45f, 1.75f), deep = 2 * hz, wide = 3.3f, low = 3.5f, high = 5.1f, bz = 1.5f;
            // The side roofs run a little way into the hall, so where they meet it they lie this much lower.
            const float tuck = 0.025f;
            Opening way = new(0, 0, 5.0f, 5.4f, Head.Round, Fill.Open) { FrameTint = c.Trim, Frame = m.Far ? 0 : 0.42f, Depth = deep };
            Opening small = new(wide * 0.5f, 0, 1.75f, 2.75f, m.Far ? Head.Flat : Head.Round, Fill.Open) { FrameTint = c.Trim, Frame = m.Far ? 0 : 0.24f, Depth = 2 * bz };
            bool across = plan == 1;
            for (int e = 0; e < 2; e++)
            {
                using var _ = m.At(0, 0, 0, e * MathF.PI);
                var f = new Facade(new(0, 0, hz), Vector3.UnitX);
                Opening hole = e == 0 ? way : way with { Depth = 0 };
                if (across) m.Wall(f, 2 * hw, h, [hole], KitMaterial.Planks, c.Board);
                else m.Gable(f, 2 * hw, h, rise, [hole], KitMaterial.Planks, c.Board);
                m.Wall(Facade.Around(1, -hw, hw, -hz, hz), deep, h, [], KitMaterial.Planks, c.Board);
                if (m.Near)
                {
                    // Beasts wind up both jambs, as on the door at Urnes.
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) NorseKnot(m, f, s * 3.17f, 0.5f, s * 3.17f, h - 0.95f, 0.15f, c.Trim, 0.012f);
                    m.Bar(f, c.Post, -hw, h - 0.14f, hw, h - 0.14f, 0.28f, 0.1f, true);
                    NorseKnot(m, f, -1.9f, 5.95f, 1.9f, 5.95f, 0.13f, c.Trim, 0.07f);
                    if (!across)
                    {
                        NorseGable(m, f, hw, h, rise, c);
                        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) Shield(f, s * hw * 0.36f, h + rise * 0.2f, 0.55f, s > 0 ? 1 : 2);
                    }
                }
                if (!m.Far)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        // Whole pines carry the roof before the wall.
                        m.Block(KitMaterial.Ashlar, c.Dressed, s * (hw - 0.28f), 0, hz + 0.35f, 0.95f, 0.45f, 0.95f);
                        m.Lathe(KitMaterial.Timber, c.Post, s * (hw - 0.28f), hz + 0.35f, m.Pick(7, 6, 4), [new(0.29f, 0.45f), new(0.25f, h - 0.7f), new(0.33f, h - 0.4f), new(0.33f, h - 0.05f), new(0.03f, h - 0.04f)]);
                    }
                // The way for walkers, its wall sloping down with the roof.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    var g = new Facade(new(s > 0 ? hw : -hw - wide, 0, bz), Vector3.UnitX);
                    ReadOnlySpan<Vector2> shape = s > 0 ? [new(0, 0), new(wide, 0), new(wide, low - 0.004f), new(0, high - tuck)] : [new(0, 0), new(wide, 0), new(wide, high - tuck), new(0, low - 0.004f)];
                    m.Wall(g, shape, [e == 0 ? small : small with { Depth = 0 }], KitMaterial.Planks, c.Board, false);
                }
            }
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                using (m.At(s * hw, 0, 0, s * QuarterTurn)) NorsePent(m, bz, wide, low, high, c, NorseWall.Boards, []);
                // The verges of the side roofs, which the lean-to leaves to its neighbours.
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                {
                    float slope = (high - low) / wide;
                    if (!m.Far) NorseSkin(m, KitMaterial.Timber, c.Trim, new(0, 0, e), [new(s * (hw + wide + 0.42f), low - 0.42f * slope, e * bz), new(s * (hw + wide + 0.42f), low - 0.42f * slope + 0.15f, e * bz), new(s * (hw - 0.05f), high + 0.15f, e * bz), new(s * (hw - 0.05f), high, e * bz)], new(-s, slope, 0));
                }
                m.Anchor("torch", new(s * 3.0f, 2.7f, hz + 0.4f), Vector3.UnitZ);
            }
            if (across)
            {
                // The ridge lies across the road, and a turret of two stages stands on it.
                float up = hz + 0.55f, r = up * 1.35f, ridge;
                m.Quad(KitMaterial.Planks, Times(c.Post, 0.75f), new(-hw - 0.3f, h, -up), new(hw + 0.3f, h, -up), new(hw + 0.3f, h, up), new(-hw - 0.3f, h, up), Vector3.UnitZ);
                using (m.At(0, 0, 0, QuarterTurn)) ridge = NorseHall(m, up, hw + 0.3f, h, 1.5f, r, 0, NorseWall.Boards, c, s => s % 2 == 1 ? Row(2, 2 * hw, NorseLight(0, 0.35f, 0.75f, 0.95f, c.Trim)) : [NorseLight(0, 1.1f, 0.6f, 1.2f, c.Trim)], 1.4f, 0, 0.5f, 0.55f, true);
                float crown = NorseTurret(m, ridge - 2.0f, ridge + 0.2f, [new(1.45f, ridge + 2.4f), new(0.95f, ridge + 4.6f)], Draw(rng, 3.6f, 5.0f), 0, c, 0);
                m.Anchor("flag", new(0, crown + 1.3f, 0), Vector3.UnitY);
            }
            else
            {
                NorseRoof(m, new RoofPlan(2 * hw, -hz, hz, h, rise)
                {
                    Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, UnderTint = Times(c.Board, 0.6f), Thick = 0.18f, Eave = 0.6f, VergeFront = 1.0f, VergeBack = 1.0f, Along = 1, Up = 2, GableMaterial = KitMaterial.Planks, GableTint = c.Board
                });
                float slope = rise / hw, peak = h + rise + 0.18f * MathF.Sqrt(1 + slope * slope);
                NorseCrest(m, peak - 0.06f, -hz - 0.7f, hz + 0.7f, 0.9f, c.Post);
                foreach (int e in (ReadOnlySpan<int>)[1, -1]) using (m.At(0, peak - 0.1f, e * (hz + 0.9f), e > 0 ? 0 : MathF.PI)) NorseDragon(m, 1.44f, c.Trim);
                Flagpole(m, 0, peak - 0.2f, 0, 3.0f, c.Post);
            }
        }

        void Posts()
        {
            float h = Draw(rng, 8.4f, 9.6f), x = 3.6f, beam = h - 1.7f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                m.Taper(KitMaterial.Rubble, c.Stone, s * x, 0, 0, 2.3f, 2.6f, 1.7f, 1.9f, 1.3f);
                m.Block(KitMaterial.Timber, c.Trim, s * x, 1.2f, 0, 0.84f, h - 1.2f, 0.84f, Sides.Bottom, Vector3.UnitY);
                using (m.At(s * x, h - 0.15f, 0, s * QuarterTurn)) NorseDragon(m, 2.1f, c.Trim);
                m.Anchor("torch", new(s * x, 3.0f, 0.75f), Vector3.UnitZ);
                for (int k = 0; k < 4 && m.Near; k++)
                {
                    float half = 0.42f;
                    Facade f = Facade.Around(k, s * x - half, s * x + half, -half, half);
                    NorseKnot(m, f, 0, 1.6f, 0, beam - 0.6f, 0.18f, c.Post, 0.004f);
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Bar(f, c.Post, t * (half - 0.05f), 1.35f, t * (half - 0.05f), beam - 0.3f, 0.1f, k % 2 == 0 ? 0.06f : 0.053f, true);
                }
                // A short wall of upright planks ties each post to the houses beside it.
                float x0 = s * (x + 0.4f), x1 = s * 7.6f;
                m.Box(KitMaterial.Rubble, c.Stone, new(Math.Min(x0, x1), 0, -0.45f), new(Math.Max(x0, x1), 0.9f, 0.45f), Sides.Bottom | (s > 0 ? Sides.Left : Sides.Right));
                m.Box(KitMaterial.Planks, c.Board, new(Math.Min(x0, x1 - s * 0.02f), 0.88f, -0.16f), new(Math.Max(x0, x1 - s * 0.02f), 3.3f, 0.16f), Sides.Bottom | (s > 0 ? Sides.Left : Sides.Right));
                if (m.Far) continue;
                using (m.At(s * (x + 2.2f), 0, 0, QuarterTurn))
                    m.Roof(new RoofPlan(0.7f, -1.75f, 1.75f, 3.25f, 0.42f) { Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.08f, Eave = 0.22f, VergeFront = 0.14f, VergeBack = 0.14f, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board });
                m.Block(KitMaterial.Timber, c.Post, s * 7.55f, 0, 0, 0.5f, 3.9f, 0.5f);
                foreach (int e in (ReadOnlySpan<int>)[1, -1])
                    for (int i = 0; i < 2; i++) Shield(new Facade(new(s * (x + 1.35f + i * 1.45f), 2.15f, e * 0.16f), Vector3.UnitX * e), 0, 0, 0.55f, i + (s > 0 ? 1 : 0));
            }
            // Two beams, a row of shields between them, and a roof along the top.
            m.Box(KitMaterial.Timber, c.Post, new(-x - 1.0f, beam - 0.28f, -0.26f), new(x + 1.0f, beam + 0.28f, 0.26f), Sides.None, Vector3.UnitX);
            m.Box(KitMaterial.Timber, c.Post, new(-x, beam - 1.75f, -0.2f), new(x, beam - 1.3f, 0.2f), Sides.Left | Sides.Right, Vector3.UnitX);
            m.Box(KitMaterial.Planks, c.Board, new(-x, beam - 1.32f, -0.1f), new(x, beam - 0.26f, 0.1f), Sides.Left | Sides.Right | Sides.Top | Sides.Bottom);
            foreach (int e in (ReadOnlySpan<int>)[1, -1])
            {
                var f = new Facade(new(0, 0, e * 0.1f), Vector3.UnitX * e);
                if (!m.Far) for (int i = 0; i < 5; i++) Shield(f, (i - 2) * 1.22f, beam - 0.8f, 0.5f, i);
                if (!m.Near) continue;
                NorseKnot(m, new Facade(new(0, 0, e * 0.26f), Vector3.UnitX * e), -x + 0.6f, beam, x - 0.6f, beam, 0.14f, c.Trim, 0.05f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, c.Trim, new(s * (x - 0.3f), beam - 3.0f, e * 0.12f), new(s * (x - 1.5f), beam - 1.7f, e * 0.12f), 0.2f, 0.24f, false);
            }
            using (m.At(0, 0, 0, QuarterTurn))
                NorseRoof(m, new RoofPlan(1.5f, -x + 0.3f, x - 0.3f, beam + 0.26f, 1.1f) { Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.12f, Eave = 0.4f, VergeFront = 0, VergeBack = 0, Sag = -0.5f, Along = 4, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board });
            Flagpole(m, 0, beam + 1.6f, 0, 2.4f, c.Post);
        }

        // A round shield, quartered or ringed in two colours, with an iron boss.
        void Shield(Facade f, float x, float y, float r, int which)
        {
            if (m.Far) return;
            uint one = (which % 3) switch { 0 => Rgb(0.80f, 0.20f, 0.14f), 1 => Rgb(0.95f, 0.78f, 0.36f), _ => Rgb(0.25f, 0.32f, 0.42f) }, two = Rgb(0.94f, 0.90f, 0.82f);
            int sides = m.Pick(12, 8, 4);
            Vector3 P(int i, float rr, float z) { var (sin, cos) = MathF.SinCos(MathF.Tau * i / sides); return f.At(x + cos * rr, y + sin * rr, z); }
            var disc = new Vector3[sides];
            for (int i = 0; i < sides; i++) disc[i] = P(i, r, 0.115f);
            m.Poly(KitMaterial.Planks, one, disc, Vector3.UnitY);
            for (int i = 0; i < sides; i++) m.Quad(KitMaterial.Iron, White, P(i, r, 0), P(i + 1, r, 0), P(i + 1, r, 0.115f), P(i, r, 0.115f));
            if (!m.Near) return;
            int quarter = sides / 4;
            foreach (int q in (ReadOnlySpan<int>)[0, 2])
            {
                var wedge = new Vector3[quarter + 2];
                wedge[0] = f.At(x, y, 0.121f);
                for (int i = 0; i <= quarter; i++) wedge[i + 1] = P(q * quarter + i, r * 0.95f, 0.121f);
                m.Poly(KitMaterial.Planks, two, wedge, Vector3.UnitY);
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 B(int k) { var (sin, cos) = MathF.SinCos(MathF.Tau * k / 6); return f.At(x + cos * r * 0.24f, y + sin * r * 0.24f, 0.121f); }
                m.Poly(KitMaterial.Iron, White, [B(i), B(i + 1), f.At(x, y, 0.225f)]);
            }
        }
    }
}
