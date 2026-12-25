using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>What somebody can be seen to be.</summary>
public enum Role : byte
{
    Labourer, Farmer, Craftsman, Smith, Baker, Merchant, Noble, Priest, Monk, Sailor, Fisher, Shepherd, Student, Servant, Innkeeper,
    Bard, Pilgrim, Child, Elder, Beggar, Thief,
    Guard, Sergeant, Soldier, Archer, Captain, StandardBearer, Drummer
}

/// <summary>What they are doing with themselves.</summary>
public enum Doing : byte
{
    Stand, Walk, Run,
    /// <summary>On a bench or stool.</summary>
    Sit,
    SitGround, Lie, Kneel, Talk, Beg, Hammer, Sweep, Carry, Drink, Cheer,
    /// <summary>On watch: upright, weapon grounded.</summary>
    Guard,
    March, Fight, Shoot, Shove, Cower,
    /// <summary>From standing to lying, once: phase 0 is on their feet and 1 on the ground.</summary>
    Fall,
    Dead,

    // ---- what children do
    /// <summary>Hand in hand with the next on either side, facing the middle and going round to their left.</summary>
    Ring,
    /// <summary>Running with a hoop and a stick to keep it going.</summary>
    Hoop,
    /// <summary>Riding a stick with a horse's head.</summary>
    Gallop,
    /// <summary>On their heels over a few knucklebones.</summary>
    Crouch,
    /// <summary>At each other with wooden swords.</summary>
    Fence,
    /// <summary>A ball, at phase 0; the foot goes back for it from a half on.</summary>
    Kick,
    /// <summary>On the ground with a doll.</summary>
    Doll,
    /// <summary>On a low form with a hornbook.</summary>
    Learn,
    /// <summary>In a choir.</summary>
    Sing,
    /// <summary>With a switch in hand, minding beasts.</summary>
    Herd,
    /// <summary>Walking with a pail of water, or with a bundle of sticks.</summary>
    Fetch, Gather,
    /// <summary>On their feet before the class, hands behind them, saying what they have learned.</summary>
    Recite,
    /// <summary>Walking with a switch behind the beasts.</summary>
    Drive,
    /// <summary>With a wooden sword in the air.</summary>
    Boast,

    // ---- short things, done with the hands
    /// <summary>On their knees with both hands at the ground: scrubbing, weeding, picking something up.</summary>
    Scrub,
    /// <summary>Both hands to and fro at the height of a bench: planing, kneading, wringing.</summary>
    Rub,
    Wave,
    /// <summary>Out of the hand.</summary>
    Eat,
    Point,
    /// <summary>On the spot.</summary>
    Dance
}

/// <summary>Somebody at one moment, ready to be drawn.</summary>
/// <param name="Who">A number that is theirs for good. Clicking on them looks it up.</param>
/// <param name="Look">Which face and clothes, any number; the renderer has a handful of each role.</param>
/// <param name="Realm">Whose colours a guard or soldier wears, or -1.</param>
/// <param name="At">Under their feet, a unit vector.</param>
/// <param name="Heading">The way they face, radians clockwise from north.</param>
/// <param name="Moved">
/// Metres they have come since they set out, for a gait: the feet are where that puts them. For anything
/// done on the spot, real seconds since it began.
/// </param>
public readonly record struct Figure(long Who, Role Role, bool Woman, int Look, int Realm, Vec3 At, double Heading, Doing Doing, double Moved)
{
    /// <summary>Years, or 0 where nobody has said.</summary>
    public int Age { get; init; }
}
