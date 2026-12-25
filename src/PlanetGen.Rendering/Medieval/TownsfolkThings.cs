using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Tools, weapons and what else is carried. In the hand Y runs along the handle to the business end and Z is
/// the side that does the work: the edge of a sword, the face of a hammer, the front of a shield.
/// </summary>
internal static class Things
{
    private static readonly uint Wood = Tint.Rgb(0.92f, 0.78f, 0.60f), DarkWood = Tint.Rgb(0.62f, 0.46f, 0.32f), Steel = Tint.White, Iron = Tint.Grey(0.62f),
        Leather = Tint.Rgb(0.33f, 0.21f, 0.13f), Wicker = Tint.Rgb(0.80f, 0.66f, 0.46f), Bread = Tint.Rgb(0.80f, 0.52f, 0.25f);

    public static void Draw(MoverMesh m, Thing t, Dress k, Pose o, int hand, int lod)
    {
        int sides = lod == 0 ? 5 : 3;
        // A thin thing has to be drawn thicker the fewer pixels there are for it.
        float thick = lod == 0 ? 1 : lod == 1 ? 1.5f : 2.2f;
        void Shaft(float from, float to, float r, uint tint)
        {
            m.With(KitMaterial.Timber, tint);
            m.Pole(new Vector3(0, from, 0), new Vector3(0, to, 0), r * thick, r * 0.9f * thick, sides, lod < 2);
        }
        // A plate with an edge all round, in the plane of Y and the given side.
        void Plate(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thickness) => m.QuadBothFaces(a, b, c, d, thickness * 0.4f);

        switch (t)
        {
            case Thing.Hammer:
                Shaft(-0.06f, 0.28f, 0.013f, Wood);
                m.With(KitMaterial.Iron, Iron);
                m.Beam(new Vector3(0, 0.27f, -0.065f), new Vector3(0, 0.27f, 0.075f), 0.052f * (lod == 0 ? 1 : 1.2f), 0.056f * (lod == 0 ? 1 : 1.2f), Vector3.UnitY);
                break;
            case Thing.Mallet:
                Shaft(-0.05f, 0.24f, 0.013f, Wood);
                m.With(KitMaterial.Timber, Wood);
                m.Beam(new Vector3(0, 0.25f, -0.075f), new Vector3(0, 0.25f, 0.075f), 0.075f, 0.095f, Vector3.UnitY);
                break;
            case Thing.Baton:
                Shaft(-0.10f, 0.46f, 0.015f, DarkWood);
                if (lod > 0) break;
                m.With(KitMaterial.Iron, Tint.Rgb(1, 0.80f, 0.42f));
                m.Lathe(new Vector3(0, 0.45f, 0), [new(0.019f, 0), new(0.022f, 0.03f), new(0.010f, 0.055f)], 5, true, true);
                break;
            case Thing.Cudgel:
                Shaft(-0.07f, 0.56f, 0.014f, DarkWood);
                m.With(KitMaterial.Timber, DarkWood);
                m.Pole(new Vector3(0, 0.30f, 0), new Vector3(0, 0.60f, 0), 0.018f * thick, 0.030f * thick, sides);
                break;
            case Thing.Knife:
                m.With(KitMaterial.Timber, DarkWood);
                m.Pole(new Vector3(0, -0.055f, 0), new Vector3(0, 0.05f, 0), 0.012f * thick, 0.012f * thick, sides);
                Blade(m, 0.05f, 0.27f, 0.034f, 0.007f, lod);
                break;
            case Thing.Sword:
            case Thing.WoodenSword:
                bool toy = t == Thing.WoodenSword;
                Sword(m, toy, k.Fight == Dress.Fights.Sword && !toy ? 0.90f : toy ? 0.52f : 0.76f, lod);
                break;
            case Thing.Tankard:
                // Held by the handle, so the cup itself is a hand's breadth further.
                m.With(KitMaterial.Planks, Tint.Rgb(0.80f, 0.60f, 0.40f));
                m.Lathe(new Vector3(0, -0.075f, 0.062f), [new(0.052f, 0), new(0.044f, 0.145f)], lod == 0 ? 8 : 5, true, lod > 0);
                if (lod > 0) break;
                m.With(KitMaterial.Planks, Tint.Rgb(0.35f, 0.25f, 0.16f));
                m.Lathe(new Vector3(0, -0.075f, 0.062f), [new(0.040f, 0.120f), new(0.044f, 0.145f)], 8, inward: true);
                m.With(KitMaterial.Cloth, Tint.Rgb(0.95f, 0.90f, 0.74f));
                m.Lathe(new Vector3(0, -0.075f, 0.062f), [new(0.041f, 0.120f), new(0.018f, 0.134f)], 8, capTop: true);
                m.With(KitMaterial.Iron, Iron);
                m.Lathe(new Vector3(0, -0.055f, 0.062f), [new(0.0535f, 0), new(0.0525f, 0.016f)], 8);
                break;
            case Thing.Bowl:
                m.With(KitMaterial.Timber, Tint.Rgb(0.70f, 0.52f, 0.36f));
                m.Lathe(new Vector3(0, -0.02f, 0), [new(0.040f, 0), new(0.088f, 0.060f)], lod == 0 ? 8 : 5, true);
                m.With(KitMaterial.Timber, Tint.Rgb(0.36f, 0.26f, 0.18f));
                m.Lathe(new Vector3(0, -0.02f, 0), [new(0.036f, 0.022f), new(0.088f, 0.060f)], lod == 0 ? 8 : 5, inward: true);
                m.With(KitMaterial.Timber, Tint.Rgb(0.36f, 0.26f, 0.18f));
                m.Lathe(new Vector3(0, -0.02f, 0), [new(0.050f, 0.024f), new(0.010f, 0.026f)], lod == 0 ? 8 : 5, capTop: true);
                break;
            case Thing.Jug:
                m.With(KitMaterial.RoofTile, Tint.Rgb(0.85f, 0.62f, 0.48f));
                m.Lathe(new Vector3(0, -0.17f, 0.10f), lod == 0 ? [new(0.060f, 0), new(0.108f, 0.09f), new(0.095f, 0.18f), new(0.042f, 0.255f), new(0.056f, 0.31f)] : [new(0.065f, 0), new(0.108f, 0.11f), new(0.050f, 0.30f)], lod == 0 ? 8 : 5, true);
                m.With(KitMaterial.Plaster, Tint.Rgb(0.20f, 0.13f, 0.10f));
                m.Lathe(new Vector3(0, -0.17f, 0.10f), [new(0.052f, 0.28f), new(0.010f, 0.285f)], lod == 0 ? 8 : 5, capTop: true);
                break;
            case Thing.Pail:
                m.With(KitMaterial.Planks, Tint.Rgb(0.80f, 0.66f, 0.50f));
                m.Lathe(new Vector3(0, -0.44f, 0), [new(0.100f, 0), new(0.130f, 0.26f)], lod == 0 ? 8 : 5, true);
                m.With(KitMaterial.Glass, Tint.Rgb(0.35f, 0.45f, 0.48f));
                m.Material = KitMaterial.Plaster;
                m.Lathe(new Vector3(0, -0.44f, 0), [new(0.127f, 0.225f), new(0.010f, 0.228f)], lod == 0 ? 8 : 5, capTop: true);
                if (lod > 0) break;
                m.With(KitMaterial.Planks, Tint.Rgb(0.40f, 0.32f, 0.24f));
                m.Lathe(new Vector3(0, -0.44f, 0), [new(0.124f, 0.215f), new(0.130f, 0.26f)], 8, inward: true);
                m.With(KitMaterial.Iron, Tint.Grey(0.45f));
                m.Lathe(new Vector3(0, -0.39f, 0), [new(0.1075f, 0), new(0.110f, 0.022f)], 8);
                m.Pole([new(0, -0.20f, -0.125f), new(0, -0.03f, -0.045f), new(0, -0.005f, 0), new(0, -0.03f, 0.045f), new(0, -0.20f, 0.125f)], [0.006f], 3, false);
                break;
            case Thing.Basket:
                BasketOf(m, new Vector3(0, -0.31f, 0), 0.120f, 0.165f, 0.18f, k, lod);
                if (lod > 0) break;
                m.With(KitMaterial.Straw, Tint.Scale(Wicker, 0.85f));
                m.Pole([new(0, -0.14f, -0.155f), new(0, -0.03f, -0.105f), new(0, 0.003f, 0), new(0, -0.03f, 0.105f), new(0, -0.14f, 0.155f)], [0.011f], 4, false);
                break;
            case Thing.Book:
                uint leather = k.Role == Role.Priest ? Tint.Rgb(0.45f, 0.14f, 0.12f) : Tint.Rgb(0.42f, 0.27f, 0.16f);
                m.With(KitMaterial.Hide, leather);
                m.Box(new Vector3(-0.085f, -0.02f, -0.022f), new Vector3(0.085f, 0.215f, 0.022f));
                if (lod > 0) break;
                m.With(KitMaterial.Plaster, Tint.Rgb(0.92f, 0.87f, 0.74f));
                m.Box(new Vector3(-0.080f, -0.024f, -0.016f), new Vector3(0.090f, 0.219f, 0.016f));
                break;
            case Thing.Purse:
                m.With(KitMaterial.Hide, Tint.Rgb(0.52f, 0.34f, 0.20f));
                m.Lathe(new Vector3(0, -0.15f, 0.01f), [new(0.030f, 0), new(0.058f, 0.04f), new(0.022f, 0.125f), new(0.036f, 0.155f)], lod == 0 ? 6 : 4, true, true);
                break;
            case Thing.Distaff:
                Shaft(-0.30f, 0.42f, 0.010f, Wood);
                m.With(KitMaterial.Cloth, Tint.Rgb(0.95f, 0.92f, 0.84f));
                m.Lathe(new Vector3(0, 0.30f, 0), [new(0.018f, 0), new(0.055f, 0.07f), new(0.045f, 0.17f), new(0.010f, 0.25f)], sides, true, true);
                break;
            case Thing.Bow:
                Bow(m, o, hand, lod);
                break;
            case Thing.Lute:
                Lute(m, lod);
                break;
            case Thing.DrumStick:
                Shaft(-0.05f, 0.30f, 0.009f, Wood);
                if (lod == 0) m.With(KitMaterial.Timber, Wood).Lathe(new Vector3(0, 0.29f, 0), [new(0.010f, 0), new(0.017f, 0.014f), new(0.008f, 0.030f)], 5, true, true);
                break;
            case Thing.Shield:
                Shield(m, k, lod);
                break;

            // ---- long tools, held a third of the way down ----
            case Thing.Hoe:
                Shaft(-0.75f, 0.62f, 0.016f, Wood);
                m.With(KitMaterial.Iron, Iron);
                Plate(new(-0.075f, 0.565f, 0.17f), new(0.075f, 0.565f, 0.17f), new(0.055f, 0.625f, 0.00f), new(-0.055f, 0.625f, 0.00f), 0.010f);
                break;
            case Thing.Scythe:
                Shaft(-0.80f, 0.70f, 0.016f, Wood);
                m.With(KitMaterial.Iron, Tint.Grey(0.8f));
                Plate(new(0, 0.66f, 0.00f), new(0, 0.72f, 0.00f), new(0, 0.77f, 0.30f), new(0, 0.69f, 0.30f), 0.008f);
                Plate(new(0, 0.69f, 0.30f), new(0, 0.77f, 0.30f), new(0, 0.70f, 0.58f), new(0, 0.665f, 0.55f), 0.008f);
                if (lod == 0) m.With(KitMaterial.Timber, Wood).Pole(new Vector3(0, -0.30f, 0), new Vector3(0, -0.26f, 0.14f), 0.012f, 0.012f, 4);
                break;
            case Thing.Fork:
                Shaft(-0.80f, 0.55f, 0.016f, Wood);
                m.With(KitMaterial.Timber, Wood);
                foreach (float s in (ReadOnlySpan<float>)(lod == 0 ? [-1f, 0f, 1f] : [-1f, 1f]))
                    m.Pole([new(0, 0.53f, 0), new(s * 0.075f, 0.62f, 0.02f), new(s * 0.085f, 0.88f, 0.05f)], [0.013f * thick, 0.012f * thick, 0.004f * thick], lod == 0 ? 4 : 3);
                break;
            case Thing.Shovel:
                Shaft(-0.72f, 0.56f, 0.017f, Wood);
                m.With(KitMaterial.Timber, Tint.Scale(Wood, 0.8f));
                Plate(new(-0.095f, 0.52f, 0.01f), new(0.095f, 0.52f, 0.01f), new(0.095f, 0.70f, 0.03f), new(-0.095f, 0.70f, 0.03f), 0.022f);
                m.With(KitMaterial.Iron, Iron);
                Plate(new(-0.100f, 0.70f, 0.03f), new(0.100f, 0.70f, 0.03f), new(0.045f, 0.83f, 0.035f), new(-0.045f, 0.83f, 0.035f), 0.016f);
                if (lod == 0) m.With(KitMaterial.Timber, Wood).Pole(new Vector3(-0.055f, -0.72f, 0), new Vector3(0.055f, -0.72f, 0), 0.014f, 0.014f, 4);
                break;
            case Thing.Peel:
                Shaft(-0.80f, 0.66f, 0.015f, Wood);
                m.With(KitMaterial.Planks, Tint.Rgb(1, 0.88f, 0.70f));
                Plate(new(-0.050f, 0.62f, 0), new(0.050f, 0.62f, 0), new(0.135f, 0.74f, 0), new(-0.135f, 0.74f, 0), 0.016f);
                Plate(new(-0.135f, 0.74f, 0), new(0.135f, 0.74f, 0), new(0.110f, 1.00f, 0), new(-0.110f, 1.00f, 0), 0.016f);
                break;
            case Thing.FishingRod:
                m.With(KitMaterial.Timber, Wood);
                m.Pole([new(0, -0.55f, 0), new(0, 0.90f, -0.02f), new(0, 2.05f, -0.16f)], [0.014f * thick, 0.010f * thick, 0.004f * thick], lod == 0 ? 4 : 3);
                break;
            case Thing.Broom:
                Shaft(-0.12f, 1.08f, 0.013f, Wood);
                m.With(KitMaterial.Straw, Tint.Rgb(0.80f, 0.68f, 0.50f));
                m.Lathe(new Vector3(0, 1.00f, 0), lod == 0 ? [new(0.022f, 0), new(0.040f, 0.10f), new(0.088f, 0.35f)] : [new(0.030f, 0), new(0.090f, 0.35f)], lod == 0 ? 7 : 4, false, true);
                if (lod == 0) m.With(KitMaterial.Rope, Tint.Grey(0.6f)).Lathe(new Vector3(0, 1.06f, 0), [new(0.037f, 0), new(0.041f, 0.025f)], 7);
                break;

            // ---- stood on the ground, and measured from there ----
            case Thing.Staff:
                Shaft(0.012f, 1.50f, 0.017f, Wood);
                if (lod > 0) break;
                m.With(KitMaterial.Timber, Wood).Lathe(new Vector3(0, 1.36f, 0), [new(0.017f, 0), new(0.030f, 0.025f), new(0.016f, 0.05f)], 5);
                break;
            case Thing.Crook:
                Shaft(0.012f, 1.56f, 0.016f, Wood);
                m.With(KitMaterial.Timber, Wood);
                if (lod == 0) m.Pole([new(0, 1.55f, 0), new(0, 1.68f, 0.02f), new(0, 1.735f, 0.075f), new(0, 1.715f, 0.140f), new(0, 1.645f, 0.155f), new(0, 1.605f, 0.120f)], [0.015f, 0.015f, 0.014f, 0.013f, 0.012f, 0.009f], 4);
                else m.Pole([new(0, 1.54f, 0), new(0, 1.73f, 0.075f), new(0, 1.62f, 0.15f)], [0.015f * thick, 0.013f * thick, 0.010f * thick], 3);
                break;
            case Thing.Stick:
                Shaft(0.012f, 0.88f, 0.014f, DarkWood);
                if (lod == 0) m.With(KitMaterial.Timber, DarkWood).Pole([new(0, 0.86f, -0.04f), new(0, 0.90f, 0.0f), new(0, 0.885f, 0.055f)], [0.013f, 0.016f, 0.013f], 4);
                break;
            case Thing.Crutch:
                Shaft(0.012f, 1.17f, 0.016f, DarkWood);
                m.With(KitMaterial.Timber, DarkWood);
                m.Pole([new(0, 1.215f, -0.095f), new(0, 1.175f, 0), new(0, 1.215f, 0.095f)], [0.016f * thick, 0.022f * thick, 0.016f * thick], lod == 0 ? 4 : 3);
                break;
            case Thing.Spear:
                Shaft(0.012f, 2.06f, 0.0165f, Wood);
                m.With(KitMaterial.Iron, Steel);
                m.Pole([new(0, 2.03f, 0), new(0, 2.13f, 0), new(0, 2.36f, 0)], [0.017f * thick, 0.036f * thick, 0.003f * thick], lod == 0 ? 4 : 3, false, hard: lod == 0);
                break;
            case Thing.Banner:
                Banner(m, k, o, hand, lod);
                break;

            // ---- what children have ----
            case Thing.HoopStick:
                Shaft(-0.06f, 0.46f, 0.012f, Wood);
                break;
            case Thing.Switch:
                m.With(KitMaterial.Timber, Tint.Rgb(0.70f, 0.62f, 0.42f));
                m.Pole([new(0, -0.10f, 0), new(0, 0.50f, 0.01f), new(0, 1.05f, -0.05f)], [0.010f * thick, 0.008f * thick, 0.004f * thick], lod == 0 ? 4 : 3);
                break;
            case Thing.Hoop:
            {
                // Off a barrel. It stands on the ground and rolls to +Z.
                const float R = 0.48f;
                int n = lod == 0 ? 20 : lod == 1 ? 12 : 8;
                float wide = 0.024f * (lod == 0 ? 1 : 1.4f), thin = 0.008f * thick;
                m.With(KitMaterial.Timber, Tint.Rgb(0.86f, 0.70f, 0.48f));
                for (int i = 0; i < n; i++)
                {
                    (float s0, float c0) = MathF.SinCos(MathF.Tau * i / n);
                    (float s1, float c1) = MathF.SinCos(MathF.Tau * (i + 1) / n);
                    m.QuadBothFaces(new(-wide, R - c0 * R, s0 * R), new(wide, R - c0 * R, s0 * R), new(wide, R - c1 * R, s1 * R), new(-wide, R - c1 * R, s1 * R), thin);
                }
                break;
            }
            case Thing.HobbyHorse:
            {
                // Held by the neck; the far end drags along behind.
                Shaft(-1.32f, 0.14f, 0.014f, Wood);
                uint coat = k.Look % 3 == 0 ? Tint.Rgb(0.52f, 0.32f, 0.18f) : k.Look % 3 == 1 ? Tint.Rgb(0.86f, 0.80f, 0.68f) : Tint.Rgb(0.30f, 0.24f, 0.21f);
                m.With(KitMaterial.Cloth, coat);
                m.Pole([new(0, 0.08f, -0.005f), new(0, 0.24f, 0.00f), new(0, 0.35f, 0.045f)], [0.040f, 0.062f, 0.056f], lod == 0 ? 7 : 4);
                m.Pole([new(0, 0.34f, 0.01f), new(0, 0.335f, 0.12f), new(0, 0.285f, 0.225f)], [0.058f, 0.050f, 0.034f], lod == 0 ? 7 : 4);
                if (lod == 2) break;
                foreach (float s in (ReadOnlySpan<float>)[-1f, 1f])
                    m.Pole(new Vector3(s * 0.028f, 0.375f, 0.015f), new Vector3(s * 0.036f, 0.455f, 0.005f), 0.018f, 0.004f, lod == 0 ? 4 : 3);
                m.With(KitMaterial.Straw, k.Look % 3 == 1 ? Tint.Rgb(0.42f, 0.32f, 0.22f) : Tint.Rgb(0.92f, 0.84f, 0.62f));
                m.QuadBothFaces(new(0, 0.10f, -0.035f), new(0, 0.10f, -0.095f), new(0, 0.42f, -0.070f), new(0, 0.40f, 0.000f), 0.016f);
                if (lod > 0) break;
                m.With(KitMaterial.Hide, Tint.Rgb(0.62f, 0.16f, 0.12f));
                m.Lathe(new Vector3(0, 0.05f, 0), [new(0.046f, 0), new(0.048f, 0.04f)], 7);
                m.With(KitMaterial.Iron, Tint.Grey(0.12f));
                foreach (float s in (ReadOnlySpan<float>)[-1f, 1f]) m.Box(new Vector3(s * 0.048f - 0.006f, 0.345f, 0.075f), new Vector3(s * 0.048f + 0.006f, 0.362f, 0.092f));
                break;
            }
            case Thing.Hornbook:
                // A board with a handle, the letters toward whoever reads it.
                Shaft(-0.05f, 0.06f, 0.016f, DarkWood);
                m.With(KitMaterial.Planks, DarkWood);
                m.Box(new Vector3(-0.095f, 0.05f, -0.010f), new Vector3(0.095f, 0.31f, 0.006f));
                m.With(KitMaterial.Plaster, Tint.Rgb(0.93f, 0.88f, 0.74f));
                m.Box(new Vector3(-0.078f, 0.068f, 0.006f), new Vector3(0.078f, 0.292f, 0.011f));
                if (lod > 0) break;
                m.With(KitMaterial.Cloth, Tint.Rgb(0.22f, 0.17f, 0.14f));
                for (int i = 0; i < 6; i++) m.Box(new Vector3(-0.062f, 0.262f - i * 0.032f, 0.011f), new Vector3(0.062f - 0.022f * (i * 7 % 3), 0.268f - i * 0.032f, 0.0125f));
                break;
            case Thing.Doll:
            {
                // Of rags, with a wooden head; its back in the hand and its face up.
                uint gown = k.Look % 2 == 0 ? Tint.Rgb(0.62f, 0.20f, 0.17f) : Tint.Rgb(0.25f, 0.38f, 0.58f);
                m.With(KitMaterial.Cloth, gown);
                m.Lathe(new Vector3(0, -0.20f, 0.045f), [new(0.075f, 0), new(0.052f, 0.12f), new(0.034f, 0.20f), new(0.042f, 0.25f), new(0.016f, 0.29f)], lod == 0 ? 8 : 4, true, true);
                m.Pole([new(-0.115f, 0.00f, 0.075f), new(-0.040f, 0.055f, 0.050f), new(0.040f, 0.055f, 0.050f), new(0.115f, 0.00f, 0.075f)], [0.014f, 0.018f, 0.018f, 0.014f], 4);
                m.With(KitMaterial.Plaster, Tint.Rgb(0.90f, 0.70f, 0.55f));
                m.Lathe(new Vector3(0, 0.080f, 0.050f), [new(0.022f, 0), new(0.046f, 0.030f), new(0.044f, 0.065f), new(0.014f, 0.098f)], lod == 0 ? 8 : 4, true, true);
                if (lod > 0) break;
                m.With(KitMaterial.Cloth, Tint.Rgb(0.93f, 0.90f, 0.82f));
                m.Lathe(new Vector3(0, 0.125f, 0.043f), [new(0.052f, 0), new(0.046f, 0.040f), new(0.012f, 0.066f)], 8, false, true);
                m.With(KitMaterial.Iron, Tint.Grey(0.10f));
                foreach (float s in (ReadOnlySpan<float>)[-1f, 1f]) m.Box(new Vector3(s * 0.017f - 0.005f, 0.122f, 0.088f), new Vector3(s * 0.017f + 0.005f, 0.132f, 0.097f));
                break;
            }
            case Thing.Knuckles:
                // A few on the ground, and one in the air.
                m.With(KitMaterial.Plaster, Tint.Rgb(0.93f, 0.89f, 0.78f));
                for (int i = 0; i < (hand == 1 ? 1 : lod == 0 ? 5 : 3); i++)
                {
                    float a = i * 2.4f, r = hand == 1 ? 0 : 0.035f + 0.022f * i, half = 0.013f * (lod == 0 ? 1 : 1.5f);
                    var at = new Vector3(MathF.Sin(a) * r, half, MathF.Cos(a) * r);
                    m.Push(at, a);
                    m.Box(new Vector3(-half * 1.6f, -half, -half * 0.8f), new Vector3(half * 1.6f, half, half * 0.8f));
                    m.Pop();
                }
                break;
            case Thing.Faggot:
            {
                int sticks = lod == 0 ? 11 : lod == 1 ? 5 : 1;
                m.With(KitMaterial.Timber, Tint.Rgb(0.55f, 0.42f, 0.30f));
                if (sticks == 1) { m.Pole(new Vector3(0, -0.46f, 0), new Vector3(0, 0.46f, 0), 0.075f, 0.070f, 4); break; }
                for (int i = 0; i < sticks; i++)
                {
                    float a = i * 2.4f, r = 0.070f * MathF.Sqrt((i + 0.3f) / sticks), over = 0.10f * MathF.Sin(i * 5.1f);
                    var middle = new Vector3(MathF.Sin(a) * r, 0, MathF.Cos(a) * r);
                    var splay = new Vector3(MathF.Sin(i * 3.3f), 0, MathF.Cos(i * 1.7f)) * 0.03f;
                    float thickness = (lod == 0 ? 0.014f : 0.024f) * (0.8f + 0.4f * MathF.Abs(MathF.Sin(i * 7.7f)));
                    m.Pole(middle - splay + new Vector3(0, -0.46f + over, 0), middle + splay + new Vector3(0, 0.46f + over, 0), thickness, thickness * 0.7f, lod == 0 ? 5 : 3);
                }
                if (lod > 0) break;
                m.With(KitMaterial.Rope, Tint.Rgb(0.80f, 0.70f, 0.50f));
                foreach (float s in (ReadOnlySpan<float>)[-0.20f, 0.18f]) m.Lathe(new Vector3(0, s, 0), [new(0.088f, 0), new(0.088f, 0.022f)], 8);
                break;
            }
        }
    }

    private static void Blade(MoverMesh m, float from, float to, float width, float thickness, int lod)
    {
        m.With(KitMaterial.Iron, Steel);
        float w = width / 2 * (lod == 0 ? 1 : lod == 1 ? 1.3f : 1.8f), h = thickness / 2 * (lod == 0 ? 1 : lod == 1 ? 1.6f : 3);
        Ring At(float y, float k) => new(new Vector3(0, y, 0), new Vector3(h * k, 0, 0), new Vector3(0, 0, -w * k), Steel);
        if (lod == 0) m.Tube([At(from, 1), At(from + (to - from) * 0.86f, 0.78f), At(to, 0.08f)], 4, false, false, hard: true);
        else m.Tube([At(from, 1), At(to, 0.15f)], 4, false, false);
    }

    private static void Sword(MoverMesh m, bool toy, float length, int lod)
    {
        bool two = length > 0.85f;
        if (toy)
        {
            m.With(KitMaterial.Timber, Wood);
            m.Beam(new Vector3(0, -0.07f, 0), new Vector3(0, length, 0), 0.036f, 0.012f, Vector3.UnitX);
            m.Beam(new Vector3(0, 0.055f, -0.075f), new Vector3(0, 0.055f, 0.075f), 0.018f, 0.018f, Vector3.UnitY);
            return;
        }
        Blade(m, 0.06f, 0.06f + length, 0.050f, 0.010f, lod);
        m.With(KitMaterial.Iron, Tint.Rgb(0.80f, 0.72f, 0.55f));
        if (lod < 2) m.Beam(new Vector3(0, 0.055f, -0.105f), new Vector3(0, 0.055f, 0.105f), 0.020f, 0.022f, Vector3.UnitY);
        if (lod > 0) return;
        m.With(KitMaterial.Hide, Tint.Rgb(0.22f, 0.12f, 0.08f));
        m.Pole(new Vector3(0, two ? -0.17f : -0.06f, 0), new Vector3(0, 0.05f, 0), 0.013f, 0.015f, 5, false);
        m.With(KitMaterial.Iron, Tint.Rgb(0.85f, 0.75f, 0.55f));
        m.Lathe(new Vector3(0, two ? -0.215f : -0.105f, 0), [new(0.012f, 0), new(0.026f, 0.022f), new(0.012f, 0.050f)], 6, true, true);
    }

    /// <summary>A heater, curved round the arm, with the colours of the realm: halved, or with a band or a cross.</summary>
    private static void Shield(MoverMesh m, Dress k, int lod)
    {
        ReadOnlySpan<Vector2> outline = lod == 0
            ? [new(-0.36f, 0.010f), new(-0.24f, 0.105f), new(-0.08f, 0.185f), new(0.10f, 0.215f), new(0.27f, 0.215f)]
            : lod == 1 ? [new(-0.36f, 0.012f), new(-0.05f, 0.195f), new(0.27f, 0.215f)] : [new(-0.34f, 0.05f), new(0.27f, 0.215f)];
        Vector2[] edge = outline.ToArray();
        int n = lod == 0 ? 5 : lod == 1 ? 3 : 2;
        Vector3[] Face(float back, bool turned)
        {
            var p = new Vector3[edge.Length * n];
            for (int r = 0; r < edge.Length; r++)
                for (int c = 0; c < n; c++)
                {
                    float x = 1 - 2f * c / (n - 1);
                    if (turned) x = -x;
                    float round = n == 2 ? 0 : 0.055f * (1 - x * x);
                    p[r * n + c] = new Vector3(x * edge[r].Y, edge[r].X + (r == edge.Length - 1 && n > 2 ? 0.02f * (1 - x * x) : 0), 0.045f + round - back);
                }
            return p;
        }
        int device = k.Look % 3;
        uint one = k.Realm1, two = k.Realm2;
        Paint Of(int r, int c)
        {
            bool half = c < (n - 1) / 2;
            uint tint = device switch
            {
                0 => half ? one : two,
                1 => lod == 0 ? r == 2 || c is 1 or 2 && false ? two : one : r == edge.Length - 2 ? two : one,
                _ => lod == 0 ? (c is 1 or 2) == (r is 0 or 3) ? two : one : half == (r == 0) ? one : two
            };
            return new Paint(tint, KitMaterial.Cloth);
        }
        // Rows go up and columns to the right seen from in front, which faces them forward.
        Weave.Skin(m, Face(0, false), edge.Length, n, false, Of);
        Weave.Skin(m, Face(0.016f, true), edge.Length, n, false, (_, _) => new Paint(Tint.Rgb(0.75f, 0.60f, 0.45f), KitMaterial.Planks));
        if (lod > 0) return;
        m.With(KitMaterial.Iron, Tint.Grey(0.75f));
        m.Push(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0.06f, 0.095f));
        m.Lathe(default, [new(0.050f, 0), new(0.036f, 0.022f), new(0.010f, 0.032f)], 7, false, true);
        m.Pop();
        // The rim along the top.
        m.With(KitMaterial.Hide, Leather);
        m.Pole([new(0.216f, 0.270f, 0.040f), new(0.108f, 0.286f, 0.080f), new(0, 0.291f, 0.094f), new(-0.108f, 0.286f, 0.080f), new(-0.216f, 0.270f, 0.040f)], [0.011f], 3, false);
    }

    private static void Bow(MoverMesh m, Pose o, int hand, int lod)
    {
        // Yew, as tall as the archer. The tips come back as the string does.
        float draw = o.Draw, back = -0.17f - draw * 0.22f, tip = 0.86f - draw * 0.13f;
        int sides = lod == 0 ? 5 : 3;
        float thick = lod == 0 ? 1 : lod == 1 ? 1.5f : 2.2f;
        m.With(KitMaterial.Timber, Tint.Rgb(0.88f, 0.62f, 0.38f));
        Vector3[] stave = lod == 2 ? [new(0, -tip, back), new(0, 0, 0.01f), new(0, tip, back)]
            : [new(0, -tip, back), new(0, -tip * 0.55f, back * 0.36f), new(0, 0, 0.008f), new(0, tip * 0.55f, back * 0.36f), new(0, tip, back)];
        float[] size = lod == 2 ? [0.009f * thick, 0.016f * thick, 0.009f * thick] : [0.007f * thick, 0.014f * thick, 0.017f * thick, 0.014f * thick, 0.007f * thick];
        m.Pole(stave, size, sides);
        if (lod == 2) return;
        // The string goes by the hand that draws it, wherever that has got to.
        Vector3 nock = new(0, 0, back);
        if (draw > 0.02f && Matrix4x4.Invert(o.Arms[hand].Held, out Matrix4x4 into)) nock = Vector3.Transform(o.Arms[1 - hand].Wrist, into);
        m.With(KitMaterial.Rope, Tint.Rgb(0.95f, 0.92f, 0.82f));
        float cord = lod == 0 ? 0.0035f : 0.005f;
        Thread(m, new Vector3(0, -tip, back), nock, cord);
        Thread(m, nock, new Vector3(0, tip, back), cord);
        if (o.Arrow <= 0 || lod > 0) return;
        // Not there is the same as very small: the corners have to be somewhere.
        Vector3 from = o.Arrow > 0.9f ? nock : nock * 0.5f, head = o.Arrow > 0.9f ? new Vector3(0.015f, 0.015f, 0.09f) : from + new Vector3(0, 0, 0.75f * o.Arrow);
        if (o.Arrow > 0.9f) head = from + Vector3.Normalize(head - from) * 0.78f;
        Vector3 along = Vector3.Normalize(head - from);
        float k = o.Arrow > 0.9f ? 1 : o.Arrow;
        m.Push(Weave.Frame(from, along, Vector3.UnitX));
        m.Push(Matrix4x4.CreateScale(k));
        m.With(KitMaterial.Timber, Wood);
        m.Pole(default, new Vector3(0, 0.74f, 0), 0.005f, 0.005f, 3);
        m.With(KitMaterial.Iron, Steel);
        m.Pole(new Vector3(0, 0.73f, 0), new Vector3(0, 0.80f, 0), 0.011f, 0.001f, 3);
        m.With(KitMaterial.Cloth, Tint.Rgb(0.92f, 0.90f, 0.86f));
        m.QuadBothFaces(new(0, 0.03f, -0.022f), new(0, 0.03f, 0.022f), new(0, 0.15f, 0.016f), new(0, 0.15f, -0.016f), 0.003f);
        m.Pop();
        m.Pop();
    }

    /// <summary>A cord that turns with whatever it is tied to and has the same corners however short it gets.</summary>
    private static void Thread(MoverMesh m, Vector3 a, Vector3 b, float r)
    {
        Vector3 along = Weave.Direction(a, b);
        Vector3[] p = Weave.Limb([a, b], Vector3.UnitX, [new(r, r, 0), new(r, r, 0)], 3);
        _ = along;
        Weave.Skin(m, p, 2, 3, true, (_, _) => new Paint(m.Colour, m.Material));
    }

    private static void Lute(MoverMesh m, int lod)
    {
        // Half a pear with a flat face, and a neck that ends in a bent pegbox. The hand is on the neck.
        int n = lod == 0 ? 7 : 4;
        Vector2[] rows = lod == 0 ? [new(-0.660f, 0.030f), new(-0.630f, 0.105f), new(-0.540f, 0.155f), new(-0.430f, 0.140f), new(-0.320f, 0.075f), new(-0.250f, 0.028f)]
            : [new(-0.660f, 0.05f), new(-0.520f, 0.155f), new(-0.250f, 0.030f)];
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = MathF.PI + MathF.PI * c / (n - 1);
                p[r * n + c] = new Vector3(rows[r].Y * MathF.Cos(a), rows[r].X, rows[r].Y * 0.85f * MathF.Sin(a));
            }
        Weave.Skin(m, p, rows.Length, n, false, (_, c) => new Paint(c % 2 == 0 ? Tint.Rgb(0.72f, 0.42f, 0.22f) : Tint.Rgb(0.52f, 0.28f, 0.15f), KitMaterial.Timber));
        var front = new Vector3[rows.Length * 2];
        for (int r = 0; r < rows.Length; r++)
        {
            front[r * 2] = new Vector3(rows[r].Y, rows[r].X, 0);
            front[r * 2 + 1] = new Vector3(-rows[r].Y, rows[r].X, 0);
        }
        Weave.Skin(m, front, rows.Length, 2, false, (_, _) => new Paint(Tint.Rgb(1, 0.86f, 0.62f), KitMaterial.Planks));
        m.With(KitMaterial.Timber, Tint.Rgb(0.45f, 0.28f, 0.17f));
        m.Beam(new Vector3(0, -0.36f, -0.002f), new Vector3(0, 0.10f, -0.002f), 0.040f, 0.020f, Vector3.UnitZ, taper: 0.85f);
        m.Beam(new Vector3(0, 0.09f, 0), new Vector3(0, 0.15f, -0.13f), 0.040f, 0.022f, Vector3.UnitY, taper: 0.8f);
        if (lod > 0) return;
        m.With(KitMaterial.Timber, Tint.Rgb(0.20f, 0.13f, 0.09f));
        // The rose, and the bridge.
        Span<Vector3> rose = stackalloc Vector3[8];
        for (int i = 0; i < 8; i++) rose[i] = new Vector3(0.038f * MathF.Cos(MathF.Tau * i / 8), -0.42f + 0.038f * MathF.Sin(MathF.Tau * i / 8), 0.003f);
        m.Flat(rose);
        m.Beam(new Vector3(-0.055f, -0.575f, 0.005f), new Vector3(0.055f, -0.575f, 0.005f), 0.012f, 0.010f, Vector3.UnitZ);
        m.With(KitMaterial.Rope, Tint.Rgb(0.95f, 0.93f, 0.85f));
        foreach (float x in (ReadOnlySpan<float>)[-0.010f, 0.010f]) m.Flat([new(x - 0.002f, -0.575f, 0.012f), new(x + 0.002f, -0.575f, 0.012f), new(x + 0.002f, 0.09f, 0.012f), new(x - 0.002f, 0.09f, 0.012f)]);
    }

    /// <summary>
    /// The realm's banner. On even ones it hangs from a bar across the pole, on odd ones it flies from the pole
    /// itself; either way it moves with the round of poses and lies down when the pole does.
    /// </summary>
    private static void Banner(MoverMesh m, Dress k, Pose o, int hand, int lod)
    {
        float thick = lod == 0 ? 1 : lod == 1 ? 1.4f : 2;
        const float top = 3.25f;
        bool barred = k.Look % 2 == 0;
        m.With(KitMaterial.Timber, Wood);
        m.Pole(new Vector3(0, 0.012f, 0), new Vector3(0, top, 0), 0.020f * thick, 0.016f * thick, lod == 0 ? 6 : 3, lod < 2);
        m.With(KitMaterial.Iron, Tint.Rgb(1, 0.82f, 0.45f));
        if (lod < 2) m.Lathe(new Vector3(0, top - 0.01f, 0), [new(0.018f, 0), new(0.036f, 0.05f), new(0.004f, 0.19f)], lod == 0 ? 6 : 4, true);

        int rows = lod == 0 ? 7 : lod == 1 ? 4 : 2, columns = lod == 0 ? 7 : lod == 1 ? 4 : 2;
        Matrix4x4 held = o.Arms[hand].Held;
        Matrix4x4.Invert(held, out Matrix4x4 into);
        // Which way is down, as the pole sees it: 1 when it stands and 0 when it lies.
        float upright = Math.Clamp(held.M22 * 1.4f - 0.2f, 0, 1);
        Vector3 down = Vector3.Normalize(Vector3.TransformNormal(-Vector3.UnitY, into)), windward = Vector3.TransformNormal(new Vector3(0, 0, -1), into);
        Vector3 fall = Vector3.Normalize(Vector3.Lerp(new Vector3(0, -1, 0), down, 0.8f * upright));
        float wind = 0.10f + MathF.Min(0.5f, -o.Wind.Z * 2.2f), wave = o.Phase * MathF.Tau;
        var p = new Vector3[rows * columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                float u = c / (columns - 1f), v = 1 - r / (rows - 1f);
                Vector3 at;
                if (barred)
                {
                    float x = (0.5f - u) * 0.84f, drop = v * 1.15f;
                    // Two tails.
                    if (r == 0) drop -= 0.20f * (1 - MathF.Abs(2 * MathF.Abs(2 * u - 1) - 1));
                    float belly = v * v * wind * 0.75f + 0.030f * v * MathF.Sin(wave - v * 4 + u * 2.5f) + 0.026f * v * MathF.Sin(u * 13);
                    at = new Vector3(x, top - 0.14f, 0.035f) + fall * drop + Weave.Direction(default, windward + fall * 0.001f) * belly * upright;
                    at.X += 0.02f * v * MathF.Sin(wave);
                }
                else
                {
                    // The free corner hangs, the more the less wind there is.
                    float slack = 0.95f - wind, reach = u * 1.25f;
                    Vector3 fly = Vector3.Normalize(Vector3.Lerp(new Vector3(0.10f, 0, -1), new Vector3(0.10f, 0, -1) + fall * 0.9f, slack * upright));
                    at = new Vector3(0, top - 0.10f - v * 0.95f, 0) + fly * reach + fall * (0.16f * u * u * slack * upright);
                    at += new Vector3(0.055f * MathF.Sin(u * 7.5f - wave) + 0.04f * MathF.Sin(u * 5 + v * 4), 0, 0) * MathF.Min(1, u * 2.2f);
                }
                p[r * columns + c] = at;
            }
        // Nothing hangs through the ground.
        for (int i = 0; i < p.Length; i++)
        {
            Vector3 world = Vector3.Transform(p[i], held);
            if (world.Y > 0.03f) continue;
            world.Y = 0.03f + 0.012f * (i % 3);
            p[i] = Vector3.Transform(world, into);
        }
        uint one = k.Realm1, two = k.Realm2;
        Paint Of(int r, int c)
        {
            int mid = (columns - 1) / 2;
            uint tint = lod == 2 ? one : lod == 1 ? c == mid || r == (rows - 1) / 2 ? two : one
                : k.Look % 3 == 0 ? c is 2 or 3 || r is 2 or 3 ? two : one : k.Look % 3 == 1 ? (c < 3) == (r < 3) ? two : one : c < 3 ? one : two;
            return new Paint(tint, KitMaterial.Cloth);
        }
        // For the one that hangs, columns run to the right seen from in front; the other is seen from its left.
        Weave.Skin(m, p, rows, columns, false, Of);
        var other = new Vector3[p.Length];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++) other[r * columns + c] = p[r * columns + columns - 1 - c] + (barred ? new Vector3(0, 0, -0.004f) : new Vector3(-0.004f, 0, 0));
        Weave.Skin(m, other, rows, columns, false, (r, c) => Of(r, columns - 2 - c).Dark(0.92f));
        if (!barred || lod == 2) return;
        m.With(KitMaterial.Timber, Wood);
        m.Pole(new Vector3(-0.45f, top - 0.14f, 0.025f), new Vector3(0.45f, top - 0.14f, 0.025f), 0.014f * thick, 0.014f * thick, lod == 0 ? 5 : 3);
    }

    /// <summary>Wickerwork, and what the one who carries it would have in it.</summary>
    public static void BasketOf(MoverMesh m, Vector3 foot, float bottom, float top, float height, Dress k, int lod)
    {
        int n = lod == 0 ? 8 : 5;
        m.With(KitMaterial.Straw, Wicker);
        m.Lathe(foot, lod == 0 ? [new(bottom, 0), new((bottom + top) * 0.52f, height * 0.5f), new(top, height)] : [new(bottom, 0), new(top, height)], n, true);
        (uint what, KitMaterial of) = k.Role switch
        {
            Role.Baker => (Bread, KitMaterial.Plaster),
            Role.Fisher or Role.Sailor => (Tint.Rgb(0.62f, 0.68f, 0.72f), KitMaterial.Hide),
            Role.Craftsman => (Tint.Rgb(0.90f, 0.86f, 0.76f), KitMaterial.Cloth),
            Role.Farmer => (Tint.Rgb(0.48f, 0.58f, 0.25f), KitMaterial.Straw),
            _ => (Tint.Rgb(0.74f, 0.42f, 0.24f), KitMaterial.Plaster)
        };
        m.With(of, what);
        m.Lathe(foot, [new(top * 0.93f, height * 0.90f), new(top * 0.55f, height * 1.18f)], n, false, true);
        if (lod > 0) return;
        m.With(KitMaterial.Straw, Tint.Scale(Wicker, 0.45f));
        m.Lathe(foot, [new(top * 0.92f, height * 0.88f), new(top, height)], n, inward: true);
        // Three things one can count, for what is a heap otherwise.
        for (int i = 0; i < 3; i++)
        {
            float a = MathF.Tau * i / 3 + 0.4f;
            Vector3 at = foot + new Vector3(MathF.Cos(a) * top * 0.50f, height * 1.02f, MathF.Sin(a) * top * 0.50f);
            m.With(of, Tint.Scale(what, 0.86f + 0.12f * i));
            if (k.Role == Role.Baker) m.Pole([at - new Vector3(0.05f, 0, 0.05f), at + new Vector3(0, 0.035f, 0), at + new Vector3(0.05f, 0, 0.05f)], [0.020f, 0.036f, 0.020f], 5);
            else m.Lathe(at, [new(0.025f, 0), new(0.045f, 0.030f), new(0.018f, 0.062f)], 5, false, true);
        }
    }
}

internal static partial class Folk
{
    /// <summary>What is hung about somebody: at the belt, on the back, over the shoulder.</summary>
    private static void Worn(MoverMesh m, Dress k, Pose o, Pose.Figure f, Garment g, int lod)
    {
        float quarter = MathF.PI / 2, behind = 0.115f + k.Belly * 0.3f + (k.Cape == Dress.Capes.None ? 0 : 0.055f);
        int sides = lod == 0 ? 5 : 3;
        uint leather = Tint.Rgb(0.33f, 0.21f, 0.13f);
        if (k.PurseAtBelt && lod == 0)
        {
            Vector3 at = o.Surface(f, 0.115f, 0.95f, 0.030f);
            m.With(KitMaterial.Hide, Tint.Rgb(0.50f, 0.30f, 0.17f));
            m.Lathe(at + new Vector3(0, -0.150f, 0), [new(0.030f, 0), new(0.052f, 0.035f), new(0.022f, 0.115f), new(0.030f, 0.140f)], 6, true, true);
        }
        if (k.Scabbard)
        {
            // From the left hip down and back; whoever sits has it lie along the ground.
            Vector3 at = o.Surface(f, 0.10f, 0.15f, 0.035f), way = Vector3.Normalize(Vector3.TransformNormal(new Vector3(0.10f, -0.86f, -0.50f), o.Pelvis));
            float length = k.Fight == Dress.Fights.Sword ? 0.90f : 0.78f;
            Vector3 end = at + way * length;
            float floor = 0.04f;
            if (end.Y < floor)
            {
                Vector3 flat = Vector3.Normalize(new Vector3(way.X, 0, way.Z) + 0.001f * Vector3.UnitX);
                float drop = Math.Clamp(floor - at.Y, -length, length);
                way = Vector3.Normalize(flat * MathF.Sqrt(MathF.Max(0.0001f, length * length - drop * drop)) + new Vector3(0, drop, 0));
            }
            m.Push(Weave.Frame(at, way, Vector3.UnitX));
            m.With(KitMaterial.Hide, k.Role == Role.Noble ? Tint.Rgb(0.45f, 0.14f, 0.12f) : Tint.Rgb(0.24f, 0.15f, 0.10f));
            float w = lod == 0 ? 1 : 1.35f;
            m.Tube([new(new Vector3(0, 0.02f, 0), new Vector3(0.012f * w, 0, 0), new Vector3(0, 0, -0.028f * w), m.Colour), new(new Vector3(0, length, 0), new Vector3(0.008f * w, 0, 0), new Vector3(0, 0, -0.014f * w), m.Colour)], 4);
            if (k.Right != Thing.Sword)
            {
                // The hilt of what is in it. Drawn, it is in the hand.
                m.With(KitMaterial.Iron, Tint.Rgb(0.85f, 0.76f, 0.56f));
                m.Beam(new Vector3(0, 0.005f, -0.095f), new Vector3(0, 0.005f, 0.095f), 0.020f * w, 0.022f * w, Vector3.UnitY);
                if (lod == 0)
                {
                    m.Lathe(new Vector3(0, -0.175f, 0), [new(0.012f, 0), new(0.026f, 0.022f), new(0.012f, 0.048f)], 6, true, true);
                    m.With(KitMaterial.Hide, Tint.Rgb(0.22f, 0.12f, 0.08f));
                    m.Pole(new Vector3(0, -0.135f, 0), new Vector3(0, 0, 0), 0.013f, 0.015f, 5, false);
                }
            }
            m.Pop();
        }
        if (k.Satchel)
        {
            Vector3 at = o.Surface(f, 0.02f, -0.25f, 0.055f), along = Vector3.TransformNormal(Vector3.UnitZ, o.Pelvis);
            along = Vector3.Normalize(along with { Y = 0 } + new Vector3(0, 0, 0.001f));
            at.Y = MathF.Max(at.Y, 0.22f);
            m.Push(Weave.Frame(at, Vector3.UnitY, along));
            m.With(KitMaterial.Canvas, Tint.Rgb(0.60f, 0.48f, 0.34f));
            m.Box(new Vector3(-0.038f, -0.20f, -0.105f), new Vector3(0.038f, 0.015f, 0.105f));
            m.With(KitMaterial.Hide, leather);
            if (lod == 0) m.Quad(new(0.0415f, -0.10f, 0.107f), new(0.0415f, -0.10f, -0.107f), new(0.040f, 0.018f, -0.107f), new(0.040f, 0.018f, 0.107f));
            m.Pop();
        }
        if ((k.Satchel || k.Drum || k.Coil || k.Quiver) && lod == 0)
        {
            var strap = k.Coil ? new Paint(Tint.Rgb(0.85f, 0.74f, 0.55f), KitMaterial.Rope) : new Paint(leather, KitMaterial.Hide);
            float half = k.Coil ? 0.034f : 0.017f, off = k.Cape == Dress.Capes.Shoulders ? 0.075f : k.Coil ? 0.022f : 0.012f;
            // Over the right shoulder and down to the left hip, in front and behind.
            float over = MathF.PI * 0.80f, top = 0.515f;
            Strip(m, g, [(0.06f, 0.10f), (0.17f, 0.80f), (0.32f, quarter + 0.05f), (0.44f, quarter + 0.60f), (top, over), (0.545f, MathF.PI * 0.95f)], half, off, strap);
            Strip(m, g, [(0.545f, MathF.PI * 1.02f), (top, MathF.PI * 1.20f), (0.42f, MathF.PI * 1.35f), (0.30f, MathF.PI * 1.52f), (0.17f, MathF.PI * 1.75f), (0.06f, MathF.PI * 1.97f)], half, off, strap);
        }

        m.Push(o.Chest);
        if (k.Quiver)
        {
            var foot = new Vector3(0.03f, 0.12f, -behind - 0.055f);
            var mouth = new Vector3(-0.105f, 0.545f, -behind - 0.045f);
            Vector3 way = Vector3.Normalize(mouth - foot);
            m.With(KitMaterial.Hide, Tint.Rgb(0.42f, 0.27f, 0.17f));
            m.Pole(foot, mouth, 0.040f, 0.052f, lod == 0 ? 6 : 4);
            m.With(KitMaterial.Cloth, Tint.Rgb(0.93f, 0.90f, 0.84f));
            if (lod == 0)
                for (int i = 0; i < 4; i++)
                {
                    Vector3 at = mouth + new Vector3(0.026f * MathF.Cos(i * 1.7f), 0, 0.022f * MathF.Sin(i * 1.7f));
                    m.QuadBothFaces(at + new Vector3(-0.014f, 0, 0), at + new Vector3(0.014f, 0, 0), at + way * 0.15f + new Vector3(0.012f, 0, 0), at + way * 0.15f + new Vector3(-0.012f, 0, 0), 0.006f);
                }
            else m.Pole(mouth, mouth + way * 0.14f, 0.036f, 0.045f, 3);
        }
        if (k.LuteOnBack)
        {
            m.Push(Weave.Frame(new Vector3(-0.14f, 0.52f, -behind - 0.035f), new Vector3(-0.45f, 1, 0.02f), new Vector3(0, 0, 1)));
            Things.Draw(m, Thing.Lute, k, o, 0, lod);
            m.Pop();
        }
        if (k.ShieldOnBack)
        {
            m.Push(Weave.Frame(new Vector3(0, 0.27f, -behind - 0.005f), Vector3.UnitY, -Vector3.UnitZ));
            Things.Draw(m, Thing.Shield, k, o, 0, lod);
            m.Pop();
        }
        if (k.Creel) Things.BasketOf(m, new Vector3(0, 0.10f, -behind - 0.115f), 0.085f, 0.120f, 0.27f, k, lod);
        if (k.Sack)
        {
            uint canvas = k.Role == Role.Thief ? Tint.Rgb(0.42f, 0.37f, 0.30f) : Tint.Rgb(0.80f, 0.72f, 0.57f);
            m.With(KitMaterial.Canvas, canvas);
            if (k.Role == Role.Thief)
            {
                // Slung over the back, its neck in the fist at the shoulder.
                Vector3[] path = [new(-0.02f, 0.02f, -behind - 0.10f), new(-0.03f, 0.12f, -behind - 0.15f), new(-0.06f, 0.30f, -behind - 0.12f), new(-0.12f, 0.50f, -behind - 0.03f), new(-0.150f, 0.565f, 0.02f), new(-0.165f, 0.480f, 0.170f)];
                m.Pole(path, [0.075f, 0.165f, 0.135f, 0.060f, 0.034f, 0.026f], lod == 0 ? 7 : 4);
            }
            else m.Sack(new Vector3(-0.215f, 0.485f, -0.05f), 0.72f, 0.31f, 0.27f, 0.12f, lod, canvas);
        }
        m.Pop();

        if (k.Drum)
        {
            m.Push(Matrix4x4.CreateRotationX(0.20f) * Matrix4x4.CreateTranslation(0.10f, -0.16f, 0.335f) * o.Pelvis);
            m.With(KitMaterial.Cloth);
            int n = lod == 0 ? 12 : 6;
            Vector3[] p = new Vector3[2 * n];
            for (int c = 0; c < n; c++)
            {
                float a = MathF.Tau * c / n;
                p[c] = new Vector3(0.170f * MathF.Cos(a), 0, 0.170f * MathF.Sin(a));
                p[n + c] = p[c] + new Vector3(0, 0.27f, 0);
            }
            Weave.Skin(m, p, 2, n, true, (_, c) => Cloth(c % 2 == 0 ? k.Realm1 : k.Realm2));
            m.With(KitMaterial.Hide, Tint.Rgb(0.95f, 0.90f, 0.78f));
            m.Lathe(new Vector3(0, 0.27f, 0), [new(0.170f, 0), new(0.020f, 0.004f)], n, capTop: true);
            m.Colour = Tint.Rgb(0.6f, 0.5f, 0.4f);
            m.Lathe(default, [new(0.010f, -0.001f), new(0.170f, 0)], n, inward: false);
            if (lod == 0)
            {
                m.With(KitMaterial.Timber, Tint.Rgb(0.60f, 0.42f, 0.28f));
                m.Lathe(new Vector3(0, -0.012f, 0), [new(0.177f, 0), new(0.177f, 0.034f)], n, true);
                m.Lathe(new Vector3(0, 0.247f, 0), [new(0.177f, 0), new(0.177f, 0.034f)], n);
                m.Lathe(new Vector3(0, 0.247f, 0), [new(0.177f, 0.034f), new(0.166f, 0.0345f)], n);
            }
            m.Pop();
        }
        if (k.HeadBasket)
        {
            m.Push(HeadFrame(k, o));
            m.With(KitMaterial.Cloth, Tint.Rgb(0.60f, 0.40f, 0.30f));
            if (lod == 0) m.Lathe(new Vector3(0, 0.825f, -0.01f), [new(0.070f, 0), new(0.085f, 0.016f), new(0.070f, 0.034f)], 8, true, true);
            Things.BasketOf(m, new Vector3(0, 0.852f, -0.01f), 0.135f, 0.195f, 0.15f, k, lod);
            m.Pop();
        }
    }
}
