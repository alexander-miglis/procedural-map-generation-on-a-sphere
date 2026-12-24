using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>The natural ground with earthworks dug into it: what people actually stand on.</summary>
public sealed class WorkedGround : IGround
{
    private readonly IGround _natural;
    private readonly SphereIndex<Earthwork> _strips = new(600);
    private readonly List<Earthwork> _basins = new();
    private double _reach;

    public WorkedGround(IGround natural, IEnumerable<Earthwork> works)
    {
        _natural = natural;
        foreach (Earthwork w in works) Add(w);
    }

    public void Add(in Earthwork w)
    {
        // A few big basins would make every lookup search kilometres around for the many small strips.
        if (w.Extent > 700) { _basins.Add(w); return; }
        _strips.Add((w.A + w.B).Normalized(), w);
        _reach = Math.Max(_reach, w.Extent);
    }

    public GroundPoint At(Vec3 direction, double detailMeters) => At(direction, detailMeters, out _);

    /// <param name="direction">Where, as a unit vector.</param>
    /// <param name="detailMeters">Natural relief finer than this is left out.</param>
    /// <param name="water">Level of the water standing here, or negative infinity on dry land.</param>
    public GroundPoint At(Vec3 direction, double detailMeters, out double water)
    {
        GroundPoint natural = _natural.At(direction, detailMeters);
        double floor = double.NegativeInfinity, ceiling = double.PositiveInfinity;
        double level = double.NegativeInfinity, causeway = double.NegativeInfinity;
        void Apply(in Earthwork w)
        {
            if (w.Raises(direction, out double bank)) causeway = Math.Max(causeway, bank);
            if (!w.Limits(direction, out double lowest, out double highest, out double edge)) return;
            floor = Math.Max(floor, lowest);
            ceiling = Math.Min(ceiling, highest);
            if (edge < 0 && w.Kind is EarthworkKind.River or EarthworkKind.Canal or EarthworkKind.Lake)
                level = Math.Max(level, Math.Min(w.LevelA, w.LevelB));
        }
        foreach (Earthwork w in _basins)
            if (Geo.Meters(w.A, direction) < w.Extent + Geo.Meters(w.A, w.B)) Apply(w);
        if (_reach > 0)
            foreach (var (_, w, _) in _strips.Near(direction, _reach)) Apply(w);

        double height = Math.Max(Math.Min(Math.Max(natural.HeightMeters, floor), ceiling), causeway);
        if (height < 0) level = Math.Max(level, 0);
        water = level > height ? level : double.NegativeInfinity;
        return natural with { HeightMeters = height };
    }
}
