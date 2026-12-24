using System.Numerics;

namespace PlanetGen.Rendering.Nature;

/// <summary>Bushes, ferns, reeds, vines, and the dead wood on the floor of a forest.</summary>
internal static class SmallPlants
{
    private static (Vector3, float) Up(Vector3 p, float height)
        => (new Vector3(p.X * 0.5f / MathF.Max(0.2f, height), 1, p.Z * 0.5f / MathF.Max(0.2f, height)), 0.45f + 0.55f * Math.Clamp(p.Y / height, 0, 1));

    /// <summary>Several stems from one root, leafy to the ground.</summary>
    public static PlantMesh Bush(float height, float spread, Skin leaves, float spray, int count, int seed, bool fine, float bright = 1)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        int n = fine ? count : count / 3;
        float size = spray * (fine ? 1 : 1.6f);
        int lobes = 3 + seed % 3;
        var middles = new Vector3[lobes];
        for (int i = 0; i < lobes; i++)
            middles[i] = dice.Around() * spread * (i == 0 ? 0.05f : 0.48f) + Vector3.UnitY * height * (i == 0 ? 0.56f : dice.Next(0.30f, 0.46f));
        for (int i = 0; i < n; i++)
        {
            Vector3 m = middles[i % lobes];
            Vector3 away = Vector3.Normalize(dice.Ball() + Vector3.UnitY * 0.25f);
            var half = new Vector3(spread * 0.55f, height * 0.44f, spread * 0.55f);
            Vector3 at = m + away * half * dice.Next(0.45f, 0.95f);
            if (at.Y < size * 0.3f) at.Y = size * 0.3f;
            Vector3 along = Vector3.Normalize(away + Vector3.UnitY * 0.55f + dice.Ball() * 0.5f);
            mesh.Card(at - along * size * 0.5f, along, dice.Ball(), size * dice.Next(0.8f, 1.2f), size, leaves,
                      p => (Vector3.Normalize((p - m) / half + new Vector3(p.X, 0, p.Z) * 0.4f / spread + Vector3.UnitY * 0.3f), (0.35f + 0.65f * MathF.Min(1, ((p - m) / half).Length())) * (0.55f + 0.45f * Math.Clamp(p.Y / height, 0, 1))),
                      bend: 0.3f, pieces: 1, bright: bright * dice.Next(0.85f, 1.15f), mirror: dice.Next() < 0.5f);
        }
        if (fine)
            foreach (Vector3 m in middles)
                mesh.Limb(new[] { new Vector3(m.X * 0.1f, -0.1f, m.Z * 0.1f), m * 0.6f, m }, t => 0.028f * height * (1 - 0.7f * t), 4, Skin.BarkBroad, open: 0.4f);
        return mesh;
    }

    public static PlantMesh Fern(float size, int fronds, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        for (int i = 0; i < fronds; i++)
        {
            float a = i * 2.39996f + dice.Next(-0.3f, 0.3f), length = size * dice.Next(0.78f, 1.15f), lean = dice.Next(0.45f, 1.15f);
            var side = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            mesh.Card(side * 0.03f * size - Vector3.UnitY * 0.04f, side * 0.62f + Vector3.UnitY * lean, Vector3.Cross(side, Vector3.UnitY), length, length * 0.52f, Skin.Fern,
                      p => Up(p, size * 0.7f), bend: 1.35f, pieces: fine ? 4 : 2, bright: dice.Next(0.8f, 1.2f), mirror: i % 2 == 0);
        }
        return mesh;
    }

    /// <summary>Upright sheets of blades around a middle: grass, sedge, reeds.</summary>
    public static PlantMesh Tuft(float height, float width, float ring, int sheets, float lean, Skin skin, int seed, bool fine, float bright = 1)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        int n = fine ? sheets : Math.Max(2, sheets / 2);
        for (int i = 0; i < n; i++)
        {
            float a = i * 3.14159f / n + dice.Next(-0.25f, 0.25f), tall = height * dice.Next(0.78f, 1.1f);
            var side = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            Vector3 out_ = Vector3.Cross(side, Vector3.UnitY) * (i % 2 == 0 ? 1 : -1);
            mesh.Card(out_ * ring * dice.Next(0.3f, 1) + side * ring * dice.Next(-0.7f, 0.7f) - Vector3.UnitY * 0.05f * height, Vector3.UnitY + out_ * lean * dice.Next(0.4f, 1.2f), side,
                      tall, width * dice.Next(0.85f, 1.15f), skin, p => Up(p, height), pieces: 1, bright: bright * dice.Next(0.86f, 1.14f), mirror: dice.Next() < 0.5f);
        }
        return mesh;
    }

    /// <summary>Sheets of blades strewn over a round patch, short at its rim, so that patches run together into a sward.</summary>
    public static PlantMesh Sward(float height, float radius, int sheets, float width, Skin skin, int seed, bool fine, float bright)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        int n = fine ? sheets : Math.Max(3, sheets / 2);
        float wide = fine ? width : width * 1.35f;
        for (int i = 0; i < n; i++)
        {
            float away = MathF.Sqrt((i + 0.4f) / n), a = i * 2.39996f + dice.Next(-0.3f, 0.3f);
            Vector3 at = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * radius * away;
            float tall = height * (1 - 0.40f * away) * dice.Next(0.82f, 1.08f);
            Vector3 side = dice.Around(), lean = dice.Around() * dice.Next(0.05f, 0.30f) + at / radius * 0.10f;
            mesh.Card(at - Vector3.UnitY * dice.Next(0.05f, 0.16f) * height, Vector3.UnitY + lean, side, tall, wide * dice.Next(0.85f, 1.15f), skin, p => Up(p, height), pieces: 1,
                      bright: bright * dice.Next(0.86f, 1.14f), mirror: dice.Next() < 0.5f);
        }
        return mesh;
    }

    /// <summary>
    /// Many small fans of blades strewn over a round patch, each from a foot as narrow as a hand: a broad
    /// sheet would show where it goes into the ground as a straight cut.
    /// </summary>
    public static PlantMesh Turf(float height, float radius, int tufts, Skin skin, int seed, bool fine, float bright)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        int n = fine ? tufts : (tufts + 1) / 2;
        for (int i = 0; i < n; i++)
        {
            float away = MathF.Sqrt((i + 0.3f) / n), a = i * 2.39996f + dice.Next(-0.4f, 0.4f), turn = dice.Next(0, 3.14f);
            Vector3 at = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * radius * away - Vector3.UnitY * dice.Next(0.02f, 0.06f) * height;
            float tall = height * (1 - 0.30f * away) * dice.Next(0.72f, 1.10f), shade = bright * dice.Next(0.84f, 1.16f);
            for (int k = 0; k < 2; k++, turn += 1.4f)
                mesh.Card(at, Vector3.UnitY + dice.Around() * dice.Next(0.05f, 0.35f), new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)), tall, tall * (fine ? 1.05f : 1.45f), skin,
                          p => Up(p, height), pieces: 1, bright: shade, mirror: dice.Next() < 0.5f);
        }
        return mesh;
    }

    /// <summary>Broad leaves lying in a rosette.</summary>
    public static PlantMesh Rosette(float size, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        for (int i = 0; i < (fine ? 5 : 3); i++)
        {
            Vector3 side = dice.Around();
            mesh.Card(-Vector3.UnitY * 0.03f - side * size * 0.1f, Vector3.UnitY * dice.Next(0.5f, 1.1f) + side * 0.8f, Vector3.Cross(side, Vector3.UnitY), size * dice.Next(0.8f, 1.1f), size * 1.1f,
                      Skin.Herb, p => Up(p, size), bend: 0.7f, pieces: fine ? 2 : 1, bright: dice.Next(0.85f, 1.15f), mirror: i % 2 == 0);
        }
        return mesh;
    }

    /// <summary>A length of trellis with its vines, running along z.</summary>
    public static PlantMesh Vine(float length, float height, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        for (int i = 0; i < 2; i++)
        {
            float z = (i - 0.5f) * length * 0.98f;
            mesh.Limb(new[] { new Vector3(0, -0.2f, z), new Vector3(0, height * 0.98f, z) }, _ => 0.045f, fine ? 5 : 3, Skin.BarkDead, bright: 0.9f);
        }
        for (int i = 0; i < 3; i++)
        {
            float z = (i - 1) * length * 0.31f;
            mesh.Limb(new[] { new Vector3(0, -0.1f, z), new Vector3(dice.Next(-0.06f, 0.06f), height * 0.3f, z + 0.05f), new Vector3(0, height * 0.55f, z) }, t => 0.05f * (1 - 0.4f * t), fine ? 5 : 3, Skin.BarkBroad, bright: 0.8f);
        }
        int n = fine ? 46 : 15;
        float size = fine ? 0.62f : 0.98f;
        for (int i = 0; i < n; i++)
        {
            float z = ((i + dice.Next()) / n - 0.5f) * length * 1.04f, y = height * dice.Next(0.42f, 0.97f);
            float s = dice.Next() < 0.5f ? -1 : 1;
            var along = new Vector3(s * dice.Next(0.3f, 1.0f), dice.Next(-0.3f, 1.0f), dice.Next(-0.9f, 0.9f));
            mesh.Card(new Vector3(s * dice.Next(0, 0.10f), y - 0.25f * size, z), along, dice.Ball(), size * dice.Next(0.8f, 1.15f), size, Skin.Beech,
                      p => (new Vector3(p.X * 3.4f, 0.55f + (p.Y - height * 0.6f), 0), 0.4f + 0.6f * Math.Clamp(p.Y / height, 0, 1)), bend: 0.5f, pieces: 1,
                      bright: dice.Next(0.78f, 1.02f), mirror: dice.Next() < 0.5f);
        }
        return mesh;
    }

    /// <summary>A fallen trunk, lying along z, a third of it sunk in the ground.</summary>
    public static PlantMesh Log(float length, float thick, bool sawn, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        float r = thick * 0.5f;
        var line = Curve(new Vector3(0, r * 0.45f, -length * 0.5f), new Vector3(dice.Next(-0.04f, 0.04f) * length, r * 0.30f, length * 0.5f),
                         new Vector3(dice.Next(-0.03f, 0.03f) * length, 0, 0), fine ? 6 : 3);
        mesh.Limb(line, t => r * (1 - (sawn ? 0.12f : 0.55f) * t) * (sawn ? 1 : 1 + 0.35f * MathF.Exp(-t * 14)), fine ? 10 : 6, sawn ? Skin.BarkBroad : Skin.BarkDead, open: 0.9f, capped: true,
                  cap: sawn ? Skin.Cut : Skin.BarkDead);
        for (int i = 0; i < (sawn ? 1 : fine ? 6 : 3); i++)
        {
            float t = dice.Next(0.2f, 0.95f);
            Vector3 at = line[(int)(t * (line.Length - 1))], out_ = Vector3.Normalize(dice.Around(dice.Next(0.1f, 1.2f)));
            float reach = length * dice.Next(0.06f, 0.20f);
            mesh.Limb(new[] { at, at + out_ * reach }, u => r * 0.28f * (1 - 0.6f * u), fine ? 5 : 3, Skin.BarkDead);
            if (!sawn && t > 0.5f) mesh.Card(at + out_ * reach * 0.5f, out_, dice.Ball(), reach * 1.5f, reach, Skin.Twig, _ => (out_ + Vector3.UnitY, 0.9f));
        }
        if (!sawn)
            for (int i = 0; i < (fine ? 7 : 4); i++)
            {
                // The root plate it tore out when it went over.
                float a = i * 6.283f / (fine ? 7 : 4);
                var out_ = new Vector3(MathF.Cos(a), MathF.Sin(a), -0.35f);
                mesh.Limb(new[] { line[0], line[0] + out_ * r * dice.Next(1.6f, 2.8f) }, u => r * 0.42f * (1 - 0.75f * u), fine ? 5 : 3, Skin.BarkDead, bright: 0.75f);
            }
        return mesh;
    }

    public static PlantMesh Stump(float height, float thick, bool sawn, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        float r = thick * 0.5f;
        mesh.Limb(new[] { new Vector3(0, -0.25f, 0), new Vector3(0, 0.06f, 0), new Vector3(0, height * 0.4f, 0), new Vector3(dice.Next(-0.03f, 0.03f), height, 0) },
                  t => r * (t < 0.1f ? 1.7f : t < 0.4f ? 1.45f : t < 0.8f ? 1.08f : 1), fine ? 11 : 6, sawn ? Skin.BarkBroad : Skin.BarkDead, capped: true, cap: sawn ? Skin.Cut : Skin.BarkDead);
        for (int i = 0; i < 5; i++)
        {
            Vector3 out_ = dice.Around();
            mesh.Limb(Curve(out_ * r * 0.6f + Vector3.UnitY * height * 0.32f, out_ * r * dice.Next(2.0f, 3.0f) - Vector3.UnitY * 0.12f, Vector3.UnitY * -0.08f * height, fine ? 3 : 2),
                      t => r * 0.34f * (1 - 0.65f * t), fine ? 5 : 3, sawn ? Skin.BarkBroad : Skin.BarkDead, open: 0.8f);
        }
        if (!sawn && fine)      // snapped, not cut: splinters stand up from the break
            for (int i = 0; i < 6; i++)
            {
                Vector3 foot = dice.Around() * r * 0.7f + Vector3.UnitY * height * 0.95f;
                mesh.Limb(new[] { foot, foot + new Vector3(dice.Next(-0.05f, 0.05f), height * dice.Next(0.15f, 0.55f), dice.Next(-0.05f, 0.05f)) }, t => r * 0.22f * (1 - 0.9f * t), 3, Skin.BarkDead, bright: 1.25f);
            }
        return mesh;
    }

    /// <summary>Branches that came down in a storm.</summary>
    public static PlantMesh Brushwood(float size, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        for (int i = 0; i < (fine ? 7 : 4); i++)
        {
            Vector3 along = dice.Around(dice.Next(0.02f, 0.30f)), at = dice.Around() * size * 0.25f;
            mesh.Card(at - along * size * 0.4f + Vector3.UnitY * 0.06f, along, Vector3.Cross(along, Vector3.UnitY) + Vector3.UnitY * dice.Next(-0.5f, 0.5f), size * dice.Next(0.7f, 1), size * 0.6f, Skin.Twig,
                      _ => (Vector3.UnitY, 0.8f), bright: 0.95f);
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 along = dice.Around(0.06f), at = dice.Around() * size * 0.2f + Vector3.UnitY * 0.05f;
            mesh.Limb(new[] { at - along * size * 0.45f, at + along * size * 0.45f }, t => 0.030f * size * (1 - 0.6f * t), fine ? 5 : 3, Skin.BarkDead);
        }
        return mesh;
    }

    private static Vector3[] Curve(Vector3 a, Vector3 b, Vector3 bow, int n)
        => Enumerable.Range(0, n + 1).Select(i => Vector3.Lerp(a, b, (float)i / n) + bow * (4f * i / n * (1 - (float)i / n))).ToArray();
}
