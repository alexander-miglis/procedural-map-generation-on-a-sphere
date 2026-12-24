// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public enum VehicleType : byte { OxCart, FarmWagon, MerchantWagon, Coach, Handcart }

public enum WagonLoad : byte { Empty, Hay, Barrels, Sacks, Timber, Goods }

/// <param name="Load">Ignored by the coach.</param>
public readonly record struct VehicleStyle(RealmColours Colours, WagonLoad Load = WagonLoad.Empty);

/// <summary>One wheel of a vehicle, in the same order as the body's "wheel" anchors.</summary>
/// <param name="Hub">Middle of the wheel, metres from the vehicle's origin.</param>
/// <param name="Model">Which of the vehicle's wheel meshes: 0 for the front pair, 1 for the rear.</param>
/// <param name="Turn">
/// About the vertical axis, before the rolling is applied: the meshes are made for the left side, and
/// the right-hand ones face the other way.
/// </param>
public readonly record struct WheelSpec(Vector3 Hub, float Radius, int Model, float Turn);

/// <param name="Speed">At the pace of the animals that pull it, m/s.</param>
public readonly record struct VehicleInfo(float Length, float Width, float Height, float Speed, int DraughtAnimals);

/// <summary>
/// Carts, wagons and coaches. The origin is on the ground between the axles, +Z the way they go.
///
/// Wheels are separate meshes, because they turn. Put one at every "wheel" anchor; the matching
/// <see cref="WheelSpec"/> has its radius. A wheel rolls by distance / radius about +X:
/// <c>CreateRotationY(spec.Turn) * CreateRotationX(distance / spec.Radius) * CreateTranslation(spec.Hub)</c>.
/// At detail level 2 the wheels are part of the body and there are no wheel anchors.
///
/// A "tow" anchor is where the "tow" anchor of a draught animal belongs (its collar, or the neck under the
/// yoke). On the handcart it is where the hands go.
/// </summary>
public static class Vehicles
{
    public const int LodCount = 3;

    private static readonly uint Oak = Tint.Rgb(0.86f, 0.80f, 0.72f);
    private static readonly uint Weathered = Tint.Rgb(0.78f, 0.76f, 0.74f);
    private static readonly uint Dark = Tint.Rgb(0.60f, 0.54f, 0.48f);
    private static readonly uint Tarred = Tint.Grey(0.18f);

    public static VehicleInfo Info(VehicleType type) => type switch
    {
        VehicleType.OxCart => new(4.4f, 1.9f, 1.6f, 1.0f, 2),
        VehicleType.FarmWagon => new(6.6f, 2.0f, 1.65f, 1.3f, 2),
        VehicleType.MerchantWagon => new(6.8f, 2.0f, 2.85f, 1.4f, 2),
        VehicleType.Coach => new(9.3f, 2.0f, 2.75f, 2.2f, 4),
        _ => new(2.1f, 1.0f, 0.95f, 1.1f, 0)
    };

    public static WheelSpec[] Wheels(VehicleType type) => type switch
    {
        VehicleType.OxCart => Pair(0.80f, 0, 0.72f, 0),
        VehicleType.FarmWagon => [.. Pair(0.82f, 1.20f, 0.46f, 0), .. Pair(0.82f, -1.15f, 0.60f, 1)],
        VehicleType.MerchantWagon => [.. Pair(0.84f, 1.20f, 0.48f, 0), .. Pair(0.84f, -1.15f, 0.62f, 1)],
        VehicleType.Coach => [.. Pair(0.84f, 1.45f, 0.50f, 0), .. Pair(0.84f, -1.40f, 0.68f, 1)],
        _ => Pair(0.42f, 0.10f, 0.36f, 0)
    };

    private static WheelSpec[] Pair(float x, float z, float radius, int model) =>
        [new(new(x, radius, z), radius, model, 0), new(new(-x, radius, z), radius, model, MathF.PI)];

    /// <summary>
    /// One wheel, standing on its rim about the origin with its axle along X and its outer face towards
    /// +X.
    /// </summary>
    public static KitMesh Wheel(VehicleType type, int model, int lod = 0)
    {
        WheelSpec spec = Wheels(type).First(w => w.Model == model);
        var m = new MoverMesh($"{type}Wheel{model}");
        DrawWheel(m, spec.Radius, type == VehicleType.Coach, lod);
        m.Mesh.Footprint = new Vector2(0.1f, spec.Radius);
        return m.Mesh;
    }

    public static KitMesh Body(VehicleType type, int seed, VehicleStyle style, int lod = 0)
    {
        var m = new MoverMesh(type.ToString());
        var rng = new MoverRng(seed, 0xCA27 + (int)type);
        switch (type)
        {
            case VehicleType.OxCart: OxCart(m, ref rng, seed, style, lod); break;
            case VehicleType.FarmWagon: FarmWagon(m, ref rng, seed, style, lod); break;
            case VehicleType.MerchantWagon: MerchantWagon(m, ref rng, seed, style, lod); break;
            case VehicleType.Coach: Coach(m, style, lod); break;
            default: Handcart(m, ref rng, seed, style, lod); break;
        }
        foreach (WheelSpec w in Wheels(type))
            if (lod < 2) m.Anchor("wheel", w.Hub, new Vector3(MathF.Sign(w.Hub.X), 0, 0));
            else FarWheel(m, w);
        VehicleInfo info = Info(type);
        m.Mesh.Footprint = new Vector2(info.Width / 2, info.Length / 2);
        return m.Mesh;
    }

    /// <summary>
    /// A pack saddle's load on its own, its origin on the animal's back. Pack horses and mules already wear
    /// one.
    /// </summary>
    public static KitMesh PackLoad(int seed, int lod = 0)
    {
        var m = new MoverMesh("PackLoad");
        DrawPack(m, seed, lod, default, 0.29f);
        m.Mesh.Footprint = new Vector2(0.65f, 0.45f);
        return m.Mesh;
    }

    // ---- wheels ----

    private static void DrawWheel(MoverMesh m, float radius, bool painted, int lod)
    {
        int segments = lod == 0 ? 12 : 8;
        float half = lod == 0 ? 0.035f : 0.050f, depth = lod == 0 ? 0.085f : 0.115f;
        uint rim = painted ? Tint.Rgb(0.74f, 0.30f, 0.20f) : Oak;
        if (lod >= 2) { FarWheel(m, new WheelSpec(default, radius, 0, 0)); return; }

        Vector3 At(int i, float r, float x)
        {
            float a = MathF.Tau * (i % segments) / segments;
            return new Vector3(x, MathF.Cos(a) * r, MathF.Sin(a) * r);
        }
        Vector2 Uv(int i, int k) => new(MathF.Tau * radius * i / segments, k * depth);
        m.With(KitMaterial.Timber, rim);
        // Further off the rim is a wedge that comes to an edge on the inside, which saves the fourth side.
        float inside = lod == 0 ? half : 0;
        m.Sheet(segments + 1, 2, (i, k) => At(i, radius - k * depth, k == 0 ? half : inside), Uv);
        m.Sheet(segments + 1, 2, (i, k) => At(i, radius - depth + k * depth, k == 0 ? -inside : -half), Uv);
        // The tyre and the inside of the rim are round, so both ends of the strip have to shade as one.
        m.With(KitMaterial.Iron, Tint.Grey(0.8f));
        m.Sheet(2, segments + 1, (k, i) => At(i, radius, half - 2 * half * k), (k, i) => Uv(i, k), wrap: true);
        m.With(KitMaterial.Timber, Tint.Scale(rim, 0.8f));
        if (lod == 0)
            m.Sheet(2, segments + 1, (k, i) => At(i, radius - depth, -half + 2 * half * k),
                    (k, i) => Uv(i, k), wrap: true);

        m.With(KitMaterial.Timber, rim);
        int spokes = lod == 0 ? (radius > 0.55f ? 10 : 8) : 2;
        for (int i = 0; i < spokes; i++)
        {
            float a = lod == 0 ? MathF.Tau * i / spokes : MathF.PI * i / spokes;
            var way = new Vector3(0, MathF.Cos(a), MathF.Sin(a));
            if (lod == 0)
            {
                Vector3 inner = way * 0.05f + new Vector3(0.015f, 0, 0), outer = way * (radius - depth * 0.6f);
                m.Beam(inner, outer, 0.045f, 0.040f, Vector3.UnitX, false, false, 0.8f);
            }
            else
            {
                Vector3 across = Vector3.Cross(Vector3.UnitX, way) * 0.045f, end = way * (radius - depth * 0.6f);
                m.QuadBothFaces(-end - across, -end + across, end + across, end - across, 0.016f + 0.010f * i);
            }
        }

        if (lod > 0) return;
        m.Push(Matrix4x4.CreateRotationZ(-MathF.PI / 2));
        m.With(KitMaterial.Timber, Tint.Scale(rim, 0.85f));
        m.Lathe(new Vector3(0, -0.11f, 0), [new(0.065f, 0), new(0.095f, 0.11f), new(0.060f, 0.27f)], 7, true, true);
        m.Pop();
    }

    /// <summary>Spokes and gaps blur into a disc of their average tone.</summary>
    private static void FarWheel(MoverMesh m, WheelSpec w)
    {
        const int sides = 5;
        m.With(KitMaterial.Timber, Tint.Scale(Oak, 0.7f));
        Span<Vector3> p = stackalloc Vector3[sides];
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            // One side of the pentagon is on the ground.
            for (int k = 0; k < sides; k++)
            {
                float a = s * MathF.Tau * k / sides;
                p[k] = w.Hub + new Vector3(s * 0.01f, (MathF.Cos(a) - 0.1f) * w.Radius * 1.10f,
                                           MathF.Sin(a) * w.Radius * 1.10f);
            }
            m.Flat(p);
        }
    }

    private static void Axle(MoverMesh m, float reach, float radius, float z, int lod)
    {
        m.With(KitMaterial.Timber, Dark);
        m.Beam(new(-reach + 0.02f, radius, z), new(reach - 0.02f, radius, z),
               0.11f, 0.12f, Vector3.UnitY, lod == 1, lod == 1);
    }

    // ---- the ox cart ----

    private static void OxCart(MoverMesh m, ref MoverRng rng, int seed, VehicleStyle style, int lod)
    {
        const float half = 0.58f, z0 = -1.30f, z1 = 1.15f, floor = 0.86f, rail = 1.34f;
        uint wood = rng.Chance(0.5f) ? Oak : Weathered;
        const float yoke = 1.545f, yokeZ = 3.35f;
        if (lod >= 2)
        {
            m.With(KitMaterial.Planks, wood);
            m.Box(new(-half, floor - 0.05f, z0), new(half, rail - 0.1f, z1), MoverMesh.Sides.Bottom);
            FarLoad(m, style.Load, half, z0, z1, rail - 0.1f);
            m.With(KitMaterial.Timber, Oak);
            m.Pole(new Vector3(0, floor, z1 - 0.1f), new(0, yoke, yokeZ), 0.05f, 0.05f, 3);
            OxTows(m, yoke, yokeZ);
            return;
        }

        Axle(m, 0.80f, 0.72f, 0, lod);
        m.With(KitMaterial.Timber, Dark);
        // The two side timbers run on in front as the frame the pole is fixed to.
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            m.Beam(new(s * 0.42f, floor - 0.075f, z0 + 0.05f), new(s * 0.42f, floor - 0.075f, z1),
                   0.09f, 0.10f, Vector3.UnitY);
        m.With(KitMaterial.Planks, wood);
        m.Box(new(-half, floor - 0.025f, z0), new(half, floor + 0.02f, z1));

        int stakes = lod == 0 ? 5 : 2;
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            m.With(KitMaterial.Planks, wood);
            m.Beam(new(s * (half - 0.01f), floor + 0.15f, z0 + 0.02f),
                   new(s * (half - 0.01f), floor + 0.15f, z1 - 0.02f), 0.035f, 0.24f, Vector3.UnitY);
            m.With(KitMaterial.Timber, Oak);
            m.Rod(new(s * (half + 0.09f), rail, z0 - 0.06f), new(s * (half + 0.09f), rail, z1 + 0.06f), 0.055f, lod);
            for (int i = 0; i < stakes; i++)
            {
                float z = z0 + 0.10f + (z1 - z0 - 0.20f) * i / (stakes - 1);
                m.Rod(new(s * (half + 0.025f), floor - 0.02f, z), new(s * (half + 0.105f), rail + 0.09f, z),
                      0.045f, lod);
            }
        }
        m.With(KitMaterial.Planks, wood);
        m.Beam(new(-half + 0.02f, floor + 0.19f, z1 - 0.03f), new(half - 0.02f, floor + 0.19f, z1 - 0.03f),
               0.035f, 0.34f, Vector3.UnitY);
        m.Beam(new(-half + 0.02f, floor + 0.13f, z0 + 0.03f), new(half - 0.02f, floor + 0.13f, z0 + 0.03f),
               0.035f, 0.22f, Vector3.UnitY);

        m.With(KitMaterial.Timber, Oak);
        m.Pole([new(0, floor - 0.09f, z0 + 0.4f), new(0, floor - 0.06f, z1 + 0.15f),
                new(0, yoke - 0.05f, yokeZ + 0.12f)], [0.055f, 0.055f, 0.042f], lod == 0 ? 6 : 3);
        Yoke(m, yoke, yokeZ, lod);
        OxTows(m, yoke, yokeZ);
        Load(m, style.Load, ref rng, seed, half - 0.05f, z0 + 0.06f, z1 - 0.08f, floor + 0.02f, rail, lod);
    }

    private const float OxSpacing = 0.47f, HorseSpacing = 0.46f;

    private static void OxTows(MoverMesh m, float yoke, float z)
    {
        m.Anchor("tow", new(OxSpacing, yoke - 0.045f, z), Vector3.UnitZ);
        m.Anchor("tow", new(-OxSpacing, yoke - 0.045f, z), Vector3.UnitZ);
    }

    private static void Yoke(MoverMesh m, float y, float z, int lod)
    {
        m.With(KitMaterial.Timber, Oak);
        if (lod == 0)
            m.Pole([new(-0.80f, y, z), new(-0.47f, y + 0.03f, z), new(0, y - 0.01f, z),
                    new(0.47f, y + 0.03f, z), new(0.80f, y, z)],
                   [0.040f, 0.055f, 0.050f, 0.055f, 0.040f], 6);
        else
            m.Pole(new Vector3(-0.80f, y, z), new(0.80f, y, z), 0.06f, 0.06f, 3);
        if (lod > 0) return;
        foreach (float s in (ReadOnlySpan<float>)[OxSpacing, -OxSpacing])
            m.Pole([new(s - 0.215f, y + 0.06f, z), new(s - 0.205f, y - 0.42f, z + 0.03f),
                    new(s, y - 0.70f, z + 0.05f), new(s + 0.205f, y - 0.42f, z + 0.03f), new(s + 0.215f, y + 0.06f, z)],
                   [0.017f], 4);
    }

    // ---- four wheels ----

    /// <summary>Axles, the reach that ties them together, the pole and the bar the horses pull on.</summary>
    private static void Undercarriage(MoverMesh m, VehicleType type, float bed, int pairs, int lod)
    {
        WheelSpec[] wheels = Wheels(type);
        WheelSpec front = wheels[0], rear = wheels[2];
        float tree = front.Hub.Z + 1.15f, end = tree + 2.45f + (pairs - 1) * 2.75f;
        m.With(KitMaterial.Timber, Dark);
        if (lod < 2)
        {
            Axle(m, front.Hub.X, front.Radius, front.Hub.Z, lod);
            Axle(m, rear.Hub.X, rear.Radius, rear.Hub.Z, lod);
            m.Beam(new(0, rear.Radius - 0.02f, rear.Hub.Z - 0.3f), new(0, front.Radius + 0.02f, front.Hub.Z + 0.25f),
                   0.10f, 0.09f, Vector3.UnitY);
            if (lod == 0)
            {
                // Bolsters carry the bed; the front one stands on a kingpin so that the axle can steer.
                m.Beam(new(-0.55f, bed - 0.09f, rear.Hub.Z), new(0.55f, bed - 0.09f, rear.Hub.Z),
                       0.13f, 0.16f, Vector3.UnitY);
                m.Beam(new(-0.55f, bed - 0.09f, front.Hub.Z), new(0.55f, bed - 0.09f, front.Hub.Z),
                       0.13f, 0.16f, Vector3.UnitY);
                m.Beam(new(0, front.Radius, front.Hub.Z), new(0, bed - 0.1f, front.Hub.Z),
                       0.16f, 0.16f, Vector3.UnitZ, false, false);
                foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                    m.Beam(new(s * 0.30f, rear.Radius, rear.Hub.Z), new(s * 0.36f, bed - 0.1f, rear.Hub.Z),
                           0.08f, 0.10f, Vector3.UnitZ, false, false);
            }
        }
        m.With(KitMaterial.Timber, Oak);
        float poleY = front.Radius + 0.03f;
        int sides = lod == 0 ? 6 : 3;
        float thick = lod == 0 ? 1 : lod == 1 ? 1.3f : 1.7f;
        if (lod < 2)
            m.Pole([new(0, poleY, front.Hub.Z - 0.1f), new(0, 0.735f, tree), new(0, 0.86f, end)],
                   [0.055f * thick, 0.050f * thick, 0.036f * thick], sides);
        else
            m.Pole(new Vector3(0, poleY + 0.1f, front.Hub.Z), new(0, 0.86f, end), 0.05f, 0.05f, 3);
        // The bars lie on top of the pole.
        float Height(float z) => float.Lerp(0.735f, 0.86f, (z - tree) / (end - tree));
        for (int p = 0; p < pairs; p++)
        {
            float z = tree + p * 2.75f;
            if (lod < 2)
            {
                m.With(KitMaterial.Timber, Oak);
                foreach (float s in (ReadOnlySpan<float>)[HorseSpacing, -HorseSpacing])
                    m.Rod(new(s - 0.33f, Height(z) + 0.115f, z), new(s + 0.33f, Height(z) + 0.115f, z), 0.05f, lod);
                if (lod == 0)
                    m.Beam(new(-HorseSpacing - 0.05f, Height(z) + 0.07f, z - 0.05f),
                           new(HorseSpacing + 0.05f, Height(z) + 0.07f, z - 0.05f), 0.07f, 0.06f, Vector3.UnitY);
            }
            // A collar sits this far ahead of the end of its traces.
            m.Anchor("tow", new(HorseSpacing, 1.18f, z + 2.13f), Vector3.UnitZ);
            m.Anchor("tow", new(-HorseSpacing, 1.18f, z + 2.13f), Vector3.UnitZ);
        }
    }

    private static void FarmWagon(MoverMesh m, ref MoverRng rng, int seed, VehicleStyle style, int lod)
    {
        const float half = 0.55f, top = 0.86f, z0 = -1.95f, z1 = 1.90f, floor = 0.97f, rail = 1.55f;
        uint wood = rng.Chance(0.5f) ? Weathered : Oak;
        Undercarriage(m, VehicleType.FarmWagon, floor, 1, lod);
        m.Anchor("seat", new(0, rail - 0.22f, z1 - 0.26f), Vector3.UnitZ);
        if (lod >= 2)
        {
            m.With(KitMaterial.Planks, wood);
            m.Box(new(-0.70f, floor - 0.1f, z0), new(0.70f, rail - 0.1f, z1), MoverMesh.Sides.Bottom);
            FarLoad(m, style.Load, 0.70f, z0, z1, rail - 0.1f);
            return;
        }
        m.With(KitMaterial.Planks, wood);
        m.Box(new(-half, floor - 0.03f, z0), new(half, floor + 0.02f, z1));
        int stakes = lod == 0 ? 6 : 2;
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            Vector3 Side(float t, float z) => new(s * float.Lerp(half, top, t), float.Lerp(floor, rail, t), z);
            Vector3 up = Vector3.Normalize(Side(1, 0) - Side(0, 0));
            m.With(KitMaterial.Planks, wood);
            m.Beam(Side(0.24f, z0 + 0.03f), Side(0.24f, z1 - 0.03f), 0.03f, 0.20f, up);
            m.With(KitMaterial.Timber, Oak);
            m.Rod(Side(1, z0 - 0.10f), Side(1, z1 + 0.10f), 0.06f, lod);
            if (lod == 0) m.Beam(Side(0.66f, z0), Side(0.66f, z1), 0.035f, 0.06f, up);
            for (int i = 0; i < stakes; i++)
            {
                float z = z0 + 0.10f + (z1 - z0 - 0.20f) * i / (stakes - 1);
                m.Rod(Side(0, z) - up * 0.03f + new Vector3(s * 0.03f, 0, 0),
                      Side(1.10f, z) + new Vector3(s * 0.02f, 0, 0), 0.045f, lod);
            }
        }
        // A ladder at each end keeps a high load in.
        foreach (float z in (ReadOnlySpan<float>)[z0, z1])
        {
            float back = z < 0 ? -0.10f : 0.10f;
            m.With(KitMaterial.Planks, wood);
            m.Beam(new(-half - 0.06f, floor + 0.14f, z), new(half + 0.06f, floor + 0.14f, z),
                   0.035f, 0.24f, Vector3.UnitY);
            if (lod > 0) continue;
            m.With(KitMaterial.Timber, Oak);
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                m.Rod(new(s * 0.42f, floor, z), new(s * 0.46f, rail + 0.22f, z + back), 0.05f, lod);
            m.Rod(new(-0.62f, rail + 0.12f, z + back * 0.85f), new(0.62f, rail + 0.12f, z + back * 0.85f), 0.05f, lod);
        }
        Load(m, style.Load, ref rng, seed, 0.62f, z0 + 0.10f, z1 - (style.Load == WagonLoad.Timber ? 0.1f : 0.55f),
             floor + 0.02f, rail, lod);
        m.With(KitMaterial.Planks, Oak);
        m.Box(new(-0.62f, rail - 0.27f, z1 - 0.42f), new(0.62f, rail - 0.22f, z1 - 0.10f));
    }

    private static void MerchantWagon(MoverMesh m, ref MoverRng rng, int seed, VehicleStyle style, int lod)
    {
        const float half = 0.66f, z0 = -2.00f, z1 = 1.35f, floor = 1.00f, side = 1.50f, top = 2.80f, bench = 1.45f;
        uint wood = rng.Chance(0.5f) ? Oak : Tint.Rgb(0.80f, 0.60f, 0.44f);
        uint cover = rng.Chance(0.35f) ? Tint.Mix(style.Colours.Pale, Tint.Rgb(0.9f, 0.86f, 0.76f), 0.5f)
            : Tint.Rgb(0.90f, 0.86f, 0.76f);
        uint band = style.Colours.Strong;
        Undercarriage(m, VehicleType.MerchantWagon, floor, 1, lod);
        const float benchZ = z1 + 0.32f;
        m.Anchor("seat", new(0.18f, bench, benchZ), Vector3.UnitZ);
        m.Anchor("seat", new(-0.30f, bench, benchZ), Vector3.UnitZ);

        // The tilt: canvas over ash hoops, sagging a little between one hoop and the next.
        int hoops = lod == 0 ? 5 : lod == 1 ? 3 : 2, rows = lod == 0 ? hoops * 2 - 1 : hoops,
        columns = lod == 0 ? 9 : lod == 1 ? 6 : 4;
        Vector3 Tilt(int r, int c, float shrink)
        {
            float t = r / (rows - 1f), a = MathF.PI * c / (columns - 1);
            float overhang = MathF.Abs(2 * t - 1);
            bool hoop = lod > 0 || r % 2 == 0;
            float sag = hoop ? 1 : 0.965f;
            float z = float.Lerp(z0 - 0.12f, z1 + 0.30f, t);
            // The end hoops lean outward a little.
            z += (2 * t - 1) * overhang * 0.09f * MathF.Sin(a);
            float x = MathF.Cos(a), y = MathF.Max(0, MathF.Sin(a));
            x = MathF.Sign(x) * MathF.Pow(MathF.Abs(x), 0.72f);
            y = MathF.Pow(y, 0.80f);
            return new Vector3(x * (half + 0.12f) * sag * shrink,
                               side - 0.10f + y * (top - side + 0.10f) * sag * shrink, z);
        }
        Vector2 Uv(int r, int c) => new(c * 0.42f, r * 3.8f / (rows - 1));
        bool banded = rng.Chance(0.6f);
        m.With(KitMaterial.Canvas, cover);
        m.Sheet(rows, columns, (r, c) => Tilt(r, columns - 1 - c, 1), Uv,
                (r, c) => banded && (r == 0 || r == rows - 1) ? band : lod == 0
                    && r % 2 == 1 ? Tint.Scale(cover, 0.90f) : cover);
        if (lod < 2)
        {
            m.Sheet(rows, columns, (r, c) => Tilt(r, c, 0.965f), Uv, (_, _) => Tint.Scale(cover, 0.42f));
            for (int e = 0; e < 2; e++)
            {
                int r = e == 0 ? 0 : rows - 1, flip = e;
                m.Sheet(2, columns, (k, c) => Tilt(r, flip == 0 ? c : columns - 1 - c, k == 0 ? 1 : 0.965f),
                        Uv, (_, _) => band);
            }
        }

        if (lod >= 2)
        {
            m.With(KitMaterial.Planks, wood);
            m.Box(new(-half, floor - 0.1f, z0), new(half, side, z1 + 0.5f), MoverMesh.Sides.Bottom);
            m.With(KitMaterial.Canvas, Tint.Scale(cover, 0.35f));
            m.Flat([Tilt(0, 0, 0.98f), Tilt(0, 3, 0.98f), Tilt(0, 2, 0.98f), Tilt(0, 1, 0.98f)]);
            m.Flat([Tilt(1, 0, 0.98f), Tilt(1, 1, 0.98f), Tilt(1, 2, 0.98f), Tilt(1, 3, 0.98f)]);
            return;
        }

        m.With(KitMaterial.Planks, wood);
        m.Box(new(-half, floor - 0.03f, z0), new(half, floor + 0.02f, z1 + 0.55f));
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            m.With(KitMaterial.Planks, wood);
            m.Beam(new(s * (half - 0.005f), (floor + side) / 2, z0 + 0.02f),
                   new(s * (half - 0.005f), (floor + side) / 2, z1 + 0.05f),
                   0.04f, side - floor - 0.02f, Vector3.UnitY);
            m.With(KitMaterial.Timber, Oak);
            m.Rod(new(s * (half + 0.035f), side, z0 - 0.04f), new(s * (half + 0.035f), side, z1 + 0.10f), 0.06f, lod);
            if (lod == 0)
                for (int i = 0; i < 5; i++)
                {
                    float z = z0 + 0.08f + (z1 - z0 - 0.10f) * i / 4f;
                    m.Beam(new(s * (half + 0.035f), floor - 0.05f, z),
                           new(s * (half + 0.035f), side, z), 0.05f, 0.04f, Vector3.UnitX, true, false);
                }
        }
        m.With(KitMaterial.Planks, wood);
        m.Beam(new(-half + 0.02f, floor + 0.21f, z0 + 0.025f), new(half - 0.02f, floor + 0.21f, z0 + 0.025f),
               0.04f, 0.38f, Vector3.UnitY);
        m.Beam(new(-half + 0.02f, floor + 0.21f, z1 + 0.02f), new(half - 0.02f, floor + 0.21f, z1 + 0.02f),
               0.04f, 0.38f, Vector3.UnitY);

        // The driver's bench, and the board that keeps the hooves' dirt off.
        m.With(KitMaterial.Planks, Oak);
        m.Box(new(-half, bench - 0.05f, benchZ - 0.17f), new(half, bench, benchZ + 0.17f));
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            m.Beam(new(s * (half - 0.05f), floor + 0.02f, benchZ), new(s * (half - 0.05f), bench - 0.05f, benchZ),
                   0.05f, 0.26f, Vector3.UnitZ, false, false);
        m.Beam(new(-half, floor + 0.12f, z1 + 0.58f), new(half, floor + 0.12f, z1 + 0.58f),
               0.035f, 0.26f, Vector3.UnitY);

        // Whatever is in it shows at the tail.
        if (lod == 0)
        {
            m.Barrel(new(0.28f, floor + 0.02f, z0 + 0.36f), 0.25f, 0.72f, 0, Tint.Rgb(0.80f, 0.66f, 0.50f));
            m.Crate(new(-0.28f, floor + 0.02f, z0 + 0.40f), new(0.50f, 0.52f, 0.56f), 0.06f, Oak);
            m.Sack(new(-0.26f, floor + 0.54f, z0 + 0.42f), 0.55f, 0.40f, 0.26f, 0.9f, 0, Tint.Rgb(0.82f, 0.74f, 0.58f));
        }
    }

    private static void Coach(MoverMesh m, VehicleStyle style, int lod)
    {
        const float half = 0.70f, z0 = -1.70f, z1 = 1.30f, floor = 0.92f, sill = 1.42f, eaves = 1.98f, top = 2.62f;
        uint field = style.Colours.Field, charge = style.Colours.Charge,
        strong = style.Colours.Strong, pale = style.Colours.Pale;
        uint gold = Tint.Rgb(0.86f, 0.64f, 0.24f);
        Undercarriage(m, VehicleType.Coach, floor, 2, lod);
        const float bench = 1.36f, benchZ = z1 + 0.33f;
        m.Anchor("seat", new(0, bench, benchZ), Vector3.UnitZ);
        m.Anchor("door", new(half, floor, 0), Vector3.UnitX);

        int rows = lod == 0 ? 7 : lod == 1 ? 3 : 2, columns = lod == 0 ? 8 : lod == 1 ? 6 : 4;
        float eave = lod < 2 ? 0.07f : 0, gable = lod < 2 ? 0.10f : 0;
        Vector3 Roof(int r, int c, float grow)
        {
            float a = MathF.PI * c / (columns - 1);
            float y = MathF.Pow(MathF.Max(0, MathF.Sin(a)), 0.85f);
            return new Vector3(MathF.Cos(a) * (half + eave) * grow, eaves + y * (top - eaves) * grow,
                               float.Lerp(z0 - gable, z1 + gable, r / (rows - 1f)));
        }
        // Each bay of the roof is its own strip, so that the stripes keep their edges.
        for (int r = 0; r + 1 < rows; r++)
        {
            int bay = r;
            m.With(KitMaterial.Cloth, bay % 2 == 0 ? strong : pale);
            m.Sheet(2, columns, (i, c) => Roof(bay + i, columns - 1 - c, 1), (i, c) => new(c * 0.35f, i * 0.5f));
        }
        m.With(KitMaterial.Planks, Tint.Scale(Tint.Mix(strong, Tint.White, 0.1f), 1));
        for (int e = 0; e < 2; e++)
        {
            // The ends: a painted board under the arch, closed down to the floor.
            int r = e == 0 ? 0 : rows - 1;
            float z = e == 0 ? z0 : z1;
            var p = new Vector3[columns + 2];
            for (int c = 0; c < columns; c++)
            {
                Vector3 q = Roof(r, e == 0 ? columns - 1 - c : c, lod < 2 ? 0.985f : 1);
                p[c] = new Vector3(Math.Clamp(q.X, -half, half), q.Y, z);
            }
            float s = e == 0 ? 1 : -1;
            p[columns] = new Vector3(s * half, floor, z);
            p[columns + 1] = new Vector3(-s * half, floor, z);
            m.With(KitMaterial.Cloth, Tint.Scale(field, 0.92f));
            m.Flat(p);
        }
        if (lod >= 2)
        {
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                m.With(KitMaterial.Cloth, field);
                SideQuad(m, s, half, floor, eaves, z0, z1);
            }
            return;
        }

        // Under the eaves the roof has a thickness, or one would look up into nothing.
        m.With(KitMaterial.Planks, Dark);
        m.Flat([Roof(0, 0, 1), Roof(rows - 1, 0, 1), Roof(rows - 1, columns - 1, 1), Roof(0, columns - 1, 1)]);
        for (int e = 0; e < 2; e++)
        {
            var lunette = new Vector3[columns];
            for (int c = 0; c < columns; c++) lunette[c] = Roof(e == 0 ? 0 : rows - 1, e == 0 ? columns - 1 - c : c, 1);
            m.With(KitMaterial.Planks, gold);
            m.Flat(lunette);
        }
        m.With(KitMaterial.Planks, Dark);
        m.Box(new(-half - 0.02f, floor - 0.06f, z0 - 0.05f), new(half + 0.02f, floor, z1 + 0.62f));

        int bays = lod == 0 ? 5 : 3;
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            for (int b = 0; b < bays; b++)
            {
                float za = float.Lerp(z0, z1, b / (float)bays), zb = float.Lerp(z0, z1, (b + 1f) / bays);
                m.With(KitMaterial.Cloth, b % 2 == 0 ? field : charge);
                SideQuad(m, s, half, floor, sill, za, zb);
                // A curtain drawn half across a dark window.
                float zm = float.Lerp(za, zb, b % 2 == 0 ? 0.42f : 0.62f);
                m.With(KitMaterial.Cloth, Tint.Scale(charge, 0.85f));
                SideQuad(m, s, half, sill, eaves + 0.02f, za, zm);
                m.With(KitMaterial.Cloth, Tint.Rgb(0.09f, 0.07f, 0.07f));
                SideQuad(m, s, half, sill, eaves + 0.02f, zm, zb);
            }
        m.With(KitMaterial.Planks, gold);
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            m.Beam(new(s * (half + 0.02f), sill, z0 - 0.04f), new(s * (half + 0.02f), sill, z1 + 0.04f),
                   0.07f, 0.07f, Vector3.UnitY);
            for (int b = 0; b <= bays; b++)
            {
                float z = float.Lerp(z0 + 0.01f, z1 - 0.01f, b / (float)bays);
                m.Beam(new(s * (half + 0.01f), floor, z), new(s * (half + 0.01f), eaves + 0.02f, z),
                       0.055f, 0.06f, Vector3.UnitX, false, false);
            }
        }
        if (lod == 0)
        {
            foreach (float z in (ReadOnlySpan<float>)[z0 - 0.08f, z1 + 0.08f])
            {
                m.With(KitMaterial.Planks, gold);
                m.Lathe(new(0, top - 0.02f, z), [new(0.035f, 0), new(0.075f, 0.09f), new(0.012f, 0.20f)],
                        6, false, true);
            }
        }

        m.With(KitMaterial.Planks, Oak);
        m.Box(new(-half + 0.05f, bench - 0.05f, benchZ - 0.16f), new(half - 0.05f, bench, benchZ + 0.16f));
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            m.Beam(new(s * (half - 0.12f), floor, benchZ), new(s * (half - 0.12f), bench - 0.05f, benchZ),
                   0.05f, 0.24f, Vector3.UnitZ, false, false);
        m.With(KitMaterial.Planks, field);
        m.Beam(new(-half, floor + 0.14f, z1 + 0.62f), new(half, floor + 0.14f, z1 + 0.62f),
               0.04f, 0.34f, Vector3.UnitY);
    }

    /// <summary>An upright panel on one side of a vehicle, facing out, grain along the vehicle.</summary>
    private static void SideQuad(MoverMesh m, float side, float x, float y0, float y1, float z0, float z1)
    {
        if (side > 0) m.Quad(new(x, y0, z1), new(x, y0, z0), new(x, y1, z0), new(x, y1, z1));
        else m.Quad(new(-x, y0, z0), new(-x, y0, z1), new(-x, y1, z1), new(-x, y1, z0));
    }

    private static void Handcart(MoverMesh m, ref MoverRng rng, int seed, VehicleStyle style, int lod)
    {
        const float half = 0.32f, z0 = -0.58f, z1 = 0.78f, floor = 0.50f, rail = 0.76f, gripY = 0.88f, gripZ = -1.22f;
        m.Anchor("tow", new(0, gripY, gripZ), Vector3.UnitZ);
        if (lod >= 2)
        {
            m.With(KitMaterial.Planks, Oak);
            m.Box(new(-half, floor - 0.05f, z0), new(half, rail + (style.Load == WagonLoad.Empty ? 0 : 0.2f), z1),
                  MoverMesh.Sides.Bottom);
            return;
        }
        Axle(m, 0.42f, 0.36f, 0.10f, lod);
        m.With(KitMaterial.Planks, Oak);
        m.Box(new(-half, floor - 0.02f, z0), new(half, floor + 0.015f, z1));
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            m.With(KitMaterial.Planks, Oak);
            m.Beam(new(s * half, (floor + rail) / 2, z0), new(s * half, (floor + rail) / 2, z1),
                   0.028f, rail - floor, Vector3.UnitY);
            m.With(KitMaterial.Timber, Oak);
            m.Pole([new(s * 0.24f, floor - 0.05f, z1 - 0.1f), new(s * 0.24f, floor - 0.03f, z0),
                    new(s * 0.24f, gripY, gripZ - 0.10f)], [0.024f, 0.026f, 0.018f], lod == 0 ? 5 : 3);
            m.Rod(new(s * 0.24f, 0.02f, z0 + 0.05f), new(s * 0.24f, floor, z0 + 0.10f), 0.04f, lod);
            m.Beam(new(s * 0.24f, 0.36f, 0.10f), new(s * 0.24f, floor - 0.03f, 0.10f),
                   0.05f, 0.09f, Vector3.UnitZ, false, false);
        }
        m.With(KitMaterial.Planks, Oak);
        m.Beam(new(-half, (floor + rail) / 2, z1), new(half, (floor + rail) / 2, z1),
               0.028f, rail - floor, Vector3.UnitY);
        m.Beam(new(-half, (floor + rail) / 2, z0), new(half, (floor + rail) / 2, z0),
               0.028f, rail - floor, Vector3.UnitY);
        if (style.Load is WagonLoad.Empty) return;
        if (style.Load is WagonLoad.Barrels)
        {
            m.Barrel(new(0, floor + 0.015f, 0.42f), 0.23f, 0.60f, lod, Oak);
            m.Barrel(new(0.02f, floor + 0.015f, -0.18f), 0.23f, 0.60f, lod, Tint.Rgb(0.80f, 0.66f, 0.50f));
            return;
        }
        if (style.Load is WagonLoad.Hay)
        {
            Hay(m, ref rng, 0.36f, z0 + 0.06f, z1 - 0.06f, floor + 0.02f, rail, 0.52f, lod);
            return;
        }
        m.Sack(new(0.06f, floor + 0.015f, 0.38f), 0.62f, 0.38f, 0.30f, 0.1f, lod, Tint.Rgb(0.82f, 0.74f, 0.58f));
        m.Sack(new(-0.01f, floor + 0.015f, -0.22f), 0.52f, 0.42f, 0.32f, 1.35f, lod, Tint.Rgb(0.72f, 0.64f, 0.48f));
        if (lod == 0)
            m.Sack(new(0.02f, floor + 0.26f, 0.12f), 0.56f, 0.38f, 0.28f, 0.7f, lod, Tint.Rgb(0.86f, 0.80f, 0.66f));
    }

    // ---- loads ----

    private static void Load(MoverMesh m, WagonLoad load, ref MoverRng rng,
                             int seed, float half, float z0, float z1, float floor, float rail, int lod)
    {
        float length = z1 - z0;
        ReadOnlySpan<uint> sacks = [Tint.Rgb(0.82f, 0.74f, 0.58f), Tint.Rgb(0.72f, 0.64f, 0.48f),
                                    Tint.Rgb(0.88f, 0.82f, 0.68f)];
        switch (load)
        {
            case WagonLoad.Hay:
                Hay(m, ref rng, half + 0.26f, z0, z1 - 0.02f, floor, rail, 1.30f, lod);
                break;

            case WagonLoad.Barrels:
                int along = Math.Max(2, (int)(length / 0.66f));
                for (int i = 0; i < along; i++)
                    foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                    {
                        uint tint = Tint.Scale(Tint.Rgb(0.88f, 0.74f, 0.58f), rng.Range(0.82f, 1.05f));
                        m.Barrel(new(s * 0.275f, floor, z0 + (i + 0.5f) * length / along), 0.265f, 0.80f, lod, tint);
                    }
                break;

            case WagonLoad.Sacks:
                int places = Math.Max(2, (int)(length / 0.72f));
                for (int i = 0; i < places; i++)
                    foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                        m.Sack(new(s * 0.25f, floor, z0 + (i + 0.5f) * length / places),
                               0.80f, 0.52f, 0.36f, rng.Range(-0.15f, 0.15f), lod, rng.Pick(sacks));
                for (int i = 0; i + 1 < places; i++)
                    m.Sack(new(rng.Range(-0.12f, 0.12f), floor + 0.29f, z0 + (i + 1f) * length / places),
                           0.80f, 0.54f, 0.36f, 1.57f + rng.Range(-0.3f, 0.3f), lod, rng.Pick(sacks));
                break;

            case WagonLoad.Timber:
                // Trunks longer than the wagon stick out behind, never in front, where the animals are.
                int layers = lod == 0 ? 3 : 2;
                float r = lod == 0 ? 0.135f : 0.20f;
                for (int layer = 0; layer < layers; layer++)
                {
                    int count = layers + 1 - layer;
                    for (int i = 0; i < count; i++)
                    {
                        float x = (i - (count - 1) / 2f) * r * 2.04f, y = floor + r + layer * r * 1.76f;
                        float tail = z0 - rng.Range(0.55f, 1.05f), nose = z1 - rng.Range(0, 0.25f);
                        m.With(KitMaterial.Timber, Tint.Scale(Tint.Rgb(0.82f, 0.72f, 0.60f), rng.Range(0.8f, 1.1f)));
                        m.Pole(new Vector3(x, y, tail), new(x, y, nose), r * 0.88f, r, lod == 0 ? 7 : 4);
                    }
                }
                break;

            case WagonLoad.Goods:
                m.Crate(new(0.24f, floor, z1 - 0.42f), new(0.52f, 0.50f, 0.70f), 0.04f, Oak);
                m.Crate(new(-0.28f, floor, z1 - 0.40f), new(0.44f, 0.38f, 0.62f), -0.05f, Weathered);
                m.Barrel(new(0.27f, floor, z1 - 1.15f), 0.25f, 0.74f, lod, Tint.Rgb(0.80f, 0.66f, 0.50f));
                m.Barrel(new(-0.26f, floor, z1 - 1.10f), 0.24f, 0.70f, lod, Tint.Rgb(0.88f, 0.74f, 0.58f));
                if (length < 2.6f) break;
                m.Sack(new(0.24f, floor, z0 + 0.55f), 0.80f, 0.50f, 0.36f, 0.1f, lod, rng.Pick(sacks));
                m.Sack(new(-0.24f, floor, z0 + 0.60f), 0.80f, 0.50f, 0.36f, -0.1f, lod, rng.Pick(sacks));
                m.Sack(new(0, floor + 0.29f, z0 + 0.60f), 0.80f, 0.52f, 0.36f, 1.4f, lod, rng.Pick(sacks));
                break;
        }
    }

    /// <summary>A load of hay bellies out over the rails and is higher in the middle than at the ends.</summary>
    private static void Hay(MoverMesh m, ref MoverRng rng, float half,
                            float z0, float z1, float floor, float rail, float height, int lod)
    {
        int rows = lod == 0 ? 7 : 4, sides = lod == 0 ? 10 : 6;
        var bump = new float[rows * sides];
        for (int i = 0; i < bump.Length; i++) bump[i] = rng.Range(0.94f, 1.05f);
        uint light = Tint.Rgb(1.00f, 0.94f, 0.78f), dark = Tint.Rgb(0.74f, 0.66f, 0.48f);
        Vector3 At(int r, int c)
        {
            // The first and last sections are drawn in, which rounds the ends off.
            bool last = r == 0 || r == rows - 1;
            float t = last ? r / (rows - 1f) : float.Lerp(0.07f, 0.93f, (r - 1) / (rows - 3f)), end = 2 * t - 1;
            float fall = MathF.Pow(1 - MathF.Pow(MathF.Abs(end), 3.2f) * 0.42f, 1);
            float a = MathF.Tau * (c % sides) / sides + MathF.PI / sides;
            float x = MathF.Cos(a), y = -MathF.Sin(a);
            x = MathF.Sign(x) * MathF.Pow(MathF.Abs(x), 0.75f);
            y = MathF.Sign(y) * MathF.Pow(MathF.Abs(y), 0.75f);
            float k = bump[r * sides + c % sides];
            // Below the rails it has to fit the bed, above them it spreads.
            float level = floor + (last ? 0.12f + 0.68f * (y + 1) / 2 : (y + 1) / 2) * height * (0.62f + 0.38f * fall);
            float width = last ? half * 0.56f : level < rail ? half * 0.74f : half * fall;
            return new Vector3(x * width * k, floor + (level - floor) * (y > 0 ? k : 1),
                               float.Lerp(z0, z1, t) + (y > 0 && !last ? 0.10f : 0) * end);
        }
        m.With(KitMaterial.Straw);
        m.Sheet(rows, sides + 1, At, (r, c) => new(r * (z1 - z0) / (rows - 1), c * half * 4 / sides),
                (r, c) => Tint.Mix(dark, light, Math.Clamp((At(r, c).Y - floor) / height * 1.3f, 0, 1)), wrap: true);
        var cap = new Vector3[sides];
        for (int c = 0; c < sides; c++) cap[c] = At(0, c);
        m.Flat(cap, Tint.Mix(dark, light, 0.4f));
        for (int c = 0; c < sides; c++) cap[c] = At(rows - 1, sides - 1 - c);
        m.Flat(cap, Tint.Mix(dark, light, 0.4f));
    }

    private static void FarLoad(MoverMesh m, WagonLoad load, float half, float z0, float z1, float rail)
    {
        if (load == WagonLoad.Empty) return;
        (KitMaterial material, uint tint, float rise) = load switch
        {
            WagonLoad.Hay => (KitMaterial.Straw, Tint.Rgb(0.95f, 0.88f, 0.70f), 0.75f),
            WagonLoad.Sacks => (KitMaterial.Canvas, Tint.Rgb(0.80f, 0.72f, 0.56f), 0.20f),
            WagonLoad.Timber => (KitMaterial.Timber, Tint.Rgb(0.82f, 0.72f, 0.60f), 0.18f),
            _ => (KitMaterial.Planks, Tint.Rgb(0.84f, 0.70f, 0.54f), 0.28f)
        };
        float wide = load == WagonLoad.Hay ? half + 0.18f : half - 0.08f, narrow = half * 0.62f;
        m.With(material, tint);
        m.Tube([Ring.Level(0, rail - 0.02f, (z0 + z1) / 2, wide * 1.414f,
                           (z1 - z0) / 2 * 1.40f, Tint.Scale(tint, 0.8f)),
                Ring.Level(0, rail + rise, (z0 + z1) / 2, narrow * 1.414f, (z1 - z0) / 2 * 1.10f, tint)],
                4, false, true, spin: MathF.PI / 4);
    }

    /// <summary>
    /// Two balanced bundles, one down each flank, and something on top.
    /// </summary>
    /// <param name="back">Top of the animal's back.</param>
    /// <param name="half">Half the width of its barrel.</param>
    internal static void DrawPack(MoverMesh m, int seed, int lod, Vector3 back, float half)
    {
        var rng = new MoverRng(seed, 0x9AC);
        uint cloth = rng.Pick<uint>([Tint.Rgb(0.80f, 0.72f, 0.56f), Tint.Rgb(0.62f, 0.52f, 0.38f),
                                     Tint.Rgb(0.66f, 0.40f, 0.26f), Tint.Rgb(0.52f, 0.55f, 0.50f)]);
        int kind = rng.Int(3);
        m.Push(back);
        if (lod >= 2)
        {
            m.With(KitMaterial.Canvas, cloth);
            m.Tube([new Ring(new(0, -0.14f, -0.42f), new(half * 1.6f + 0.28f, 0, 0), new(0, 0.42f, 0), cloth),
                    new Ring(new(0, -0.14f, 0.38f), new(half * 1.6f + 0.28f, 0, 0), new(0, 0.42f, 0), cloth)],
                   4, true, true);
            m.Pop();
            return;
        }
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            float x = s * (half + 0.15f);
            switch (kind)
            {
                case 0: m.Sack(new(x, -0.62f, 0), 0.86f, 0.36f, 0.56f, 0, lod, cloth); break;
                case 1: m.Cask(new(x + s * 0.03f, -0.32f, 0), 0.205f, 0.66f, lod, Tint.Rgb(0.84f, 0.70f, 0.54f)); break;
                default: m.Crate(new(x, -0.56f, 0), new(0.28f, 0.42f, 0.70f), 0, Oak); break;
            }
        }
        m.Sack(new(0, -0.02f, 0), 0.74f, 0.34f, 0.26f, MathF.PI / 2, lod, Tint.Mix(cloth, Tint.White, 0.25f));
        if (lod == 0)
        {
            m.With(KitMaterial.Rope);
            foreach (float z in (ReadOnlySpan<float>)[-0.20f, 0.20f])
                m.Pole([new(half + 0.17f, -0.30f, z), new(half * 0.8f, 0.12f, z * 0.6f), new(0, 0.27f, z * 0.5f),
                        new(-half * 0.8f, 0.12f, z * 0.6f), new(-half - 0.17f, -0.30f, z)], [0.013f], 3, false);
        }
        m.Pop();
    }
}
