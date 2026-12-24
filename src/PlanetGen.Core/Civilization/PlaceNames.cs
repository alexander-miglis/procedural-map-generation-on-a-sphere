using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Civilization;

/// <summary>
/// Names places in the manner of their realm. A stem and an ending is how most old place names were
/// made, and the ending usually says what was there, so a ford is only called one on a river.
/// </summary>
public sealed class PlaceNames
{
    private sealed record Tongue(
        string[] Stems, string[] Inland, string[] River, string[] Coast, string[] High, string[] Lands);

    private static readonly Tongue[] Tongues =
    {
        new(new[] { "Ash", "Wex", "Hart", "Thorn", "Alder", "Win", "Stan", "Brom", "Elm", "Hollo", "King", "Marl", "Oak", "Raven", "Shel", "Whit", "Black", "Fair", "Grim", "Col", "Dun", "Ever", "Har", "Lang", "Mal", "Pem", "Rock", "Sel", "Til", "Wor" },
            new[] { "ton", "ham", "ley", "worth", "field", "stead", "bury", "wick", "den", "combe" },
            new[] { "ford", "bridge", "brook", "well", "water", "bourne" },
            new[] { "mouth", "haven", "port", "ness", "strand", "sea", "pool" },
            new[] { "fell", "crag", "tor", "down", "moor", "scar" },
            new[] { "shire", "mark", "land", "mere" }),
        new(new[] { "Skar", "Thor", "Hvit", "Ulf", "Bjorn", "Grav", "Sund", "Rost", "Stav", "Eld", "Frey", "Hav", "Jarl", "Kald", "Lang", "Nord", "Odd", "Rauf", "Sig", "Tryg", "Vest", "Asker", "Brand", "Drang" },
            new[] { "by", "heim", "gard", "stad", "torp", "rud", "tun" },
            new[] { "vad", "elv", "bru", "foss", "aa" },
            new[] { "vik", "havn", "sund", "nes", "holm", "fjord" },
            new[] { "fjell", "berg", "dal", "hamar" },
            new[] { "mark", "rike", "land", "gard" }),
        new(new[] { "Beau", "Mont", "Clair", "Vau", "Roche", "Bel", "Char", "Aig", "Bran", "Cour", "Dam", "Fon", "Gran", "Haut", "Lan", "Mar", "Nev", "Orl", "Per", "Riv", "Sau", "Tour", "Val", "Vern" },
            new[] { "ville", "court", "mont", "ac", "ain", "eval", "igny", "ence", "elle" },
            new[] { "pont", "rive", "gue", "fontaine", "eau" },
            new[] { "port", "mer", "greve", "havre", "anse" },
            new[] { "roc", "mont", "combe", "aiguille" },
            new[] { "ois", "aine", "ie", "ence" }),
        new(new[] { "Nov", "Star", "Bel", "Kras", "Vel", "Zlat", "Drag", "Rad", "Mir", "Bor", "Yar", "Tver", "Smol", "Lub", "Kam", "Grad", "Vish", "Zor", "Ost", "Pol", "Slav", "Cher" },
            new[] { "ograd", "ova", "itsa", "insk", "opol", "ets", "evo", "avin" },
            new[] { "obrod", "omost", "orek", "avod" },
            new[] { "omorsk", "ogavan", "obreg", "ozal" },
            new[] { "ogora", "ohorod", "okamen", "ovrh" },
            new[] { "ia", "avia", "zemlya", "ovina" }),
        new(new[] { "Alca", "Val", "Mont", "Cala", "Ribe", "Tor", "Sal", "Cor", "Mer", "Bada", "Cas", "Mar", "Oli", "Pal", "Se", "Ter", "Vil", "Zar", "Al", "Gran", "Lor", "Xer" },
            new[] { "vera", "dova", "manca", "goza", "tella", "lona", "nares", "rida", "mora", "cete" },
            new[] { "puente", "rio", "vado", "fuente" },
            new[] { "mar", "puerto", "bahia", "playa", "gata" },
            new[] { "sierra", "pena", "alto", "monte" },
            new[] { "ia", "onia", "encia", "dura" })
    };

    private readonly Rng _rng;
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);

    public PlaceNames(int seed) => _rng = new Rng(seed);

    public static int TongueCount => Tongues.Length;

    public string Realm(int tongue)
    {
        Tongue t = Tongues[tongue % Tongues.Length];
        return Unique(() => Join(Pick(t.Stems), Pick(t.Lands)));
    }

    public string Settlement(int tongue, bool coast, bool river, bool high)
    {
        Tongue t = Tongues[tongue % Tongues.Length];
        return Unique(() =>
        {
            string[] endings = t.Inland;
            if (_rng.NextDouble() < 0.6)
                endings = coast ? t.Coast : river ? t.River : high ? t.High : t.Inland;
            return Join(Pick(t.Stems), Pick(endings));
        });
    }

    private string Pick(string[] from) => from[_rng.NextInt(from.Length)];

    private string Unique(Func<string> make)
    {
        for (int i = 0; i < 12; i++)
        {
            string name = make();
            if (_taken.Add(name)) return name;
        }

        // Every tongue runs out in the end, and real ones cope the same way: by saying which one.
        string[] which = { "Upper", "Lower", "Old", "New", "Great", "Little", "East", "West", "North", "South", "Far", "Saint" };
        for (int i = 0; ; i++)
        {
            string name = $"{which[_rng.NextInt(which.Length)]} {make()}";
            if (_taken.Add(name) || i > 200) return name;
        }
    }

    private static string Join(string stem, string ending)
    {
        // "Bell" + "ley", "Alca" + "ac": drop a doubled letter or a clash of vowels at the joint.
        char last = char.ToLowerInvariant(stem[^1]), first = ending[0];
        bool clash = last == first || (IsVowel(last) && IsVowel(first));
        return clash ? stem + ending[1..] : stem + ending;
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';
}
