using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>The people of a town by what they are and what they are doing.</summary>
public static class Townsfolk
{
    /// <summary>How many different ones there are of each role. Any look is taken modulo this.</summary>
    public const int Looks = 6;

    /// <summary>
    /// The eight poses of whatever they are doing, the same corners in the same order in each, so that a shader
    /// can go from one to the next. What stands still comes as eight alike.
    /// </summary>
    public static KitMesh[] Build(Role role, bool woman, int look, RealmColours colours, Doing doing, int lod)
        => Creatures.PersonCycle(Like(role, woman), look, colours, lod, doing is Doing.Walk or Doing.Run or Doing.March or Doing.Carry ? Posture.Walk : Posture.Stand);

    /// <summary>What <see cref="Figure.Moved"/> has to grow by for one round of the poses: metres for a gait, seconds otherwise.</summary>
    public static double Round(Role role, bool woman, Doing doing) => doing switch
    {
        Doing.Walk or Doing.Run or Doing.March or Doing.Carry => Creatures.MetresPerCycle(Like(role, woman)),
        _ => 2
    };

    private static PersonType Like(Role role, bool woman) => role switch
    {
        Role.Merchant or Role.Noble => PersonType.Merchant,
        Role.Priest or Role.Monk or Role.Student => PersonType.Monk,
        Role.Sailor or Role.Fisher => PersonType.Sailor,
        Role.Shepherd => PersonType.Shepherd,
        Role.Pilgrim => PersonType.Pilgrim,
        >= Role.Guard => PersonType.Guard,
        _ => woman ? PersonType.PeasantWoman : PersonType.PeasantMan
    };
}
