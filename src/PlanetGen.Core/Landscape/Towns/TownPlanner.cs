using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>Everything that makes a place, laid out on the ground around it.</summary>
/// <param name="Place">Whose plan this is.</param>
/// <param name="Buildings">What stands there, walls, quays and wells included, each at its finished level.</param>
/// <param name="Patches">Squares, yards, gardens and churchyards.</param>
/// <param name="Streets">Ways inside it, widest first. The main ones lie on the carriageways that arrive.</param>
/// <param name="Boundaries">Fences, hedges and yard walls.</param>
/// <param name="Earthworks">Terraces under it, and a village pond. Dig these as well as the roads and rivers.</param>
/// <param name="Wards">The blocks between the streets, counter-clockwise. Not always convex.</param>
/// <param name="Outline">The built-up edge, counter-clockwise: the town wall, where there is one.</param>
public sealed record TownPlan(Place Place, IReadOnlyList<Placement> Buildings, IReadOnlyList<Patch> Patches,
    IReadOnlyList<Lane> Streets, IReadOnlyList<Boundary> Boundaries, IReadOnlyList<Earthwork> Earthworks,
    IReadOnlyList<Vec3[]> Wards, Vec3[] Outline)
{
    /// <summary>Lines across the open places, along which people cross them. Nothing is to be drawn there.</summary>
    public IReadOnlyList<Lane> Commons { get; init; } = [];

    /// <summary>
    /// Open ground between the edge of the town and the first fields, where everyone's cows go. The
    /// fields know nothing of the shape of the town and reach over it: wherever they do, they win.
    /// </summary>
    public IReadOnlyList<Patch> Pastures { get; init; } = [];
}

/// <summary>
/// Lays out a medieval town, from a hamlet strung along a road to a walled capital.
///
/// It goes the way such towns came about. The ground and the roads decide how far the place reaches
/// and what shape it has. The roads meet at the market; the church, and a castle on the high ground
/// at the wall, take their plots early. Lanes then branch off the roads and off one another, houses
/// fill the frontage from the market outwards, and whatever is left behind them is yard and garden.
/// Only then is the ground levelled, street by street, and every house set on it.
///
/// The same place on the same ground gives the same plan. Nothing is kept between calls, and any
/// number may run at once.
/// </summary>
public static class TownPlanner
{
    /// <param name="place">What to build. Its position is the market square, where the roads end.</param>
    /// <param name="roads">Carriageways within some distance; <see cref="RangeOf"/> says how far is useful.</param>
    /// <param name="rivers">River channels in that range.</param>
    /// <param name="lakes">Lakes in that range.</param>
    /// <param name="canals">Canals in that range.</param>
    /// <param name="ground">The natural ground, without any earthworks.</param>
    public static TownPlan Plan(Place place, IReadOnlyList<Carriageway> roads, IReadOnlyList<Channel> rivers,
                                IReadOnlyList<Mere> lakes, IReadOnlyList<Canal> canals, IGround ground)
        => new TownDraft(place, roads, rivers, lakes, canals, ground).Finish();

    /// <summary>How far from the square a plan may reach, metres: suburbs and windmills included.</summary>
    public static double RangeOf(Place place)
        => place.Walled ? place.BuiltRadius * 1.75 + 420 : Math.Max(place.BuiltRadius, 40) * 2.6 + 260;
}
