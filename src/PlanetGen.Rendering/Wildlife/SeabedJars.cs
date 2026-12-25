using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The cargo of a ship that is long gone: jars for wine and oil.</summary>
internal static class SeabedJars
{
    /// <summary>A shape of jar as (radius, height), from the foot to the lip, for one a metre tall. The last of all is inside the neck.</summary>
    /// <param name="Shoulder">Where the handles come down, and <paramref name="Neck"/> where they start.</param>
    private readonly record struct JarForm(Vector2[] Profile, float Shoulder, float Neck, float Handle);

    private static readonly JarForm[] Jars =
    [
        // Long and slim, with a spike to stand in sand.
        new([new(0.022f, 0), new(0.035f, 0.10f), new(0.120f, 0.26f), new(0.150f, 0.48f), new(0.135f, 0.66f), new(0.055f, 0.76f), new(0.050f, 0.95f), new(0.068f, 1.0f), new(0.042f, 0.99f), new(0, 0.86f)], 0.69f, 0.95f, 0.11f),
        // Round-bellied, for oil.
        new([new(0.040f, 0), new(0.170f, 0.14f), new(0.260f, 0.36f), new(0.255f, 0.58f), new(0.150f, 0.76f), new(0.070f, 0.82f), new(0.066f, 0.94f), new(0.096f, 1.0f), new(0.056f, 0.99f), new(0, 0.88f)], 0.72f, 0.92f, 0.15f),
        // Flat-footed and high-shouldered.
        new([new(0.080f, 0), new(0.105f, 0.12f), new(0.160f, 0.38f), new(0.190f, 0.60f), new(0.130f, 0.74f), new(0.060f, 0.80f), new(0.055f, 0.95f), new(0.076f, 1.0f), new(0.046f, 0.99f), new(0, 0.88f)], 0.70f, 0.94f, 0.13f)
    ];

    private readonly record struct Lie(float X, float Z, float Y, float Turn, float Tip, int Kind, float Size, float Broken);

    public static void Heap(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        ReadOnlySpan<uint> clays = [Hue.Of(0.84f, 0.54f, 0.38f), Hue.Of(0.88f, 0.70f, 0.50f), Hue.Of(0.72f, 0.46f, 0.36f), Hue.Of(0.80f, 0.66f, 0.54f)];
        var lies = new List<Lie>();
        switch (individual)
        {
            case 1:
                // As they were stowed: rows on their sides, a second layer in the gaps of the first.
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 6 - row; i++)
                        lies.Add(new((i - 2.5f + row * 0.5f) * 0.34f + rng.Range(-0.03f, 0.03f), rng.Range(-0.12f, 0.12f) - 0.45f, 0.10f + row * 0.26f, rng.Range(-0.08f, 0.08f), 1.50f + rng.Range(-0.05f, 0.05f), 0, rng.Range(1.0f, 1.08f), i == 4 && row == 0 ? 0.62f : 0));
                for (int i = 0; i < 3; i++) lies.Add(new(rng.Range(-1.2f, 1.2f), 0.85f + 0.3f * i, 0.08f, rng.Range(0, 6), 1.4f, 0, 1, i == 1 ? 0.55f : 0));
                break;
            default:
                int count = individual switch { 0 => 15, 2 => 10, _ => 13 };
                for (int i = 0; i < count; i++)
                {
                    float r = 1.15f * MathF.Sqrt((i + 0.3f) / count), a = i * 2.39996f + rng.Range(-0.3f, 0.3f);
                    bool upright = i % 5 == 3;
                    float top = MathF.Max(0, 0.30f - r * 0.34f) * (i % 2);
                    lies.Add(new(MathF.Sin(a) * r, MathF.Cos(a) * r, upright ? -rng.Range(0.30f, 0.55f) : 0.10f + top, rng.Range(0, 6.28f), upright ? rng.Range(0.1f, 0.4f) : rng.Range(1.25f, 1.65f),
                                  individual == 0 ? i % 4 == 2 ? 1 : 0 : individual == 2 ? 2 : i % 3, rng.Range(0.85f, 1.1f), i % (individual == 2 ? 2 : 4) == 1 ? rng.Range(0.45f, 0.68f) : 0));
                }
                break;
        }
        if (lod == 2) lies.RemoveRange(lies.Count * 3 / 4, lies.Count - lies.Count * 3 / 4);
        uint silt = Hue.Of(0.74f, 0.68f, 0.54f), moss = Hue.Of(0.46f, 0.50f, 0.30f), crust = Hue.Of(0.82f, 0.54f, 0.58f);
        for (int i = 0; i < lies.Count; i++)
        {
            Lie j = lies[i];
            uint clay = Hue.Vary(clays[(i + individual) % clays.Length], ref rng, 0.10f);
            Matrix4x4 place = Matrix4x4.CreateScale(j.Size) * Matrix4x4.CreateRotationX(j.Tip) * Matrix4x4.CreateRotationY(j.Turn) * Matrix4x4.CreateTranslation(new Vector3(j.X, j.Y, j.Z));
            int salt = 1500 + individual * 40 + i;
            // Silt lies on what faces up, and things have grown here and there.
            uint Worn(Vector3 p, uint c)
            {
                Vector3 w = Vector3.Transform(p, place), axis = Vector3.Transform(new Vector3(0, p.Y, 0), place);
                float up = (w - axis).Y / MathF.Max(0.02f, Vector3.Distance(w, axis)), n = Growing.Noise(w * 6, salt);
                c = Hue.Mix(c, silt, Growing.Step(0.35f, 1, up + 0.6f * (n - 0.5f)) * 0.75f);
                c = Hue.Mix(c, moss, Growing.Step(0.55f, 0.8f, Growing.Noise(w * 4.5f, salt + 1)) * 0.7f);
                return Hue.Mix(c, crust, Growing.Step(0.68f, 0.8f, Growing.Noise(w * 7, salt + 2)) * 0.7f);
            }
            m.Push(place);
            Jar(m, Jars[j.Kind], j.Broken, clay, Worn, lod, salt);
            m.Pop();
        }

        if (lod == 2) return;
        // Sherds.
        m.With(KitMaterial.Plaster);
        int sherds = lod == 0 ? 16 : 5;
        for (int i = 0; i < sherds; i++)
        {
            float a = rng.Range(0, 6.28f), r = rng.Range(0.5f, 1.9f), s = rng.Range(0.06f, 0.14f) * (lod == 1 ? 1.4f : 1);
            uint clay = Hue.Vary(clays[i % clays.Length], ref rng, 0.15f);
            Vector3 n = Vector3.Normalize(new Vector3(rng.Range(-0.6f, 0.6f), 1, rng.Range(-0.6f, 0.6f))), x = Vector3.Normalize(Vector3.Cross(n, Growing.Towards(a, 0.1f))) * s, z = Vector3.Cross(x, n);
            Vector3 c = Growing.Towards(a, 0) * r + new Vector3(0, s * 0.20f, 0), bow = n * s * 0.28f;
            Vector3[] rim = [c - x - z * 0.6f, c - x * 0.2f + z * 0.9f, c + x + z * 0.4f, c + x * 0.5f - z];
            Vector3 under = -n * (lod == 0 ? 0.012f : 0.001f);
            m.Flat([rim[0], rim[1], rim[2], rim[3]], clay);
            m.Flat([rim[3] + under, rim[2] + under, rim[1] + under, rim[0] + under], Hue.Shade(clay, 0.7f));
            if (lod == 0) for (int k = 0; k < 4; k++) m.Flat([rim[k], rim[k] + under, rim[(k + 1) % 4] + under, rim[(k + 1) % 4]], Hue.Shade(clay, 1.1f));
        }
        if (lod > 0) return;
        m.Still = true;
        for (int i = 0; i < 3; i++)
        {
            m.Push(Growing.Towards(i * 2.2f + 0.5f, 0) * rng.Range(0.6f, 1.3f), rng.Range(0, 6), 0.7f);
            Seabed.Draw(m, i == 0 ? Growth.RedWeed : i == 1 ? Growth.Bladderwrack : Growth.SeaUrchin, i, 1, 0);
            m.Pop();
        }
    }

    /// <param name="broken">How much of it is left, or 0 if it is whole. It is the top that has gone.</param>
    private static void Jar(SeabedMesh m, JarForm f, float broken, uint clay, Func<Vector3, uint, uint> worn, int lod, int salt)
    {
        if (lod == 2)
        {
            Vector2[] p = f.Profile;
            float top = broken > 0 ? broken : 1;
            m.With(KitMaterial.Plaster);
            m.Bead(new Vector3(0, top / 2, 0), new Vector3(0, top / 2, 0), p[3].X * 1.05f, clay, worn(new Vector3(p[3].X, p[3].Y, 0), clay), 0.45f, 5);
            return;
        }
        int sides = lod == 0 ? 8 : 5;
        Vector2[] line = lod == 0 ? f.Profile : [f.Profile[0], f.Profile[2], f.Profile[3], f.Profile[5], f.Profile[7], f.Profile[9]];
        m.With(KitMaterial.Plaster);
        if (broken > 0)
        {
            // A ragged edge, and the wall seen from within.
            var kept = line.Where(p => p.Y < broken - 0.12f).ToList();
            float girth = f.Profile[2].X + (f.Profile[3].X - f.Profile[2].X) * Math.Clamp((broken - f.Profile[2].Y) / (f.Profile[3].Y - f.Profile[2].Y), 0, 1);
            kept.Add(new Vector2(girth, broken));
            Vector3 Ragged(int r, int c, Vector3 p) => r == kept.Count - 1 ? p + new Vector3(0, 0.20f * (Growing.Noise(new Vector3(c * 1.7f, 0, 0), salt) - 0.5f), 0) : p;
            m.Turned([.. kept], sides, (r, c) => worn(new Vector3(MathF.Cos(MathF.Tau * c / sides) * kept[r].X, kept[r].Y, MathF.Sin(MathF.Tau * c / sides) * kept[r].X), clay), Ragged, startPoint: false);
            // Cut into the same triangles as the outside, or the two would show through each other.
            float floor = MathF.Max(kept[^2].Y * 0.45f, kept[0].Y + 0.03f);
            Vector2[] within = [new(0, floor), new(kept[^2].X * 0.90f, MathF.Max(kept[^2].Y, floor + 0.01f)), kept[^1]];
            m.Turned(within, sides, (r, _) => Hue.Shade(clay, r == 2 ? 1.1f : r == 1 ? 0.55f : 0.3f), (r, c, p) => r == 2 ? Ragged(kept.Count - 1, c, p) : p, startPoint: true, inside: true);
            Foot(kept[0]);
            return;
        }
        m.Turned(line, sides, (r, c) => r >= line.Length - 1 ? Hue.Shade(clay, 0.2f) : worn(new Vector3(MathF.Cos(MathF.Tau * c / sides) * line[r].X, line[r].Y, MathF.Sin(MathF.Tau * c / sides) * line[r].X), clay), endPoint: true);
        Foot(line[0]);
        if (lod > 0) return;
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            float neck = 0.05f, body = f.Profile[4].X * 0.86f;
            m.Stem([new Vector3(s * neck, f.Neck, 0), new Vector3(s * f.Handle, f.Neck + 0.005f, 0), new Vector3(s * (f.Handle + 0.02f), (f.Neck + f.Shoulder) / 2, 0), new Vector3(s * body, f.Shoulder, 0)],
                   _ => 0.017f, _ => clay, 4, Tip.Open);
        }

        void Foot(Vector2 p)
        {
            var disc = new Vector3[sides];
            for (int i = 0; i < sides; i++) disc[i] = new Vector3(MathF.Cos(MathF.Tau * i / sides) * p.X, p.Y, MathF.Sin(MathF.Tau * i / sides) * p.X);
            m.Flat(disc, clay);
        }
    }
}
