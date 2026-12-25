using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>What is so of whom and when, and where people go for a loan, a loaf or a word.</summary>
public sealed partial class TownLife
{
    /// <summary>Days in a year, as the sky over the planet has it.</summary>
    private const int YearDays = 96;

    /// <summary>0 spring .. 3 winter, or -1 near the equator, where one month is like another.</summary>
    private int SeasonOf(int day)
    {
        double latitude = Place.Position.Latitude;
        if (Math.Abs(latitude) < 15 * Math.PI / 180) return -1;
        return (int)InTurn(day / (YearDays / 4) + (latitude < 0 ? 2 : 0), 4);
    }

    /// <summary>What there is to say of a day.</summary>
    private If Almanac(int day)
    {
        int week = (int)WorldTime.WeekdayOf(day), season = SeasonOf(day);
        return (If)((long)If.Monday << week) | (week == (int)Weekday.Sunday ? If.Any : If.Workday) | (season < 0 ? If.Any : (If)((long)If.Spring << season));
    }

    /// <summary>The saints' days of the place, on which work stops at noon.</summary>
    private bool Feast(int day)
    {
        int date = (int)InTurn(day, YearDays), part = YearDays / 8;
        return date % part == 4 + (int)((part - 4) * H(date / part, 230)) && WorldTime.WeekdayOf(day) != Weekday.Sunday;
    }

    /// <summary>What a house has to talk about on a day, or nothing. Every one has its own three days of it.</summary>
    private Bit[]? StoryOf(Citizen c, int day)
    {
        if (c.Home < 0 || c.Rank > 1 || c.Age < Grown) return null;
        int since = day + c.Home % 3, block = (int)Math.Floor(since / 3.0);
        if (H(c.Home, 231, block) > 0.6) return null;
        Tale tale = Tale.All[(int)(H(c.Home, 232, block) * Tale.All.Length)];
        return (tale.Needs & ~c.Facts) == 0 ? tale.On(since - block * 3) : null;
    }

    /// <summary>Sets down once and for all what does not change from day to day.</summary>
    private void TakeStock()
    {
        bool country = Place.Kind <= PlaceKind.Hamlet, town = Place.Population < 6000;
        foreach (Household h in _homes)
        {
            List<int> members = h.Members;
            if (members.Count == 0) continue;
            Citizen head = _people[members[0]];
            int home = head.Home;
            bool family = IsFamily(h.Building), rich = _buildings[h.Building].What.IsRich() || head.Role is Role.Noble or Role.Merchant;
            If house = rich ? If.Rich : head.Living == Living.Haul || H(home, 233) < 0.25 ? If.Poor | If.Humble : If.Humble;
            if (family)
            {
                bool Keeps(int what, double inTheCountry, double inTown, double inTheCity) => H(home, what) < (country ? inTheCountry : town ? inTown : inTheCity);
                if (Keeps(234, 0.8, 0.4, 0.15)) house |= If.Hens;
                if (Keeps(235, 0.45, 0.07, 0.01)) house |= If.Cow;
                if (Keeps(236, 0.5, 0.25, 0.06)) house |= If.Pig;
                if (Keeps(237, 0.9, 0.5, 0.15)) house |= If.Garden;
                if (H(home, 238) < 0.4) house |= If.Cat;
                bool kids = false, baby = false, lodger = false;
                for (int k = 2; k < members.Count; k++)
                {
                    int age = _people[members[k]].Age;
                    (kids, baby) = (kids || age is > 2 and < 13, baby || age < 3);
                    lodger |= PlaceOf(members, k) == InHouse.Lodger;
                }
                house |= (kids ? If.Kids : If.Any) | (baby ? If.Baby : If.Any) | (lodger ? If.Lodgers : If.Any);
            }
            bool married = family && members.Count > 1 && head.Woman != _people[members[1]].Woman;
            for (int k = 0; k < members.Count; k++)
            {
                Citizen c = _people[members[k]];
                c.Rank = (sbyte)Math.Min(k, 100);
                If own = house;
                // The little ones are looked after by those whose they are, and by the bigger ones.
                if (k > 1) own &= c.Age < Grown ? ~(If.Kids | If.Lodgers) : ~(If.Kids | If.Baby | If.Lodgers);
                if (c.Role == Role.Servant && rich) own = own & ~If.Rich | If.Humble;
                if (k < 2 && married) own |= If.Wed;
                own |= members.Count == 1 ? If.Alone : If.Company;
                c.Facts = own;
            }
        }
        foreach (Citizen c in _people)
        {
            c.Facts |= (If)(long)(int)c.Temper | (c.Woman ? If.Woman : If.Man);
            if (c.Age < Grown) c.Facts |= c.Age < 8 ? If.Little : If.Big;
            else
            {
                if (c.Age < 27) c.Facts |= If.Young;
                if (c.Age > 55) c.Facts |= If.Grey;
                if (c.Age < 32 && (c.Facts & If.Wed) == 0 && c.Role is not (Role.Priest or Role.Monk)) c.Facts |= If.Unwed;
            }
            if (c.Church != null) c.Facts |= If.Parish;
            if (c.Living is Living.Bench or Living.Forge or Living.Stall or Living.Desk or Living.Quay or Living.Inn) c.Craft = Trade.Of(c.Trade);
        }
    }

    // ---------------------------------------------------------------- where to

    /// <summary>A line of people at a door, each with so many minutes and a place that nobody else has then.</summary>
    private sealed class Queue(Spot[] places, double from, int turns)
    {
        public const double Turn = 0.2;
        public readonly Spot[] Places = places;
        public readonly double From = from;
        public readonly int Turns = turns;
        public int Customers;
    }

    /// <summary>Those who bake and brew, and where one waits for it.</summary>
    private readonly Dictionary<int, Queue> _queues = new();

    private Queue QueueAt(int building, int many, double from, double to)
    {
        if (_queues.TryGetValue(building, out Queue? queue)) return queue;
        double front = Footprint.Of(_buildings[building].What).Depth / 2;
        return _queues[building] = new Queue([.. Enumerable.Range(0, many).Select(k => By(building, -0.75 - 0.12 * (k % 2), front + 0.95 + 0.78 * k, Math.PI, Called(_buildings[building].What)))], from, (int)((to - from) / Queue.Turn));
    }

    /// <summary>When somebody's turn is, and where they stand for it.</summary>
    private static (double At, Spot There)? TurnAt(Queue? queue, int number, int day)
    {
        if (queue == null) return null;
        int mine = (int)InTurn(number + (long)day * 13, queue.Customers), all = queue.Places.Length;
        return mine >= all * queue.Turns ? null : (day * 24.0 + queue.From + mine / all * Queue.Turn, queue.Places[mine % all]);
    }

    /// <summary>Places that belong to one house or one of its people, made when they are first wanted.</summary>
    private readonly ConcurrentDictionary<(int Kind, int Whose), Spot?> _visits = new();

    /// <summary>Where one goes for that, or nothing if there is no such place about.</summary>
    private Spot? SpotFor(Where at, Itinerary p)
    {
        Citizen c = p.Who;
        switch (at)
        {
            case Where.Church: return c.Church;
            case Where.Grave: return GraveOf(c);
            case Where.Call: return Caller(c, p.Day, p.Free - p.T0 < 13 ? 0 : 1);
            case Where.Square:
                return Around(Middle.X, Middle.Y, 45, c.Index, p.Day, 90 + p.Legs.Count) is >= 0 and var node ? On(node, 3 + c.Index % (3 * Rounds)) : null;
            default:
                return c.Home < 0 ? null : _homes[c.Home].Services[at - Where.Tavern];
        }
    }

    /// <summary>At the door of a neighbour. All call on the same day as many houses on, so that no two houses call at one.</summary>
    private Spot? Caller(Citizen c, int day, int half)
    {
        if (c.Home < 0 || c.Rank > 2) return null;
        int to = (c.Home + 1 + (int)InTurn(day * 2L + half, 4)) % _homes.Count;
        return to == c.Home ? null : _visits.GetOrAdd((c.Rank, to), k =>
        {
            int b = _homes[k.Whose].Building;
            if (!IsFamily(b)) return null;
            var (left, ahead) = k.Kind switch { 0 => (-0.85, 1.2), 1 => (-0.45, 2.1), _ => (-1.4, 2.0) };
            Spot at = By(b, left, Footprint.Of(_buildings[b].What, _buildings[b].Length).Depth / 2 + ahead, Math.PI - 0.25, "a neighbour's door");
            return at.Node >= 0 && _clear!.At(at.X, at.Y) > 0.3 ? at : null;
        });
    }

    /// <summary>A house has its dead beside the church, or behind it.</summary>
    private Spot? GraveOf(Citizen c)
    {
        if (c.Church is not { Building: >= 0 } church || c.Home < 0) return null;
        return _visits.GetOrAdd((9, c.Home), k =>
        {
            var (width, depth) = Footprint.Of(_buildings[church.Building].What);
            for (int tries = 0; tries < 4; tries++)
            {
                double side = H(k.Whose, 239, tries) < 0.5 ? 1 : -1;
                Spot at = By(church.Building, side * (width / 2 + 1.5 + 5 * H(k.Whose, 240, tries)), depth * (0.3 - 0.8 * H(k.Whose, 241, tries)), side * Math.PI / 2 + H(k.Whose, 242) - 0.5, "the churchyard");
                if (at.Node >= 0 && _clear!.At(at.X, at.Y) > 0.4) return at;
            }
            return null;
        });
    }
}
