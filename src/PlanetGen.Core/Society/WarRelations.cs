using PlanetGen.Core.Landscape;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>How two realms stand to each other, from worst to best.</summary>
public enum Relation : byte { War, Uneasy, Peace, Allied }

/// <param name="Kind">How they stand.</param>
/// <param name="Since">The day it began. For what has lasted longer than anybody remembers, the day memory begins.</param>
/// <param name="Sentence">The same for a chronicle.</param>
public readonly record struct Standing(Relation Kind, int Since, string Sentence);

/// <summary>
/// War and peace. Every pair of realms has a humour that wanders over the months, from a hash of the pair;
/// how low it has to sink before they fight depends on whether a road runs from one into the other.
/// </summary>
internal sealed class WarRelations
{
    /// <summary>Days between one turn of the humour and the next, and as far back as anyone looks for a beginning.</summary>
    private const double Season = 110;
    private const int Memory = 900;

    private static readonly string[] Quarrels =
    {
        "the tolls on the border roads", "a ship taken in harbour", "the hand of an heiress", "a boundary stone moved by night",
        "the grazing on the high pastures", "a debt that neither side denies and neither will pay", "a murdered envoy",
        "who may crown whom", "the fishing in the straits", "a bridge burnt in their fathers' time", "a runaway bishop",
        "the salt road", "an insult at a wedding", "the wardship of a boy king", "a lawsuit about a wood"
    };

    private readonly Civilization.Civilization _people;
    private readonly HashSet<(int, int)> _bordering = new();

    public WarRelations(Civilization.Civilization people)
    {
        _people = people;
        foreach (var road in people.Roads)
        {
            int a = people.Settlements[road.From].Realm, b = people.Settlements[road.To].Realm;
            if (a != b && a >= 0 && b >= 0) _bordering.Add((Math.Min(a, b), Math.Max(a, b)));
        }
    }

    public bool Bordering(int a, int b) => _bordering.Contains((Math.Min(a, b), Math.Max(a, b)));

    public Relation Between(int a, int b, int day)
    {
        if (a == b || a < 0 || b < 0) return Relation.Peace;
        if (a > b) (a, b) = (b, a);
        long pair = a * 4099L + b;
        double at = day / Season + Geo.Hash(pair, 1, 0x57A2) * 7;
        long k = (long)Math.Floor(at);
        double from = Geo.Hash(pair, k, 0x57A3), to = Geo.Hash(pair, k + 1, 0x57A3), humour = from + (to - from) * Geo.Smooth(0.2, 0.8, at - k);
        return Bordering(a, b)
            ? humour < 0.42 ? Relation.War : humour < 0.58 ? Relation.Uneasy : humour < 0.86 ? Relation.Peace : Relation.Allied
            : humour < 0.10 ? Relation.War : humour < 0.26 ? Relation.Uneasy : humour < 0.93 ? Relation.Peace : Relation.Allied;
    }

    public Standing Of(int a, int b, int day)
    {
        Relation kind = Between(a, b, day);
        int since = day, step = 8;
        while (day - since < Memory && Between(a, b, since - step) == kind) since -= step;
        for (int i = 0; i < step && Between(a, b, since - 1) == kind && day - since < Memory; i++) since--;
        if (a < 0 || b < 0 || a >= _people.Realms.Count || b >= _people.Realms.Count) return new Standing(kind, since, "Nobody rules there.");
        string one = _people.Realms[a].Name, two = _people.Realms[b].Name;
        if (a == b) return new Standing(Relation.Peace, since, $"{one} is at peace with itself.");
        // The same war is about the same thing, whichever of the two is asked first.
        long war = Math.Min(a, b) * 4099L + Math.Max(a, b);
        string over = Quarrels[(int)(Geo.Hash(war, since, 0x57A4) * Quarrels.Length)], length = Span(day - since);
        string sentence = kind switch
        {
            Relation.War => day - since < 14 ? $"{one} and {two} have gone to war over {over}." : $"{one} and {two} have been at war {length}, over {over}.",
            Relation.Uneasy => $"{one} and {two} watch each other across the border; there is talk of {over}.",
            Relation.Allied => $"{one} and {two} are sworn allies, and have been {length}.",
            _ => day - since < 30 ? $"{one} and {two} have made their peace." : $"{one} and {two} have been at peace {length}."
        };
        return new Standing(kind, since, sentence);
    }

    private static string Span(int days) => days switch
    {
        >= Memory => "as long as anyone can remember",
        >= 700 => "for two years",
        >= 330 => "for a year",
        >= 60 => $"for {WarNames.Number(days / 30)} months",
        >= 30 => "for a month",
        _ => $"for {WarNames.Number(Math.Max(2, days / 7))} weeks"
    };
}
