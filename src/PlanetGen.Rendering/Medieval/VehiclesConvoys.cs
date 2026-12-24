// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Collections.Concurrent;
using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>Who one meets on the road.</summary>
public enum PartyType : byte
{
    OxCart, FarmWagon, MerchantWagon, MerchantCaravan, Coach, Pilgrims, Shepherd, LoneRider, Patrol, PackTrain, Pedlar,
    Drovers, Travellers
}

public enum MoverKind : byte { Vehicle, Animal, Person, Mounted }

/// <summary>
/// Names one model: which generator, and what to hand it. Two members with equal models share a mesh, so this
/// is the key to group instances by. Fields that do not apply to the kind are left at their default.
/// </summary>
public readonly record struct MoverModel(MoverKind Kind, int Variant)
{
    public VehicleType Vehicle { get; init; }
    public WagonLoad Load { get; init; }
    public AnimalType Animal { get; init; }
    public PersonType Person { get; init; }
    public Posture Posture { get; init; }
}

/// <summary>One thing in a road party.</summary>
/// <param name="Offset">
/// Metres. Z is along the road, positive in front of the party's own position, X to the left of its line.
/// On a bend, walk Z metres along the road first and step X metres sideways there, so that a long party
/// follows the curve instead of swinging over the verge.
/// </param>
/// <param name="Turn">About the vertical axis, on top of the road's own direction there.</param>
/// <param name="Phase">To add to the walking phase, so that a crowd does not march in step.</param>
/// <param name="RigidTo">
/// Index of the member this one sits on, or -1. Then <paramref name="Offset"/> is in that member's own frame
/// and it has to be moved as one piece with it.
/// </param>
public readonly record struct PartyMember(MoverModel Model, Vector3 Offset, float Turn, float Phase, int RigidTo = -1);

/// <param name="Speed">m/s.</param>
/// <param name="Ahead">How far the party reaches in front of its position, metres.</param>
/// <param name="Behind">And behind it.</param>
/// <param name="HalfWidth">And to either side.</param>
public sealed record Party(PartyType Type, Gait Gait, float Speed, float Ahead,
                           float Behind, float HalfWidth, IReadOnlyList<PartyMember> Members);

/// <summary>Puts vehicles, animals and people together into the parties that travel the roads.</summary>
public static class Convoys
{
    /// <summary>
    /// How many different ones there are of each person, animal and cart. It is kept small on purpose: every one
    /// is a mesh of its own (eight for anything with legs), and nobody compares two sheep.
    /// </summary>
    public const int Variants = 4;

    public static Party Create(PartyType type, int seed)
    {
        var rng = new MoverRng(seed, 0xC0FF + (int)type);
        var party = new Builder();
        switch (type)
        {
            case PartyType.OxCart:
            {
                WagonLoad load = rng.Pick<WagonLoad>([WagonLoad.Hay, WagonLoad.Sacks,
                                                      WagonLoad.Barrels, WagonLoad.Timber, WagonLoad.Empty]);
                int cart = party.Cart(ref rng, VehicleType.OxCart, load, 0, AnimalType.Ox);
                party.Walker(ref rng, PersonType.Drover, new(1.45f, 0, 3.3f));
                if (rng.Chance(0.4f)) party.Walker(ref rng, PersonType.PeasantWoman, new(-1.3f, 0, -1.6f));
                return party.Done(type, Gait.Walk, 1.0f);
            }
            case PartyType.FarmWagon:
            {
                WagonLoad load = rng.Pick<WagonLoad>([WagonLoad.Hay, WagonLoad.Hay,
                                                      WagonLoad.Sacks, WagonLoad.Barrels, WagonLoad.Timber]);
                int wagon = party.Cart(ref rng, VehicleType.FarmWagon, load, 0, AnimalType.DraughtHorse);
                party.Seated(ref rng, PersonType.PeasantMan, Posture.Drive, wagon, 0);
                if (rng.Chance(0.5f)) party.Walker(ref rng, PersonType.PeasantMan, new(0.5f, 0, -3.4f));
                return party.Done(type, Gait.Walk, 1.3f);
            }
            case PartyType.MerchantWagon:
            {
                int wagon = party.Cart(ref rng, VehicleType.MerchantWagon, WagonLoad.Goods, 0, AnimalType.DraughtHorse);
                party.Seated(ref rng, PersonType.PeasantMan, Posture.Drive, wagon, 0);
                party.Seated(ref rng, PersonType.Merchant, Posture.Sit, wagon, 1);
                party.Walker(ref rng, PersonType.Guard, new(1.75f, 0, 2.6f));
                party.Walker(ref rng, PersonType.Guard, new(-1.75f, 0, rng.Range(-2, 1)));
                return party.Done(type, Gait.Walk, 1.3f);
            }
            case PartyType.MerchantCaravan:
            {
                party.Rider(ref rng, PersonType.Guard, new(0.8f, 0, 10.5f));
                party.Rider(ref rng, PersonType.Guard, new(-0.8f, 0, 10.2f));
                int wagons = 2 + rng.Int(2);
                for (int i = 0; i < wagons; i++)
                {
                    int wagon = party.Cart(ref rng, VehicleType.MerchantWagon,
                                           WagonLoad.Goods, -13f * i, AnimalType.DraughtHorse);
                    party.Seated(ref rng, PersonType.PeasantMan, Posture.Drive, wagon, 0);
                    if (i == 0) party.Seated(ref rng, PersonType.Merchant, Posture.Sit, wagon, 1);
                    party.Walker(ref rng, PersonType.Guard,
                                 new(i % 2 == 0 ? 1.75f : -1.75f, 0, -13f * i + rng.Range(-1, 2)));
                }
                float tail = -13f * (wagons - 1) - 6.5f;
                for (int i = 0; i < 2 + rng.Int(2); i++)
                    party.Beast(ref rng, rng.Chance(0.5f) ? AnimalType.Mule : AnimalType.PackHorse,
                                new(0, 0, tail - 3.4f * i));
                party.Walker(ref rng, PersonType.Drover, new(1.1f, 0, tail + 0.9f));
                return party.Done(type, Gait.Walk, 1.3f);
            }
            case PartyType.Coach:
            {
                int coach = party.Cart(ref rng, VehicleType.Coach, WagonLoad.Empty,
                                       0, AnimalType.DraughtHorse, Gait.Trot);
                party.Seated(ref rng, PersonType.PeasantMan, Posture.Drive, coach, 0);
                party.Rider(ref rng, PersonType.Guard, new(0.9f, 0, 11.6f));
                party.Rider(ref rng, PersonType.Guard, new(-0.9f, 0, 11.9f));
                party.Rider(ref rng, PersonType.Guard, new(0.8f, 0, -5.0f));
                if (rng.Chance(0.6f)) party.Rider(ref rng, PersonType.Guard, new(-0.8f, 0, -5.4f));
                return party.Done(type, Gait.Trot, 2.4f);
            }
            case PartyType.Pilgrims:
            {
                int count = 5 + rng.Int(6);
                for (int i = 0; i < count; i++)
                {
                    PersonType who = i == 0 ? PersonType.Monk
                        : rng.Pick<PersonType>([PersonType.Pilgrim, PersonType.Pilgrim,
                                                PersonType.Pilgrim, PersonType.Monk, PersonType.PeasantWoman]);
                    party.Walker(ref rng, who, new((i % 2 == 0 ? 0.55f : -0.55f) + rng.Range(-0.25f, 0.25f),
                                                   0, -(i / 2) * 1.75f + rng.Range(-0.35f, 0.35f)));
                }
                return party.Done(type, Gait.Walk, 1.15f);
            }
            case PartyType.Shepherd:
            {
                party.Walker(ref rng, PersonType.Shepherd, new(0.3f, 0, 0));
                // Rows of a loosely packed flock; jitter stays below half the spacing so that none overlap.
                int sheep = 9 + rng.Int(10);
                for (int i = 0; i < sheep; i++)
                    party.Beast(ref rng, AnimalType.Sheep, new((i % 4 - 1.5f) * 0.82f + rng.Range(-0.15f, 0.15f),
                                                               0, -2.0f - (i / 4) * 1.55f + rng.Range(-0.25f, 0.25f)),
                                rng.Range(-0.12f, 0.12f));
                if (sheep > 13)
                    party.Walker(ref rng, PersonType.PeasantMan, new(-0.8f, 0, -2.9f - (sheep + 3) / 4 * 1.55f));
                return party.Done(type, Gait.Walk, 0.9f);
            }
            case PartyType.LoneRider:
            {
                bool monk = rng.Chance(0.25f), fast = !monk && rng.Chance(0.5f);
                PersonType who = monk ? PersonType.Monk
                    : rng.Pick<PersonType>([PersonType.Merchant, PersonType.Guard, PersonType.Merchant]);
                party.Rider(ref rng, who, default, monk ? AnimalType.Mule : AnimalType.RidingHorse);
                return party.Done(type, fast ? Gait.Trot : Gait.Walk, fast ? 3.3f : 1.5f);
            }
            case PartyType.Patrol:
            {
                party.Rider(ref rng, PersonType.Guard, new(0, 0, 3.4f));
                int ranks = 3 + rng.Int(3);
                for (int i = 0; i < ranks; i++)
                    foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                        // Soldiers do keep step.
                        party.Walker(ref rng, PersonType.Guard, new(s * 0.55f, 0, -1.55f * i), 0);
                return party.Done(type, Gait.Walk, 1.35f);
            }
            case PartyType.PackTrain:
            {
                party.Walker(ref rng, PersonType.Drover, new(0.35f, 0, 2.1f));
                int beasts = 3 + rng.Int(4);
                for (int i = 0; i < beasts; i++)
                    party.Beast(ref rng, rng.Chance(0.7f) ? AnimalType.Mule : AnimalType.PackHorse,
                                new(0, 0, -3.4f * i));
                party.Walker(ref rng, PersonType.PeasantMan, new(1.05f, 0, -3.4f * (beasts - 1) + 0.6f));
                return party.Done(type, Gait.Walk, 1.25f);
            }
            case PartyType.Pedlar:
            {
                WagonLoad load = rng.Pick<WagonLoad>([WagonLoad.Sacks, WagonLoad.Barrels, WagonLoad.Hay]);
                int cart = party.Vehicle(ref rng, VehicleType.Handcart, load, 0);
                Vector3 grip = AnchorsOf(VehicleType.Handcart, "tow")[0];
                party.Walker(ref rng, PersonType.PeasantMan, new(0, 0, grip.Z - 0.50f), posture: Posture.Push);
                return party.Done(type, Gait.Walk, 1.1f);
            }
            case PartyType.Drovers:
            {
                int cattle = 4 + rng.Int(4);
                for (int i = 0; i < cattle; i++)
                    party.Beast(ref rng, rng.Chance(0.85f) ? AnimalType.Cow : AnimalType.Ox,
                                new((i % 2 == 0 ? 0.75f : -0.75f) + rng.Range(-0.15f, 0.15f),
                                    0, -(i / 2) * 3.0f + rng.Range(-0.4f, 0.4f)),
                                rng.Range(-0.08f, 0.08f));
                party.Walker(ref rng, PersonType.Drover, new(0.3f, 0, -(cattle + 1) / 2 * 3.0f - 0.2f));
                party.Walker(ref rng, PersonType.PeasantMan, new(-0.2f, 0, 2.4f));
                return party.Done(type, Gait.Walk, 1.0f);
            }
            default:
            {
                int count = 1 + rng.Int(3);
                for (int i = 0; i < count; i++)
                    party.Walker(ref rng,
                                 rng.Pick<PersonType>([PersonType.PeasantMan, PersonType.PeasantWoman,
                                                       PersonType.Monk, PersonType.Merchant, PersonType.Pilgrim]),
                                 new((i - (count - 1) / 2f) * 0.8f, 0, rng.Range(-0.3f, 0.3f)));
                return party.Done(type, Gait.Walk, 1.25f);
            }
        }
    }

    /// <summary>
    /// The mesh of a model: one for a vehicle or somebody sitting still, a cycle of
    /// <see cref="Creatures.PosesPerCycle"/> for whatever walks. Vehicles still need their wheels.
    /// </summary>
    public static KitMesh[] Build(MoverModel model, RealmColours colours, int lod,
                                  Gait gait = Gait.Walk) => model.Kind switch
    {
        MoverKind.Vehicle => [Vehicles.Body(model.Vehicle, model.Variant, new VehicleStyle(colours, model.Load), lod)],
        MoverKind.Animal => Creatures.AnimalCycle(model.Animal, model.Variant, lod, gait),
        MoverKind.Mounted => Creatures.MountedCycle(model.Person, model.Animal, model.Variant, colours, lod, gait),
        _ => model.Posture is Posture.Walk or Posture.Push
            ? Creatures.PersonCycle(model.Person, model.Variant, colours, lod, model.Posture)
            : [Creatures.Person(model.Person, model.Variant, colours, lod, model.Posture)]
    };

    /// <summary>Ground covered in one cycle of a model's legs; 0 for what has none that move.</summary>
    public static float MetresPerCycle(MoverModel model, Gait gait) => model.Kind switch
    {
        MoverKind.Animal or MoverKind.Mounted => Creatures.MetresPerCycle(model.Animal, gait),
        MoverKind.Person when model.Posture is Posture.Walk or Posture.Push => Creatures.MetresPerCycle(model.Person),
        _ => 0
    };

    private static readonly ConcurrentDictionary<(VehicleType, string), Vector3[]> s_vehicleAnchors = new();
    private static readonly ConcurrentDictionary<AnimalType, Vector3> s_tows = new();

    private static Vector3[] AnchorsOf(VehicleType type, string kind) => s_vehicleAnchors.GetOrAdd((type, kind), key =>
        [.. Vehicles.Body(key.Item1, 0, default, 2).Anchors.Where(a => a.Kind == key.Item2).Select(a => a.Position)]);

    private static Vector3 TowOf(AnimalType type) =>
        s_tows.GetOrAdd(type, t => Creatures.Animal(t, 0, 1).Anchors.First(a => a.Kind == "tow").Position);

    private sealed class Builder
    {
        private readonly List<PartyMember> _members = new();
        private float _ahead, _behind, _side;

        private int Add(PartyMember member, float front, float back, float side)
        {
            _members.Add(member);
            _ahead = MathF.Max(_ahead, member.Offset.Z + front);
            _behind = MathF.Max(_behind, back - member.Offset.Z);
            _side = MathF.Max(_side, MathF.Abs(member.Offset.X) + side);
            return _members.Count - 1;
        }

        public int Vehicle(ref MoverRng rng, VehicleType type, WagonLoad load, float z)
        {
            VehicleInfo info = Vehicles.Info(type);
            var model = new MoverModel(MoverKind.Vehicle, rng.Int(Variants)) { Vehicle = type, Load = load };
            return Add(new(model, new(0, 0, z), 0, 0), 2, 3, info.Width / 2);
        }

        /// <summary>A vehicle with an animal at every place there is to pull it from.</summary>
        public int Cart(ref MoverRng rng, VehicleType type, WagonLoad load,
                        float z, AnimalType team, Gait gait = Gait.Walk)
        {
            int cart = Vehicle(ref rng, type, load, z);
            Vector3 collar = TowOf(team);
            foreach (Vector3 tow in AnchorsOf(type, "tow"))
                Beast(ref rng, team, new(tow.X, 0, z + tow.Z - collar.Z));
            return cart;
        }

        public void Beast(ref MoverRng rng, AnimalType type, Vector3 at, float turn = 0) =>
            Add(new(new(MoverKind.Animal, rng.Int(Variants)) { Animal = type }, at, turn, rng.Next()),
                1.4f, 1.3f, type == AnimalType.Sheep ? 0.25f : 0.4f);

        public void Walker(ref MoverRng rng, PersonType type, Vector3 at,
                           float? phase = null, Posture posture = Posture.Walk) =>
            Add(new(new(MoverKind.Person, rng.Int(Variants)) { Person = type, Posture = posture },
                    at, 0, phase ?? rng.Next()), 0.4f, 0.4f, 0.3f);

        public void Rider(ref MoverRng rng, PersonType type, Vector3 at, AnimalType mount = AnimalType.RidingHorse) =>
            Add(new(new(MoverKind.Mounted, rng.Int(Variants)) { Person = type, Animal = mount }, at, 0, rng.Next()),
                1.4f, 1.3f, 0.45f);

        public void Seated(ref MoverRng rng, PersonType type, Posture posture, int on, int seat)
        {
            Vector3 at = AnchorsOf(_members[on].Model.Vehicle, "seat")[seat];
            _members.Add(new(new(MoverKind.Person, rng.Int(Variants)) { Person = type, Posture = posture },
                             at, 0, 0, on));
        }

        public Party Done(PartyType type, Gait gait, float speed) =>
            new(type, gait, speed, _ahead, _behind, _side, _members);
    }
}
