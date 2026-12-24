using System.Numerics;

namespace PlanetGen.Rendering.Nature;

/// <summary>
/// Grows trees out of bark and sprays of leaves.
///
/// A tree is planned once -- trunk, limbs, and the tufts of leaves the limbs carry -- and then built at
/// two levels of detail from that plan, the coarser with fewer and larger sprays in the same places, so
/// that one can stand in for the other. Farther off the finer one is only a picture (see
/// NatureImpostors), taken from this very mesh.
/// </summary>
internal static class TreeGrower
{
    /// <summary>A ball of leaves at the end of a limb.</summary>
    private readonly record struct Tuft(Vector3 At, Vector3 Size, float Weight);

    private sealed record Limb(Vector3[] Path, float Thick, float Thin);

    private sealed class Plan
    {
        public readonly List<Limb> Limbs = new();
        public readonly List<Tuft> Tufts = new();
        public Vector3 Heart;       // middle of the crown
        public Vector3 Reach;       // its half size
    }

    private static Vector3[] Curve(Vector3 a, Vector3 b, Vector3 bow, int n)
    {
        var p = new Vector3[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            p[i] = Vector3.Lerp(a, b, t) + bow * (4 * t * (1 - t));
        }
        return p;
    }

    // ---------------------------------------------------------------- broad crowns

    public sealed record Crown(
        float Height, float Spread, float Clear,      // metres; how far the crown reaches out; bare trunk below it
        int Limbs, int TuftsPerLimb, float TuftSize,
        Skin Leaves, Skin Bark, float Trunk,          // radius at the foot
        float Spray,                                  // length of a spray of leaves, metres
        int Sprays,                                   // how many at the fine level
        float Flat = 0.75f,                           // height of a tuft against its width
        float Umbrella = 0,                           // 1 for a table of leaves on top
        float Hang = 0,                               // sprays droop
        float Cone = 0,                               // 1 for narrow at the top
        float Buttress = 0, float Lean = 0.02f, float Bright = 1, float LeafBright = 1);

    public static PlantMesh Broad(Crown c, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var plan = new Plan();
        Vector3 top = new(dice.Next(-1) * c.Lean * c.Height, c.Height * (c.Umbrella > 0.5f ? 0.86f : 0.80f), dice.Next(-1) * c.Lean * c.Height);
        var trunk = Curve(Vector3.Zero, top, dice.Around() * c.Height * 0.03f * (1 + 6 * c.Lean), 7);
        plan.Limbs.Add(new Limb(trunk, c.Trunk, c.Trunk * 0.22f));
        Vector3 On(float t)
        {
            float f = Math.Clamp(t, 0, 1) * 7;
            int i = Math.Min((int)f, 6);
            return Vector3.Lerp(trunk[i], trunk[i + 1], f - i);
        }

        float under = c.Clear, over = c.Height;
        plan.Heart = new Vector3(top.X * 0.6f, (under + over) * 0.5f, top.Z * 0.6f);
        plan.Reach = new Vector3(c.Spread, (over - under) * 0.5f, c.Spread);
        float turn = dice.Next(0, 6.28f);
        for (int i = 0; i < c.Limbs; i++)
        {
            // Limbs go round the trunk by the golden angle, the lowest reaching out the most.
            float t = (i + 0.5f) / c.Limbs, a = turn + i * 2.39996f + dice.Next(-0.35f, 0.35f);
            var side = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            float high = under + (over - under) * (0.12f + 0.74f * t);
            float round = MathF.Sqrt(MathF.Max(0.05f, 1 - MathF.Pow(MathF.Abs(2 * (0.10f + 0.80f * t) - 1), 2.2f)));
            float reach = c.Spread * (round * (1 - c.Cone) + (1 - t * 0.92f) * c.Cone) * dice.Next(0.70f, 1.02f);
            if (c.Umbrella > 0)
            {
                reach = c.Spread * MathF.Sqrt((i + 0.4f) / c.Limbs) * dice.Next(0.86f, 1.02f);
                high = c.Height - c.TuftSize * c.Flat * 0.8f - 0.13f * c.Height * c.Umbrella * (reach / c.Spread) * (reach / c.Spread) + dice.Next(-0.02f, 0.02f) * c.Height;
            }
            Vector3 end = new Vector3(top.X, 0, top.Z) * (high / c.Height) + side * MathF.Max(0.1f, reach - c.TuftSize * 0.55f) + Vector3.UnitY * high;
            float fork = c.Umbrella > 0 ? dice.Next(0.40f, 0.86f) : Math.Clamp((high - reach * dice.Next(0.35f, 0.75f)) / top.Y, 0.14f, 0.93f);
            Vector3 start = On(fork);
            float thick = c.Trunk * (1 - 0.72f * fork) * 0.52f;
            plan.Limbs.Add(new Limb(Curve(start, end, Vector3.UnitY * (c.Umbrella > 0 ? -0.05f : 0.06f) * Vector3.Distance(start, end), 4), thick, thick * 0.25f));
            for (int k = 0; k < c.TuftsPerLimb; k++)
            {
                float size = c.TuftSize * dice.Next(0.72f, 1.12f) * (1 - 0.45f * c.Cone * t);
                Vector3 at = k == 0 ? end : end + new Vector3(dice.Next(-1), dice.Next(-0.5f, 0.65f) * c.Flat * 1.3f, dice.Next(-1)) * c.TuftSize * 1.25f - side * dice.Next(0, 0.45f) * reach;
                float ceiling = c.Height - size * c.Flat * 0.7f;
                if (at.Y > ceiling) at.Y = ceiling;
                plan.Tufts.Add(new Tuft(at, new Vector3(size, size * c.Flat, size), size * size));
                if (k > 0 && fine)
                {
                    Vector3 from = Vector3.Lerp(start, end, dice.Next(0.45f, 0.8f));
                    plan.Limbs.Add(new Limb(Curve(from, at, Vector3.UnitY * 0.1f, 2), thick * 0.4f, thick * 0.1f));
                }
            }
        }

        var mesh = new PlantMesh();
        Trunk(mesh, plan.Limbs[0], c.Bark, fine ? 9 : 5, c.Buttress, c.Bright, dice);
        foreach (Limb limb in plan.Limbs.Skip(1).Where(l => fine || l.Thick > 0.035f * c.Trunk))
            mesh.Limb(fine ? limb.Path : new[] { limb.Path[0], limb.Path[limb.Path.Length / 2], limb.Path[^1] },
                      t => limb.Thick + (limb.Thin - limb.Thick) * t, fine ? 5 : 3, c.Bark, open: 0.62f, bright: c.Bright);
        Leaves(mesh, plan, c, fine, new Dice(seed * 31 + 7));
        return mesh;
    }

    private static void Trunk(PlantMesh mesh, Limb trunk, Skin bark, int sides, float buttress, float bright, Dice dice)
    {
        // A step below the ground, so that it still stands in it on a slope, and a flare where the roots go in.
        var path = trunk.Path.Prepend(new Vector3(0, -0.05f * trunk.Path[^1].Y - 0.3f, 0)).ToList();
        path.Insert(2, Vector3.Lerp(path[1], path[2], 0.22f));
        mesh.Limb(path, t =>
        {
            float along = t * (path.Count - 1), y = along < 1 ? 0 : (along - 1) / (path.Count - 2);
            float r = trunk.Thick + (trunk.Thin - trunk.Thick) * MathF.Pow(y, 0.85f);
            return r * (along <= 1 ? 1.45f + 1.6f * buttress : along <= 2 ? 1 + 0.35f * buttress : 1);
        }, sides, bark, open: 0.72f, bright: bright);
        if (buttress <= 0) return;
        for (int i = 0; i < 6; i++)
        {
            Vector3 out_ = dice.Around();
            var root = Curve(out_ * trunk.Thick * 0.5f + Vector3.UnitY * trunk.Thick * (2 + 2.5f * buttress), out_ * trunk.Thick * (2.1f + 2 * buttress) - Vector3.UnitY * 0.25f,
                             -(out_ + Vector3.UnitY) * trunk.Thick * 0.35f, 4);
            mesh.Limb(root, t => trunk.Thick * (0.42f - 0.22f * t), Math.Max(3, sides - 3), bark, open: 0.6f, bright: bright);
        }
    }

    private static void Leaves(PlantMesh mesh, Plan plan, Crown c, bool fine, Dice dice)
    {
        float all = plan.Tufts.Sum(t => t.Weight);
        int count = fine ? c.Sprays : (int)(c.Sprays * 0.36f);
        float size = c.Spray * (fine ? 1 : 1.48f);
        foreach (Tuft tuft in plan.Tufts)
        {
            int sprays = Math.Max(3, (int)MathF.Round(count * tuft.Weight / all));
            for (int i = 0; i < sprays; i++)
            {
                // Evenly over a ball, but for the underside, which gets little light and few leaves.
                float y = 1 - 1.62f * (i + dice.Next()) / sprays, a = i * 2.39996f + dice.Next(-0.4f, 0.4f), r = MathF.Sqrt(MathF.Max(0, 1 - y * y));
                var away = new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r);
                float deep = dice.Next(0.45f, 0.95f);
                float length = size * dice.Next(0.78f, 1.2f);
                Vector3 centre = tuft.At + away * tuft.Size * deep;
                Vector3 along = Vector3.Normalize(away + dice.Ball() * 0.75f + Vector3.UnitY * (0.25f - 1.5f * c.Hang));
                Vector3 stalk = centre - along * length * 0.55f;
                (Vector3, float) Shade(Vector3 p)
                {
                    Vector3 local = (p - tuft.At) / tuft.Size, whole = (p - plan.Heart) / plan.Reach;
                    float edge = MathF.Min(1, whole.Length());
                    float open = (0.30f + 0.70f * MathF.Min(1, local.Length())) * (0.42f + 0.58f * edge * edge) * (0.68f + 0.32f * Math.Clamp(whole.Y * 0.8f + 0.5f, 0, 1));
                    return (Vector3.Normalize(local * 0.62f + whole * 0.55f + Vector3.UnitY * 0.12f), open * 1.12f);
                }
                mesh.Card(stalk, along, dice.Ball(), length, length * 0.95f, c.Leaves, Shade, bend: 0.25f + 0.9f * c.Hang, pieces: fine ? 2 : 1,
                          bright: c.LeafBright * dice.Next(0.86f, 1.14f), mirror: dice.Next() < 0.5f);
            }
        }
    }

    // ---------------------------------------------------------------- conifers

    /// <summary>A spire: boughs in rings, long and drooping below, short above.</summary>
    public static PlantMesh Spire(float height, float spread, float clear, float trunk, int rings, Skin leaves, Skin bark, float droop, float ragged, int seed, bool fine, float leafBright = 1)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        var line = Curve(Vector3.Zero, new Vector3(dice.Next(-1) * 0.012f * height, height * 0.97f, dice.Next(-1) * 0.012f * height), dice.Around() * 0.008f * height, 6);
        Trunk(mesh, new Limb(line, trunk, trunk * 0.08f), bark, fine ? 8 : 5, 0, 1, dice);
        int skip = fine ? 1 : 2;
        for (int ring = 0; ring < rings; ring += skip)
        {
            float t = (ring + dice.Next(-0.25f, 0.25f)) / (rings - 1);
            float y = clear + (height * 0.975f - clear) * Math.Clamp(t, 0, 1);
            float reach = spread * MathF.Pow(MathF.Max(0.02f, 1 - t), 0.82f) * (0.72f + 0.28f * MathF.Min(1, t * 7)) + 0.045f * height * (1 - t * 0.6f) * 0.5f;
            int boughs = fine ? (t < 0.75f ? 7 : 5) : (t < 0.75f ? 6 : 4);
            float turn = dice.Next(0, 6.28f);
            for (int i = 0; i < boughs; i++)
            {
                float a = turn + i * 6.2832f / boughs + dice.Next(-0.25f, 0.25f), length = reach * dice.Next(1 - ragged, 1.08f);
                var side = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                float rise = -droop * (1 - t) + 0.75f * t * t + dice.Next(-0.12f, 0.12f);
                Vector3 along = Vector3.Normalize(side + Vector3.UnitY * rise);
                Vector3 at = line[Math.Min(6, (int)(y / height * 6))] * new Vector3(1, 0, 1) + Vector3.UnitY * (y + dice.Next(-0.25f, 0.25f) * height / rings);
                // Two sheets to a bough, tilted like a roof, and one hanging between them: seen from the
                // side the first two are slivers, and the sky showed through between the rings.
                Vector3 flat = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitY));
                for (int sheet = 0; sheet < 3; sheet++)
                {
                    float tilt = (sheet == 0 ? 0.70f : sheet == 1 ? -0.70f : 1.45f) + dice.Next(-0.2f, 0.2f);
                    Vector3 across = flat * MathF.Cos(tilt) + Vector3.UnitY * MathF.Sin(tilt);
                    float middle = y;
                    (Vector3, float) Shade(Vector3 p)
                    {
                        float outward = Math.Clamp(new Vector2(p.X, p.Z).Length() / MathF.Max(0.2f, reach), 0, 1);
                        var n = new Vector3(p.X, 0, p.Z);
                        n = n.LengthSquared() > 1e-4f ? Vector3.Normalize(n) : side;
                        return (n * 0.80f + Vector3.UnitY * (0.42f + 1.2f * Math.Clamp((p.Y - middle) / (0.3f + reach * 0.4f), -0.5f, 0.6f)), 0.24f + 0.76f * outward * outward);
                    }
                    float broad = sheet < 2 ? length * (fine ? 0.62f : 0.80f) + 0.10f : length * 0.50f + 0.055f * height;
                    mesh.Card(at - along * 0.04f * length - Vector3.UnitY * (sheet < 2 ? 0 : broad * 0.22f), along, across, length * (sheet < 2 ? 1.04f : 0.90f), broad, leaves, Shade,
                              bend: -0.30f * (1 - t) + 0.25f, pieces: fine && sheet < 2 ? 2 : 1,
                              bright: leafBright * dice.Next(0.84f, 1.12f), mirror: dice.Next() < 0.5f);
                }
            }
        }
        // The leader, straight up.
        for (int i = 0; i < 2; i++)
            mesh.Card(line[^1] - Vector3.UnitY * 0.05f * height, Vector3.UnitY, i == 0 ? Vector3.UnitX : Vector3.UnitZ, 0.085f * height, 0.045f * height, leaves,
                      p => (new Vector3(p.X, 0.3f, p.Z), 1), bright: leafBright);
        return mesh;
    }

    /// <summary>A pillar, like the cypresses of the south.</summary>
    public static PlantMesh Pillar(float height, float spread, float trunk, Skin leaves, Skin bark, int seed, bool fine, float leafBright)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        var line = Curve(Vector3.Zero, new Vector3(0, height * 0.94f, 0), dice.Around() * 0.01f * height, 5);
        Trunk(mesh, new Limb(line, trunk, trunk * 0.1f), bark, fine ? 7 : 4, 0, 1, dice);
        int count = fine ? 340 : 100;
        for (int i = 0; i < count; i++)
        {
            float t = (i + dice.Next()) / count, a = i * 2.39996f, y = height * (0.05f + 0.90f * t);
            float reach = spread * MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(0.10f + 0.86f * MathF.Pow(t, 0.72f), 0, 1)), 0.62f);
            var side = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            float length = height * (fine ? 0.085f : 0.15f) * dice.Next(0.8f, 1.2f);
            mesh.Card(new Vector3(0, y - length * 0.4f, 0) + side * reach * dice.Next(0.45f, 0.86f), Vector3.UnitY + side * dice.Next(0.10f, 0.42f), Vector3.Cross(side, Vector3.UnitY) + dice.Ball() * 0.6f,
                      length, length * 0.62f, leaves, p => (new Vector3(p.X, 0.12f * spread, p.Z), 0.30f + 0.70f * MathF.Min(1, new Vector2(p.X, p.Z).Length() / MathF.Max(0.1f, reach))),
                      bright: leafBright * dice.Next(0.85f, 1.1f), mirror: dice.Next() < 0.5f);
        }
        return mesh;
    }

    // ---------------------------------------------------------------- palms and dead wood

    public static PlantMesh Palm(float height, float frond, int fronds, float lean, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        Vector3 top = dice.Around() * lean * height + Vector3.UnitY * (height - frond * 0.35f);
        var line = Curve(Vector3.Zero, top, -new Vector3(top.X, 0, top.Z) * 0.22f, 8);
        Trunk(mesh, new Limb(line, 0.24f, 0.13f), Skin.BarkBroad, fine ? 8 : 5, 0, 1.12f, dice);
        for (int i = 0; i < fronds; i++)
        {
            float t = (i + 0.5f) / fronds, a = i * 2.39996f;
            float rise = 1.25f - 1.95f * t;         // the young ones stand, the old ones hang
            Vector3 along = Vector3.Normalize(dice.Around() * 0.12f + new Vector3(MathF.Cos(a), rise, MathF.Sin(a)));
            float length = frond * dice.Next(0.85f, 1.08f) * (t < 0.12f ? 0.75f : 1);
            Vector3 flat = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitY));
            for (int half = 0; half < (fine ? 2 : 1); half++)
            {
                // Folded down the middle: two sheets, each showing half the leaf where they meet.
                Vector3 across = fine ? flat * 0.90f + Vector3.UnitY * (half == 0 ? 0.42f : -0.42f) : flat;
                mesh.Card(top, along, across, length, length * 0.44f, Skin.Palm,
                          p => (Vector3.Normalize(p - top + Vector3.UnitY * frond * 0.5f), 0.45f + 0.55f * MathF.Min(1, Vector3.Distance(p, top) / frond)),
                          bend: 1.15f, pieces: fine ? 6 : 3, bright: (t > 0.86f ? 0.82f : 1.05f) * dice.Next(0.9f, 1.1f));
            }
        }
        return mesh;
    }

    /// <summary>A tree that has died standing.</summary>
    public static PlantMesh Snag(float height, float trunk, int limbs, bool twigs, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        Vector3 top = new(dice.Next(-1) * 0.07f * height, height, dice.Next(-1) * 0.07f * height);
        var line = Curve(Vector3.Zero, top, dice.Around() * 0.03f * height, 7);
        Trunk(mesh, new Limb(line, trunk, trunk * (twigs ? 0.16f : 0.45f)), Skin.BarkDead, fine ? 8 : 5, 0.15f, 1.1f, dice);
        for (int i = 0; i < limbs; i++)
        {
            float t = 0.30f + 0.66f * (i + dice.Next()) / limbs;
            Vector3 at = Vector3.Lerp(line[(int)(t * 7)], line[Math.Min(7, (int)(t * 7) + 1)], t * 7 % 1);
            Vector3 out_ = dice.Around(dice.Next(0.05f, 0.85f));
            float length = height * (0.34f - 0.22f * t) * dice.Next(0.45f, 1.25f), thick = trunk * (1 - t * 0.8f) * 0.42f;
            Vector3 end = at + out_ * length;
            mesh.Limb(Curve(at, end, Vector3.UnitY * length * dice.Next(-0.12f, 0.1f), fine ? 3 : 1), u => thick * (1 - 0.75f * u), fine ? 5 : 3, Skin.BarkDead, bright: 1.1f);
            if (!twigs) continue;
            for (int k = 0; k < (fine ? 3 : 2); k++)
                mesh.Card(Vector3.Lerp(at, end, 0.35f + 0.3f * k), out_ + dice.Ball() * 0.8f, dice.Ball(), length * 0.75f, length * 0.6f, Skin.Twig,
                          _ => (out_ + Vector3.UnitY * 0.5f, 0.9f), bright: 1.15f);
        }
        return mesh;
    }
}
