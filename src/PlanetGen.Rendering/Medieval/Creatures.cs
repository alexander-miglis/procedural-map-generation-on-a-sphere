// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public enum AnimalType : byte { RidingHorse, DraughtHorse, PackHorse, Ox, Mule, Sheep, Cow }

public enum PersonType : byte { PeasantMan, PeasantWoman, Merchant, Monk, Guard, Sailor, Pilgrim, Shepherd, Drover }

public enum Gait : byte { Stand, Walk, Trot }

/// <summary>
/// What a figure is doing. The ones on their feet have y = 0 under their soles; the seated ones
/// (<see cref="Sit"/>, <see cref="Drive"/>, <see cref="Ride"/>, <see cref="Row"/>) have their origin on the
/// seat, so that they can be put straight onto a "seat" anchor.
/// </summary>
public enum Posture : byte { Stand, Walk, Push, Steer, Sit, Drive, Ride, Row }

/// <summary>
/// Animals and people. Every generator is a pure function of its arguments.
///
/// Walking comes as a fixed cycle of <see cref="PosesPerCycle"/> meshes that have the same vertices in the
/// same order, so a shader can mix pose floor(8 p) with the one after it for a phase p in 0..1. The
/// feet lift and land exactly on those eighths and travel in a straight line while they are down, so
/// the mix leaves a planted foot planted, as long as the phase advances by one for every
/// MetresPerCycle covered.
///
/// Three levels of detail: 0 is close by, 1 mid distance, 2 a few pixels tall.
/// </summary>
public static class Creatures
{
    public const int PosesPerCycle = 8;
    public const int LodCount = 3;

    /// <param name="phase">Where in the cycle, 0..1. Ignored when standing.</param>
    public static KitMesh Animal(AnimalType type, int seed, int lod = 0, Gait gait = Gait.Stand, float phase = 0)
    {
        var m = new MoverMesh(type.ToString());
        Quadrupeds.Draw(m, type, seed, lod, gait, phase);
        m.Mesh.Footprint = Quadrupeds.Footprint(type);
        return m.Mesh;
    }

    public static KitMesh[] AnimalCycle(AnimalType type, int seed, int lod = 0, Gait gait = Gait.Walk) =>
        Cycle(p => Animal(type, seed, lod, gait, p));

    /// <summary>Ground covered in one cycle, metres. Advance the phase by distance / this.</summary>
    public static float MetresPerCycle(AnimalType type, Gait gait) => Quadrupeds.Stride(type, gait);

    /// <summary>An unhurried speed for the gait, m/s.</summary>
    public static float Speed(AnimalType type, Gait gait) => gait switch
    {
        Gait.Stand => 0,
        Gait.Trot => type is AnimalType.Ox or AnimalType.Cow ? 2.2f : type is AnimalType.Sheep ? 1.9f : 3.4f,
        _ => type switch
        {
            AnimalType.Ox => 1.0f,
            AnimalType.Cow => 1.0f,
            AnimalType.Sheep => 0.9f,
            AnimalType.Mule => 1.35f,
            AnimalType.DraughtHorse => 1.4f,
            _ => 1.5f
        }
    };

    /// <param name="phase">Where in the walk or the oar stroke, 0..1.</param>
    public static KitMesh Person(PersonType type, int seed, RealmColours colours, int lod = 0,
                                 Posture posture = Posture.Stand, float phase = 0)
    {
        var m = new MoverMesh(type.ToString());
        People.Draw(m, People.LookOf(type, seed, colours), posture, phase, lod);
        m.Mesh.Footprint = new Vector2(0.3f, 0.3f);
        return m.Mesh;
    }

    public static KitMesh[] PersonCycle(PersonType type, int seed, RealmColours colours, int lod = 0,
                                        Posture posture = Posture.Walk) =>
        Cycle(p => Person(type, seed, colours, lod, posture, p));

    /// <summary>Ground covered in one cycle of two steps, metres.</summary>
    public static float MetresPerCycle(PersonType type) => People.Stride(type);

    public const float WalkingSpeed = 1.25f;

    /// <summary>A horse or mule with somebody on its back, as one mesh, so the two can never drift apart.</summary>
    public static KitMesh Mounted(PersonType rider, AnimalType mount, int seed, RealmColours colours, int lod = 0,
                                  Gait gait = Gait.Stand, float phase = 0)
    {
        var m = new MoverMesh("Mounted" + rider);
        Quadrupeds.Draw(m, mount, seed, lod, gait, phase, colours);
        Vector3 seat = m.Mesh.Anchors.First(a => a.Kind == "seat").Position;
        m.Push(seat);
        People.Draw(m, People.LookOf(rider, seed + 7, colours), Posture.Ride, phase, lod);
        m.Pop();
        m.Mesh.Footprint = Quadrupeds.Footprint(mount);
        return m.Mesh;
    }

    public static KitMesh[] MountedCycle(PersonType rider, AnimalType mount,
                                         int seed, RealmColours colours, int lod = 0,
                                         Gait gait = Gait.Walk) =>
        Cycle(p => Mounted(rider, mount, seed, colours, lod, gait, p));

    private static KitMesh[] Cycle(Func<float, KitMesh> pose)
    {
        var poses = new KitMesh[PosesPerCycle];
        for (int i = 0; i < PosesPerCycle; i++) poses[i] = pose(i / (float)PosesPerCycle);
        return poses;
    }
}

/// <summary>
/// The timing and geometry legs have in common, whatever they belong to.
/// </summary>
internal static class Limbs
{
    /// <summary>
    /// Where a foot is along its stride. On the ground it moves back at exactly walking pace, which is
    /// what keeps it still in the world. The time on the ground is a whole number of eighths for every
    /// gait, so lift-off and landing fall on a pose and never between two.
    /// </summary>
    /// <param name="phase">This foot's own phase; it lands at 0.</param>
    /// <param name="onGround">Share of the cycle the foot is down.</param>
    /// <returns>Offset ahead of the hip in metres, and how far through the swing it is (0 while down).</returns>
    public static (float Ahead, float Swing, float Stance) Step(float phase, float stride, float onGround)
    {
        phase -= MathF.Floor(phase);
        float reach = stride * onGround / 2;
        if (phase <= onGround) return (reach - stride * phase, 0, phase / onGround);
        float s = (phase - onGround) / (1 - onGround);
        return (-reach + 2 * reach * s * s * (3 - 2 * s), s, 1);
    }

    /// <summary>
    /// The joint between two bones. A limb asked to reach further than it is long is stretched rather
    /// than left short, because a few percent of extra shin does not show and a sliding foot does.
    /// </summary>
    public static Vector3 Joint(Vector3 from, Vector3 to, float first, float second, Vector3 bendTowards)
    {
        Vector3 d = to - from;
        float length = d.Length();
        Vector3 along = d / length;
        float stretch = MathF.Max(1, length * 1.002f / (first + second));
        first *= stretch;
        second *= stretch;
        float x = Math.Clamp((first * first - second * second + length * length) / (2 * length), -first, first);
        float h = MathF.Sqrt(MathF.Max(0, first * first - x * x));
        Vector3 aside = Vector3.Normalize(bendTowards - along * Vector3.Dot(bendTowards, along));
        return from + along * x + aside * h;
    }

    /// <summary>
    /// Flesh over a chain of joints. The side axis is always taken from X, never from the limb's own
    /// direction, so that no vertex swaps places with another from one pose to the next.
    /// </summary>
    /// <param name="radii">Sideways and fore-and-aft, per joint.</param>
    public static void Skin(MoverMesh m, ReadOnlySpan<Vector3> path, ReadOnlySpan<Vector2> radii,
                            ReadOnlySpan<uint> tints,
                            int sides, bool capStart = false, bool capEnd = false, float spin = 0)
    {
        var rings = new Ring[path.Length];
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 before = i > 0 ? Vector3.Normalize(path[i] - path[i - 1]) : default;
            Vector3 after = i + 1 < path.Length ? Vector3.Normalize(path[i + 1] - path[i]) : default;
            Vector3 along = Vector3.Normalize(before + after);
            // The section at a bend is cut at half the angle, so it has to be wider to look as thick.
            float bend = i > 0 && i + 1 < path.Length ? MathF.Min(1.35f, 1 / MathF.Max(0.5f, Vector3.Dot(along, after)))
                : 1;
            Vector3 side = Vector3.Normalize(Vector3.UnitX - along * along.X);
            rings[i] = new Ring(path[i], side * radii[i].X, Vector3.Cross(along, side) * radii[i].Y * bend, tints[i]);
        }
        m.Tube(rings, sides, capStart, capEnd, spin: spin);
    }

    /// <summary>Turns a direction in the fore-and-aft plane; positive lifts the front.</summary>
    public static Vector3 Pitch(Vector3 v, float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new Vector3(v.X, v.Y * c + v.Z * s, v.Z * c - v.Y * s);
    }
}
