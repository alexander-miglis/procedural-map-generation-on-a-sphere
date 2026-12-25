// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public enum VesselType : byte { Cog, Carrack, Longship, FishingBoat, RowingBoat, RiverBarge, CanalBoat, FerryRaft }

public enum SailState : byte { Set, Furled }

/// <param name="Oars">Out and in use; otherwise they are stowed and not drawn.</param>
/// <param name="Brace">How far the yards are turned from square across, radians, positive swings the port end
/// aft.</param>
public readonly record struct VesselStyle(RealmColours Colours, SailState Sails = SailState.Set,
                                          bool Crew = true, bool Oars = true, float Brace = 0)
{
    /// <summary>Alongside a quay: sails rolled up and oars put away.</summary>
    public VesselStyle Moored => this with { Sails = SailState.Furled, Oars = false };
}

/// <summary>What the traffic and the water need to know about a type of vessel. Metres, seconds, radians.</summary>
/// <param name="CruiseSpeed">m/s.</param>
/// <param name="RollStiffness">
/// Angular acceleration per radian between the deck and the water's slope across the ship, 1/s^2: it is
/// (2 pi / roll period)^2. Integrate <c>acceleration = stiffness * (slope - angle) - 2 * Damping * sqrt(stiffness) *
/// rate</c>.
/// </param>
/// <param name="PitchStiffness">The same fore and aft.</param>
/// <param name="HeaveStiffness">The same for height above the water, 1/s^2.</param>
/// <param name="Damping">Share of critical damping; a beamy boat with little under water stops rolling sooner.</param>
/// <param name="DryHeight">
/// The lowest boards that can be seen from above, metres above the waterline. A water surface higher than this
/// beside the ship also shows inside it.
/// </param>
/// <param name="MetresPerStroke">How far one cycle of <see cref="Vessels.RowingCycle"/> takes it; 0 if it has no
/// oars.</param>
public readonly record struct VesselInfo(float Length, float Beam, float Draught,
                                         float Height, float CruiseSpeed, float RollStiffness,
                                         float PitchStiffness, float HeaveStiffness,
                                         float Damping, float DryHeight, float MetresPerStroke);

/// <summary>
/// Ships and boats. y = 0 is the waterline, +Z the bow, +X port.
///
/// Sails and streamers are drawn as if the wind came from astern. Crew are part of the mesh at detail
/// levels 0 and 1.
///
/// Anchors: "flag" at every masthead (where a streamer is already flying), "oar" where each oar passes the
/// side, "tow" where a towing line is made fast, "seat" for the helmsman.
/// </summary>
public static class Vessels
{
    public const int LodCount = 3;

    public static VesselInfo Info(VesselType type) => type switch
    {
        VesselType.Cog => Describe(22.6f, 7.6f, 2.3f, 21.5f, 2.6f, 0.22f, 0.12f, 0),
        VesselType.Carrack => Describe(37.5f, 9.8f, 3.6f, 30.5f, 3.3f, 0.18f, 0.45f, 0),
        VesselType.Longship => Describe(23.5f, 4.5f, 0.9f, 11.0f, 4.2f, 0.25f, 0.18f, 6.5f),
        VesselType.FishingBoat => Describe(8.4f, 2.8f, 0.72f, 6.6f, 2.0f, 0.28f, 0.10f, 0),
        VesselType.RowingBoat => Describe(4.7f, 1.6f, 0.30f, 1.5f, 1.3f, 0.32f, 0.08f, 3.0f),
        VesselType.RiverBarge => Describe(18.0f, 4.3f, 0.6f, 9.4f, 1.5f, 0.40f, 0.10f, 0),
        VesselType.CanalBoat => Describe(14.0f, 2.2f, 0.55f, 2.2f, 1.0f, 0.40f, 0.10f, 0),
        _ => Describe(7.6f, 4.0f, 0.30f, 2.1f, 0.6f, 0.55f, 0.28f, 0)
    };

    /// <summary>
    /// The roll period of a ship goes with the square root of its beam, the pitch period with that of its
    /// length. That is why a skiff twitches on a swell that a cog takes a slow breath over.
    /// </summary>
    private static VesselInfo Describe(float length, float beam, float draught,
                                       float height, float speed, float damping, float dry, float stroke)
    {
        static float Stiffness(float period) => MathF.Pow(MathF.Tau / period, 2);
        return new VesselInfo(length, beam, draught, height, speed, Stiffness(2.15f * MathF.Sqrt(beam)),
                              Stiffness(0.72f * MathF.Sqrt(length)),
                              Stiffness(2.0f * MathF.Sqrt(draught + 0.35f)), damping, dry, stroke);
    }

    /// <param name="stroke">Where the oars are in their stroke, 0..1: the blades are in the water from 0 to a
    /// half.</param>
    public static KitMesh Build(VesselType type, int seed, VesselStyle style, int lod = 0, float stroke = 0.2f)
    {
        var m = new MoverMesh(type.ToString());
        var rng = new MoverRng(seed, 0x5419 + (int)type);
        lod = Math.Clamp(lod, 0, 2);
        switch (type)
        {
            case VesselType.Cog: Cog(m, ref rng, seed, style, lod); break;
            case VesselType.Carrack: Carrack(m, ref rng, seed, style, lod); break;
            case VesselType.Longship: Longship(m, ref rng, seed, style, lod, stroke); break;
            case VesselType.FishingBoat: FishingBoat(m, ref rng, seed, style, lod); break;
            case VesselType.RowingBoat: RowingBoat(m, ref rng, seed, style, lod, stroke); break;
            case VesselType.RiverBarge: RiverBarge(m, ref rng, seed, style, lod); break;
            case VesselType.CanalBoat: CanalBoat(m, ref rng, seed, style, lod); break;
            default: FerryRaft(m, ref rng, seed, style, lod); break;
        }
        VesselInfo info = Info(type);
        m.Mesh.Footprint = new Vector2(info.Beam / 2, info.Length / 2);
        return m.Mesh;
    }

    /// <summary>
    /// The longship or the rowing boat being rowed: <see cref="Creatures.PosesPerCycle"/> meshes with the same
    /// vertices in the same order, to be mixed like a walk. Other types have nothing that moves.
    /// </summary>
    public static KitMesh[] RowingCycle(VesselType type, int seed, VesselStyle style, int lod = 0)
    {
        var poses = new KitMesh[Creatures.PosesPerCycle];
        for (int i = 0; i < poses.Length; i++)
            poses[i] = Build(type, seed, style with { Oars = true }, lod, i / (float)poses.Length);
        return poses;
    }

    /// <summary>
    /// A slack rope from the origin to <paramref name="to"/>, for a tow path horse or a ferry's crossing line.
    /// </summary>
    public static KitMesh Rope(Vector3 to, float sag, int lod = 0)
    {
        var m = new MoverMesh("Rope");
        m.With(KitMaterial.Rope);
        m.Line(default, to, Rigger.RopeRadius(lod) * 0.8f, sag, lod == 0 ? 12 : lod == 1 ? 6 : 3);
        return m.Mesh;
    }

    // ---- shared pieces ----

    private static float Eased(float u, float power) => MathF.Pow(MathF.Abs(u), power);

    private static uint Oak(ref MoverRng rng) => rng.Pick<uint>(
        [Tint.Rgb(0.88f, 0.78f, 0.66f), Tint.Rgb(0.76f, 0.70f, 0.64f),
         Tint.Rgb(0.70f, 0.56f, 0.44f), Tint.Rgb(0.95f, 0.84f, 0.68f)]);

    private static readonly uint Pitch = Tint.Rgb(0.26f, 0.22f, 0.20f);
    private static readonly uint Boards = Tint.Rgb(0.98f, 0.90f, 0.78f);
    private static readonly uint DarkOak = Tint.Rgb(0.70f, 0.62f, 0.54f);

    private static void Crewman(MoverMesh m, PersonType type, int seed,
                                RealmColours colours, Vector3 at, float turn, Posture posture, int lod,
                                (Vector3, Vector3)? hands = null)
    {
        People.Look look = People.LookOf(type, seed, colours);
        // A spear on deck is only in the way, and a shield hangs on the rail.
        if (type == PersonType.Sailor) look = look with { Held = People.Held.Nothing };
        m.Push(at, turn);
        People.Draw(m, look, posture, 0, lod + 1, hands);
        m.Pop();
    }

    /// <summary>A rudder hung on the sternpost, as deep as the keel, with its tiller coming in over the rail.</summary>
    private static void Rudder(MoverMesh m, HullForm hull, float top, float chord,
                               float tillerY, float tillerLength, int lod, uint tint)
    {
        float low = hull.Keel(-1) + 0.05f;
        Vector3 At(float y, float back, float x) => new(x, y, hull.Stern(y) - 0.20f - back);
        m.With(KitMaterial.Planks, tint);
        const float t = 0.07f;
        Vector3 a = At(low, 0, t), b = At(top, 0, t), c = At(top, chord * 0.45f, t), d = At(low, chord, t);
        Vector3 f(Vector3 p) => p with { X = -p.X };
        m.Quad(d, c, b, a);
        m.Quad(f(a), f(b), f(c), f(d));
        m.Quad(f(d), f(c), c, d);
        m.Quad(a, b, f(b), f(a));
        m.Quad(c, f(c), f(b), b);
        m.Quad(a, f(a), f(d), d);
        if (lod > 1) return;
        m.With(KitMaterial.Timber, DarkOak);
        m.Beam(new Vector3(0, tillerY, hull.Stern(top) - 0.25f - chord * 0.2f),
               new(0, tillerY + 0.12f, hull.Stern(top) + tillerLength), 0.09f, 0.09f, Vector3.UnitY);
    }

    private static void Anchor(MoverMesh m, Vector3 at, float size)
    {
        m.With(KitMaterial.Iron, Tint.Grey(0.6f));
        Vector3 crown = at - new Vector3(0, size, 0);
        m.Pole(at, crown, 0.045f, 0.055f, 4);
        m.Pole([crown + new Vector3(0, size * 0.34f, size * 0.42f), crown + new Vector3(0, size * 0.05f, size * 0.24f),
                crown, crown + new Vector3(0, size * 0.05f, -size * 0.24f),
                crown + new Vector3(0, size * 0.34f, -size * 0.42f)],
               [0.02f, 0.05f, 0.06f, 0.05f, 0.02f], 4);
        m.With(KitMaterial.Timber, DarkOak);
        m.Beam(at + new Vector3(0.02f, -0.12f, -size * 0.4f), at + new Vector3(0.02f, -0.12f, size * 0.4f),
               0.09f, 0.09f, Vector3.UnitY);
    }

    // ---- the cog ----

    private static readonly HullForm CogHull = new()
    {
        HalfBeam = 3.75f,
        KeelLine = _ => -2.1f,
        SheerLine = u => 2.05f + (u > 0 ? 1.75f : 1.35f) * Eased(u, 2.2f),
        // Straight posts, the stem raked far more than the stern: what tells a cog from anything Norse.
        Stern = y => -8.5f - (y + 2.1f) * 0.36f,
        Bow = y => 6.6f + (y + 2.1f) * 0.74f,
        Section = [new(0, 0), new(0.015f, 0.10f), new(0.05f, 0.58f), new(0.12f, 0.78f),
                   new(0.24f, 0.90f), new(0.40f, 0.965f), new(0.60f, 1), new(0.80f, 1), new(1, 0.985f)],
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - Eased(u, float.Lerp(2.0f, 3.2f, h))), float.Lerp(1.0f, 0.66f, h))
    };

    private static void Cog(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod)
    {
        HullForm hull = CogHull;
        RealmColours c = style.Colours;
        uint wood = Oak(ref rng);
        const float mastZ = 0.9f;
        var hatch = new Shipwright.Hatch(-4.4f, -1.0f, 1.15f, 0.12f);
        Func<float, float> deck = u => 1.10f + 0.45f * u * u;
        float ua = hull.Station(hatch.Aft, 1.12f), uf = hull.Station(hatch.Fore, 1.10f);
        float[] u = lod == 0 ? HullForm.Stations(7, ua, uf) : lod == 1
            ? HullForm.Stations(3) : [-1, -0.75f, 0, 0.75f, 1];
        float[] rows = lod == 0 ? [0, 0.015f, 0.05f, 0.12f, 0.24f, 0.40f, 0.54f, 0.68f, 0.84f, 1]
            : lod == 1 ? [0, 0.05f, 0.24f, 0.6f, 1] : [0, 0.12f, 1];
        hull = hull.Cut(u, rows);

        Shipwright.Planking(m, hull, u, rows, wood, Pitch, clinker: true, ref rng);
        if (lod < 2)
            Shipwright.Backbone(m, hull, u, rows, lod == 0 ? 0.04f : 0.10f, 0.16f, 0.16f, 0.35f, 0.75f, DarkOak);
        if (lod == 2)
            Shipwright.Deck(m, hull, u, hull.Sheer, 0, Tint.Scale(Boards, 0.8f));
        else
        {
            Shipwright.Inside(m, hull, u, deck, 0.14f, wood);
            Shipwright.Deck(m, hull, u, deck, 0.14f, Boards,
                            lod == 0 ? new Shipwright.Hatch(ua, uf, hatch.Half, hatch.Floor) : null);
            Shipwright.Rail(m, hull, u, 0.24f, 0.16f, DarkOak, lod);
        }
        if (lod == 0)
        {
            Shipwright.Wale(m, hull, u, _ => 0.74f, 0.20f, 0.09f, DarkOak);
            Shipwright.Coaming(m, hull.AtHeight(ua, deck(ua)).Z, hull.AtHeight(uf, deck(uf)).Z,
                               hatch.Half, 1.13f, 0.24f, DarkOak);
            Cargo(m, ref rng, hatch, lod);
        }
        Rudder(m, hull, 3.0f, 1.05f, 3.25f, 2.3f, lod, DarkOak);

        // ---- castles ----
        uint band = Tint.Mix(wood, c.Strong, 0.75f);
        Vector3[] aft = Shipwright.Outline([new(2.05f, 4.35f, -11.35f), new(2.95f, 4.35f, -5.6f)]);
        Vector3[] fore = Shipwright.Outline([new(2.15f, 4.75f, 7.3f), new(0.85f, 4.75f, 11.9f)]);
        foreach (Vector3[] lower in (Vector3[][])[aft, fore])
        {
            Vector3[] upper = [.. lower.Select(p => p + new Vector3(p.X * 0.03f, 1.15f, 0))];
            Shipwright.Castle(m, lower, upper, 0.98f, wood, band, Boards, lod, underside: true);
            if (lod < 2)
                Shipwright.Merlons(m, upper, lod == 0 ? 0.95f : 2.6f, 0.46f,
                                   lod == 0 ? wood : Tint.Mix(wood, band, 0.3f));
            if (lod == 0)
            {
                Shipwright.Pavises(m, Low(lower[0]), Low(lower[1]), lower == aft ? 6 : 4, 0.74f, c.Field, c.Charge);
                Shipwright.Pavises(m, Low(lower[2]), Low(lower[3]), lower == aft ? 6 : 4, 0.74f, c.Field, c.Charge);
                static Vector3 Low(Vector3 p) => p + new Vector3(p.X * 0.02f, 0.68f, 0);
            }
        }
        if (lod < 2)
        {
            m.With(KitMaterial.Timber, DarkOak);
            ReadOnlySpan<float> aftPosts = lod == 0 ? [-10.4f, -8.4f, -6.0f] : [-10.2f, -6.1f];
            ReadOnlySpan<float> forePosts = lod == 0 ? [7.7f, 9.3f] : [7.8f];
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                foreach (float z in aftPosts)
                    Post(z, float.Lerp(2.0f, 2.8f, (z + 11.35f) / 5.75f), 4.36f);
                foreach (float z in forePosts)
                    Post(z, float.Lerp(2.05f, 0.95f, (z - 7.3f) / 4.6f), 4.76f);
                void Post(float z, float x, float top)
                {
                    float at = Math.Clamp(hull.Station(z, 2.6f), -1, 1);
                    m.Beam(new(s * MathF.Min(x, hull.At(at, 1).X), hull.Sheer(at) - 0.1f, z),
                           new(s * x, top, z), 0.20f, 0.20f, Vector3.UnitZ, false, false);
                }
            }
        }

        // ---- mast and sail ----
        const float top = 20.2f;
        Rigger.Mast(m, new Vector3(0, lod == 0 ? 0.9f : 0.6f, mastZ), top, 0.34f, lod);
        bool furled = style.Sails == SailState.Furled;
        float yardY = furled ? 13.6f : 15.9f;
        var mast = new Vector3(0, top - 1.2f, mastZ);
        Rigger.Square(m, new Rigger.SquareSail(new(0, yardY, mastZ + 0.45f), 5.9f, 6.2f, 10.4f, 2.5f),
                      c, furled, style.Brace, mast,
                      new(2.9f, 2.5f, -3.2f), new(2.4f, 5.5f, -7.0f), lod);
        Vector3 Chain(float z) => hull.AtHeight(hull.Station(z, 2.1f), hull.Sheer(hull.Station(z, 2.1f)) - 0.05f)
            + new Vector3(0.08f, 0, 0);
        if (lod < 2)
        {
            Rigger.Shrouds(m, mast, [Chain(-0.9f), Chain(-0.1f), Chain(0.7f), Chain(1.5f)], true, lod);
            Rigger.Stay(m, mast, new(0, 4.6f, hull.Bow(4.4f) - 0.1f), lod);
            Rigger.Stay(m, mast, new(0, 5.5f, -11.2f), lod);
        }
        if (lod == 0)
        {
            // The top, a barrel for a lookout.
            m.Material = KitMaterial.Planks;
            m.Tub(new(0, top - 1.15f, mastZ), 0.40f, 0.72f, 0.95f, 0.06f, 8, wood);
            Vector3 cat = hull.At(0.72f, 0.92f);
            Anchor(m, cat + new Vector3(0.20f, 0, 0), 1.5f);
        }
        Rigger.Pennant(m, new(0, top + 0.1f, mastZ), 4.4f, 0.75f, c, lod);
        m.Anchor("seat", new(0.4f, 4.5f, -8.4f), Vector3.UnitZ);

        if (!style.Crew || lod > 1) return;
        float d = 4.53f;
        Crewman(m, PersonType.Sailor, seed + 1, c, new(-0.32f, 1.38f, -8.1f), 0.35f, Posture.Steer, lod);
        Crewman(m, PersonType.Merchant, seed + 2, c, new(0.9f, d, -7.0f), 0.3f, Posture.Stand, lod);
        Crewman(m, PersonType.Sailor, seed + 3, c, new(2.1f, 1.13f, 1.6f), 1.2f, Posture.Stand, lod);
        if (lod > 0) return;
        Crewman(m, PersonType.Guard, seed + 4, c, new(-0.6f, 4.93f, 9.6f), -0.3f, Posture.Stand, lod);
        Crewman(m, PersonType.Sailor, seed + 5, c, new(-1.9f, 1.14f, 2.6f), -2.0f, Posture.Stand, lod);
    }

    private static void Cargo(MoverMesh m, ref MoverRng rng, Shipwright.Hatch hold, int lod)
    {
        float length = hold.Fore - hold.Aft;
        int rows = Math.Max(1, (int)(length / 0.78f));
        for (int i = 0; i < rows; i++)
        {
            float z = hold.Aft + (i + 0.5f) * length / rows;
            for (int k = -1; k <= 1; k++)
            {
                float x = k * hold.Half * 0.62f;
                if (rng.Chance(0.72f))
                    m.Barrel(new(x, hold.Floor, z), 0.31f, 0.80f, 1,
                             Tint.Scale(Tint.Rgb(0.9f, 0.76f, 0.6f), rng.Range(0.75f, 1)));
                else
                    m.Sack(new(x, hold.Floor, z), 0.72f, 0.5f, 0.5f, rng.Range(-0.4f, 0.4f),
                           1, Tint.Rgb(0.82f, 0.74f, 0.58f));
            }
        }
    }

    // ---- the carrack ----

    private static readonly HullForm CarrackHull = new()
    {
        HalfBeam = 4.9f,
        KeelLine = _ => -3.4f,
        SheerLine = u => 3.1f + (u > 0 ? 2.1f : 1.9f) * Eased(u, 2.4f),
        Stern = y => -13.2f - 1.9f * MathF.Pow(Math.Clamp((y + 3.4f) / 8.4f, 0, 1), 0.8f),
        Bow = y => 8.2f + 7.2f * MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(1 - Math.Clamp((y + 3.4f) / 9.6f, 0, 1), 2.4f))),
        // Widest at the water and drawn in above it: the tumblehome that keeps high castles from capsizing her.
        Section = [new(0, 0), new(0.02f, 0.06f), new(0.08f, 0.36f), new(0.18f, 0.64f),
                   new(0.32f, 0.86f), new(0.48f, 0.98f), new(0.60f, 1), new(0.80f, 0.95f), new(1, 0.86f)],
        Plan = (u, h) =>
        {
            float fine = MathF.Pow(MathF.Max(0, 1 - Eased(u, float.Lerp(1.9f, 3.4f, h))), float.Lerp(1.1f, 0.62f, h));
            if (u >= 0) return fine;
            // Above the waterline the stern ends in a flat transom, below it the run closes on the sternpost.
            float transom = 0.70f * Math.Clamp((h - 0.42f) / 0.30f, 0, 1);
            return MathF.Max(fine, transom);
        }
    };

    private static void Carrack(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod)
    {
        HullForm hull = CarrackHull;
        RealmColours c = style.Colours;
        uint wood = Oak(ref rng);
        Func<float, float> deck = u => 1.95f + 0.6f * u * u;
        const float hatchAft = -2.6f, hatchFore = 1.6f;
        float ua = hull.Station(hatchAft, 1.96f), uf = hull.Station(hatchFore, 1.96f);
        const float cut = -0.34f, step = -0.68f, beak = 0.60f;
        float[] u = lod == 0 ? HullForm.Stations(7, ua, uf, cut, step, beak)
            : lod == 1 ? [-1, step, cut, 0.15f, beak, 0.88f, 1] : [-1, step, cut, beak, 0.88f, 1];
        float[] rows = lod == 0 ? [0, 0.02f, 0.08f, 0.18f, 0.32f, 0.48f, 0.60f, 0.74f, 0.88f, 1]
            : lod == 1 ? [0, 0.08f, 0.32f, 0.6f, 1] : [0, 0.32f, 1];
        hull = hull.Cut(u, rows);

        uint painted = Tint.Mix(wood, c.Strong, 0.6f);
        Shipwright.Planking(m, hull, u, rows, wood, Pitch, clinker: false, ref rng, lod < 2 ? painted : null);
        if (lod < 2)
            Shipwright.Backbone(m, hull, u, rows, lod == 0 ? 0.05f : 0.15f, 0.20f, 0.20f, 0.1f, 0.25f, DarkOak);
        if (lod == 2)
            Shipwright.Deck(m, hull, u, hull.Sheer, 0, Tint.Scale(Boards, 0.8f));
        else
        {
            Shipwright.Inside(m, hull, u, deck, 0.18f, wood);
            Shipwright.Deck(m, hull, u, deck, 0.18f, Boards,
                            lod == 0 ? new Shipwright.Hatch(ua, uf, 1.3f, 0.5f) : null);
            Shipwright.Rail(m, hull, [.. u.Where(x => x >= cut - 0.001f && x <= beak + 0.001f)],
                            0.28f, 0.18f, DarkOak, lod);
        }
        if (lod == 0)
        {
            Shipwright.Wale(m, hull, u, _ => 0.66f, 0.26f, 0.12f, DarkOak);
            Shipwright.Wale(m, hull, u, _ => 0.86f, 0.20f, 0.10f, DarkOak);
            Shipwright.Coaming(m, hull.AtHeight(ua, deck(ua)).Z, hull.AtHeight(uf, deck(uf)).Z,
                               1.3f, 1.97f, 0.28f, DarkOak);
            Cargo(m, ref rng, new(hatchAft, hatchFore, 1.3f, 1.0f), lod);
        }
        Rudder(m, hull, 3.6f, 1.5f, 4.0f, 1.2f, lod, DarkOak);

        // ---- the castles, which carry on the line of the hull ----
        Vector3[] Works(float from, float to, Func<float, Vector3> at) =>
            Shipwright.Outline([.. u.Where(x => x >= from - 0.001f && x <= to + 0.001f).Select(at)]);
        Vector3 HalfDeck(float x) { Vector3 p = hull.At(x, 1); return new(p.X * 0.95f,
            6.55f + 0.5f * Eased(x, 2), p.Z - 0.5f * Eased(x, 4)); }
        Vector3 Poop(float x) { Vector3 p = HalfDeck(x); return new(p.X * 0.93f, p.Y + 2.05f, p.Z - 0.35f); }
        Vector3 Forecastle(float x)
        {
            Vector3 p = hull.At(x, 1);
            float out_ = (x - beak) / (1 - beak);
            return new(p.X * 1.02f + 0.25f * MathF.Min(1, p.X), 7.7f + 0.35f * out_, p.Z + 2.7f * out_ * out_);
        }
        uint band = Tint.Mix(wood, c.Strong, 0.72f), gilt = Tint.Mix(wood, c.Pale, 0.55f);
        Vector3[] sheerAft = Works(-1, cut, x => hull.At(x, 1)), half = Works(-1, cut, HalfDeck);
        Vector3[] halfAft = Works(-1, step, HalfDeck), poop = Works(-1, step, Poop);
        Vector3[] sheerFore = Works(beak, 1, x => hull.At(x, 1)), fore = Works(beak, 1, Forecastle);
        Shipwright.Castle(m, sheerAft, half, 0.95f, wood, band, Boards, lod, false);
        Shipwright.Castle(m, [.. halfAft.Select(p => p - new Vector3(0, lod == 2 ? 0 : 0.96f, 0))],
                          poop, 0.90f, wood, gilt, Boards, lod, false);
        Shipwright.Castle(m, sheerFore, fore, 0.95f, wood, band, Boards, lod, false);
        if (lod < 2)
        {
            // Bulkheads close the castles off below the rail, each with a dark doorway.
            foreach ((float at, float face) in (ReadOnlySpan<(float, float)>)[(cut, 1f), (beak, -1f)])
            {
                Vector3 p = hull.At(at, 1, 0.05f), q = hull.AtHeight(at, deck(at), 0.05f);
                Vector3 z = new(0, 0, face * 0.02f);
                m.With(KitMaterial.Planks, Tint.Scale(wood, 0.8f));
                Vector3 a = q + z, b = p + z, a2 = a with { X = -a.X }, b2 = b with { X = -b.X };
                if (face > 0) m.Quad(a2, a, b, b2); else m.Quad(a, a2, b2, b);
                if (lod > 0) continue;
                m.With(KitMaterial.Planks, Tint.Grey(0.12f));
                m.Box(new(1.5f, a.Y, a.Z - 0.05f), new(2.4f, a.Y + 1.7f, a.Z + 0.05f), MoverMesh.Sides.Bottom);
                m.Box(new(-2.4f, a.Y, a.Z - 0.05f), new(-1.5f, a.Y + 1.7f, a.Z + 0.05f), MoverMesh.Sides.Bottom);
            }
        }
        if (lod == 0)
        {
            Arcade(m, sheerAft, half, 3, 0.95f);
            Arcade(m, sheerFore, fore, 3, 0.95f);
            foreach (Vector3[] wall in (Vector3[][])[half, fore])
            {
                int port = wall.Length / 2;
                for (int i = 0; i < wall.Length; i++)
                {
                    int j = (i + 1) % wall.Length;
                    float run = Vector3.Distance(wall[i], wall[j]);
                    if (MathF.Abs(wall[i].Z - wall[j].Z) < 0.3f || wall == half && wall[i].Z < -12 && wall[j].Z < -12)
                        continue;
                    Vector3 drop = new(0, -0.44f, 0), lean = wall[i]
                        + wall[j] - (wall == half ? sheerAft : sheerFore)[i] - (wall == half ? sheerAft : sheerFore)[j];
                    Shipwright.Pavises(m, wall[i] + drop, wall[j] + drop,
                                       Math.Max(1, (int)(run / 0.95f)), 0.78f, c.Field, c.Charge, lean);
                }
            }
        }

        // ---- three masts and a bowsprit ----
        bool furled = style.Sails == SailState.Furled;
        const float mainZ = 0.0f + 2.6f, foreZ = 11.4f, mizzenZ = -9.6f;
        float main = 28.2f, fmast = 21.5f, mizzen = 19.0f;
        Rigger.Mast(m, new(0, 1.7f, mainZ), main, 0.46f, lod);
        Rigger.Mast(m, new(0, 6.4f, foreZ), fmast, 0.32f, lod);
        Rigger.Mast(m, new(0, 6.0f, mizzenZ), mizzen, 0.27f, lod);
        m.With(KitMaterial.Timber, Tint.Rgb(0.92f, 0.82f, 0.68f));
        Vector3 spritFoot = new(0, 6.6f, 13.2f), sprit = new(0, 11.2f, 23.2f);
        m.Pole(spritFoot, sprit, lod == 2 ? 0.30f : 0.26f, lod == 2 ? 0.2f : 0.12f,
               lod == 0 ? 7 : lod == 1 ? 4 : 3, lod < 2);

        Vector3 mainTop = new(0, 21.4f, mainZ), foreTop = new(0, fmast - 1.0f, foreZ),
        mizzenTop = new(0, mizzen - 0.8f, mizzenZ);
        Rigger.Square(m, new(new(0, furled ? 17.2f : 19.2f, mainZ + 0.60f), 7.0f, 7.5f, 11.6f, 3.1f),
                      c, furled, style.Brace, mainTop, new(4.4f, 3.6f, -3.6f), new(3.2f, 7.6f, -7.5f), lod);
        Rigger.Square(m, new(new(0, furled ? 16.6f : 17.6f, foreZ + 0.45f), 4.7f, 5.1f, 7.6f, 2.0f),
                      c, furled, style.Brace, foreTop, new(4.6f, 3.6f, 5.2f), new(1.2f, 13.5f, mainZ + 0.4f), lod);
        if (lod < 2)
            Rigger.Square(m, new(new(0, furled ? 25.6f : 26.6f, mainZ + 0.35f), 2.9f, 4.3f, 4.3f, 1.0f),
                          c with { Pattern = SailPattern.Plain }, furled, style.Brace, new(0, main - 0.4f, mainZ),
                          new(6.6f, furled ? 17.4f : 19.4f, mainZ + 0.5f), new(0.5f, 14.0f, mizzenZ), lod);
        Rigger.Lateen(m, new(0.35f, 9.6f, mizzenZ + 4.9f), new(0.35f, 18.6f, mizzenZ - 3.4f),
                      new(0.35f, 10.0f, mizzenZ - 4.4f), 0.9f, c, furled, new(0.2f, 9.2f, -15.0f), lod);

        if (lod < 2)
        {
            Vector3 Chain(float z)
            {
                float at = hull.Station(z, 3.2f);
                return hull.At(at, 0.97f) + new Vector3(0.12f, 0, 0);
            }
            Rigger.Shrouds(m, mainTop, [Chain(0.2f), Chain(1.1f), Chain(2.0f), Chain(2.9f), Chain(3.8f)], true, lod);
            Vector3 fr = Forecastle(beak + 0.05f), fr2 = Forecastle(beak + 0.16f);
            Rigger.Shrouds(m, foreTop, [fr, Vector3.Lerp(fr, fr2, 0.5f), fr2], true, lod);
            Vector3 mr = HalfDeck(-0.60f), mr2 = HalfDeck(-0.48f);
            Rigger.Shrouds(m, mizzenTop, [mr, mr2], false, lod);
            Rigger.Stay(m, mainTop, new(0, 8.6f, foreZ - 0.4f), lod);
            Rigger.Stay(m, foreTop, sprit, lod);
            Rigger.Stay(m, mizzenTop, new(0, 7.4f, mainZ - 0.4f), lod);
        }
        if (lod == 0)
        {
            foreach ((float y, float z, float r) in (ReadOnlySpan<(float, float, float)>)[(21.0f, mainZ, 1.15f),
                                                                                          (fmast - 1.3f, foreZ, 0.75f)])
            {
                m.Material = KitMaterial.Planks;
                m.Tub(new(0, y, z), r * 0.55f, r, 0.95f, 0.07f, 8, wood);
            }
            Anchor(m, hull.At(0.80f, 0.95f) + new Vector3(0.24f, 0, 0), 2.0f);
        }
        Rigger.Pennant(m, new(0, main + 0.1f, mainZ), 7.0f, 1.0f, c, lod);
        if (lod < 2)
        {
            Rigger.Pennant(m, new(0, fmast + 0.1f, foreZ), 4.0f, 0.7f, c, lod);
            Rigger.Pennant(m, new(0, mizzen + 0.1f, mizzenZ), 3.6f, 0.65f, c, lod);
        }
        m.Anchor("seat", new(0, 6.0f, -8.0f), Vector3.UnitZ);

        if (!style.Crew || lod > 1) return;
        float quarter = HalfDeck(-0.5f).Y - 0.95f, high = Poop(-0.85f).Y - 0.90f, bow = Forecastle(0.75f).Y - 0.95f;
        Crewman(m, PersonType.Merchant, seed + 1, c, new(1.0f, high + 0.03f, -13.0f), 0.2f, Posture.Stand, lod);
        Crewman(m, PersonType.Sailor, seed + 2, c, new(-0.7f, quarter + 0.02f, -6.6f), 0.1f, Posture.Steer, lod);
        Crewman(m, PersonType.Sailor, seed + 3, c, new(3.0f, 1.98f, 3.4f), 1.3f, Posture.Stand, lod);
        if (lod > 0) return;
        Crewman(m, PersonType.Guard, seed + 4, c, new(-1.2f, bow + 0.05f, 12.8f), 0.2f, Posture.Stand, lod);
        Crewman(m, PersonType.Sailor, seed + 5, c, new(-3.0f, 1.98f, 0.6f), -1.1f, Posture.Stand, lod);
        Crewman(m, PersonType.Sailor, seed + 6, c, new(1.9f, quarter + 0.02f, -5.8f), 0.9f, Posture.Stand, lod);
    }

    /// <summary>A row of dark openings under the wall of a castle, one between each pair of frames.</summary>
    private static void Arcade(MoverMesh m, Vector3[] lower, Vector3[] upper, int perEdge, float parapet)
    {
        for (int i = 0; i < lower.Length; i++)
        {
            int j = (i + 1) % lower.Length;
            Vector3 mi = Vector3.Lerp(lower[i], upper[i], 1 - parapet / (upper[i].Y - lower[i].Y)),
            mj = Vector3.Lerp(lower[j], upper[j], 1 - parapet / (upper[j].Y - lower[j].Y));
            Vector3 along = lower[j] - lower[i];
            float run = along.Length();
            if (run < 1.2f || mi.Y - lower[i].Y < 0.9f) continue;
            Vector3 outward = Vector3.Normalize(Vector3.Cross(mi - lower[i], along));
            int count = Math.Max(1, (int)(run / 1.35f));
            m.With(KitMaterial.Planks, Tint.Grey(0.13f));
            for (int k = 0; k < count; k++)
            {
                Vector3 P(float t, float h) => Vector3.Lerp(Vector3.Lerp(lower[i], mi, h),
                                                            Vector3.Lerp(lower[j], mj, h),
                                                            (k + t) / count) + outward * 0.035f;
                m.Flat([P(0.72f, 0.42f), P(0.28f, 0.42f), P(0.28f, 0.72f), P(0.5f, 0.88f), P(0.72f, 0.72f)]);
            }
        }
    }

    // ---- the longship ----

    private static readonly HullForm LongshipHull = new()
    {
        HalfBeam = 2.2f,
        KeelLine = _ => -0.72f,
        SheerLine = u => 0.98f + 2.2f * Eased(u, 4.2f),
        Stern = y => -LongshipStem(y),
        Bow = LongshipStem,
        Section = [new(0, 0), new(0.04f, 0.10f), new(0.14f, 0.42f), new(0.28f, 0.70f),
                   new(0.44f, 0.86f), new(0.62f, 0.95f), new(0.80f, 0.99f), new(1, 1)],
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - Eased(u, float.Lerp(1.7f, 2.3f, h))), float.Lerp(1.15f, 0.92f, h))
    };

    /// <summary>A quarter of an ellipse: the stem leaves the keel level and ends upright.</summary>
    private static float LongshipStem(float y) => 7.4f
        + 4.1f * MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(Math.Clamp((3.6f - y) / 4.32f, 0, 1), 2)));

    private static void Longship(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod, float stroke)
    {
        HullForm hull = LongshipHull;
        RealmColours c = style.Colours;
        uint wood = Oak(ref rng);
        float[] u = lod == 0 ? HullForm.Stations(8) : lod == 1 ? HullForm.Stations(4) : [-1, -0.72f, 0, 0.72f, 1];
        float[] rows = lod == 0 ? [0, 0.04f, 0.14f, 0.28f, 0.44f, 0.62f, 0.80f, 1]
            : lod == 1 ? [0, 0.14f, 0.44f, 1] : [0, 0.28f, 1];
        hull = hull.Cut(u, rows);
        const float floor = 0.18f;
        Shipwright.Planking(m, hull, u, rows, wood, Pitch, clinker: true, ref rng);
        if (lod < 2)
            Shipwright.Backbone(m, hull, u, rows, lod == 0 ? 0.03f : 0.08f, 0.09f, 0.12f, 0.45f, 0.45f, DarkOak);
        if (lod == 2)
            Shipwright.Deck(m, hull, u, hull.Sheer, 0, Tint.Scale(Boards, 0.65f));
        else
        {
            Func<float, float> boards = x => floor + 1.6f * Eased(x, 5);
            Shipwright.Inside(m, hull, u, boards, 0.05f, wood);
            Shipwright.Deck(m, hull, u, boards, 0.05f, Tint.Scale(Boards, 0.9f));
            Shipwright.Rail(m, hull, u, 0.12f, 0.09f, DarkOak, lod);
        }
        Figurehead(m, c, wood, lod);

        // ---- shields and oars ----
        const int benches = 10;
        const float pitch = 0.98f, first = -4.9f;
        float gunwale = 0;
        if (lod < 2)
        {
            for (int i = 0; i < 14; i++)
            {
                if (lod == 1 && i % 2 == 1) continue;
                float z = -6.1f + i * 0.92f;
                float at = hull.Station(z, 0.95f);
                Vector3 edge = hull.At(at, 0.97f), ahead = hull.At(at + 0.04f, 0.97f);
                gunwale = MathF.Atan2(ahead.X - edge.X, ahead.Z - edge.Z);
                foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                {
                    m.Push(Matrix4x4.CreateRotationZ(-MathF.PI / 2 * s) * Matrix4x4.CreateRotationY(s * gunwale)
                           * Matrix4x4.CreateTranslation(s * (edge.X + 0.07f), edge.Y + 0.08f, z));
                    uint a = i % 2 == 0 ? c.Field : c.Charge, b = i % 2 == 0 ? c.Charge : c.Field;
                    float r = lod == 0 ? 0.47f : 0.60f;
                    m.With(KitMaterial.Planks, Tint.Mix(a, Tint.White, 0.12f));
                    m.Material = KitMaterial.Cloth;
                    m.Lathe(default, [new(r, 0.02f), new(r * 0.32f, 0.10f)], lod == 0 ? 8 : 5, capBottom: true);
                    var boss = new Vector3[lod == 0 ? 8 : 5];
                    for (int k = 0; k < boss.Length; k++)
                        boss[k] = new(r * 0.32f * MathF.Cos(MathF.Tau * k / boss.Length),
                                      0.10f, -r * 0.32f * MathF.Sin(MathF.Tau * k / boss.Length));
                    m.Flat(boss, b);
                    m.Pop();
                }
            }
        }
        if (style.Oars)
            for (int i = 0; i < benches; i++)
            {
                if (lod == 2 && i % 3 != 1) continue;
                float z = first + i * pitch;
                float at = hull.Station(z, 0.8f);
                Vector3 port = hull.At(at, 0.86f);
                // The after oars lead by a hair, as in any crew.
                float phase = stroke + (benches - i) * 0.006f;
                foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                {
                    Vector3 handle = Oar(m, port with { X = port.X * s }, s, 1.25f, 3.6f, phase, lod);
                    if (style.Crew && lod < 2)
                        Rower(m, new(s * (MathF.Abs(port.X) - 1.05f), 0.60f, z - 0.62f),
                              handle, phase, seed * 31 + i * 2 + (s > 0 ? 1 : 0), c, lod);
                }
            }
        else if (lod == 0)
        {
            // Laid along the middle of the ship.
            m.With(KitMaterial.Timber, Tint.Rgb(0.95f, 0.84f, 0.68f));
            for (int i = 0; i < 6; i++)
                m.Pole(new Vector3(-0.55f + i * 0.22f, 0.62f + 0.05f * (i % 2), -4.8f),
                       new(-0.45f + i * 0.18f, 0.66f + 0.05f * (i % 2), 0.0f - 0.3f), 0.035f, 0.035f, 3);
        }
        if (lod == 0)
        {
            m.With(KitMaterial.Planks, DarkOak);
            for (int i = 0; i < benches; i++)
                foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                {
                    float z = first + i * pitch - 0.62f, x = hull.AtHeight(hull.Station(z, 0.8f), 0.8f).X - 1.0f;
                    m.Box(new(s * x - 0.28f, floor - 0.02f, z - 0.17f),
                          new(s * x + 0.28f, 0.60f, z + 0.17f), MoverMesh.Sides.Bottom);
                }
        }

        // ---- steering oar, on the starboard quarter ----
        if (lod < 2)
        {
            Vector3 q = hull.AtHeight(-0.80f, 1.0f);
            var pivot = new Vector3(-q.X - 0.14f, 1.10f, q.Z);
            m.With(KitMaterial.Timber, DarkOak);
            m.Pole(pivot + new Vector3(0.02f, 0.75f, 0.12f), pivot + new Vector3(-0.02f, -1.0f, -0.18f),
                   0.055f, 0.055f, lod == 0 ? 5 : 3);
            m.With(KitMaterial.Planks, DarkOak);
            m.Box(pivot + new Vector3(-0.055f, -1.95f, -0.48f), pivot + new Vector3(0.015f, -0.85f, 0.08f));
            m.Beam(pivot + new Vector3(0, 0.68f, 0.11f), pivot + new Vector3(0.85f, 0.72f, 0.20f),
                   0.05f, 0.05f, Vector3.UnitY);
        }

        // ---- mast ----
        const float mastZ = 0.35f, top = 10.0f;
        bool furled = style.Sails == SailState.Furled;
        Rigger.Mast(m, new(0, 0.1f, mastZ), top, 0.17f, lod);
        var masthead = new Vector3(0, top - 0.35f, mastZ);
        RealmColours sail = c with { Pattern = SailPattern.Stripes };
        Rigger.Square(m, new(new(0, furled ? 4.6f : 9.0f, mastZ + 0.26f), 4.3f, 4.7f, 6.4f, 1.5f),
                      sail, furled, style.Brace, masthead,
                      new(1.85f, 1.1f, -3.4f), new(1.4f, 1.5f, -7.2f), lod);
        if (lod < 2)
        {
            Vector3 Chain(float z) => hull.At(hull.Station(z, 1), 1);
            Rigger.Shrouds(m, masthead, [Chain(-0.9f), Chain(-0.1f)], false, lod);
            Rigger.Stay(m, masthead, new(0, 3.3f, 11.2f), lod);
            Rigger.Stay(m, masthead, new(0, 3.3f, -11.2f), lod);
        }
        Rigger.Pennant(m, new(0, top + 0.05f, mastZ), 1.9f, 0.42f, c, lod);
        m.Anchor("seat", new(-1.2f, 1.0f, -8.0f), Vector3.UnitZ);
        if (!style.Crew || lod > 1) return;
        Crewman(m, PersonType.Sailor, seed + 40, c, new(-0.50f, 0.62f, -8.3f), 0, Posture.Steer, lod);
        Crewman(m, PersonType.Guard, seed + 41, c, new(0.25f, 0.45f, 7.6f), 0, Posture.Stand, lod);
    }

    private static void Figurehead(MoverMesh m, RealmColours c, uint wood, int lod)
    {
        m.With(KitMaterial.Timber, Tint.Mix(wood, c.Strong, 0.35f));
        int sides = lod == 0 ? 6 : lod == 1 ? 4 : 3;
        if (lod == 2)
        {
            m.Pole([new(0, 2.7f, 11.2f), new(0, 4.2f, 11.6f), new(0, 4.0f, 12.3f)], [0.24f, 0.17f, 0.08f], 3, false);
            m.Pole([new(0, 2.7f, -11.2f), new(0, 4.4f, -11.3f)], [0.24f, 0.08f], 3, false);
            return;
        }
        m.Pole([new(0, 3.05f, 11.42f), new(0, 3.65f, 11.50f), new(0, 4.15f, 11.68f), new(0, 4.45f, 11.98f)],
               [0.17f, 0.15f, 0.13f, 0.15f], sides);
        // The head: a brow, a long jaw, an open mouth and a pair of horns.
        m.Pole([new(0, 4.30f, 11.75f), new(0, 4.50f, 12.02f), new(0, 4.40f, 12.36f), new(0, 4.36f, 12.62f)],
               [0.06f, 0.17f, 0.10f, 0.05f], sides);
        if (lod == 0)
        {
            m.Pole([new(0, 4.30f, 11.96f), new(0, 4.16f, 12.26f), new(0, 4.18f, 12.48f)], [0.10f, 0.065f, 0.03f], 5);
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                m.Pole([new(s * 0.09f, 4.56f, 11.95f), new(s * 0.17f, 4.76f, 11.78f), new(s * 0.16f, 4.86f, 11.56f)],
                       [0.045f, 0.03f, 0.008f], 4);
        }
        // The stern post curls over like a tail.
        m.Pole(lod == 0
                   ? [new(0, 3.05f, -11.42f), new(0, 3.75f, -11.52f), new(0, 4.35f, -11.40f),
                      new(0, 4.70f, -11.02f), new(0, 4.62f, -10.62f), new(0, 4.34f, -10.55f)]
                   : [new(0, 3.05f, -11.42f), new(0, 4.35f, -11.40f), new(0, 4.62f, -10.75f)],
               lod == 0 ? [0.17f, 0.14f, 0.12f, 0.10f, 0.08f, 0.04f] : [0.18f, 0.13f, 0.06f], sides);
    }

    /// <summary>
    /// One oar swinging about the point where it passes the side.
    /// </summary>
    /// <param name="inner">Length inside the pivot.</param>
    /// <param name="outer">Length outside it, to the tip of the blade.</param>
    /// <returns>Where the hands go.</returns>
    private static Vector3 Oar(MoverMesh m, Vector3 pivot, float side, float inner, float outer, float stroke, int lod)
    {
        // Rowers sit with their backs to the bow: the blade goes in ahead, near the bow, and is pulled aft.
        float sweep = 0.52f * MathF.Cos(MathF.Tau * stroke);
        float wet = MathF.Sin(MathF.Tau * stroke);
        float depth = -MathF.Asin(Math.Clamp((pivot.Y + (wet > 0 ? 0.16f : 0.02f) * wet
                                              + (wet > 0 ? 0 : 0.34f * wet)) / outer, -0.9f, 0.9f));
        Vector3 way = new(side * MathF.Cos(sweep) * MathF.Cos(depth), MathF.Sin(depth),
                          MathF.Sin(sweep) * MathF.Cos(depth));
        float thick = lod == 0 ? 0.030f : lod == 1 ? 0.045f : 0.08f;
        if (inner < 1) thick *= 0.8f;
        m.Anchor("oar", pivot, new Vector3(side, 0, 0));
        m.With(KitMaterial.Timber, Tint.Rgb(0.95f, 0.84f, 0.68f));
        Vector3 neck = pivot + way * (outer * 0.72f), tip = pivot + way * outer, handle = pivot - way * inner;
        m.Pole(handle, neck, thick, thick, 3, caps: true);
        Vector3 across = Vector3.Normalize(Vector3.Cross(way, new Vector3(0, 0, 1)));
        float wide = (inner < 1 ? 0.065f : 0.10f) * (lod == 0 ? 1 : 1.5f);
        if (lod == 2) return handle;
        if (lod == 1)
        {
            Vector3 half = across * wide;
            m.QuadBothFaces(neck - half, tip - half, tip + half, neck + half, 0.02f);
            return handle;
        }
        // A flat blade, square to the pull, closed all round because it dips under the water.
        m.Beam(neck - way * 0.05f, tip, 0.028f, wide * 2, across);
        return handle;
    }

    /// <summary>One of a crew of twenty: only a back, a head and two arms that follow the oar.</summary>
    private static void Rower(MoverMesh m, Vector3 seat, Vector3 handle,
                              float stroke, int seed, RealmColours colours, int lod)
    {
        People.Look look = People.LookOf(seed % 5 == 0 ? PersonType.Guard : PersonType.Sailor, seed, colours);
        // Facing aft, so leaning forward for the catch is leaning towards the stern.
        float lean = -0.34f * MathF.Cos(MathF.Tau * stroke) + 0.10f;
        Vector3 At(float y) => seat + new Vector3(0, y * MathF.Cos(lean), y * MathF.Sin(lean));
        int sides = lod == 0 ? 5 : 4;
        float spin = lod == 0 ? MathF.PI / 10 : MathF.PI / 4;
        Ring Slice(float y, float rx, float rz, uint t) => Ring.Level(0, 0, 0, rx, rz, t) with { Centre = At(y) };
        m.With(KitMaterial.Cloth);
        if (lod == 0)
        {
            m.Tube([Slice(-0.02f, 0.18f, 0.16f, look.Cloth), Slice(0.42f, 0.20f, 0.13f, look.Cloth),
                    Slice(0.58f, 0.04f, 0.04f, look.Cloth)], sides, false, false, spin: spin);
            m.With(KitMaterial.Plaster);
            uint crown = look.Hat == People.Hat.None ? look.Hair : look.HatTint;
            m.Tube([Slice(0.52f, 0.058f, 0.058f, look.Skin), Slice(0.70f, 0.092f, 0.105f,
                Tint.Mix(look.Skin, crown, 0.4f)), Slice(0.83f, 0.05f, 0.06f, crown)], sides, false, true, spin: spin);
            m.With(KitMaterial.Cloth);
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                Vector3 shoulder = At(0.46f) + new Vector3(s * 0.19f, 0, 0),
                hand = handle + new Vector3(s * 0.10f, 0, 0);
                m.Colour = look.Sleeve;
                m.Pole(shoulder, hand, 0.055f, 0.036f, 3);
            }
        }
        else
        {
            m.Tube([Slice(-0.02f, 0.22f, 0.20f, look.Cloth), Slice(0.50f, 0.22f, 0.14f, look.Cloth)],
                   sides, false, true, spin: spin);
            m.With(KitMaterial.Plaster);
            m.Tube([Slice(0.48f, 0.10f, 0.11f, look.Skin), Slice(0.82f,
                0.10f, 0.11f, look.Hat == People.Hat.None ? look.Hair : look.HatTint)], sides, false, true, spin: spin);
        }
    }

    // ---- small boats ----

    private static readonly HullForm FishingHull = new()
    {
        HalfBeam = 1.40f,
        KeelLine = u => -0.58f + 0.10f * MathF.Max(0, u),
        SheerLine = u => 0.74f + (u > 0 ? 0.70f : 0.42f) * Eased(u, 2),
        Stern = y => -3.45f - 0.62f * MathF.Pow(Math.Clamp((y + 0.58f) / 1.75f, 0, 1), 0.7f),
        Bow = y => 2.9f + 1.35f * MathF.Pow(Math.Clamp((y + 0.58f) / 2.0f, 0, 1), 0.62f),
        Section = [new(0, 0), new(0.04f, 0.10f), new(0.14f, 0.46f), new(0.30f, 0.74f),
                   new(0.50f, 0.90f), new(0.74f, 0.98f), new(1, 1)],
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - Eased(u, float.Lerp(1.9f, 2.7f, h))), float.Lerp(1.05f, 0.75f, h))
    };

    /// <summary>An open boat's hull, inside and out.</summary>
    private static void OpenBoat(MoverMesh m, HullForm hull, float[] u, float[] rows, Func<float,
                                 float> floor, uint wood, float thickness, int lod, ref MoverRng rng, uint? top = null)
    {
        Shipwright.Planking(m, hull, u, rows, wood, Pitch, clinker: true, ref rng, top);
        if (lod == 2)
        {
            Shipwright.Deck(m, hull, u, hull.Sheer, 0, Tint.Scale(Boards, 0.55f));
            return;
        }
        Shipwright.Inside(m, hull, u, floor, thickness, wood);
        Shipwright.Deck(m, hull, u, floor, thickness, Tint.Scale(Boards, 0.85f));
        Shipwright.Rail(m, hull, u, thickness * 2.2f, thickness * 1.6f, DarkOak, lod);
    }

    private static void Thwart(MoverMesh m, HullForm hull, float z, float y, float depth, uint tint)
    {
        // As wide as the hull is at its tightest corner, or that corner comes out through the planking.
        float Half(float at) => hull.AtHeight(hull.Station(at, y), y - 0.045f, 0.02f).X;
        float x = MathF.Min(Half(z - depth / 2), Half(z + depth / 2));
        m.With(KitMaterial.Planks, tint);
        m.Box(new(-x, y - 0.045f, z - depth / 2), new(x, y, z + depth / 2),
              MoverMesh.Sides.Left | MoverMesh.Sides.Right);
    }

    private static void FishingBoat(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod)
    {
        HullForm hull = FishingHull;
        uint wood = Oak(ref rng);
        ReadOnlySpan<uint> paints = [Tint.Rgb(0.36f, 0.50f, 0.58f), Tint.Rgb(0.62f, 0.26f, 0.18f),
                                     Tint.Rgb(0.36f, 0.48f, 0.34f), wood];
        float[] u = lod == 0 ? HullForm.Stations(6) : lod == 1 ? HullForm.Stations(3) : [-1, -0.6f, 0.2f, 0.75f, 1];
        float[] rows = lod == 0 ? [0, 0.04f, 0.14f, 0.30f, 0.50f, 0.74f, 1]
            : lod == 1 ? [0, 0.14f, 0.50f, 1] : [0, 0.30f, 1];
        hull = hull.Cut(u, rows);
        Func<float, float> floor = x => 0.10f + 0.45f * Eased(x, 4);
        OpenBoat(m, hull, u, rows, floor, wood, 0.05f, lod, ref rng, rng.Pick(paints));
        if (lod < 2)
            Shipwright.Backbone(m, hull, u, rows, lod == 0 ? 0.02f : 0.05f, 0.055f, 0.07f, 0.10f, 0.20f, DarkOak);
        Rudder(m, hull, 1.10f, 0.48f, 1.16f, 0.95f, Math.Max(lod, 0), DarkOak);

        const float mastZ = 0.85f, top = 5.9f;
        bool furled = style.Sails == SailState.Furled;
        Rigger.Mast(m, new(0, 0.05f, mastZ), top, 0.085f, lod);
        // Tanned with oak bark against rot; only the odd owner had paint to spare for a stripe.
        uint tan = rng.Pick<uint>([Tint.Rgb(0.60f, 0.34f, 0.20f), Tint.Rgb(0.80f, 0.68f, 0.48f),
                                   Tint.Rgb(0.88f, 0.82f, 0.68f)]);
        var sail = new RealmColours(tan, rng.Chance(0.3f) ? style.Colours.Strong : Tint.Scale(tan, 0.84f),
                                    rng.Chance(0.6f) ? SailPattern.Plain : SailPattern.Stripes);
        var masthead = new Vector3(0, top - 0.15f, mastZ);
        Rigger.Square(m, new(new(0, furled ? 3.6f : 5.35f, mastZ + 0.13f), 1.75f, 1.95f, 3.75f, 0.85f),
                      sail, furled, style.Brace + 0.12f, masthead,
                      new(1.15f, 0.85f, -1.4f), new(0.9f, 0.95f, -2.6f), lod);
        if (lod < 2)
        {
            Rigger.Shrouds(m, masthead, [hull.At(hull.Station(0.1f, 0.8f), 1)], false, lod);
            Rigger.Stay(m, masthead, new(0, hull.Sheer(1) + 0.15f, hull.Bow(hull.Sheer(1))), lod);
        }
        m.Anchor("seat", new(0, 0.42f, -2.5f), Vector3.UnitZ);
        if (lod == 2) return;

        Thwart(m, hull, -2.45f, 0.42f, 0.34f, DarkOak);
        Thwart(m, hull, -0.75f, 0.42f, 0.28f, DarkOak);
        Thwart(m, hull, mastZ, 0.45f, 0.30f, DarkOak);
        if (lod == 0)
        {
            // Nets in a heap, floats, and a creel or two of what was caught in them.
            m.With(KitMaterial.Rope, Tint.Rgb(0.62f, 0.56f, 0.44f));
            m.Lathe(new(0.18f, 0.10f, 1.75f), [new(0.62f, 0), new(0.56f, 0.22f), new(0.34f, 0.40f), new(0.12f, 0.46f)],
                    8, capTop: true,
                    tint: i => i % 2 == 0 ? Tint.Rgb(0.42f, 0.36f, 0.27f) : Tint.Rgb(0.70f, 0.62f, 0.48f));
            m.With(KitMaterial.Straw, Tint.Rgb(0.84f, 0.70f, 0.52f));
            foreach (Vector3 at in (ReadOnlySpan<Vector3>)[new(-0.55f, 0.10f, 0.05f), new(0.58f, 0.10f, -0.15f)])
            {
                m.With(KitMaterial.Straw, Tint.Rgb(0.84f, 0.70f, 0.52f));
                m.Lathe(at, [new(0.20f, 0), new(0.27f, 0.34f)], 7);
                m.With(KitMaterial.Iron, Tint.White);
                m.Lathe(at, [new(0.27f, 0.34f), new(0.08f, 0.40f)], 7, capTop: true);
            }
        }
        if (!style.Crew) return;
        Crewman(m, PersonType.Sailor, seed + 1, style.Colours, new(0.12f, 0.42f, -2.42f), 0, Posture.Sit, lod);
        Crewman(m, PersonType.Sailor, seed + 2, style.Colours, new(-0.42f, 0.10f, 1.55f), -1.2f, Posture.Stand, lod);
    }

    private static readonly HullForm RowingHull = new()
    {
        HalfBeam = 0.78f,
        KeelLine = u => -0.24f + 0.05f * Eased(u, 3),
        SheerLine = u => 0.44f + (u > 0 ? 0.30f : 0.14f) * Eased(u, 2.2f),
        Stern = y => -2.02f - 0.24f * Math.Clamp((y + 0.24f) / 0.8f, 0, 1),
        Bow = y => 1.75f + 0.68f * MathF.Pow(Math.Clamp((y + 0.24f) / 1.0f, 0, 1), 0.6f),
        Section = [new(0, 0), new(0.05f, 0.22f), new(0.16f, 0.60f), new(0.36f, 0.82f), new(0.64f, 0.94f), new(1, 1)],
        Plan = (u, h) => u >= 0
            ? MathF.Pow(MathF.Max(0, 1 - Eased(u, float.Lerp(1.8f, 2.6f, h))), float.Lerp(1.0f, 0.78f, h))
            : 1 - Eased(u, 2.4f) * (1 - 0.66f * Math.Clamp((h - 0.10f) / 0.40f, 0, 1))
    };

    private static void RowingBoat(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod, float stroke)
    {
        HullForm hull = RowingHull;
        uint wood = Oak(ref rng);
        float[] u = lod == 0 ? HullForm.Stations(5) : lod == 1 ? HullForm.Stations(2) : [-1, 0, 0.7f, 1];
        float[] rows = lod == 0 ? [0, 0.05f, 0.16f, 0.36f, 0.64f, 1] : lod == 1 ? [0, 0.16f, 0.5f, 1] : [0, 0.16f, 1];
        hull = hull.Cut(u, rows);
        OpenBoat(m, hull, u, rows, x => 0.08f + 0.22f * Eased(x, 4), wood,
                 0.035f, lod, ref rng, rng.Chance(0.4f) ? Tint.Mix(wood, style.Colours.Strong, 0.6f) : null);
        if (lod == 0) Shipwright.Backbone(m, hull, u, rows, 0.015f, 0.035f, 0.05f, 0.02f, 0.06f, DarkOak);
        m.Anchor("tow", new(0, hull.Sheer(1), hull.Bow(hull.Sheer(1))), Vector3.UnitZ);
        const float seatZ = 0.32f, seatY = 0.31f;
        if (lod < 2)
        {
            Thwart(m, hull, seatZ, seatY, 0.22f, DarkOak);
            Thwart(m, hull, -1.55f, seatY, 0.34f, DarkOak);
            if (lod == 0) Thwart(m, hull, 1.35f, seatY + 0.06f, 0.20f, DarkOak);
        }
        Vector3 left = default, right = default;
        if (style.Oars)
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                Vector3 pivot = hull.At(hull.Station(seatZ - 0.48f, 0.45f), 1) + new Vector3(0.03f, 0.07f, 0);
                Vector3 handle = Oar(m, pivot with { X = pivot.X * s }, s, 0.66f, 1.75f, stroke, lod);
                // The rower faces aft, so what is port for the boat is on the right hand.
                Vector3 local = new(-handle.X, handle.Y - seatY, seatZ - handle.Z);
                if (s > 0) right = local; else left = local;
            }
        m.Anchor("seat", new(0, seatY, -1.52f), Vector3.UnitZ);
        if (!style.Crew || lod > 1) return;
        m.Push(new Vector3(0, seatY, seatZ), MathF.PI);
        // The stroke has to come out of the same number the oar was given, or the hands would leave it.
        People.Draw(m, People.LookOf(PersonType.Sailor, seed + 1, style.Colours),
                    style.Oars ? Posture.Row : Posture.Sit, stroke, lod, style.Oars ? (left, right) : null);
        m.Pop();
        PersonType fare = rng.Pick<PersonType>([PersonType.PeasantWoman, PersonType.Merchant, PersonType.Monk]);
        Crewman(m, fare, seed + 2, style.Colours, new(0, seatY, -1.52f), 0, Posture.Sit, lod - 1);
    }

    // ---- inland craft ----

    private static readonly HullForm BargeHull = new()
    {
        HalfBeam = 2.15f,
        // Flat-bottomed, and the bottom sweeps up at both ends so that she can put her nose on a bank.
        KeelLine = u => -0.55f + 0.95f * MathF.Pow(MathF.Max(0, (MathF.Abs(u) - 0.55f) / 0.45f), 1.6f),
        SheerLine = u => 0.86f + 0.42f * Eased(u, 3),
        Stern = y => -8.0f - 0.95f * Math.Clamp((y + 0.55f) / 1.9f, 0, 1),
        Bow = y => 8.0f + 0.95f * Math.Clamp((y + 0.55f) / 1.9f, 0, 1),
        Section = [new(0, 0), new(0.02f, 0.84f), new(0.18f, 0.93f), new(0.55f, 0.985f), new(1, 1)],
        Plan = (u, _) => 1 - 0.40f * Eased(u, 3.2f)
    };

    private static void RiverBarge(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod)
    {
        HullForm hull = BargeHull;
        RealmColours c = style.Colours;
        uint wood = Oak(ref rng);
        Func<float, float> deck = x => 0.52f + 0.36f * Eased(x, 3);
        float ua = hull.Station(-3.6f, 0.53f), uf = hull.Station(3.4f, 0.53f);
        float[] u = lod == 0 ? HullForm.Stations(6, ua, uf) : lod == 1
            ? HullForm.Stations(3, ua, uf) : [-1, -0.6f, 0.6f, 1];
        float[] rows = lod == 0 ? [0, 0.02f, 0.18f, 0.40f, 0.70f, 1] : lod == 1 ? [0, 0.02f, 0.55f, 1] : [0, 0.02f, 1];
        hull = hull.Cut(u, rows);
        Shipwright.Planking(m, hull, u, rows, wood, Pitch, clinker: true, ref rng, Tint.Mix(wood, c.Strong, 0.45f));
        if (lod == 2)
            Shipwright.Deck(m, hull, u, hull.Sheer, 0, Tint.Scale(Boards, 0.65f));
        else
        {
            Shipwright.Inside(m, hull, u, deck, 0.09f, wood);
            Shipwright.Deck(m, hull, u, deck, 0.09f, Boards, new Shipwright.Hatch(ua, uf, 1.45f, 0.10f));
            Shipwright.Rail(m, hull, u, 0.18f, 0.12f, DarkOak, lod);
        }
        if (lod == 0)
            Shipwright.Coaming(m, hull.AtHeight(ua, deck(ua)).Z, hull.AtHeight(uf, deck(uf)).Z,
                               1.45f, 0.53f, 0.20f, DarkOak);

        // ---- freight ----
        int kind = rng.Int(3);
        if (lod < 2)
            for (int i = 0; i < 7; i++)
            {
                float z = -3.1f + i * 1.0f;
                if (z > 1.7f && z < 2.5f) continue;
                foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                    if (kind == 0 || (kind == 2 && i > 3))
                        m.Barrel(new(s * 0.62f, 0.10f, z), 0.44f, 1.05f, i % 2 == 0 && lod == 0 ? 0 : 1,
                                 Tint.Scale(Tint.Rgb(0.9f, 0.76f, 0.6f), rng.Range(0.8f, 1)));
                    else
                    {
                        m.Sack(new(s * 0.68f, 0.10f, z), 0.96f, 0.80f, 0.55f, rng.Range(-0.2f, 0.2f),
                               1, Tint.Scale(Tint.Rgb(0.88f, 0.80f, 0.64f), rng.Range(0.82f, 1)));
                        if (s > 0)
                            m.Sack(new(rng.Range(-0.2f, 0.2f), 0.52f, z),
                                   0.96f, 0.85f, 0.52f, 1.5f + rng.Range(-0.2f, 0.2f),
                                   1, Tint.Scale(Tint.Rgb(0.88f, 0.80f, 0.64f), rng.Range(0.82f, 1)));
                    }
            }
        else
        {
            m.With(kind == 0 ? KitMaterial.Planks : KitMaterial.Canvas, Tint.Rgb(0.80f, 0.70f, 0.54f));
            m.Box(new(-1.3f, 0.6f, -3.4f), new(1.3f, 1.15f, 3.2f), MoverMesh.Sides.Bottom);
        }

        Tilt(m, -6.7f, -4.0f, 1.45f, 0.60f, 2.45f, rng.Chance(0.5f)
             ? Tint.Mix(c.Strong, Tint.Rgb(0.8f, 0.74f, 0.62f), 0.45f) : Tint.Rgb(0.84f, 0.78f, 0.64f), lod);

        const float mastZ = 2.1f, top = 8.6f;
        bool furled = style.Sails == SailState.Furled;
        Rigger.Mast(m, new(0, 0.1f, mastZ), top, 0.15f, lod);
        var masthead = new Vector3(0, top - 0.3f, mastZ);
        Rigger.Square(m, new(new(0, furled ? 5.6f : 7.7f, mastZ + 0.24f), 2.55f, 2.8f, 5.0f, 1.2f),
                      c, furled, style.Brace, masthead,
                      new(1.95f, 1.0f, -1.0f), new(1.9f, 1.1f, -3.5f), lod);
        if (lod < 2)
        {
            Rigger.Shrouds(m, masthead, [hull.At(hull.Station(1.1f, 0.9f), 1), hull.At(hull.Station(1.9f, 0.9f), 1)],
                           false, lod);
            Rigger.Stay(m, masthead, new(0, 1.3f, 8.6f), lod);
            // A long sweep over the stern steers her even when she only drifts with the stream.
            m.With(KitMaterial.Timber, DarkOak);
            var pivot = new Vector3(0, 1.42f, -8.85f);
            m.Beam(new(0, 1.0f, -8.85f), new(0, 1.40f, -8.85f), 0.12f, 0.12f, Vector3.UnitZ);
            Vector3 way = Vector3.Normalize(new Vector3(0, -0.36f, -1));
            m.Pole(pivot - way * 2.0f, pivot + way * 3.0f, 0.05f, 0.06f, lod == 0 ? 6 : 3);
            m.With(KitMaterial.Planks, DarkOak);
            m.Beam(pivot + way * 2.8f, pivot + way * 4.9f, 0.05f, 0.42f, Vector3.UnitY);
            m.With(KitMaterial.Timber, Tint.Rgb(0.95f, 0.84f, 0.68f));
            if (lod == 0) m.Pole(new Vector3(1.75f, 0.92f, -3.2f), new(1.75f, 0.92f, 3.6f), 0.035f, 0.035f, 4);
        }
        Rigger.Pennant(m, new(0, top + 0.05f, mastZ), 1.6f, 0.36f, c, lod);
        m.Anchor("tow", new(0, 5.2f, mastZ), Vector3.UnitZ);
        m.Anchor("seat", new(0, 0.80f, -7.4f), Vector3.UnitZ);
        if (!style.Crew || lod > 1) return;
        Crewman(m, PersonType.Sailor, seed + 1, c, new(0.35f, 0.76f, -7.45f), MathF.PI, Posture.Steer, lod);
        Crewman(m, PersonType.Sailor, seed + 2, c, new(0.8f, 0.66f, 6.2f), 0.4f, Posture.Stand, lod);
        if (lod == 0) Crewman(m, PersonType.Merchant, seed + 3, c, new(-0.7f, 0.64f, 5.4f), -0.8f, Posture.Stand, lod);
    }

    /// <summary>Canvas over bent hoops, open at both ends.</summary>
    private static void Tilt(MoverMesh m, float z0, float z1, float half, float y0, float y1, uint tint, int lod)
    {
        int bays = lod == 0 ? Math.Max(3, (int)((z1 - z0) / 0.9f)) : lod == 1 ? 2 : 1,
        columns = lod == 0 ? 9 : lod == 1 ? 6 : 4;
        Vector3 At(int r, int c, float k)
        {
            float a = MathF.PI * c / (columns - 1);
            return new Vector3(MathF.Cos(a) * half * k, y0 + MathF.Pow(MathF.Max(0, MathF.Sin(a)),
                0.85f) * (y1 - y0) * k, float.Lerp(z0, z1, r / (float)bays));
        }
        Vector2 Uv(int r, int c) => new(c * half * 0.4f, r * (z1 - z0) / bays);
        m.With(KitMaterial.Canvas, tint);
        // Hoops show as ridges of light and dark rather than as geometry.
        m.Sheet(bays + 1, columns, (r, c) => At(r, columns - 1 - c, 1),
                Uv, (r, _) => Tint.Scale(tint, r % 2 == 0 ? 1 : 0.86f));
        if (lod < 2)
        {
            m.Sheet(bays + 1, columns, (r, c) => At(r, c, 0.965f), Uv, (_, _) => Tint.Scale(tint, 0.40f));
            m.Sheet(2, columns, (k, c) => At(0, c, k == 0 ? 1 : 0.965f), Uv);
            m.Sheet(2, columns, (k, c) => At(bays, columns - 1 - c, k == 0 ? 1 : 0.965f), Uv);
            return;
        }
        m.Colour = Tint.Scale(tint, 0.35f);
        m.Flat([At(0, 0, 0.98f), At(0, 3, 0.98f), At(0, 2, 0.98f), At(0, 1, 0.98f)]);
        m.Flat([At(1, 0, 0.98f), At(1, 1, 0.98f), At(1, 2, 0.98f), At(1, 3, 0.98f)]);
    }

    private static readonly HullForm CanalHull = new()
    {
        HalfBeam = 1.08f,
        KeelLine = _ => -0.50f,
        SheerLine = u => 0.72f + (u > 0 ? 0.40f : 0.24f) * Eased(u, 5),
        Stern = y => -6.55f - 0.35f * Math.Clamp((y + 0.50f) / 1.5f, 0, 1),
        Bow = y => 6.30f + 0.75f * MathF.Pow(Math.Clamp((y + 0.50f) / 1.6f, 0, 1), 0.7f),
        Section = [new(0, 0), new(0.02f, 0.88f), new(0.16f, 0.96f), new(0.55f, 1), new(1, 1)],
        // As wide as the lock lets it be for nearly all its length, then a short round nose.
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - Eased(u, float.Lerp(5.5f, 8f, h))), 0.72f)
    };

    private static void CanalBoat(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod)
    {
        HullForm hull = CanalHull;
        RealmColours c = style.Colours;
        uint wood = Oak(ref rng);
        float[] u = lod == 0 ? [-1, -0.975f, -0.92f, -0.84f, -0.70f, -0.35f, 0, 0.35f, 0.70f, 0.84f, 0.92f, 0.975f, 1]
                  : lod == 1 ? [-1, -0.95f, -0.75f, 0, 0.75f, 0.95f, 1] : [-1, -0.88f, 0.88f, 1];
        float[] rows = lod == 0 ? [0, 0.02f, 0.16f, 0.40f, 0.72f, 1] : lod == 1 ? [0, 0.02f, 0.5f, 1] : [0, 0.02f, 1];
        hull = hull.Cut(u, rows);
        Func<float, float> floor = x => 0.12f + 0.25f * Eased(x, 6);
        Shipwright.Planking(m, hull, u, rows, wood, Pitch, clinker: true, ref rng, Tint.Mix(wood, c.Strong, 0.65f));
        if (lod == 2)
            Shipwright.Deck(m, hull, u, hull.Sheer, 0, Tint.Scale(Boards, 0.6f));
        else
        {
            Shipwright.Inside(m, hull, u, floor, 0.06f, wood);
            Shipwright.Deck(m, hull, u, floor, 0.06f, Tint.Scale(Boards, 0.9f));
            Shipwright.Rail(m, hull, u, 0.13f, 0.10f, DarkOak, lod);
            Shipwright.Backbone(m, hull, u, rows, lod == 0 ? 0.02f : 0.04f, 0.05f, 0.05f, 0.08f, 0.16f, DarkOak);
        }
        Rudder(m, hull, 0.95f, 0.75f, 1.02f, 1.35f, lod, DarkOak);

        uint cloth = rng.Chance(0.5f) ? Tint.Rgb(0.82f, 0.76f, 0.62f)
            : Tint.Mix(c.Pale, Tint.Rgb(0.8f, 0.74f, 0.6f), 0.6f);
        Tilt(m, -3.5f, 3.1f, 1.02f, 0.62f, 1.95f, cloth, lod);
        // Towed from a post well forward but not at the nose, or she would be pulled into the bank.
        const float postZ = 4.1f, postTop = 1.95f;
        m.With(KitMaterial.Timber, DarkOak);
        if (lod < 2)
        {
            m.Beam(new(0, 0.05f, postZ), new(0, postTop, postZ), 0.13f, 0.13f, Vector3.UnitZ);
            if (lod == 0)
                m.Beam(new(-0.22f, postTop - 0.18f, postZ), new(0.22f, postTop - 0.18f, postZ),
                       0.06f, 0.06f, Vector3.UnitY);
            Thwart(m, hull, postZ, 0.55f, 0.24f, DarkOak);
        }
        m.Anchor("tow", new(0, postTop - 0.06f, postZ), Vector3.UnitZ);
        m.Anchor("seat", new(0, 0.55f, -5.2f), Vector3.UnitZ);
        if (lod == 0)
        {
            m.Barrel(new(0.42f, 0.13f, 4.9f), 0.27f, 0.70f, 1, Boards);
            m.Crate(new(-0.35f, 0.13f, 4.95f), new(0.55f, 0.45f, 0.65f), 0.1f, Boards);
            m.Sack(new(0.38f, 0.13f, 5.55f), 0.7f, 0.42f, 0.34f, 0.5f, 1, Tint.Rgb(0.84f, 0.76f, 0.6f));
        }
        if (!style.Crew || lod > 1) return;
        Crewman(m, PersonType.Sailor, seed + 1, c, new(0.22f, 0.20f, -5.35f), 0, Posture.Steer, lod);
        if (lod == 0)
            Crewman(m, PersonType.PeasantMan, seed + 2, c, new(0.15f, 0.55f, postZ - 0.05f), 0, Posture.Sit, lod);
    }

    private static void FerryRaft(MoverMesh m, ref MoverRng rng, int seed, VesselStyle style, int lod)
    {
        const float half = 1.95f, z0 = -3.1f, z1 = 3.1f, deck = 0.34f;
        uint wood = Oak(ref rng);
        if (lod == 2)
        {
            m.With(KitMaterial.Planks, wood);
            m.Box(new(-half, -0.28f, z0), new(half, deck, z1));
        }
        else
        {
            // Tree trunks for buoyancy with planks laid across them.
            int logs = lod == 0 ? 6 : 4;
            float r = lod == 0 ? 0.30f : 0.40f;
            for (int i = 0; i < logs; i++)
            {
                float x = float.Lerp(-half + r, half - r, i / (logs - 1f));
                m.With(KitMaterial.Timber, Tint.Scale(Tint.Rgb(0.72f, 0.62f, 0.50f), rng.Range(0.8f, 1.05f)));
                m.Pole(new Vector3(x, -0.01f, z0 - rng.Range(0, 0.25f)),
                       new(x, -0.01f, z1 + rng.Range(0, 0.25f)), r, r * 0.92f, lod == 0 ? 8 : 5);
            }
            if (lod == 0)
            {
                const int planks = 14;
                for (int i = 0; i < planks; i++)
                {
                    float a = float.Lerp(z0 + 0.08f, z1 - 0.08f, i / (float)planks),
                    b = float.Lerp(z0 + 0.08f, z1 - 0.08f, (i + 1f) / planks);
                    m.With(KitMaterial.Planks, Tint.Scale(wood, rng.Range(0.80f, 1.08f)));
                    m.Box(new(-half - rng.Range(-0.03f, 0.06f), deck - 0.07f, a + 0.012f),
                          new(half + rng.Range(-0.03f, 0.06f), deck + rng.Range(-0.012f, 0.012f), b - 0.012f),
                          MoverMesh.Sides.Bottom);
                }
                m.With(KitMaterial.Planks, Tint.Scale(wood, 0.3f));
                m.Box(new(-half + 0.1f, 0.15f, z0 + 0.1f), new(half - 0.1f, deck - 0.04f, z1 - 0.1f),
                      MoverMesh.Sides.Bottom);
            }
            else
            {
                m.With(KitMaterial.Planks, wood);
                m.Box(new(-half, 0.20f, z0 + 0.08f), new(half, deck, z1 - 0.08f));
            }
            // Flaps to drive over, let down at either end.
            m.With(KitMaterial.Planks, Tint.Scale(wood, 0.9f));
            m.Beam(new(0, deck - 0.03f, z1 - 0.02f), new(0, 0.72f, z1 + 0.95f), 2.5f, 0.06f, Vector3.UnitY);
            m.Beam(new(0, deck - 0.03f, z0 + 0.02f), new(0, 0.72f, z0 - 0.95f), 2.5f, 0.06f, Vector3.UnitY);
        }

        float thick = lod == 0 ? 0.08f : lod == 1 ? 0.10f : 0.16f;
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            float x = s * (half - 0.10f);
            m.With(KitMaterial.Timber, DarkOak);
            int posts = lod == 0 ? 5 : 2;
            if (lod < 2)
                for (int i = 0; i < posts; i++)
                {
                    float z = float.Lerp(z0 + 0.25f, z1 - 0.25f, i / (posts - 1f));
                    // The two on the upstream side that the rope runs through stand taller.
                    bool guide = s > 0 && (i == 0 || i == posts - 1);
                    m.Rod(new(x, deck - 0.05f, z), new(x, deck + (guide ? 1.45f : 0.98f), z),
                          guide ? thick * 1.5f : thick, lod);
                }
            if (lod < 2) m.Rod(new(x, deck + 0.95f, z0 + 0.15f), new(x, deck + 0.95f, z1 - 0.15f), thick, lod);
            if (lod == 0) m.Rod(new(x, deck + 0.52f, z0 + 0.15f), new(x, deck + 0.52f, z1 - 0.15f), 0.06f, lod);
        }

        // The rope lies on the river bed from bank to bank and comes up over the raft as it is hauled along.
        float ropeX = half + 0.02f, ropeY = deck + 1.22f;
        m.With(KitMaterial.Rope);
        float rope = Rigger.RopeRadius(lod) * 0.9f;
        if (lod < 2)
            m.Pole([new(ropeX, -0.5f, z1 + 7.0f), new(ropeX, 0.35f, z1 + 3.6f),
                    new(ropeX, ropeY, z1 - 0.25f), new(ropeX, ropeY - 0.10f, 0.35f),
                    new(ropeX, ropeY, z0 + 0.25f), new(ropeX, 0.35f, z0 - 3.6f), new(ropeX, -0.5f, z0 - 7.0f)],
                   [rope], lod == 0 ? 4 : 3, true);
        else
            m.Pole([new(ropeX, -0.5f, z1 + 7.0f), new(ropeX, ropeY, 0), new(ropeX, -0.5f, z0 - 7.0f)], [rope], 3, true);
        m.Anchor("tow", new(ropeX, ropeY, z1 - 0.25f), Vector3.UnitZ);
        m.Anchor("tow", new(ropeX, ropeY, z0 + 0.25f), -Vector3.UnitZ);

        if (!style.Crew || lod > 1) return;
        // Facing the rope, one hand ahead of the other.
        Crewman(m, PersonType.PeasantMan, seed + 1, style.Colours, new(ropeX - 0.48f, deck + 0.01f, 0.05f),
                MathF.PI / 2, Posture.Stand, lod,
                (new Vector3(0.24f, ropeY - deck - 0.10f, 0.45f), new Vector3(-0.22f, ropeY - deck - 0.12f, 0.45f)));
        Crewman(m, PersonType.PeasantWoman, seed + 2, style.Colours, new(-0.7f, deck + 0.01f, -0.9f),
                0.3f, Posture.Stand, lod);
        if (lod == 0)
            Crewman(m, PersonType.Pilgrim, seed + 3, style.Colours, new(-0.2f, deck + 0.01f, 0.9f),
                    -0.2f, Posture.Stand, lod);
    }
}
