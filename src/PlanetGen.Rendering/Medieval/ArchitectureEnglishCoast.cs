// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The light that monks kept for the ships, long before anybody thought of a lamp behind glass.
public static partial class Architecture
{
    /// <summary>A battlement round an octagon, with a post on every corner where two sides meet.</summary>
    private static void EnglishParapet(Mason m, float r, float y, float thick, KitMaterial wall, uint tint, uint cap, float breast, float merlon)
    {
        if (m.Far)
        {
            MonumentPrism(m, wall, tint, 8, [new(r - 0.45f, y), new(r, y + 0.1f), new(r, y + breast + merlon * 0.6f), new(0.05f, y + breast + merlon * 0.6f)]);
            return;
        }
        float w = (r - thick) * MathF.Tan(MathF.PI / 8), at = (r - thick * 0.42f) / MathF.Cos(MathF.PI / 8);
        for (int i = 0; i < 8; i++)
        {
            EnglishBattlement(m, MonumentSide(i, 8, r, y), -w, w, 0, thick, wall, tint, cap, breast, merlon, false);
            float a = MathF.Tau * (i + 0.5f) / 8;
            using var _ = m.At(MathF.Sin(a) * at, 0, MathF.Cos(a) * at, a);
            m.Block(KitMaterial.Ashlar, cap, 0, y - 0.03f, 0, thick * 1.25f, breast + merlon + 0.16f, thick * 1.05f, m.Near ? Sides.None : Sides.Bottom);
        }
    }

    /// <summary>
    /// A tower with a fire in an iron basket, open to the sea on every side: the buttressed octagon of St Catherine's with
    /// its stone pyramid, the drum on a drum of Hook Head, an octagon with a cresset on its battlement, or a lantern of
    /// eight piers over two stages.
    /// </summary>
    private static KitMesh EnglishLighthouse(int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 1301);
        var m = new Mason("english lighthouse", seed, lod);
        int kind = seed % 4;
        bool limed = seed % 8 >= 4 && kind != 0;
        uint stone = Times(Choose(rng, [Rgb(0.86f, 0.84f, 0.78f), Rgb(0.80f, 0.82f, 0.84f), Rgb(0.94f, 0.88f, 0.76f)]), Draw(rng, 0.94f, 1)), dressed = Times(Mix(stone, White, 0.45f), 0.97f), oak = Oak(rng), paint = Paint(rng);
        KitMaterial wall = limed ? KitMaterial.Plaster : kind == 1 ? KitMaterial.Rubble : KitMaterial.Ashlar;
        uint tint = limed ? Rgb(0.97f, 0.95f, 0.90f) : stone;
        bool round = kind == 1;
        int sides = round ? m.Pick(20, 12, 6) : 8;
        float r = kind switch { 0 => 2.55f, 1 => 4.05f, 2 => 3.3f, _ => 3.7f }, high = Draw(rng, 0, 3) + kind switch { 0 => 16, 1 => 13.5f, 2 => 18, _ => 14 };
        float second = kind switch { 1 => 2.55f, 3 => 2.75f, _ => r * 0.90f }, deck = kind is 1 or 3 ? high + Draw(rng, 5, 7) : high;

        void Body(KitMaterial material, uint shade, ReadOnlySpan<Vector2> profile)
        {
            if (round) m.Lathe(material, shade, 0, 0, sides, profile);
            else MonumentPrism(m, material, shade, 8, profile);
        }
        float Flat(float at) => round ? at * MathF.Cos(MathF.PI / sides) : at;
        float Radius(float y) => y < high ? r + (r * (kind is 1 or 3 ? 0.93f : 0.90f) - r) * y / high : second * (1 - 0.04f * (y - high) / Math.Max(1, deck - high));

        // The stages, each a little narrower than the one below.
        float top1 = Radius(high - 0.01f);
        if (m.Far) Body(wall, tint, [new(r + 0.1f, 0), new(top1, high), new(second, high + 0.02f), new(Radius(deck), deck), new(0.05f, deck + 0.01f)]);
        else
        {
            Body(KitMaterial.Ashlar, dressed, [new(r + 0.32f, 0), new(r + 0.28f, 0.9f), new(Radius(1.2f), 1.2f)]);
            Body(wall, tint, [new(Radius(1.15f), 1.15f), new(Radius(high * 0.55f), high * 0.55f), new(top1, high)]);
            foreach (float u in (ReadOnlySpan<float>)[0.36f, 0.70f])
            {
                float y = high * u, at = Radius(y);
                Body(KitMaterial.Ashlar, dressed, m.Near ? [new(at - 0.02f, y - 0.14f), new(at + 0.12f, y - 0.06f), new(at + 0.12f, y + 0.10f), new(at - 0.02f, y + 0.18f)] : [new(at - 0.02f, y - 0.14f), new(at + 0.12f, y), new(at - 0.02f, y + 0.18f)]);
            }
            if (deck > high)
            {
                // The walk round the foot of the upper stage.
                Body(KitMaterial.Ashlar, dressed, [new(top1 - 0.02f, high - 0.5f), new(top1 + 0.24f, high - 0.1f), new(top1 + 0.24f, high), new(second - 0.1f, high + 0.02f)]);
                if (round) RingBattlement(m, 0, 0, top1 + 0.20f, high, 0.32f, m.Pick(10, 6, 4), wall, tint, dressed, 0.6f, 0.55f);
                else EnglishParapet(m, top1 + 0.20f, high, 0.3f, wall, tint, dressed, 0.5f, 0.5f);
                Body(wall, tint, [new(second, high), new(Radius(deck), deck)]);
            }
        }

        // Light slits up the stair, turning as it turns, and the door towards the land.
        for (int i = 0; i < 7; i++)
        {
            float y = 2.9f + i * (deck - 4.6f) / 6.5f, a = kind == 0 ? MathF.Tau * (i * 3 % 8) / 8 : MathF.Tau * ((round ? i * 2.6f + 1 : i * 3 % 8) / (round ? 12 : 8f)), at = Flat(Radius(y));
            if (MathF.Abs(y + 0.5f - high) < 1.6f && deck > high) y = high + 1.9f;
            at = Flat(Radius(y));
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            var f = new Facade(way * (at - 0.10f) + new Vector3(0, y, 0), new(way.Z, 0, -way.X));
            m.Anchor("window", way * (Radius(y) + 0.2f) + new Vector3(0, y + 0.55f, 0), way);
            if (m.Far) continue;
            float proud = round ? at * (1 / MathF.Cos(MathF.PI / sides) - 1) + 0.16f : 0.16f;
            if (m.Near) m.Slab(f, KitMaterial.Ashlar, dressed, -0.32f, 0.32f, -0.12f, 1.28f, proud);
            m.Quad(KitMaterial.Glass, White, f.At(-0.15f, 0.02f, proud + 0.006f), f.At(0.15f, 0.02f, proud + 0.006f), f.At(0.15f, 1.12f, proud + 0.006f), f.At(-0.15f, 1.12f, proud + 0.006f));
        }
        {
            float at = Flat(Radius(1.3f));
            var f = new Facade(new(0, 0, at - 0.15f), Vector3.UnitX);
            const float proud = 0.62f;
            m.Anchor("door", new(0, 0, Radius(1.3f) + 0.45f), Vector3.UnitZ);
            if (!m.Far)
            {
                using (m.At(0, 0, at - 0.15f)) MonumentCut(m, KitMaterial.Ashlar, dressed, [new(-0.95f, 0), new(0.95f, 0), new(0.95f, 2.35f), new(0, 3.35f), new(-0.95f, 2.35f)], 0, proud, true);
                m.Poly(KitMaterial.Planks, paint, [f.At(-0.55f, 0.02f, proud + 0.012f), f.At(0.55f, 0.02f, proud + 0.012f), f.At(0.55f, 1.6f, proud + 0.012f), f.At(0, 2.35f, proud + 0.012f), f.At(-0.55f, 1.6f, proud + 0.012f)]);
                for (int k = 0; k < 2 && m.Near; k++) m.Quad(KitMaterial.Iron, White, f.At(-0.5f, 0.45f + 0.95f * k, proud + 0.02f), f.At(0.4f, 0.45f + 0.95f * k, proud + 0.02f), f.At(0.4f, 0.53f + 0.95f * k, proud + 0.02f), f.At(-0.5f, 0.53f + 0.95f * k, proud + 0.02f));
                Step(m, 0, at + proud - 0.15f, 1.7f, dressed);
            }
        }

        if (kind == 0)
            // Four great fins, put there when it began to lean.
            for (int i = 0; i < 4; i++)
            {
                using var _ = m.At(0, 0, 0, MathF.Tau * (i + 0.5f) / 4);
                float inner = Radius(0) - 0.25f, tall = high * 0.72f;
                Vector2[] fin = [new(inner, 0), new(4.35f, 0), new(4.2f, tall * 0.30f), new(3.45f, tall * 0.42f), new(3.3f, tall * 0.80f), new(inner - 0.1f, tall)];
                Vector3 P(Vector2 p, float x) => new(x, p.Y, p.X);
                if (m.Far)
                {
                    m.Quad(wall, tint, P(fin[1], -0.42f), P(fin[1], 0.42f), P(fin[4], 0.42f), P(fin[4], -0.42f));
                    m.Quad(wall, tint, P(fin[4], -0.42f), P(fin[4], 0.42f), P(fin[5], 0.42f), P(fin[5], -0.42f));
                    m.Quad(wall, tint, P(fin[1], 0.42f), P(fin[0], 0.42f), P(fin[5], 0.42f), P(fin[4], 0.42f));
                    m.Quad(wall, tint, P(fin[0], -0.42f), P(fin[1], -0.42f), P(fin[4], -0.42f), P(fin[5], -0.42f));
                    continue;
                }
                // Seen from its right side the outline runs the other way round.
                var face = new Vector3[4];
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    // It is hollow at the ledge, so it goes in two pieces.
                    foreach (int[] part in (int[][])[[0, 1, 2, 3], [0, 3, 4, 5]])
                    {
                        for (int k = 0; k < 4; k++) face[k] = P(fin[part[s < 0 ? k : 3 - k]], s * 0.42f);
                        m.Poly(wall, tint, face);
                    }
                }
                for (int k = 1; k < 5; k++) m.Quad(k is 2 or 4 ? KitMaterial.Ashlar : wall, k is 2 or 4 ? dressed : tint, P(fin[k], -0.42f), P(fin[k], 0.42f), P(fin[k + 1], 0.42f), P(fin[k + 1], -0.42f));
            }

        // The deck with its fire.
        float edge = Radius(deck), hearth = deck + 0.75f, fire;
        if (!m.Far) Body(KitMaterial.Ashlar, dressed, [new(edge - 0.02f, deck - 0.65f), new(edge + 0.34f, deck - 0.12f), new(edge + 0.34f, deck + 0.02f), new(0.05f, deck + 0.04f)]);
        if (kind == 2)
        {
            // Nothing over it but the sky: the basket stands on a post, clear of the battlement.
            EnglishParapet(m, edge + 0.30f, deck, 0.35f, wall, tint, dressed, 0.6f, 0.55f);
            float post = deck + 2.3f;
            MonumentPrism(m, KitMaterial.Ashlar, dressed, 8, m.Far ? [new(1.0f, deck), new(0.8f, post), new(0.02f, post)] : [new(1.25f, deck + 0.02f), new(1.15f, deck + 0.7f), new(0.75f, deck + 0.95f), new(0.70f, post - 0.3f), new(0.95f, post - 0.1f), new(0.95f, post), new(0.02f, post + 0.01f)]);
            hearth = post + 0.15f;
        }
        fire = hearth + 0.95f;
        if (m.Far) m.Lathe(KitMaterial.Iron, Rgb(0.5f, 0.45f, 0.42f), 0, 0, 5, [new(0.25f, deck), new(0.7f, fire - 0.05f), new(0.02f, fire - 0.05f)]);
        else
        {
            uint iron = Rgb(0.62f, 0.56f, 0.52f), ember = Rgb(0.42f, 0.24f, 0.16f);
            int bars = m.Pick(10, 6, 0);
            m.Lathe(KitMaterial.Iron, iron, 0, 0, bars, [new(0.16f, kind == 2 ? hearth - 0.2f : deck), new(0.14f, hearth - 0.05f), new(0.52f, hearth + 0.10f), new(0.56f, hearth + 0.20f), new(0.03f, hearth + 0.20f)]);
            m.Lathe(KitMaterial.Timber, ember, 0, 0, m.Pick(7, 5, 0), [new(0.50f, hearth + 0.18f), new(0.58f, fire - 0.35f), new(0.40f, fire - 0.08f), new(0.03f, fire + 0.05f)], false);
            for (int i = 0; i < bars; i++)
            {
                float a = MathF.Tau * i / bars;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                m.Beam(KitMaterial.Iron, iron, way * 0.53f + new Vector3(0, hearth + 0.12f, 0), way * 0.80f + new Vector3(0, fire + 0.05f, 0), 0.05f, 0.05f, m.Near);
            }
            if (m.Near)
                for (int i = 0; i < 6; i++)
                {
                    // Billets of driftwood thrown on top.
                    float a = i * 1.1f;
                    m.Beam(KitMaterial.Timber, i % 2 == 0 ? ember : Rgb(0.62f, 0.44f, 0.32f), new(-0.45f * MathF.Cos(a), fire - 0.24f + 0.05f * i, -0.45f * MathF.Sin(a)), new(0.45f * MathF.Cos(a), fire - 0.14f + 0.05f * i, 0.45f * MathF.Sin(a)), 0.11f, 0.11f);
                }
        }
        m.Anchor("beacon", new(0, fire, 0), Vector3.UnitY);

        if (kind != 2)
        {
            // Eight piers and a pyramid of stone keep the rain off, and leave the light free all round.
            float ring = kind == 1 ? edge - 0.25f : edge - 0.22f, head = deck + (kind == 0 ? 3.4f : 3.8f), rise = kind switch { 0 => 4.6f, 1 => 2.6f, _ => 3.8f };
            for (int i = 0; i < 8; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / 8, at = (ring - (m.Far ? 0.25f : 0)) / MathF.Cos(MathF.PI / 8);
                using var _ = m.At(MathF.Sin(a) * at, 0, MathF.Cos(a) * at, a);
                if (m.Far) m.Lathe(KitMaterial.Ashlar, dressed, 0, 0, 3, [new(0.27f, deck), new(0.27f, head)], false);
                else m.Block(KitMaterial.Ashlar, dressed, 0, deck, 0, 0.42f, head - deck, 0.42f, Sides.Bottom | Sides.Top);
            }
            float side = ring * MathF.Tan(MathF.PI / 8);
            for (int i = 0; i < 8 && !m.Far; i++)
            {
                // A low wall between the piers, and an arch over each gap.
                Facade f = MonumentSide(i, 8, ring + 0.10f, deck);
                using var _ = m.Within(MonumentFrameOf(f, 0, 0));
                m.Block(KitMaterial.Ashlar, tint, 0, 0, -0.12f, 2 * side - 0.25f, 0.70f, 0.24f);
                float half = side - 0.06f;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    if (m.Near) MonumentCut(m, KitMaterial.Ashlar, dressed, s > 0 ? [new(half, head - deck - 0.95f), new(half, head - deck), new(0, head - deck), new(half * 0.55f, head - deck - 0.38f)] : [new(-half, head - deck - 0.95f), new(-half * 0.55f, head - deck - 0.38f), new(0, head - deck), new(-half, head - deck)], -0.22f, 0);
            }
            MonumentPrism(m, KitMaterial.Ashlar, tint, 8, m.Far ? [new(0.05f, head), new(ring + 0.35f, head), new(0.05f, head + rise)]
                : [new(0.05f, head + 0.9f), new(ring - 0.30f, head - 0.02f), new(ring + 0.42f, head - 0.02f), new(ring + 0.42f, head + 0.22f), new(ring + 0.16f, head + 0.34f), new(0.10f, head + rise)]);
            if (m.Near)
                for (int k = 1; k < 4; k++)
                {
                    float u = k / 4.4f, at = (ring + 0.16f) * (1 - u) + 0.1f * u, y = head + 0.34f + (rise - 0.34f) * u;
                    MonumentPrism(m, KitMaterial.Ashlar, dressed, 8, [new(at - 0.05f, y - 0.10f), new(at + 0.07f, y - 0.03f), new(at + 0.05f, y + 0.07f), new(at - 0.12f, y + 0.12f)]);
                }
            using (m.At(0, head + rise - 0.15f, 0)) MonumentCross(m, KitMaterial.Ashlar, dressed, 1.3f, 0.16f, seed % 2);
        }
        Flagpole(m, kind == 2 ? -edge * 0.75f : 0, kind == 2 ? deck + 0.03f : deck + 7.0f, 0, kind == 2 ? 5.2f : 2.4f, oak);
        m.Mesh.Footprint = new(4.45f, 4.45f);
        return m.Mesh;
    }
}
