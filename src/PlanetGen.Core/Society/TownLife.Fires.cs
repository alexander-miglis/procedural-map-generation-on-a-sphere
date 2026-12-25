using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>
/// Whose chimneys smoke.
///
/// Wood that burns well gives next to none; what one sees over a roof is a fire that has just been lit or fed. So
/// every chimney has its spells, an hour or two each and at times of its own, and at any moment of an ordinary day
/// about one in five has one: fewer at night, more towards dinner and supper, and more again when it freezes.
/// </summary>
public sealed partial class TownLife
{
    /// <summary>The share of chimneys that smoke at an hour of a mild day.</summary>
    private static readonly (double Hour, double Share)[] Smoking =
        [(0, 0.05), (4.5, 0.05), (6.5, 0.19), (8, 0.20), (9.5, 0.15), (11.5, 0.23), (13, 0.20), (15, 0.15), (18, 0.25), (20, 0.22), (22, 0.10), (24, 0.05)];

    /// <summary>
    /// How much of a smoke comes out of a chimney, 0 for none to 1 for a fire of green wood.
    /// </summary>
    /// <param name="building">Counted as they were given to this town.</param>
    /// <param name="flue">Which of its chimneys. The first is the kitchen's.</param>
    /// <param name="chill">0 on a mild day .. 1 in hard frost.</param>
    public double Smoke(int building, int flue, WorldTime now, double chill)
    {
        if (building < 0 || building >= _buildings.Count) return 0;
        Structure what = _buildings[building].What;
        double local = Local(now);
        long who = ((long)building << 8) | (uint)flue;

        // What there is one of in a street smokes for as long as there is work.
        if (flue == 0 && AtWork(building, what) is (var from, var to))
        {
            double hour = WorldTime.HourOf(local);
            if (WorldTime.WeekdayOf(WorldTime.DayOf(local)) != Weekday.Sunday && hour > from - 0.2 && hour < to + 0.3)
                return (0.6 + 0.4 * H(who, 165)) * Geo.Smooth(from - 0.2, from + 0.2, hour) * (1 - Geo.Smooth(to - 0.1, to + 0.3, hour));
        }
        else if (!what.IsHouse() && HomeIn(building) < 0) return 0;

        double length = 1.3 + 0.9 * H(who, 162), at = local / length + H(who, 163);
        long spell = (long)Math.Floor(at);
        double share = ShareAt(WorldTime.HourOf((spell + 0.5 - H(who, 163)) * length));
        share *= flue == 0 ? 1.15 : 0.8;
        if (what is Structure.Inn or Structure.Palace or Structure.Keep or Structure.Abbey or Structure.College) share *= flue == 0 ? 2.5 : 1.3;
        share += 0.07 * Geo.Smooth(0.25, 0.85, chill);
        if (H(who, 164, spell) >= share) return 0;

        double since = (at - spell) * length, left = length - since;
        return (0.5 + 0.5 * H(who, 166, spell)) * Geo.Smooth(0, 0.15, since) * Geo.Smooth(0, 0.45, left);
    }

    /// <summary>The hours of somebody who cannot work without a fire.</summary>
    private (double From, double To)? AtWork(int building, Structure what) => what switch
    {
        Structure.Smithy => (6.5, 18),
        Structure.Bakery => (3.3, 11),
        Structure.Brewery => (7, 15),
        Structure.Bathhouse => (9, 20),
        _ when HomeIn(building) is >= 0 and var home && _homes[home].Members.Exists(i => _people[i].Role == Role.Baker) => (3.3, 10),
        _ => null
    };

    private static double ShareAt(double hour)
    {
        int i = 1;
        while (i < Smoking.Length - 1 && Smoking[i].Hour < hour) i++;
        var (a, b) = (Smoking[i - 1], Smoking[i]);
        return a.Share + (b.Share - a.Share) * Math.Clamp((hour - a.Hour) / (b.Hour - a.Hour), 0, 1);
    }

    private Dictionary<int, int>? _homeIn;
    private int HomeIn(int building)
    {
        if (_homeIn == null)
        {
            var map = new Dictionary<int, int>();
            for (int h = 0; h < _homes.Count; h++) if (_homes[h].Members.Count > 0) map.TryAdd(_homes[h].Building, h);
            _homeIn = map;
        }
        return _homeIn.TryGetValue(building, out int home) ? home : -1;
    }
}
