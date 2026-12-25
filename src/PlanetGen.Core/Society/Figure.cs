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
    Dead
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
public readonly record struct Figure(long Who, Role Role, bool Woman, int Look, int Realm, Vec3 At, double Heading, Doing Doing, double Moved);
