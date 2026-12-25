using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>Somebody as one would get to know them.</summary>
/// <param name="Nature">Two or three words on what they are like.</param>
/// <param name="Kin">Who they share a roof with.</param>
/// <param name="Now">What they are doing at this moment.</param>
/// <param name="Today">The day as they mean to spend it, with the hour of each.</param>
public sealed record Person(string Name, int Age, Role Role, string Trade, string Nature, string Home, string Kin, string Now, IReadOnlyList<(double Hour, string What)> Today, string Week);

public sealed partial class TownLife
{
    public string NameOf(Citizen c)
    {
        string given = PersonNames.Given(Place.Culture, c.Woman, _key ^ c.Index);
        if (c.Living == Living.Cloister) return "Brother " + given;
        string family = PersonNames.Family(Place.Culture, _key ^ (c.Home < 0 ? 900_000L + c.Index : c.Home), c.Woman);
        // Under an inn's or a palace's roof everybody has a name of their own.
        if (c.Home >= 0 && !IsHouse(_buildings[_homes[c.Home].Building].What)) family = PersonNames.Family(Place.Culture, _key ^ (700_000L + c.Index), c.Woman);
        return c.Role == Role.Priest ? $"Father {given}" : $"{given} {family}";
    }

    public Person? Who(long who, WorldTime now)
    {
        if (!Knows(who)) return null;
        Citizen c = _people[(int)(who & 0xFFFFFF)];
        double local = Local(now);
        int day = DayAt(local);
        var plan = new Itinerary(this);
        PlanDay(c, day, now.Pace, plan);

        var today = new List<(double, string)>();
        foreach (Leg leg in plan.Legs)
            if (today.Count == 0 || today[^1].Item2 != leg.Why) today.Add((WorldTime.HourOf(Math.Max(leg.Arrive, day * 24.0 + Dawn)), leg.Why));

        Leg at = LegAt(c, local, now.Pace).Leg;
        string doing = local >= at.Arrive ? at.To.Indoors || at.Why.Contains(at.To.Name) || at.To.Name is "home" or "the street" || at.Game?.Kind == Play.Doll ? at.Why : at.Game != null ? $"{at.Why} {(at.To.Name.StartsWith("the step") ? "on" : at.Game.Kind is Play.Flock or Play.Crows ? "in" : at.Game.Kind is Play.Lesson or Play.Choir ? "by" : "on")} {at.To.Name}" : $"{at.Why}, by {at.To.Name}"
            : at.Going == Doing.Run ? at.Why : $"on the way {(at.To == c.House ? "home" : "to " + at.To.Name)}: {at.Why}";

        if (at.Game is { Players: > 1 } game && local >= at.Arrive) doing += Company(c, game);

        return new Person(NameOf(c), c.Age, c.Role, c.Trade, NatureOf(c), HomeOf(c), KinOf(c), doing, today, WeekOf(c));
    }

    /// <summary>With whom somebody is at it: two of them by name, and how many more there are.</summary>
    private string Company(Citizen c, Game game)
    {
        string Given(int i) => PersonNames.Given(Place.Culture, _people[i].Woman, _key ^ i);
        int teacher = game.Kind is Play.Lesson or Play.Choir ? game.Who[0] : -1;
        if (teacher == c.Index) return $", {game.Players - 1} of them";
        if (teacher >= 0) return $", from {NameOf(_people[teacher])}, with {game.Players - 2} others";
        var others = game.Who.Where(i => i != c.Index).ToList();
        return " with " + (others.Count == 1 ? Given(others[0]) : others.Count == 2 ? $"{Given(others[0])} and {Given(others[1])}" : $"{Given(others[0])}, {Given(others[1])} and {(others.Count == 3 ? Given(others[2]) : $"{others.Count - 2} more")}");
    }

    private static string NatureOf(Citizen c)
    {
        var words = new List<string>();
        foreach (Temper t in Enum.GetValues<Temper>())
            if (t != Temper.None && c.Is(t) && !(t == Temper.FondOfDrink && c.Age < Grown)) words.Add(t switch { Temper.FondOfDrink => "fond of a drink", Temper.HotTempered => "hot-tempered", Temper.Early => "up with the lark", Temper.Late => "never up before the sun", Temper.Gossip => "a gossip", _ => t.ToString().ToLowerInvariant() });
        if (words.Count == 0) return "keeps to the middle of the road";
        return words.Count == 1 ? words[0] : string.Join(", ", words.Take(words.Count - 1)) + " and " + words[^1];
    }

    private string HomeOf(Citizen c)
    {
        if (c.Home < 0) return $"sleeps in {c.House.Name}";
        int building = _homes[c.Home].Building;
        Structure what = _buildings[building].What;
        if (!IsHouse(what)) return $"lives at {Called(what)}";
        if (Place.Kind <= PlaceKind.Hamlet) return $"lives in {Name}";
        // Those along one stretch of street give the same name to it.
        long street = (long)Math.Floor(c.House.X / 90) * 4096 + (long)Math.Floor(c.House.Y / 90);
        return $"lives in {PersonNames.Street(Place.Culture, _key ^ street)}, {Name}";
    }

    private string KinOf(Citizen c)
    {
        if (c.Home < 0) return "nobody that anyone knows of";
        List<int> members = _homes[c.Home].Members;
        if (!IsHouse(_buildings[_homes[c.Home].Building].What)) return $"{members.Count - 1} others under that roof";
        if (members.Count == 1) return "lives alone";
        int me = members.IndexOf(c.Index);
        var kin = new List<string>();
        for (int k = 0; k < members.Count && kin.Count < 6; k++)
        {
            if (k == me) continue;
            Citizen o = _people[members[k]];
            string name = PersonNames.Given(Place.Culture, o.Woman, _key ^ o.Index);
            bool young = o.Age < Math.Min(_people[members[0]].Age, 200) - 14;
            string what = me <= 1 && k <= 1 ? o.Woman == c.Woman ? o.Woman ? "sister" : "brother" : o.Woman ? "wife" : "husband"
                : me <= 1 ? o.Role == Role.Servant && o.Trade == "servant" ? "servant" : young ? o.Woman ? "daughter" : "son" : o.Woman ? "mother" : "father"
                : k <= 1 ? c.Trade == "servant" ? o.Woman ? "mistress" : "master" : c.Age < o.Age - 14 ? o.Woman ? "mother" : "father" : o.Woman ? "daughter" : "son"
                : "of the same house";
            if (what is "mother" or "father" && kin.Exists(q => q.EndsWith($"({what})"))) what += "-in-law";
            kin.Add($"{name} ({what})");
        }
        return string.Join(", ", kin);
    }

    private static string WeekOf(Citizen c) => c.Living switch
    {
        Living.Gate or Living.Patrol => $"on the watch every day from {(c.Shift == 0 ? "six till two" : c.Shift == 1 ? "two till ten" : "ten at night till six")}",
        Living.Beg => "one day is like another",
        Living.Steal => "keeps no regular hours",
        Living.Cloister or Living.Altar => "keeps the hours, and says mass on Sunday",
        Living.Stall => "market on Wednesday and Saturday, church on Sunday",
        Living.Field => "in the fields Monday to Saturday, church on Sunday",
        Living.Play => c.School >= 0 ? "lessons every morning but Sunday, and church then" : c.Age < 8 ? "no cares yet" : "a hand with the beasts, the water and the wood, and the rest of the day to play",
        Living.Apprentice => "at the master's side Monday to Saturday, church on Sunday",
        Living.Urchin => "nobody asks where they have been",
        Living.Rest => "earned their rest",
        Living.Leisure => "does as they please",
        Living.House => "market on Wednesday and Saturday, church on Sunday",
        _ => "works Monday to Saturday" + (c.Is(Temper.Pious) ? ", church on Sunday and some mornings" : c.Church != null ? ", church on Sunday" : "") + (c.Is(Temper.FondOfDrink) && c.Tavern != null ? ", the inn most evenings" : "")
    };

    // ---------------------------------------------------------------- smoke

    /// <summary>
    /// How much of a fire a building has going, 0..1: under a pot when its household cooks, and in the
    /// hearth when it is cold and somebody is up.
    /// </summary>
    /// <param name="building">Its place in the list the town was made from.</param>
    /// <param name="chill">0 on a mild day .. 1 in hard frost.</param>
    public double Hearth(int building, WorldTime now, double chill)
    {
        if (building < 0 || building >= _buildings.Count) return 0;
        double local = Local(now), hour = WorldTime.HourOf(local);
        int day = WorldTime.DayOf(local), home = HomeIn(building);
        Structure what = _buildings[building].What;
        double Between(double from, double to, double soft = 0.2) => Geo.Smooth(from - soft, from + soft, hour) * (1 - Geo.Smooth(to - soft, to + soft, hour));

        double fire = 0;
        if (what == Structure.Smithy) fire = WorldTime.WeekdayOf(day) == Weekday.Sunday ? 0 : Between(6.5, 18);
        else if (home >= 0)
        {
            bool great = !IsHouse(what);
            for (int k = 0; k < 3; k++)
            {
                if (k == 0 && !great && H(home, 160, day) < 0.45) continue;      // bread and ale will do
                var (from, to) = Meal(home, k);
                fire = Math.Max(fire, (k == 0 ? 0.5 : k == 1 ? 0.85 : 1) * Between(from, to));
            }
            if (great && what != Structure.Church && what != Structure.Chapel) fire = Math.Max(fire, 0.55 * Between(7, 22));
            if (_homes[home].Members.Exists(i => _people[i].Role == Role.Baker)) fire = Math.Max(fire, Between(3.3, 10));
            if (what is Structure.Church or Structure.Chapel or Structure.Cathedral) fire *= 0.4;
        }
        else return 0;
        // First the evenings, then the whole day, and in a hard frost it is kept in overnight.
        double thrift = 0.12 * (H(building, 161) - 0.5);
        fire = Math.Max(fire, 0.75 * Geo.Smooth(0.22, 0.4, chill + thrift) * Between(16.5, 22, 0.5));
        fire = Math.Max(fire, 0.7 * Geo.Smooth(0.42, 0.65, chill + thrift) * Between(5.8, 22, 0.5));
        fire = Math.Max(fire, 0.35 * Geo.Smooth(0.7, 0.9, chill + thrift));
        return fire;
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
