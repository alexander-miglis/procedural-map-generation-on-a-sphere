using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What an army puts up round its tents.
public static partial class Architecture
{
    // ---- The fire ---------------------------------------------------------------------------------------

    /// <summary>
    /// A ring of stones with burning logs. The one "fire" anchor is where the flames stand; the renderer
    /// draws those, and the smoke. Pots hang high enough for them.
    /// </summary>
    private static void CampFire(Mason m, Rng rng, int form)
    {
        uint wood = CampWood(rng), stone = Times(Choose(rng, [Rgb(0.66f, 0.64f, 0.60f), Rgb(0.74f, 0.68f, 0.58f), Rgb(0.56f, 0.57f, 0.58f)]), Draw(rng, 0.9f, 1));
        uint ember = Rgb(1, 0.40f, 0.10f), ash = Rgb(0.42f, 0.40f, 0.40f);
        float ring = form == 4 ? 0.74f : form == 3 ? 0.46f : 0.60f;
        m.Anchor("fire", new(0, 0.12f, 0), Vector3.UnitY);

        CampHeap(m, KitMaterial.Earth, m.Far ? Mix(ash, Char, 0.6f) : ash, 0, 0, ring * 1.04f, ring * 1.04f, m.Far ? 0.24f : 0.05f, 0.06f, 0, m.Pick(10, 6, 4));
        if (m.Near) CampHeap(m, KitMaterial.Plaster, ember, 0.02f, 0.01f, ring * 0.42f, ring * 0.38f, 0.085f, 0.25f, 0.012f, 7);
        int stones = m.Pick(form == 4 ? 10 : 9, 6, 0);
        for (int i = 0; i < stones; i++)
        {
            float a = MathF.Tau * (i + (m.Near ? (float)m.Trim.Range(-0.18, 0.18) : 0)) / stones;
            CampStone(m, Mix(Times(stone, m.Near ? (float)m.Trim.Range(0.82, 1.0) : 0.92f), Char, 0.18f), MathF.Sin(a) * ring, MathF.Cos(a) * ring, form == 3 ? 0.13f : 0.15f);
        }

        // A log that burns: black where the fire is, still wood at the far end.
        void Burning(Vector3 outer, Vector3 inner, float r)
        {
            Vector3 mid = Vector3.Lerp(outer, inner, 0.4f);
            if (m.Far) { CampTube(m, KitMaterial.Timber, Mix(wood, Char, 0.6f), [inner, outer], [r * 1.5f, 0], 3); return; }
            if (m.Middle) { CampLog(m, Mix(wood, Char, 0.6f), outer, inner, r, r * 0.9f, 4, Mix(Sapwood, Char, 0.5f)); return; }
            CampTube(m, KitMaterial.Timber, Times(wood, 0.8f), [outer, mid], [r, r * 0.98f], 5, Cut.Both, Sapwood);
            CampTube(m, KitMaterial.Timber, Char, [mid, inner], [r * 1.03f, r * 0.8f], 5, Cut.Both, ember);
        }
        switch (form)
        {
            case 0:
            case 3:
            {
                // Leaned together, the way a fire is begun.
                int logs = m.Pick(form == 0 ? 7 : 5, 4, form == 0 ? 0 : 2);
                for (int i = 0; i < logs; i++)
                {
                    var (s, c) = MathF.SinCos(MathF.Tau * (i + 0.3f) / logs);
                    float out_ = ring * 0.78f, up = form == 0 ? 0.46f : 0.34f;
                    Burning(new(s * out_, 0.07f, c * out_), new(-s * 0.05f, up + 0.03f * (i % 3), -c * 0.05f), 0.048f);
                }
                break;
            }
            case 1:
            case 2:
            {
                // Lying like the spokes of a wheel, pushed inwards as they burn away.
                int logs = m.Pick(form == 1 ? 6 : 4, 4, form == 1 ? 2 : 0);
                for (int i = 0; i < logs; i++)
                {
                    var (s, c) = MathF.SinCos(MathF.Tau * (i + 0.15f * (i % 2)) / logs + 0.4f);
                    float out_ = form == 1 ? 0.92f : 0.7f;
                    Burning(new(s * out_, 0.13f, c * out_), new(s * 0.05f, 0.10f + 0.02f * (i % 2), c * 0.05f), form == 1 ? 0.062f : 0.055f);
                }
                break;
            }
            default:
                // Stacked crosswise: a big one, for a whole company.
                for (int layer = 0; layer < m.Pick(4, 2, 1); layer++)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float y = 0.10f + layer * 0.125f, half = 0.50f - 0.03f * layer, off = s * (0.27f - 0.02f * layer);
                        Vector3 a = layer % 2 == 0 ? new(-half, y, off) : new(off, y, -half), b = layer % 2 == 0 ? new(half, y, off) : new(off, y, half);
                        CampLog(m, Mix(wood, Char, m.Near ? 0.85f - 0.15f * layer : 0.7f), a, b, 0.07f, 0.065f, m.Pick(5, 4, 3), Mix(Sapwood, Char, 0.55f));
                    }
                break;
        }

        uint iron = Rgb(0.42f, 0.40f, 0.40f), stew = Rgb(0.46f, 0.30f, 0.18f);
        switch (form)
        {
            case 0:
            {
                // Three poles and a cauldron on a chain.
                const float top = 1.72f;
                for (int i = 0; i < 3; i++)
                {
                    var (s, c) = MathF.SinCos(MathF.Tau * (i + 0.12f) / 3);
                    CampPole(m, wood, new(s * 0.86f, 0, c * 0.86f), new(-s * 0.09f, top + 0.05f * i, -c * 0.09f), 0.028f, 0.02f, m.Pick(5, 3, 3));
                }
                CampRope(m, new(0, top - 0.16f, 0), new(0, 1.02f, 0), 0, 0.012f, KitMaterial.Iron, Wrought);
                Cauldron(new(0, 0.66f, 0), 0.20f, 0.30f);
                if (m.Near) Beside();
                break;
            }
            case 1:
                // Nothing to eat, but something to sit on.
                foreach (var (a, len) in ((float, float)[])[(0.5f, 0.95f), (2.5f, 0.8f), (4.5f, 0.9f)])
                {
                    if (m.Far && a > 1) break;
                    var (s, c) = MathF.SinCos(a);
                    Vector3 mid = new(s * 1.13f, 0.14f, c * 1.13f), along = new Vector3(c, 0, -s) * len / 2;
                    CampLog(m, Times(wood, 0.8f), mid - along, mid + along, 0.145f, 0.14f, m.Pick(9, 6, 4));
                }
                break;
            case 2:
            {
                // Two forked sticks and a joint on the spit.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    CampPole(m, wood, new(s * 0.84f, 0, 0.02f), new(s * 0.80f, 0.92f, 0), 0.03f, 0.026f, m.Pick(5, 3, 3));
                    if (!m.Near) continue;
                    CampTube(m, KitMaterial.Timber, wood, [new(s * 0.805f, 0.84f, 0), new(s * 0.80f, 1.02f, 0.09f)], [0.022f, 0.016f], 4, Cut.Tip);
                    CampTube(m, KitMaterial.Timber, wood, [new(s * 0.805f, 0.84f, 0), new(s * 0.80f, 1.02f, -0.09f)], [0.022f, 0.016f], 4, Cut.Tip);
                }
                if (!m.Far) CampTube(m, KitMaterial.Iron, Wrought, [new(-1.0f, 0.955f, 0), new(1.05f, 0.955f, 0)], [0.012f], 4);
                // A leg of mutton, brown and thin towards the bone.
                CampTube(m, KitMaterial.Hide, Rgb(0.66f, 0.40f, 0.25f), m.Far ? [new(-0.30f, 0.94f, 0), new(0.34f, 0.95f, 0)] : [new(-0.32f, 0.935f, 0), new(-0.24f, 0.93f, 0), new(-0.08f, 0.93f, 0.01f), new(0.10f, 0.945f, 0), new(0.26f, 0.955f, 0)],
                         m.Far ? [0.12f, 0.05f] : [0.055f, 0.118f, 0.142f, 0.095f, 0.036f], m.Pick(8, 5, 3));
                if (m.Near) CampTube(m, KitMaterial.Plaster, Rgb(0.92f, 0.86f, 0.74f), [new(0.24f, 0.962f, 0.012f), new(0.37f, 0.972f, 0.012f)], [0.017f, 0.024f], 5);
                if (m.Near)
                {
                    m.Beam(KitMaterial.Iron, Wrought, new(1.045f, 0.96f, 0), new(1.045f, 0.80f, 0.05f), 0.016f, 0.016f);
                    m.Beam(KitMaterial.Timber, wood, new(1.04f, 0.805f, 0.05f), new(1.16f, 0.805f, 0.05f), 0.03f, 0.03f);
                    Woodpile(-0.75f, -0.92f, 4);
                }
                break;
            }
            case 3:
            {
                // One stick leaned over a small fire, a kettle, and the wood for the night.
                Vector3 tip = new(0.02f, 1.12f, 0);
                CampPole(m, wood, new(-1.02f, 0, -0.35f), tip + new Vector3(0.12f, 0.06f, 0.04f), 0.032f, 0.02f, m.Pick(5, 3, 3));
                if (m.Near) CampPole(m, wood, new(-0.62f, 0, 0.18f), new(-0.52f, 0.60f, -0.16f), 0.024f, 0.02f, 4);
                CampRope(m, tip, tip with { Y = 0.80f }, 0, 0.009f, KitMaterial.Iron, Wrought);
                Cauldron(new(tip.X, 0.55f, tip.Z), 0.15f, 0.22f);
                if (m.Near) Woodpile(0.72f, -0.80f, 6);
                if (!m.Far) CampPot(m, KitMaterial.Planks, Rgb(0.86f, 0.70f, 0.54f), new(0.85f, 0, 0.62f), 0.14f, 0.24f, Rgb(0.10f, 0.13f, 0.14f), false);
                break;
            }
            default:
                // A bar on two trestles with a pot at each end of the fire.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        if (!m.Far) CampPole(m, wood, new(s * 1.02f, 0, t * 0.42f), new(s * 1.02f, 1.48f, -t * 0.06f), 0.03f, 0.024f, m.Pick(5, 3, 3));
                CampLog(m, wood, new(-1.17f, 1.41f, 0), new(1.17f, 1.41f, 0), 0.032f, 0.028f, m.Pick(5, 3, 3));
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    CampRope(m, new(s * 0.36f, 1.39f, 0), new(s * 0.36f, 1.08f, 0), 0, 0.011f, KitMaterial.Iron, Wrought);
                    Cauldron(new(s * 0.36f, 0.80f, 0), s > 0 ? 0.185f : 0.155f, s > 0 ? 0.28f : 0.23f);
                }
                break;
        }

        void Cauldron(Vector3 foot, float r, float h)
        {
            if (m.Far) return;
            CampPot(m, KitMaterial.Iron, iron, foot, r, h, stew, true);
            if (!m.Near) return;
            // Its bail, from ear to ear over the hook.
            float y = foot.Y + h * 0.95f;
            CampTube(m, KitMaterial.Iron, Wrought, [new(foot.X - r * 0.77f, y, foot.Z), new(foot.X - r * 0.5f, y + 0.09f, foot.Z), new(foot.X, y + 0.12f, foot.Z), new(foot.X + r * 0.5f, y + 0.09f, foot.Z), new(foot.X + r * 0.77f, y, foot.Z)], [0.008f], 3, Cut.Open);
        }

        void Beside()
        {
            CampLog(m, Times(wood, 0.8f), new(0.55f, 0.12f, -1.15f), new(1.18f, 0.12f, -0.45f), 0.125f, 0.12f, 8);
            CampPot(m, KitMaterial.Planks, Rgb(0.86f, 0.70f, 0.54f), new(-0.98f, 0, -0.55f), 0.14f, 0.24f, Rgb(0.10f, 0.13f, 0.14f), false);
        }

        void Woodpile(float x, float z, int logs)
        {
            using (m.At(x, 0, z, 0.35f))
                for (int i = 0; i < logs; i++)
                {
                    int row = i < logs - logs / 3 ? 0 : 1, k = row == 0 ? i : i - (logs - logs / 3);
                    float r = 0.05f, off = ((k - (row == 0 ? (logs - logs / 3 - 1) / 2f : (logs / 3 - 1) / 2f))) * 0.105f;
                    CampLog(m, Times(wood, 0.75f + 0.06f * (i % 4)), new(-0.27f + 0.03f * (i % 2), r + row * 0.088f, off), new(0.27f + 0.02f * (i % 3), r + row * 0.088f, off), r, r * 0.92f, 5);
                }
        }
    }

    // ---- Arms at rest ----------------------------------------------------------------------------------

    /// <summary>
    /// Where a company leaves its arms: a rail, a stack of spears, a barrel, a ladder of pegs, a stand with
    /// a man's armour.
    /// </summary>
    private static void WeaponRack(Mason m, Rng rng, int form)
    {
        var (field, charge) = Livery(form);
        uint wood = CampWood(rng), shaft = Rgb(0.95f, 0.80f, 0.62f);
        Arms arms = form switch { 0 => Arms.Cross, 1 => Arms.Chevron, 2 => Arms.Quarterly, 3 => Arms.Pale, _ => Arms.Bend };
        Matrix4x4 Leaning(float x, float y, float z, float tilt, float turn = 0) => Matrix4x4.CreateRotationX(-tilt) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(x, y, z);
        switch (form)
        {
            case 0:
            {
                // Spears against a rail on two posts, shields before them.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(s * 1.16f, 0, -0.12f), new(s * 1.16f, 1.45f, -0.12f), 0.045f, 0.04f);
                if (!m.Far) CampLog(m, wood, new(-1.27f, 1.24f, -0.12f), new(1.27f, 1.24f, -0.12f), 0.035f, 0.035f, m.Pick(6, 3, 3));
                if (m.Near) CampLog(m, wood, new(-1.2f, 0.42f, -0.12f), new(1.2f, 0.42f, -0.12f), 0.03f, 0.03f, 5);
                int spears = m.Pick(7, 5, 3);
                for (int i = 0; i < spears; i++)
                {
                    float x = -0.95f + 1.9f * i / (spears - 1), off = m.Near ? (float)m.Trim.Range(-0.05, 0.05) : 0, tall = 2.05f + 0.08f * (i * 3 % 4);
                    // Against the front of the rail.
                    float lean = (0.33f + off) / 1.24f;
                    Vector3 butt = new(x + off, 0, 0.27f + off);
                    CampSpear(m, shaft, butt, new(x - off * 0.5f, tall, butt.Z - tall * lean), i % 3 == 1 ? 1 : 0, i == 3 ? field : 0);
                }
                int shields = m.Pick(3, 2, 1);
                for (int i = 0; i < shields; i++)
                    CampShield(m, Leaning(shields == 1 ? 0 : -0.75f + 1.5f * i / (shields - 1), 0.31f, 0.42f - 0.02f * i, 0.3f, 0.08f * (i - 1)), 0, i == 1 ? Arms.Pale : arms, i == 1 ? charge : field, i == 1 ? field : charge);
                CampHelmet(m, new(-1.16f, 1.47f, -0.12f), false);
                CampHelmet(m, new(1.16f, 1.47f, -0.12f), true);
                break;
            }
            case 1:
            {
                // Spears stacked upright with their heads together, shields all round.
                int spears = m.Pick(9, 6, 5);
                for (int i = 0; i < spears; i++)
                {
                    var (s, c) = MathF.SinCos(MathF.Tau * (i + 0.2f) / spears);
                    CampSpear(m, shaft, new(s * 0.62f, 0, c * 0.44f), new(-s * 0.16f + c * 0.05f, 2.0f + 0.05f * (i % 3), -c * 0.13f - s * 0.05f), i % 4 == 2 ? 1 : 0, i == 1 ? field : i == 5 ? charge : 0);
                }
                if (m.Near) m.Lathe(KitMaterial.Rope, White, 0, 0, 6, [new(0.01f, 1.55f), new(0.085f, 1.56f), new(0.095f, 1.61f), new(0.085f, 1.66f), new(0.01f, 1.67f)]);
                int shields = m.Pick(4, 3, 2);
                for (int i = 0; i < shields; i++)
                {
                    float a = 0.35f + i * (shields == 4 ? 1.35f : 1.9f);
                    var (s, c) = MathF.SinCos(a);
                    CampShield(m, Leaning(s * 0.72f, 0.46f, c * 0.46f - 0.04f, 0.26f, a), 1, i % 2 == 0 ? arms : Arms.Fess, i % 2 == 0 ? field : charge, i % 2 == 0 ? charge : field);
                }
                CampHelmet(m, new(1.0f, 0.06f, 0.05f), true);
                break;
            }
            case 2:
            {
                // An empty cask full of pole arms, a round shield against it, swords on a cloth.
                CampCask(m, Rgb(0.84f, 0.68f, 0.52f), -0.35f, 0, -0.08f, 0.34f, 0.82f, true, false, m.Far ? 0 : Rgb(0.10f, 0.08f, 0.07f));
                int spears = m.Pick(7, 5, 2);
                for (int i = 0; i < spears; i++)
                {
                    var (s, c) = MathF.SinCos(MathF.Tau * i / spears + 0.5f);
                    float tall = 1.95f + 0.14f * (i * 2 % 5) / 2;
                    CampSpear(m, shaft, new(-0.35f - s * 0.14f, 0.3f, -0.08f - c * 0.14f), new(-0.35f + s * 0.36f, tall, -0.08f + c * 0.24f), i % 2, i == 2 ? field : 0);
                }
                if (!m.Far) CampShield(m, Leaning(-0.28f, 0.36f, 0.40f, 0.22f, 0.15f), 2, arms, field, charge);
                if (!m.Far) CampShield(m, Leaning(0.96f, 0.31f, 0.21f, 0.24f, 0.1f), 0, Arms.Cross, charge, field);
                CampCrate(m, Rgb(0.90f, 0.82f, 0.72f), 0.72f, 0, -0.16f, 0.85f, 0.42f, 0.5f, 0.06f);
                if (m.Near)
                {
                    foreach (float z in (ReadOnlySpan<float>)[-0.25f, -0.10f])
                    {
                        // Swords laid out on the lid.
                        CampBlade(m, Steel, new(0.50f, 0.437f, z), new(1.12f, 0.437f, z + 0.03f), Vector3.UnitZ, 0.05f, 0.018f, 0.05f);
                        m.Beam(KitMaterial.Hide, Rgb(0.7f, 0.55f, 0.45f), new(0.36f, 0.445f, z), new(0.49f, 0.445f, z), 0.028f, 0.026f);
                        m.Beam(KitMaterial.Iron, Wrought, new(0.495f, 0.446f, z - 0.07f), new(0.495f, 0.446f, z + 0.07f), 0.02f, 0.025f);
                    }
                    CampHelmet(m, new(0.42f, 0.42f, 0.0f), false);
                }
                break;
            }
            case 3:
            {
                // A ladder of pegs with the long arms lying across it, helmets on top.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = s * 0.72f;
                    CampPole(m, wood, new(x, 0, -0.05f), new(x, 1.72f, -0.05f), 0.05f, 0.042f);
                    if (m.Far) continue;
                    m.Beam(KitMaterial.Timber, wood, new(x, 0.045f, -0.45f), new(x, 0.045f, 0.45f), 0.1f, 0.09f);
                    if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, wood, new(x, 0.07f, t * 0.38f - 0.02f), new(x, 0.62f, t * 0.03f - 0.05f), 0.05f, 0.05f, false);
                    CampHelmet(m, new(x, 1.74f, -0.05f), s > 0);
                }
                int rows = m.Pick(5, 4, 3);
                for (int i = 0; i < rows; i++)
                {
                    float y = 0.52f + 1.08f * i / (rows - 1), z = 0.055f;
                    if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampTube(m, KitMaterial.Timber, wood, [new(s * 0.72f, y - 0.03f, -0.03f), new(s * 0.72f, y + 0.02f, 0.13f)], [0.016f], 3, Cut.Tip);
                    int way = i % 2 == 0 ? 1 : -1;
                    CampSpear(m, shaft, new(-way * 1.18f, y, z), new(way * 0.98f, y + 0.01f, z), i % 2 == 0 ? 1 : 0);
                }
                CampShield(m, Leaning(0.05f, 0.33f, 0.36f, 0.28f, 0.05f), 0, arms, field, charge);
                if (!m.Far) CampShield(m, Leaning(-0.62f, 0.33f, 0.40f, 0.30f, -0.12f), 0, Arms.Chevron, charge, field);
                break;
            }
            default:
            {
                // One man's harness on a cross of wood: mail, a coat of arms, helmet, sword and shield.
                CampPole(m, wood, new(-0.55f, 0, 0), new(-0.55f, 1.62f, 0), 0.04f, 0.032f);
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, wood, new(-0.55f - 0.32f * s, 0.035f, -0.3f), new(-0.55f + 0.32f * s, 0.035f, 0.3f), 0.08f, 0.066f + 0.004f * s);
                uint mail = Rgb(0.46f, 0.49f, 0.54f);
                using (m.Within(Matrix4x4.CreateScale(1, 1, 0.62f) * Matrix4x4.CreateTranslation(-0.55f, 0, 0)))
                {
                    int sides = m.Pick(10, 5, 4);
                    // Far off the coat is all there is to see of it.
                    m.Lathe(KitMaterial.Cloth, m.Far ? field : mail, 0, 0, sides, m.Far ? [new(0.27f, 0.60f), new(0.2f, 1.44f), new(0.01f, 1.5f)] : m.Middle ? [new(0.01f, 0.62f), new(0.31f, 0.60f), new(0.24f, 1.0f), new(0.20f, 1.42f), new(0.01f, 1.51f)] : [new(0.01f, 0.63f), new(0.31f, 0.60f), new(0.235f, 0.98f), new(0.255f, 1.22f), new(0.20f, 1.42f), new(0.075f, 1.50f), new(0.01f, 1.51f)]);
                }
                if (!m.Far)
                {
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        Vector3 shoulder = new(-0.55f + s * 0.16f, 1.36f, 0), elbow = new(-0.55f + s * 0.40f, 1.26f, 0), cuff = new(-0.55f + s * 0.52f, 1.08f, 0.02f);
                        CampTube(m, KitMaterial.Cloth, mail, m.Near ? [shoulder, elbow, cuff] : [shoulder, cuff], m.Near ? [0.10f, 0.088f, 0.095f] : [0.11f, 0.09f], m.Pick(6, 3, 3), Cut.Both, Rgb(0.12f, 0.11f, 0.11f));
                    }
                    // The surcoat, front and back, a finger's breadth outside the mail; farther off only its front.
                    foreach (int s in m.Near ? (ReadOnlySpan<int>)[1, -1] : [1])
                        CampArms(m, KitMaterial.Cloth, arms, field, charge, (u, v) =>
                        {
                            float y = 0.50f + 0.93f * v, round = y < 0.98f ? float.Lerp(0.33f, 0.245f, Math.Max(0, (y - 0.5f) / 0.48f)) : y < 1.22f ? 0.262f : float.Lerp(0.262f, 0.205f, (y - 1.22f) / 0.21f);
                            float x = (2 * u - 1) * 0.92f * round;
                            return new Vector3(-0.55f + s * x, y, s * (0.62f * MathF.Sqrt(round * round - x * x) + 0.034f));
                        }, m.Pick(3, 2, 1), m.Pick(3, 1, 1));
                }
                CampHelmet(m, new(-0.55f, 1.56f, 0), false);
                CampShield(m, Leaning(0.12f, 0.47f, 0.24f, 0.2f, 0.12f), 1, arms, field, charge);
                // A stool to lean the shield and the spears on.
                if (!m.Far) m.Box(KitMaterial.Planks, wood, new(0.28f, 0.48f, -0.32f), new(1.02f, 0.53f, 0.10f), m.Near ? Sides.None : Sides.Bottom, Vector3.UnitX);
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(0.65f + s * 0.36f, 0, -0.11f + t * 0.2f), new(0.65f + s * 0.27f, 0.49f, -0.11f + t * 0.13f), 0.024f, 0.022f, 3);
                CampSpear(m, shaft, new(1.16f, 0, 0.15f), new(0.98f, 2.12f, -0.33f), 0, field);
                if (m.Near) CampSpear(m, shaft, new(1.04f, 0, 0.22f), new(0.80f, 2.0f, -0.30f), 1);
                if (m.Near)
                {
                    // Gauntlets, and a sword in its sheath across the seat.
                    CampTube(m, KitMaterial.Hide, Rgb(0.5f, 0.36f, 0.3f), [new(0.34f, 0.555f, -0.02f), new(1.10f, 0.555f, -0.10f)], [0.028f, 0.016f], 4);
                    m.Beam(KitMaterial.Iron, Wrought, new(0.33f, 0.56f, -0.12f), new(0.33f, 0.56f, 0.085f), 0.022f, 0.025f);
                    CampTube(m, KitMaterial.Hide, Rgb(0.7f, 0.5f, 0.4f), [new(0.32f, 0.558f, -0.015f), new(0.18f, 0.56f, 0)], [0.016f, 0.022f], 4);
                }
                break;
            }
        }
    }

    // ---- The banner ------------------------------------------------------------------------------------

    /// <summary>A lord's banner on a tall pole: flown from its side, or hung from a cross bar.</summary>
    private static void WarBanner(Mason m, Rng rng, int form)
    {
        var (field, charge) = Livery(form);
        float tall = form switch { 0 => 5.4f, 1 => 5.0f, 2 => 5.8f, 3 => 4.6f, _ => 5.2f } * Draw(rng, 0.97f, 1.04f), wave = Draw(rng, 0, 0.6f);
        uint wood = Rgb(0.90f, 0.74f, 0.56f);
        CampPole(m, wood, new(0, 0, 0), new(0, tall, 0), 0.05f, 0.032f, m.Pick(7, 4, 3));
        // What holds it up: stones, or a cross of beams with stays.
        if (form is 0 or 3) { for (int i = 0; i < m.Pick(7, 4, 0); i++) { var (s, c) = MathF.SinCos(MathF.Tau * i / m.Pick(7, 4, 1)); CampStone(m, Times(Rgb(0.68f, 0.66f, 0.62f), 0.85f + 0.05f * (i % 4)), s * 0.24f, c * 0.24f, 0.17f); } }
        else if (!m.Far)
            for (int i = 0; i < 4; i++)
            {
                var (s, c) = MathF.SinCos(QuarterTurn * i + 0.785f);
                m.Beam(KitMaterial.Timber, wood, new(s * 0.62f, 0.05f, c * 0.62f), new(s * 0.03f, 0.05f, c * 0.03f), 0.1f, 0.1f);
                if (m.Near) m.Beam(KitMaterial.Timber, wood, new(s * 0.52f, 0.08f, c * 0.52f), new(s * 0.03f, 0.95f, c * 0.03f), 0.06f, 0.06f);
            }

        int nu = m.Pick(8, 4, 1), nv = m.Pick(8, 4, 1);
        bool hung = form is 0 or 3;
        if (hung)
        {
            // On a cross bar: always to be read, even in a calm.
            float w = form == 0 ? 1.15f : 1.0f, len = form == 0 ? 2.1f : 1.75f, bar = tall - 0.28f, z = 0.075f;
            CampLog(m, wood, new(-w / 2 - 0.1f, bar, 0.03f), new(w / 2 + 0.1f, bar, 0.03f), 0.024f, 0.024f, m.Pick(6, 3, 3), Gilt);
            int tails = form == 0 ? 3 : 2;
            nu = m.Pick(tails * 2 + (form == 3 ? 4 : 0), form == 0 ? 6 : 4, form == 0 ? 1 : tails);
            CampArms(m, KitMaterial.Cloth, form != 0 ? Arms.Quarterly : m.Far ? Arms.Fess : Arms.Cross, field, charge, (u, v) =>
            {
                // Cut into tongues below, which hang lower than the cloth between them.
                float tooth = 1 - MathF.Abs(2 * (u * tails - MathF.Floor(Math.Min(u * tails, tails - 0.001f))) - 1);
                float low = Math.Clamp((0.3f - v) / 0.3f, 0, 1);
                return new Vector3((u - 0.5f) * w, bar - (1 - v) * len + (1 - tooth) * low * 0.42f, z + 0.07f * (1 + MathF.Sin(4.2f * (1 - v) + wave + 2.2f * u)) * (1 - v));
            }, nu, m.Pick(8, 3, 1));
            if (m.Near)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    // Cords with tassels at the ends of the bar.
                    CampRope(m, new(s * (w / 2 + 0.07f), bar, 0.03f), new(0, tall - 0.04f, 0), 0, 0.009f, KitMaterial.Rope, charge);
                    CampRope(m, new(s * (w / 2 + 0.07f), bar, 0.05f), new(s * (w / 2 + 0.07f), bar - 0.5f, 0.05f), 0, 0.009f, KitMaterial.Rope, charge);
                    m.Lathe(KitMaterial.Rope, charge, s * (w / 2 + 0.07f), 0.05f, 6, [new(0.01f, bar - 0.68f), new(0.032f, bar - 0.68f), new(0.022f, bar - 0.52f), new(0.01f, bar - 0.49f)]);
                }
        }
        else
        {
            float h = form == 1 ? 1.5f : form == 2 ? 1.0f : 1.3f, w = form == 1 ? 1.25f : form == 2 ? 1.95f : 1.3f, top = tall - 0.16f;
            Arms arms = form switch { 1 => m.Far ? Arms.Fess : Arms.Chevron, 2 => Arms.Barry, _ => m.Far ? Arms.Fess : Arms.Lozenge };
            if (form == 2) nv = 6;
            Vector3 Fly(float u, float v)
            {
                float half = form == 2 ? h / 2 * (1 - 0.45f * u) : h / 2, fork = form == 2 ? 0.42f * (MathF.Abs(2 * v - 1) - 1) * Math.Clamp((u - 0.55f) / 0.45f, 0, 1) : 0;
                float x = 0.035f + w * u + fork, sway = 0.13f * MathF.Sin(5.6f * u + wave + 0.7f * v) * MathF.Min(1, 2.2f * u);
                return new Vector3(x * 0.97f, top - h / 2 + (2 * v - 1) * half - 0.10f * u * u - 0.05f * u * (1 - v), sway);
            }
            if (m.Far && form == 2) nv = 2;
            CampArms(m, KitMaterial.Cloth, arms, field, charge, Fly, nu, nv);
            if (form == 4)
            {
                // The long tail of a great lord's banner, from its upper corner.
                Vector3 from = Fly(1, 0.86f);
                CampArms(m, KitMaterial.Cloth, Arms.Plain, charge, charge, (u, v) => from + new Vector3(0.78f * u, (v - 0.4f) * 0.30f * (1 - 0.9f * u) - 0.16f * u * u, 0.09f * MathF.Sin(u * 6 + 1) * u), m.Pick(5, 2, 1), 1);
            }
            if (m.Near)
            {
                // Laced to the pole.
                for (int i = 0; i < 4; i++) { float y = top - h * (0.06f + 0.29f * i); m.Lathe(KitMaterial.Rope, White, 0, 0, 5, [new(0.028f, y - 0.025f), new(0.052f, y), new(0.028f, y + 0.025f)]); }
                CampRope(m, new(0, tall - 0.1f, 0), new(-0.42f, 0.1f, 0.42f), 0.05f, 0.009f);
            }
        }
        // What crowns it: a gilded ball, a spear head, a cross.
        if (m.Far) return;
        m.Lathe(KitMaterial.Plaster, Gilt, 0, 0, m.Pick(8, 4, 3), [new(0.03f, tall - 0.02f), new(0.07f, tall + 0.05f), new(0.03f, tall + 0.12f), new(0.01f, tall + 0.13f)]);
        if (form == 0)
        {
            m.Box(KitMaterial.Plaster, Gilt, new(-0.022f, tall + 0.1f, -0.022f), new(0.022f, tall + 0.46f, 0.022f));
            m.Box(KitMaterial.Plaster, Gilt, new(-0.13f, tall + 0.28f, -0.02f), new(0.13f, tall + 0.325f, 0.02f), Sides.None);
        }
        else CampBlade(m, form is 2 or 4 ? Gilt : Steel, new(0, tall + 0.1f, 0), new(0, tall + 0.46f, 0), Vector3.UnitX, 0.11f, 0.04f);
    }

    // ---- Stakes ----------------------------------------------------------------------------------------

    /// <summary>
    /// Sharpened stakes against horse, 4 m of them along x, their points to the front and at the height of
    /// a horse's chest. Pieces stand side by side round a camp.
    /// </summary>
    private static void Stakes(Mason m, Rng rng, int form)
    {
        uint bark = Times(Choose(rng, [Rgb(0.86f, 0.74f, 0.60f), Rgb(0.74f, 0.66f, 0.58f), Rgb(0.94f, 0.82f, 0.64f)]), Draw(rng, 0.9f, 1)), earth = Rgb(0.92f, 0.86f, 0.78f);

        // Barked wood, and a point hewn white.
        void Spike(Vector3 foot, Vector3 tip, float r, bool free = false)
        {
            Vector3 way = Vector3.Normalize(tip - foot);
            uint skin = Times(bark, m.Near ? (float)m.Trim.Range(0.8, 1.0) : 0.92f);
            if (m.Far)
            {
                if (!free) foot -= way * ((r * 1.3f + 0.005f) / Math.Max(0.35f, way.Y));
                CampTube(m, KitMaterial.Timber, Mix(skin, White, 0.15f), [foot, tip], [r * 1.35f, 0], 3, free ? Cut.Both : Cut.Open);
                return;
            }
            Vector3 neck = tip - way * 0.34f;
            if (free) CampLog(m, skin, foot, neck, r, r * 0.92f, m.Pick(6, 4, 3));
            else
            {
                Vector3 low = foot - way * ((r * 0.9f + 0.005f) / Math.Max(0.35f, way.Y));
                CampTube(m, KitMaterial.Timber, skin, [low, neck], [r, r * 0.92f], m.Pick(6, 4, 3), Cut.Open);
            }
            CampTube(m, KitMaterial.Plaster, Sapwood, [neck, tip], [r * 0.92f, 0], m.Pick(6, 4, 3), Cut.Open);
        }
        float Off(float by) => m.Near ? (float)m.Trim.Range(-by, by) : 0;

        switch (form)
        {
            case 0:
            {
                // One close row, driven in aslant.
                int n = m.Pick(13, 11, 9);
                for (int i = 0; i < n; i++)
                {
                    float x = -1.88f + 3.76f * i / (n - 1);
                    Spike(new(x + Off(0.05f), 0, -0.55f + Off(0.06f)), new(x + Off(0.12f), 1.32f + Off(0.13f), 0.62f + Off(0.1f)), 0.055f);
                }
                if (m.Near) for (int i = 0; i < 6; i++) CampHeap(m, KitMaterial.Earth, earth, -1.7f + 0.68f * i, -0.62f, 0.38f, 0.24f, 0.10f, 0.25f, 0, 7);
                break;
            }
            case 1:
            {
                // A Spanish rider: a beam with spikes through it, standing on their other ends.
                float y = 0.74f;
                CampLog(m, Times(bark, 0.85f), new(-1.98f, y, 0), new(1.98f, y, 0), 0.10f, 0.095f, m.Pick(9, 6, 3));
                int n = m.Pick(12, 8, 6);
                for (int i = 0; i < n; i++)
                {
                    float x = -1.8f + 3.6f * i / (n - 1), s = i % 2 == 0 ? 1 : -1;
                    Vector3 foot = new(x + Off(0.03f), 0, -s * 0.66f), tip = new(x + Off(0.06f), 1.46f + Off(0.05f), s * 0.66f);
                    Spike(foot, tip, 0.038f);
                }
                break;
            }
            case 2:
            {
                // Two ranks behind each other on a low bank, the ditch it came from left to the imagination.
                float[] xs = m.Near ? [-2, -1.6f, -1.1f, -0.4f, 0.3f, 1.0f, 1.55f, 2] : [-2, -1.5f, 1.5f, 2];
                float[] zs = m.Far ? [0.70f, 0, -0.78f] : [0.70f, 0.15f, -0.35f, -0.78f], ys = m.Far ? [0, 0.36f, 0] : [0, 0.36f, 0.32f, 0];
                var bank = new Vector3[xs.Length, zs.Length];
                for (int i = 0; i < xs.Length; i++)
                {
                    // It runs out at both ends, so that the next piece can stand at any angle to it.
                    bool end = i == 0 || i == xs.Length - 1;
                    for (int j = 0; j < zs.Length; j++) bank[i, j] = new(xs[i], end ? 0 : ys[j] * (1 + Off(0.2f)), zs[j] * (end ? 0.8f : 1 + Off(0.08f)));
                }
                m.Sheet(KitMaterial.Earth, earth, bank);
                int n = m.Pick(8, 5, 3);
                for (int rank = 0; rank < 2; rank++)
                    for (int i = 0; i < n - rank; i++)
                    {
                        float x = -1.75f + 3.5f * (i + rank * 0.5f) / (n - 1), z = rank == 0 ? -0.18f : -0.52f;
                        Spike(new(x + Off(0.05f), 0, z), new(x + Off(0.12f), (rank == 0 ? 1.18f : 1.62f) + Off(0.1f), z + 1.02f + Off(0.06f)), 0.055f);
                    }
                break;
            }
            case 3:
            {
                // Crossed pairs with a rail lying in the forks.
                int n = m.Pick(7, 5, 4);
                for (int i = 0; i < n; i++)
                {
                    float x = -1.75f + 3.5f * i / (n - 1);
                    Spike(new(x + Off(0.03f), 0, -0.62f), new(x + 0.05f + Off(0.08f), 1.55f + Off(0.08f), 0.70f), 0.052f);
                    if (!m.Far) Spike(new(x + 0.10f, 0, 0.42f), new(x + 0.02f + Off(0.05f), 1.36f + Off(0.08f), -0.64f), 0.046f);
                }
                CampLog(m, Times(bark, 0.8f), new(-1.97f, 0.88f, -0.02f), new(1.97f, 0.90f, 0.0f), 0.055f, 0.045f, m.Pick(7, 4, 3));
                // Lashed where they cross.
                if (m.Near)
                    for (int i = 0; i < n; i += 2)
                    {
                        float x = -1.72f + 3.5f * i / (n - 1);
                        var loop = new Vector3[7];
                        for (int k = 0; k < 7; k++) { var (s, c) = MathF.SinCos(MathF.Tau * k / 6); loop[k] = new(x + 0.05f * s, 0.86f + 0.095f * c, -0.02f + 0.095f * s); }
                        CampTube(m, KitMaterial.Rope, White, loop, [0.02f], 3);
                    }
                break;
            }
            default:
            {
                // Whole tree tops, not trimmed: an abatis with a few proper stakes in it.
                int n = m.Pick(5, 4, 3);
                for (int i = 0; i < n; i++)
                {
                    float x = -1.55f + 3.1f * i / (n - 1), aim = Off(0.2f);
                    Vector3 foot = new(x, 0.065f, -0.72f), fork = new(x + aim, 0.55f, 0.05f);
                    if (m.Far) CampPole(m, Times(bark, 0.82f), foot with { Y = 0 }, fork, 0.1f, 0.075f);
                    else
                    {
                        // The butt is sawn; at the fork it only parts.
                        CampTube(m, KitMaterial.Timber, Times(bark, 0.82f), [foot, fork], [0.085f, 0.06f], m.Pick(6, 4, 3), Cut.Tip, Times(bark, 0.5f));
                        CampTube(m, KitMaterial.Timber, Times(bark, 0.82f), [foot - Vector3.Normalize(fork - foot) * 0.01f, foot + Vector3.Normalize(fork - foot) * 0.02f], [0.084f], m.Pick(6, 4, 3), Cut.Both, Sapwood);
                    }
                    int arms = m.Pick(4, 2, 1);
                    for (int k = 0; k < arms; k++)
                    {
                        float a = arms == 1 ? (i % 2 == 0 ? 0.4f : -0.4f) : -0.75f + 1.5f * k / (arms - 1), rise = 0.35f + 0.38f * (k % 2) + 0.1f * (i % 2);
                        Vector3 start = Vector3.Lerp(foot, fork, 0.62f + 0.36f * (k % 2));
                        Spike(start, fork + new Vector3(a * 0.62f, rise, 0.62f + Off(0.08f)), 0.036f, true);
                    }
                }
                break;
            }
        }
    }

    // ---- The wagon -------------------------------------------------------------------------------------

    /// <summary>
    /// A supply wagon left standing, its shafts on the ground in front (+z): four wheels or two, under
    /// canvas, or with its load lashed down.
    /// </summary>
    private static void SupplyWagon(Mason m, Rng rng, int form)
    {
        uint wood = Times(Choose(rng, [Rgb(0.90f, 0.78f, 0.64f), Rgb(0.95f, 0.92f, 0.88f), Rgb(0.84f, 0.62f, 0.46f)]), Draw(rng, 0.9f, 1)), frame = Times(wood, 0.8f);
        uint canvas = form switch { 0 => Rgb(1, 0.98f, 0.92f), 1 => Rgb(0.92f, 0.84f, 0.68f), 2 => Rgb(0.96f, 0.95f, 0.92f), 3 => Rgb(0.80f, 0.74f, 0.62f), _ => Rgb(0.86f, 0.80f, 0.66f) };
        bool cart = form == 1;
        float half = 0.64f, floor = cart ? 0.90f : 0.94f, z0 = cart ? -1.25f : -2.3f, z1 = cart ? 1.25f : 0.62f, side = floor + (form == 3 ? 0.62f : 0.42f), hubX = 0.88f, top = side + (form == 3 ? 1.0f : 1.15f);

        // The wheels stand on the ground whatever the body does. The one with an open load has a spoke less in each.
        int fewer = form == 2 ? 1 : 0;
        if (cart) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampWheel(m, wood, new(s * hubX, 0.74f, -0.75f), 0.74f, 12, 14);
        else
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                CampWheel(m, wood, new(s * hubX, 0.60f, -1.62f), 0.60f, 8 - fewer, 10 - fewer);
                CampWheel(m, wood, new(s * hubX, 0.45f, 0.10f), 0.45f, 6, 9 - fewer);
            }

        // A cart without its horse tips forward until its shafts touch the ground.
        Matrix4x4 rest = cart ? Matrix4x4.CreateRotationX(0.255f) * Matrix4x4.CreateTranslation(0, 0.0f, -0.55f) : Matrix4x4.Identity;
        if (cart) rest *= Matrix4x4.CreateTranslation(0, 0.74f - Vector3.Transform(new(0, 0.74f, 0), rest).Y, -0.75f - Vector3.Transform(new(0, 0.74f, 0), rest).Z);
        using (m.Within(rest))
        {
            Body();
            if (form == 4) Lashed(); else if (form == 3) Pitched(); else Tilt();
        }

        void Body()
        {
            if (m.Far)
            {
                // Open above: the canvas begins on its rim.
                m.Box(KitMaterial.Planks, wood, new(-half - 0.03f, floor - 0.1f, z0), new(half + 0.03f, side, z1), Sides.Top, Vector3.UnitZ);
                return;
            }
            // The side boards stand on the edge of the floor, which closes them from below.
            m.Box(KitMaterial.Planks, wood, new(-half - 0.018f, floor - 0.05f, z0), new(half + 0.018f, floor, z1), Sides.None, Vector3.UnitZ);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = s * half;
                m.Box(KitMaterial.Planks, wood, new(x - 0.018f, floor, z0), new(x + 0.018f, side - 0.03f, z1), Sides.Bottom, Vector3.UnitZ);
                if (m.Near)
                {
                    m.Box(KitMaterial.Timber, frame, new(x - 0.035f, side - 0.03f, z0 - 0.06f), new(x + 0.035f, side + 0.03f, z1 + 0.06f), Sides.None, Vector3.UnitZ);
                    for (int i = 0; i < (cart ? 4 : 3); i++)
                    {
                        float z = float.Lerp(z0 + 0.12f, z1 - 0.12f, i / (cart ? 3f : 2f));
                        m.Box(KitMaterial.Timber, frame, new(Math.Min(x, x + s * 0.034f), floor - 0.06f, z - 0.04f), new(Math.Max(x, x + s * 0.034f), side - 0.03f, z + 0.04f), Sides.Top | Sides.Bottom | (s > 0 ? Sides.Left : Sides.Right));
                    }
                }
                // The shafts: from under the bed forwards and down.
                Vector3 root = cart ? new(s * 0.46f, floor - 0.10f, -0.9f) : new(s * 0.36f, 0.50f, 0.15f);
                Vector3 bend = cart ? new(s * 0.44f, floor - 0.09f, z1 + 0.1f) : new(s * 0.34f, 0.34f, 1.0f), end = cart ? new(s * 0.33f, floor - 0.125f, 3.12f) : new(s * 0.30f, 0.035f, 2.42f);
                CampTube(m, KitMaterial.Timber, frame, m.Near ? [root, bend, end] : [root, end], m.Near ? [0.045f, 0.042f, 0.03f] : [0.045f, 0.03f], m.Pick(5, cart ? 4 : 3, 3));
            }
            foreach (float z in (ReadOnlySpan<float>)[z0 + 0.02f, z1 - 0.02f])
                m.Box(KitMaterial.Planks, wood, new(-half + 0.018f, floor, z - 0.018f), new(half - 0.018f, side - 0.06f, z + 0.018f), Sides.Bottom | Sides.Left | Sides.Right, Vector3.UnitX);
            // Axles, bolsters, and the reach between them.
            foreach (float z in cart ? (ReadOnlySpan<float>)[0] : [-1.62f, 0.10f])
            {
                float y = cart ? 0.74f : z < 0 ? 0.60f : 0.45f;
                m.Beam(KitMaterial.Timber, frame, new(-hubX + 0.06f, y, z), new(hubX - 0.06f, y, z), 0.10f, 0.10f, !m.Near);
                if (m.Near) m.Box(KitMaterial.Timber, frame, new(-0.42f, y + 0.05f, z - 0.07f), new(0.42f, floor - 0.05f, z + 0.07f), Sides.Top);
            }
            if (!cart && m.Near) m.Beam(KitMaterial.Timber, frame, new(0, 0.61f, -1.62f), new(0, 0.46f, 0.1f), 0.09f, 0.09f, false);
            if (cart || !m.Near) return;
            m.Beam(KitMaterial.Timber, frame, new(-0.42f, 0.27f, 1.32f), new(0.42f, 0.27f, 1.32f), 0.05f, 0.06f);
        }

        // Round hoops under canvas.
        void Tilt()
        {
            float from = m.Far ? z0 : form == 2 ? -1.0f : z0 - 0.10f, to = m.Far ? z1 : z1 + 0.16f;
            int bays = form == 2 ? 2 : 3, rows = m.Near ? bays * 2 : 1, cols = m.Pick(form == 2 ? 7 : 8, 5, 3);
            Vector3 Arch(float t, float z, float grow)
            {
                var (s, c) = MathF.SinCos(MathF.PI * t);
                float x = MathF.Sign(c) * MathF.Pow(MathF.Abs(c), 0.74f), y = MathF.Pow(Math.Max(0, s), 0.82f);
                if (m.Far) return new((half + 0.03f) * x, side + (s < 1e-3f ? 0 : y) * (top - side), z);
                return new((half + 0.11f + grow) * x, side - 0.08f + y * (top - side + 0.08f + grow), z);
            }
            var p = new Vector3[cols + 1, rows + 1];
            for (int i = 0; i <= cols; i++)
                for (int j = 0; j <= rows; j++)
                {
                    float t = i / (float)cols, e = 2 * j / (float)rows - 1;
                    // It hangs in between the hoops, and the last ones lean out.
                    p[i, j] = Arch(1 - t, float.Lerp(to, from, j / (float)rows) - (m.Far ? 0 : e * MathF.Abs(e) * 0.12f * MathF.Sin(MathF.PI * t)), m.Near && j % 2 == 1 ? -0.035f : 0);
                }
            if (m.Far)
            {
                m.Sheet(KitMaterial.Canvas, canvas, p);
                foreach (int e in (ReadOnlySpan<int>)[0, rows])
                {
                    Vector3[] end = [p[0, e], p[1, e], p[2, e], p[3, e]];
                    m.Poly(KitMaterial.Canvas, Times(canvas, 0.5f), e == 0 ? end.Reverse().ToArray() : end);
                }
                return;
            }
            CampCloth(m, KitMaterial.Canvas, canvas, Times(canvas, 0.75f), p);
            if (form == 2) Cargo(from);
            else
            {
                // The back is drawn together with a cord, but for a hole.
                var pucker = new Vector3[cols + 1, 2];
                for (int i = 0; i <= cols; i++)
                {
                    Vector3 rim = p[cols - i, rows], eye = new(0, side + 0.42f, from - 0.02f);
                    pucker[i, 0] = rim;
                    pucker[i, 1] = eye + (rim - eye) with { Z = 0 } * (m.Near && i % 2 == 1 ? 0.27f : 0.36f);
                }
                CampCloth(m, KitMaterial.Canvas, Times(canvas, 0.95f), Times(canvas, 0.7f), pucker);
                if (m.Near)
                {
                    CampChest(m, Rgb(0.72f, 0.54f, 0.42f), 0.02f, floor, z1 - 0.36f, 0.95f, 0.46f, 0.46f, 0);
                    if (cart) CampSack(m, KitMaterial.Canvas, Sacking(rng), new(0.05f, floor + 0.46f, z1 - 0.38f), 0.7f, 0.42f, 0.26f, QuarterTurn);
                }
            }
        }

        // The rear half stands open: bare hoops, the canvas rolled up in front of them.
        void Cargo(float from)
        {
            if (m.Near)
            {
                foreach (float z in (ReadOnlySpan<float>)[z0 + 0.06f, (z0 + from) / 2 - 0.02f])
                {
                    var path = new Vector3[6];
                    for (int j = 0; j < 6; j++) { var (s, c) = MathF.SinCos(MathF.PI * j / 5); path[j] = new((half + 0.03f) * MathF.Sign(c) * MathF.Pow(MathF.Abs(c), 0.74f), side - 0.05f + MathF.Pow(Math.Max(0, s), 0.82f) * (top - side), z); }
                    CampTube(m, KitMaterial.Timber, frame, path, [0.018f], 3, Cut.Open);
                }
            }
            CampCask(m, Rgb(0.86f, 0.68f, 0.50f), 0.30f, floor, z0 + 0.38f, 0.26f, 0.68f, false);
            CampCrate(m, Rgb(0.95f, 0.88f, 0.76f), -0.29f, floor, z0 + 0.36f, 0.52f, 0.46f, 0.5f, 0.04f);
            if (m.Near) CampSack(m, KitMaterial.Canvas, Sacking(rng), new(0, floor, z0 + 0.98f), 1.0f, 0.50f, 0.46f, QuarterTurn, 0.8f, 0.35f, 0, White, 6);
        }

        // A roof of canvas over a ridge pole.
        void Pitched()
        {
            float from = m.Far ? z0 : z0 - 0.16f, to = m.Far ? z1 : z1 + 0.26f, eave = m.Far ? half + 0.03f : half + 0.19f, low = m.Far ? side : side - 0.10f;
            int rows = m.Pick(4, 1, 1), up = m.Pick(3, 1, 1);
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                var p = new Vector3[rows + 1, up + 1];
                for (int i = 0; i <= rows; i++)
                    for (int j = 0; j <= up; j++)
                    {
                        float a = i / (float)rows, t = j / (float)up, z = s > 0 ? float.Lerp(to, from, a) : float.Lerp(from, to, a);
                        p[i, j] = new(s * (eave * (1 - t) - 0.05f * 4 * t * (1 - t)), low + (top - low) * t - 0.05f * MathF.Sin(a * MathF.PI) * t, z);
                    }
                if (m.Far) m.Sheet(KitMaterial.Canvas, canvas, p); else CampCloth(m, KitMaterial.Canvas, canvas, Times(canvas, 0.75f), p);
            }
            foreach (int e in (ReadOnlySpan<int>)[1, -1])
            {
                float z = m.Far ? e > 0 ? to : from : e > 0 ? to - 0.1f : from + 0.1f, w = m.Far ? eave : half + 0.12f, foot = m.Far ? side : side - 0.06f;
                Vector3 l = new(-e * w, foot, z), r = new(e * w, foot, z), peak = new(0, m.Far ? top : top - 0.06f, z), mid = new(0, foot, z);
                if (m.Far) { m.Poly(KitMaterial.Canvas, Times(canvas, 0.6f), [l, r, peak]); continue; }
                // Closed behind; in front one half is folded away.
                Vector3 edge = e > 0 ? Vector3.Lerp(mid, r, 0.72f) : mid;
                m.Poly(KitMaterial.Canvas, Times(canvas, 0.94f), [l, e > 0 ? Vector3.Lerp(mid, l, 0.25f) : mid, peak]);
                m.Poly(KitMaterial.Canvas, Times(canvas, 0.7f), [peak, e > 0 ? Vector3.Lerp(mid, l, 0.25f) : mid, l]);
                m.Poly(KitMaterial.Canvas, Times(canvas, 0.90f), [edge, r, peak]);
                m.Poly(KitMaterial.Canvas, Times(canvas, 0.7f), [peak, r, edge]);
            }
            if (m.Far) return;
            CampLog(m, frame, new(0, top - 0.13f, from - 0.06f), new(0, top - 0.13f, to + 0.06f), 0.03f, 0.03f, m.Pick(5, 3, 3));
            // Ropes hold the roof down to the stakes.
            if (m.Near)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    for (int i = 0; i < 3; i++) { float z = float.Lerp(z0 + 0.2f, z1 - 0.2f, i / 2f); CampRope(m, new(s * (half + 0.17f), side - 0.07f, z), new(s * (half + 0.06f), floor + 0.05f, z + 0.12f), 0, 0.01f); }
            CampSack(m, KitMaterial.Canvas, Sacking(rng), new(0.1f, floor, z1 - 0.38f), 0.95f, 0.5f, 0.44f, QuarterTurn);
        }

        // No hoops: the load itself holds the canvas up, and ropes hold it down.
        void Lashed()
        {
            // Across and along: down over the boards, their edge, and what lies between.
            float[] xs = m.Near ? [-1.01f, -1, -0.55f, 0, 0.55f, 1, 1.01f] : m.Middle ? [-1.01f, -1, 0, 1, 1.01f] : [-1, 0, 1];
            float[] zs = m.Near ? [1.02f, 1, 0.82f, 0.64f, 0.46f, 0.30f, 0.15f, 0, -0.02f] : m.Middle ? [1.02f, 1, 0.55f, 0, -0.02f] : [1, 0.55f, 0];
            int nx = xs.Length - 1, nz = zs.Length - 1;
            float Height(float across, float along)
            {
                float a = MathF.Abs(across);
                if (m.Far && (a > 0.99f || along is < 0.01f or > 0.99f)) return side;
                if (a > 1.005f || along is < -0.01f or > 1.01f) return side - 0.16f;
                float lump = 0.30f + 0.16f * MathF.Sin(along * 9.4f + 0.6f) + 0.10f * MathF.Sin(along * 17 + across * 2.6f) + (along is > 0.55f and < 0.8f ? 0.16f : 0);
                float full = MathF.Sqrt(1 - a * a * a) * (along is < 0.01f or > 0.99f ? 0.15f : 1);
                return side + 0.05f + (0.26f + lump) * full;
            }
            var p = new Vector3[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++) p[i, j] = new(xs[i] * (half + (m.Far ? 0.03f : 0.085f)), Height(xs[i], zs[j]), float.Lerp(z0 - (m.Far ? 0 : 0.09f), z1 + (m.Far ? 0 : 0.09f), zs[j]));
            if (m.Far) m.Sheet(KitMaterial.Canvas, canvas, p); else CampCloth(m, KitMaterial.Canvas, canvas, Times(canvas, 0.7f), p);
            if (!m.Near) return;
            for (int k = 0; k < 3; k++)
            {
                int j = 2 + 2 * k;
                Vector3 lift = Vector3.UnitY * 0.018f;
                for (int i = 0; i < nx; i++) CampRope(m, p[i, j] + lift, p[i + 1, j] + lift, 0, 0.012f);
            }
            CampPot(m, KitMaterial.Planks, wood, new(0.0f, 0.42f, z0 - 0.02f), 0.13f, 0.24f, Rgb(0.1f, 0.12f, 0.12f), false);
            CampRope(m, new(0, 0.66f, z0 - 0.02f), new(0, floor - 0.04f, z0 + 0.02f), 0, 0.01f);
        }
    }

    // ---- The horse line --------------------------------------------------------------------------------

    /// <summary>
    /// Where the horses are tied: a rope or rail along x at z = 0, at the height of their chests. They are
    /// put there by others, heads to the rope on either side, so everything else keeps under it or to the ends.
    /// </summary>
    private static void HorseLine(Mason m, Rng rng, int form)
    {
        uint wood = CampWood(rng), hay = Rgb(0.88f, 0.86f, 0.62f);
        float high = 1.22f, half = 4.55f;
        int posts = form switch { 0 => 5, 1 => 4, 2 => 4, 3 => 3, _ => 6 };
        float X(int i) => -half + 2 * half * i / (posts - 1);
        // The heads of the posts have been pulled this way and that.
        float Bent(int i) => X(i) + 0.06f * MathF.Sin(i * 2.7f + form);
        if (m.Far)
        {
            // What is left of it: stakes in a row, water and hay.
            for (int i = 0; i < 4; i++) { float at = -half + 2 * half * i / 3; CampTube(m, KitMaterial.Timber, wood, [new(at, 0, 0), new(at + 0.03f, high + 0.3f, 0)], [0.10f, 0], 3, Cut.Open); }
            CampTrough(m, wood, half - 0.95f, form == 2 ? -1.45f : 1.45f, 1.6f, 0.46f, 0, false);
            if (form == 1) m.Both(KitMaterial.Timber, wood, new(-half, high - 0.05f, 0), new(half, high - 0.05f, 0), new(half, high + 0.05f, 0), new(-half, high + 0.05f, 0));
            else CampHeap(m, KitMaterial.Straw, hay, -0.6f, 0, 2.6f, 0.45f, 0.26f, 0);
            CampHeap(m, KitMaterial.Straw, hay, form == 3 ? -half + 1.0f : 1.6f, form == 3 ? 1.15f : 0, form == 3 ? 0.95f : 1.2f, 0.6f, form == 3 ? 1.1f : 0.26f, 0, 0, 4, form == 3);
            return;
        }
        for (int i = 0; i < posts; i++)
        {
            float x = X(i);
            if (form == 2)
            {
                // Crossed poles instead of posts: quicker to set up on hard ground.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(x + 0.04f * s, 0, s * 0.42f), new(x + 0.04f * s, high + 0.42f, -s * 0.12f), 0.04f, 0.03f, m.Pick(6, 3, 3));
                continue;
            }
            CampPole(m, wood, new(x, 0, 0), new(Bent(i), high + (form == 1 ? 0.10f : 0.24f), 0.6f * (Bent(i) - x)), 0.062f, 0.05f, m.Pick(6, 4, 3), Sapwood);
            if (!m.Near || form == 1) continue;
            m.Lathe(KitMaterial.Rope, White, float.Lerp(x, Bent(i), 0.9f), 0.54f * (Bent(i) - x), 5, [new(0.04f, high + 0.03f), new(0.076f, high + 0.08f), new(0.04f, high + 0.13f)]);
            if (i == 0 || i == posts - 1) CampPeg(m, wood, x + (i == 0 ? -0.42f : 0.42f), 0.02f, i == 0 ? -1 : 1, 0, new(Bent(i), high + 0.05f, 0), 0.02f);
        }
        for (int i = 0; i + 1 < posts; i++)
        {
            float a = form == 2 ? X(i) : Bent(i), b = form == 2 ? X(i + 1) : Bent(i + 1);
            if (form == 1) { CampLog(m, wood, new(X(i) - 0.12f, high + 0.03f * (i % 2), 0.07f), new(X(i + 1) + 0.12f, high + 0.03f * (i % 2), 0.07f), 0.045f, 0.038f, m.Pick(6, 3, 3)); continue; }
            CampRope(m, new(a, high + 0.08f, 0), new(b, high + 0.08f, 0), 0.10f, 0.016f);
            if (m.Near) for (int k = 0; k < (posts > 4 ? 1 : 2); k++) CampHitch(m, float.Lerp(a, b, 0.33f + 0.34f * (posts > 4 ? i % 2 : k)), high - 0.01f, (i + k) % 2 == 0 ? 1 : -1);
        }

        // Hay under the rope, trodden about.
        int heaps = m.Pick(form == 3 ? 3 : 4, 3, 2);
        for (int i = 0; i < heaps; i++)
        {
            float x = -half + 0.9f + (2 * half - 2.6f) * i / (heaps - 1f), big = 0.80f + 0.25f * MathF.Sin(i * 3.1f + form);
            CampHeap(m, KitMaterial.Straw, Times(hay, 0.92f + 0.08f * (i % 2)), x, 0.05f * MathF.Sin(i * 5f), 1.0f * big, 0.46f * big, 0.30f * big, 0.18f, 0, m.Pick(6, 5, 4));
        }
        if (m.Near) CampHeap(m, KitMaterial.Straw, Times(hay, 0.85f), -0.4f, 0.1f, 2.1f, 0.8f, 0.04f, 0.3f, 0, 9);
        // Water at one end, crosswise, clear of the horses.
        float end = half - 0.55f;
        if (form is 1 or 4) CampTrough(m, wood, end - 0.35f, 1.45f, 1.7f, 0.5f, 0, true);
        else CampTrough(m, wood, end - 0.4f, form == 2 ? -1.45f : 1.45f, 1.6f, 0.46f, 0, false);
        if (m.Near) CampPot(m, KitMaterial.Planks, Rgb(0.86f, 0.70f, 0.54f), new(end - 1.6f, 0, form == 2 ? -1.35f : 1.42f), 0.15f, 0.27f, Rgb(0.10f, 0.13f, 0.14f), false);
        switch (form)
        {
            case 0:
                // Saddles over a rail of their own.
                SaddleRail(-half + 0.95f, -1.55f, 2);
                break;
            case 1:
                // A rack on legs for the hay.
                CampManger(m, wood, hay, -half + 1.35f, -1.5f, 2.2f);
                break;
            case 2:
                CampFullSack(m, Sacking(rng), half - 0.4f, 0, 1.3f, 0.24f, 0.62f, true, Rgb(0.95f, 0.82f, 0.55f));
                if (m.Near) CampFullSack(m, Sacking(rng), half - 0.95f, 0, 1.5f, 0.23f, 0.66f, false, White);
                break;
            case 3:
                // The hay cart was emptied right here.
                CampHeap(m, KitMaterial.Straw, hay, -half + 1.0f, 1.15f, 0.95f, 0.75f, 1.15f, 0.1f, 0, m.Pick(12, 7, 4), true);
                if (m.Near)
                {
                    CampPole(m, wood, new(-half + 1.9f, 0, 1.7f), new(-half + 1.4f, 1.5f, 1.15f), 0.018f, 0.016f, 5);
                    SaddleRail(half - 1.2f, -1.55f, 1);
                }
                break;
            default:
                SaddleRail(-half + 1.2f, 1.5f, 1);
                break;
        }

        void SaddleRail(float x, float z, int saddles)
        {
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(x + s * 0.8f, 0, z + t * 0.3f), new(x + s * 0.72f, 0.92f, z - t * 0.03f), 0.028f, 0.024f, m.Pick(4, 3, 3));
            CampLog(m, wood, new(x - 0.9f, 0.88f, z), new(x + 0.9f, 0.88f, z), 0.045f, 0.045f, m.Pick(7, 4, 3));
            for (int k = 0; k < saddles; k++) CampSaddle(m, new(x + (saddles == 1 ? 0 : -0.4f + 0.8f * k), 0.93f, z), k == 0 ? Rgb(0.86f, 0.64f, 0.50f) : Rgb(0.60f, 0.44f, 0.36f), Dye(rng));
        }
    }

    /// <summary>A halter rope hanging from the line, its end in a hook.</summary>
    private static void CampHitch(Mason m, float x, float y, int side) =>
        CampTube(m, KitMaterial.Rope, Rgb(0.8f, 0.7f, 0.6f), [new(x, y + 0.02f, 0.01f), new(x + 0.02f, y - 0.36f, side * 0.05f), new(x + 0.10f, y - 0.46f, side * 0.06f)], [0.011f], 3);

    /// <summary>A war saddle, high before and behind, lying across a rail along x, over its cloth.</summary>
    private static void CampSaddle(Mason m, Vector3 at, uint leather, uint cloth)
    {
        Vector3 On(float along, float across, float grow, float rise)
        {
            // Half round over the rail, then straight down.
            float a = Math.Clamp(MathF.Abs(across), 0, 1), drop = a < 0.4f ? 0.05f * a / 0.4f : 0.05f + (a - 0.4f) * 0.72f;
            return at + new Vector3(along, -drop + rise + grow, MathF.Sign(across) * (0.20f * Math.Min(1, a / 0.4f) + 0.06f * Math.Max(0, a - 0.4f) + grow));
        }
        Vector3[,] Blanket(int na, int nc, float half, float reach, float grow, Func<float, float, float> rise)
        {
            var p = new Vector3[na + 1, nc + 1];
            for (int i = 0; i <= na; i++) for (int j = 0; j <= nc; j++) { float s = 2 * i / (float)na - 1, c = 2 * j / (float)nc - 1; p[i, j] = On(s * half, -c * reach, grow, rise(s, c)); }
            return p;
        }
        CampCloth(m, KitMaterial.Cloth, cloth, Times(cloth, 0.7f), Blanket(1, m.Pick(6, 4, 2), 0.32f, 1.0f, 0.02f, (_, _) => 0));
        if (m.Near) CampCloth(m, KitMaterial.Hide, leather, Times(leather, 0.7f), Blanket(4, 4, 0.23f, 0.82f, 0.045f, (s, c) => 0.15f * MathF.Pow(MathF.Abs(s), 3) * Math.Max(0, 1 - 1.6f * MathF.Abs(c))));
    }

    /// <summary>A trough full of water: hollowed from a trunk, or nailed together from boards.</summary>
    private static void CampTrough(Mason m, uint wood, float x, float z, float length, float width, float turn, bool trunk)
    {
        float hl = length / 2, hw = width / 2, h = 0.46f, lip = 0.05f;
        uint water = Rgb(0.10f, 0.14f, 0.15f);
        using (m.At(x, 0, z, turn))
        {
            if (m.Far) { m.Box(KitMaterial.Planks, wood, new(-hl, 0, -hw), new(hl, h, hw), Sides.Bottom | Sides.Top, Vector3.UnitX); m.Quad(KitMaterial.Plaster, water, new(-hl, h, hw), new(hl, h, hw), new(hl, h, -hw), new(-hl, h, -hw)); return; }
            float low = m.Near ? 0.1f : 0;
            if (trunk)
            {
                // The lower half of a tree, on two blocks.
                int n = m.Pick(6, 3, 2);
                var skin = new Vector3[2, n + 1];
                for (int j = 0; j <= n; j++) { var (s, c) = MathF.SinCos(MathF.PI * j / n); for (int i = 0; i < 2; i++) skin[i, j] = new((i == 0 ? -1 : 1) * hl, h - s * (h - low), -c * hw); }
                m.Sheet(KitMaterial.Timber, wood, skin);
                foreach (int e in (ReadOnlySpan<int>)[0, 1])
                {
                    var end = new Vector3[n + 1];
                    for (int j = 0; j <= n; j++) end[j] = skin[e, e == 0 ? j : n - j];
                    m.Poly(KitMaterial.Plaster, Times(Sapwood, 0.8f), end);
                }
            }
            else m.Box(KitMaterial.Planks, wood, new(-hl, low, -hw), new(hl, h, hw), Sides.Top, Vector3.UnitX);
            // Rim, inner faces and water.
            for (int k = 0; k < 4; k++)
            {
                Facade f = Facade.Around(k, -hl, hl, -hw, hw);
                float half = k % 2 == 0 ? hl : hw;
                m.Quad(KitMaterial.Timber, Times(wood, 0.95f), f.At(-half, h), f.At(half, h), f.At(half - lip, h, -lip), f.At(-half + lip, h, -lip), f.Right);
                m.Quad(KitMaterial.Timber, Times(wood, 0.55f), f.At(half - lip, h - 0.08f, -lip), f.At(-half + lip, h - 0.08f, -lip), f.At(-half + lip, h, -lip), f.At(half - lip, h, -lip), f.Right);
            }
            m.Quad(KitMaterial.Plaster, water, new(-hl + lip, h - 0.08f, hw - lip), new(hl - lip, h - 0.08f, hw - lip), new(hl - lip, h - 0.08f, -hw + lip), new(-hl + lip, h - 0.08f, -hw + lip));
            if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, Times(wood, 0.8f), s * hl * 0.66f, 0, 0, 0.14f, trunk ? 0.2f : 0.1f, width * 0.9f, trunk ? Sides.Bottom : Sides.Bottom | Sides.Top);
        }
    }

    /// <summary>Two ladders leaned apart with hay between them.</summary>
    private static void CampManger(Mason m, uint wood, uint hay, float x, float z, float length)
    {
        float hl = length / 2;
        if (m.Far) { m.Taper(KitMaterial.Straw, hay, x, 0.45f, z, length, 0.2f, length, 0.8f, 0.7f, true, true); return; }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(x + s * hl, 0, z - t * 0.38f), new(x + s * hl, 1.2f, z + t * 0.45f), 0.036f, 0.03f, m.Pick(5, 3, 3));
            CampLog(m, wood, new(x - hl - 0.08f, 1.08f, z + s * 0.40f), new(x + hl + 0.08f, 1.08f, z + s * 0.40f), 0.03f, 0.03f, m.Pick(5, 3, 3));
            for (int i = 0; i < m.Pick(8, 0, 0); i++) { float at = x - hl + (i + 0.5f) * length / 8; CampTube(m, KitMaterial.Timber, wood, [new(at, 0.56f, z + s * 0.045f), new(at, 1.07f, z + s * 0.39f)], [0.013f], 3, Cut.Open); }
        }
        CampLog(m, wood, new(x - hl - 0.06f, 0.55f, z), new(x + hl + 0.06f, 0.55f, z), 0.035f, 0.035f, m.Pick(5, 3, 3));
        int n = m.Pick(6, 2, 1);
        // Hay as a wedge with a ragged top.
        float Top(int i) => 1.10f + (m.Near ? 0.12f * MathF.Sin(i * 2.3f) + 0.05f : 0.08f);
        for (int side = 0; side < 2; side++)
        {
            int s = side == 0 ? 1 : -1;
            var p = new Vector3[n + 1, 4];
            for (int i = 0; i <= n; i++)
            {
                float at = x + (s > 0 ? 1 : -1) * (-hl + 0.05f + (length - 0.1f) * i / n);
                int k = s > 0 ? i : n - i;
                p[i, 0] = new(at, 0.58f, z + s * 0.02f);
                p[i, 1] = new(at, 1.02f, z + s * 0.31f);
                p[i, 2] = new(at, Top(k), z + s * 0.24f);
                p[i, 3] = new(at, Top(k) + 0.06f, z);
            }
            m.Sheet(KitMaterial.Straw, hay, p);
        }
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            float at = x + s * (hl - 0.05f), t = Top(s > 0 ? n : 0);
            Vector3[] end = [new(at, 0.58f, z + s * 0.02f), new(at, 0.58f, z - s * 0.02f), new(at, 1.02f, z - s * 0.31f), new(at, t, z - s * 0.24f), new(at, t + 0.06f, z), new(at, t, z + s * 0.24f), new(at, 1.02f, z + s * 0.31f)];
            m.Poly(KitMaterial.Straw, Times(hay, 0.85f), end);
        }
    }
}
