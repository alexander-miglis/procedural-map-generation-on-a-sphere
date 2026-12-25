using System.Collections.Concurrent;
using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// The mammals of the land. A table of measurements says what a kind looks like (<see cref="Form"/>), one builder makes
/// the standing animal of it, and one set of bones moves them all.
/// </summary>
internal static partial class Mammals
{
    /// <summary>Standing animals that somebody still uses: a cycle asks for the same one eight times.</summary>
    private static readonly ConcurrentDictionary<(Species, int, int), WeakReference<Model>> Standing = new();

    public static KitMesh Pose(Species species, int individual, int lod, Motion motion, float phase)
    {
        Model model = ModelOf(species, individual, lod);
        Posed posed = Take(model, motion, phase, Stride(species, motion), individual == 3);
        var mesh = new KitMesh { Name = species.ToString() };
        mesh.Vertices.EnsureCapacity(model.Corners.Length);
        float soft = 0.02f * model.Form.Size;
        var moved = new Corner[model.Corners.Length];
        for (int i = 0; i < moved.Length; i++)
        {
            ref Corner m = ref moved[i];
            m = posed.Move(model.Corners[i]);
            // What lies on the ground is pressed flat by it, and toes bend where they push off.
            if (motion == Motion.Lie && m.P.Y < soft) m.P.Y = soft * MathF.Exp((m.P.Y - soft) / soft);
            else if (motion != Motion.Swim) m.P.Y = MathF.Max(m.P.Y, 0);
        }
        Straighten(moved, model.Triangles, lod);
        foreach (Corner m in moved) mesh.Vertices.Add(new KitVertex(m.P, m.N, m.Uv, m.Tint, m.Skin));
        mesh.Indices.AddRange(model.Triangles);
        return mesh;
    }

    /// <summary>
    /// Where the hide is creased by a sharp bend, its corners no longer face the way its triangles do. There the light is
    /// taken from the triangles, and sooner on the coarse ones.
    /// </summary>
    private static void Straighten(Corner[] corners, uint[] triangles, int lod)
    {
        float least = lod switch { 0 => 0.45f, 1 => 0.6f, _ => 0.85f };
        var faces = new Vector3[corners.Length];
        Vector3 Face(int i) => Vector3.Cross(corners[triangles[i + 1]].P - corners[triangles[i]].P, corners[triangles[i + 2]].P - corners[triangles[i]].P);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 n = Face(i);
            for (int k = 0; k < 3; k++) faces[triangles[i + k]] += n;
        }
        for (int i = 0; i < corners.Length; i++)
        {
            float length = faces[i].Length();
            if (length < 1e-9f) continue;
            Vector3 face = faces[i] / length;
            float off = least - Vector3.Dot(face, corners[i].N);
            if (off > 0) corners[i].N = Vector3.Normalize(corners[i].N + face * (3 * off));
        }
        // What is still lit from behind is a fold by itself.
        for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 n = Face(i);
                float length = n.Length();
                if (length < 1e-9f || Vector3.Dot(n, corners[triangles[i]].N + corners[triangles[i + 1]].N + corners[triangles[i + 2]].N) >= 0) continue;
                for (int k = 0; k < 3; k++) corners[triangles[i + k]].N = Vector3.Normalize(corners[triangles[i + k]].N + n * (0.6f / length));
            }
    }

    public static bool Can(Species species, Motion motion) => Array.IndexOf(FormOf(species, 1).Can, motion) >= 0;

    public static float Stride(Species species, Motion motion) => motion switch
    {
        Motion.Walk => FormOf(species, 1).Walk,
        Motion.Run => FormOf(species, 1).Run,
        Motion.Swim => FormOf(species, 1).Swim,
        _ => 0
    };

    private static Model ModelOf(Species species, int individual, int lod)
    {
        (Species, int, int) key = (species, individual, lod);
        if (Standing.TryGetValue(key, out WeakReference<Model>? held) && held.TryGetTarget(out Model? model)) return model;
        model = new Builder(species, individual, lod, FormOf(species, individual)).Build();
        Standing[key] = new WeakReference<Model>(model);
        return model;
    }

    private static readonly ConcurrentDictionary<(Species, int), Form> Forms = new();

    private static Form FormOf(Species species, int who) => Forms.GetOrAdd((species, who), k => Make(k.Item1, k.Item2));

    private static Form Make(Species species, int who) => species switch
    {
        Species.RedDeer => RedDeer(who),
        Species.RoeDeer => RoeDeer(who),
        Species.FallowDeer => FallowDeer(who),
        Species.Reindeer => Reindeer(who),
        Species.Moose => Moose(who),
        Species.Wolf => Wolf(who),
        Species.RedFox => RedFox(who),
        Species.ArcticFox => ArcticFox(who),
        Species.Fennec => Fennec(who),
        Species.Hyena => Hyena(who),
        Species.BrownBear => BrownBear(who),
        Species.PolarBear => PolarBear(who),
        Species.Badger => Badger(who),
        Species.Lynx => Lynx(who),
        Species.SnowLeopard => SnowLeopard(who),
        Species.Lion => Lion(who),
        Species.Leopard => Leopard(who),
        Species.Cheetah => Cheetah(who),
        Species.Tiger => Tiger(who),
        Species.Ibex => Ibex(who),
        Species.Chamois => Chamois(who),
        Species.Saiga => Saiga(who),
        Species.Oryx => Oryx(who),
        Species.Gazelle => Gazelle(who),
        Species.Wildebeest => Wildebeest(who),
        Species.Wisent => Wisent(who),
        Species.Buffalo => Buffalo(who),
        Species.MuskOx => MuskOx(who),
        Species.WildHorse => WildHorse(who),
        Species.Zebra => Zebra(who),
        Species.Giraffe => Giraffe(who),
        Species.Dromedary => Dromedary(who),
        Species.BactrianCamel => BactrianCamel(who),
        Species.WildBoar => WildBoar(who),
        Species.Warthog => Warthog(who),
        Species.Hare => Hare(who),
        Species.ArcticHare => ArcticHare(who),
        Species.Beaver => Beaver(who),
        Species.Capybara => Capybara(who),
        Species.Elephant => Elephant(who),
        Species.Rhinoceros => Rhinoceros(who),
        Species.Hippopotamus => Hippopotamus(who),
        Species.Tapir => Tapir(who),
        Species.Baboon => Baboon(who),
        Species.Gorilla => Gorilla(who),
        _ => throw new ArgumentOutOfRangeException(nameof(species))
    };

    /// <summary>
    /// A young one: long legs under a short, shallow body, a big head with a short face on a thin neck.
    /// </summary>
    /// <param name="size">Height at the withers, metres.</param>
    private static Form Young(Form f, float size, float face = 0.86f, float head = 1.22f)
    {
        float deep = 0.86f, along = 0.88f;
        Leg Leggy(Leg g) => g with
        {
            Root = g.Root with { X = g.Root.X * along }, Upper = g.Upper with { X = g.Upper.X * along }, Middle = g.Middle with { X = g.Middle.X * along },
            Lower = g.Lower with { X = g.Lower.X * along }, Tip = g.Tip with { X = g.Tip.X * along }, Muscle = g.Muscle * 0.86f, Bone = g.Bone * 1.12f,
            Inner = g.Inner * 0.86f, Outer = g.Outer * 0.92f
        };
        // The front half of the muzzle is what is short.
        float Shorter(float a) => a < 0.4f ? a : 0.4f + (a - 0.4f) * face;
        float whole = Shorter(1);
        return f with
        {
            Size = size,
            Trunk = [.. f.Trunk.Select(s => s with { Z = s.Z * along, Bottom = s.Top - (s.Top - s.Bottom) * deep, Half = s.Half * 0.88f })],
            Neck = [.. f.Neck.Select((r, i) =>
            {
                float t = i / (f.Neck.Length - 1f), slim = float.Lerp(0.86f, 1, t);
                Rod o = f.Neck[0];
                return new Rod((o.Z + (r.Z - o.Z) * 0.84f) * along, o.Y + (r.Y - o.Y) * 0.94f, r.Up, r.Down * slim, r.Half * slim);
            })],
            Head = [.. f.Head.Select(c => c with { A = Shorter(c.A) / whole, Top = c.Top / whole, Bottom = c.Bottom / whole, Half = c.Half / whole })],
            HeadLong = f.HeadLong * head * whole,
            Tail = [.. f.Tail.Select(r => r with { Z = r.Z + f.Tail[0].Z * (along - 1), Y = f.Tail[0].Y + (r.Y - f.Tail[0].Y) * 0.9f })],
            Fore = Leggy(f.Fore), Hind = Leggy(f.Hind),
            LieDrop = f.Trunk.Min(s => s.Top - (s.Top - s.Bottom) * deep) - 0.01f
        };
    }
}
