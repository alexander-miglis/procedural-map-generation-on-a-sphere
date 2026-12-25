using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;

namespace PlanetGen.Core.Society.Warfare;

/// <summary>What soldiers and their companies are called.</summary>
internal static class WarNames
{
    private static readonly string[] Small =
    {
        "No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen",
        "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"
    };
    private static readonly string[] Tens = { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };

    /// <summary>A number under a hundred in words, small letters.</summary>
    public static string Number(int n) => Count(n).ToLowerInvariant();

    /// <summary>The same to begin a sentence with.</summary>
    public static string Count(int n)
        => n < 0 || n > 99 ? n.ToString() : n < 20 ? Small[n] : n % 10 == 0 ? Tens[n / 10] : $"{Tens[n / 10]}-{Small[n % 10].ToLowerInvariant()}";

    private static readonly string[] Shades = { "White", "Red", "Black", "Golden", "Blue", "Green", "Silver", "Grey" };
    private static readonly string[][] Beasts =
    {
        new[] { "Hart", "Boar", "Lion", "Hound", "Bear", "Falcon", "Swan", "Ram", "Rose", "Talbot", "Griffin", "Stag" },
        new[] { "Raven", "Wolf", "Bear", "Serpent", "Elk", "Hawk", "Walrus", "Axe" },
        new[] { "Lily", "Cockerel", "Greyhound", "Salamander", "Unicorn", "Lion", "Star", "Porcupine", "Ermine" },
        new[] { "Eagle", "Bear", "Bison", "Horse", "Falcon", "Wolf", "Lynx", "Sun" },
        new[] { "Bull", "Castle", "Lion", "Cross", "Eagle", "Pomegranate", "Lynx", "Tower" }
    };

    public static string Company(Culture culture, long seed)
    {
        string[] beasts = Beasts[(int)culture];
        string shade = Shades[(int)(Geo.Hash(seed, 11) * Shades.Length)], beast = beasts[(int)(Geo.Hash(seed, 12) * beasts.Length)];
        return culture switch
        {
            Culture.Norse => $"the {shade} {beast} Hird",
            Culture.Slavic => $"the Druzhina of the {shade} {beast}",
            Culture.Iberian => $"the Banner of the {shade} {beast}",
            _ => $"the Company of the {shade} {beast}"
        };
    }

    private static readonly string[][] Men =
    {
        new[] { "Wat", "Hob", "Adam", "Hugh", "Ralph", "Simon", "Piers", "Gilbert", "Roger", "Walter", "Geoffrey", "Will", "Robin", "Alan", "Jack", "Osbert", "Miles", "Perkin", "Edmund", "Giles" },
        new[] { "Ulf", "Ketil", "Orm", "Torstein", "Sigurd", "Hakon", "Bard", "Egil", "Gunnar", "Halvard", "Ivar", "Leif", "Roald", "Snorri", "Tormod", "Vebjorn", "Asgeir", "Kolbein", "Eystein", "Odd" },
        new[] { "Gaucher", "Perrin", "Thibaut", "Renaud", "Aubry", "Colin", "Enguerrand", "Foulques", "Guillot", "Hue", "Jehan", "Lambert", "Mahieu", "Odon", "Robinet", "Yvon", "Bertran", "Amaury", "Denis", "Gautier" },
        new[] { "Dobrynya", "Boris", "Ratibor", "Mstislav", "Yaropolk", "Stanimir", "Vlad", "Miroslav", "Bogdan", "Radek", "Zbigniew", "Lech", "Igor", "Sviatopolk", "Kazimir", "Nikita", "Danilo", "Vuk", "Milosh", "Gleb" },
        new[] { "Nuno", "Rodrigo", "Gonzalo", "Alvaro", "Fernan", "Martin", "Sancho", "Diego", "Lope", "Garcia", "Pero", "Ramiro", "Tello", "Suero", "Vasco", "Alfonso", "Inigo", "Bermudo", "Ordono", "Mendo" }
    };

    private static readonly string[][] Women =
    {
        new[] { "Joan", "Maud", "Alys", "Edith", "Isolde", "Cecily", "Agnes", "Marjory" },
        new[] { "Thora", "Sigrid", "Astrid", "Gudrun", "Ragnhild", "Hervor", "Ingrid", "Yrsa" },
        new[] { "Jehanne", "Perrette", "Aalis", "Mahaut", "Colette", "Ysabeau", "Margot", "Heloise" },
        new[] { "Olga", "Milena", "Zorya", "Vasilisa", "Dobrava", "Ludmila", "Yaroslava", "Nastasya" },
        new[] { "Urraca", "Elvira", "Ximena", "Sancha", "Mencia", "Teresa", "Leonor", "Aldonza" }
    };

    private static readonly string[][] Bynames =
    {
        new[] { "Carter", "Fletcher", "Attwood", "Miller", "Long", "Reed", "Thatcher", "Cooper", "Hayward", "Strong", "Marsh", "Turner", "Webb", "Sharp", "Underhill", "Fuller" },
        new[] { "the Red", "Half-Hand", "Crookback", "the Quiet", "Ironside", "Salt-Beard", "the Far-Travelled", "Skinflint" },
        new[] { "le Roux", "le Fort", "Bras-de-Fer", "le Borgne", "Sans-Avoir", "Taillefer", "le Breton", "Malet", "Boniface", "Tournebeuf" },
        new[] { "the Bold", "Krivoy", "Medved", "the Long", "Sokol", "Volk", "the Left-Handed", "Koval" },
        new[] { "el Zurdo", "Calvo", "el Moreno", "Barbarroja", "Cabeza", "el Bravo", "Mudo", "Sin Miedo" }
    };

    public static string Person(Culture culture, bool woman, string town, long seed)
    {
        double H(int k) => Geo.Hash(seed, k, 0x4A3E);
        static string Of(string[] from, double luck) => from[(int)(luck * from.Length)];
        int c = (int)culture;
        string first = Of(woman ? Women[c] : Men[c], H(1)), father = Of(Men[c], H(2));
        if (H(3) < 0.16) return $"{first} of {town}";
        if (H(3) < 0.5) return $"{first} {Of(Bynames[c], H(4))}";
        return culture switch
        {
            Culture.Norse => first + " " + father + (woman ? "sdottir" : "sson"),
            Culture.Slavic => first + " " + father.TrimEnd('a', 'o') + (woman ? "ovna" : "ovich"),
            Culture.Iberian => first + " " + father.TrimEnd('o', 'a', 'e') + "ez",
            Culture.French => $"{first} de {town}",
            _ => $"{first} {Of(Bynames[c], H(4))}"
        };
    }

    private static readonly string[] Tempers =
    {
        "Steady, and slow to anger.", "Hot-headed; has been put in the stocks for it.", "Cheerful in any weather.", "Says little and misses nothing.",
        "Homesick, and hides it badly.", "Brags of battles that others remember differently.", "Prays before every meal and twice before a fight.",
        "Never without dice.", "Kind to horses, short with people.", "Brave, or has not yet thought about it.", "Counts the days to the end of the term.",
        "Sings on the march, not well.", "Grumbles, and is always first up.", "Careful with money and careless with everything else.",
        "Afraid of the dark, and takes the night watch anyway.", "Would rather talk than fight, and is good at both."
    };

    public static string Temper(long seed) => Tempers[(int)(Geo.Hash(seed, 5, 0x4A3E) * Tempers.Length)];

    private static readonly string[] Afterwards =
    {
        "Served out the term and went home to the plough.", "Took the pay owed and opened a tavern that did badly.", "Signed on again under another banner.",
        "Married a miller's child and never marched again.", "Went on pilgrimage and did not come back.", "Rose to sergeant in a bigger town.",
        "Was let go with a bad knee and a good story.", "Joined the town watch, for the sake of a dry bed.", "Took ship as a guard and settled overseas."
    };

    public static string Afterward(long seed) => Afterwards[(int)(Geo.Hash(seed, 6, 0x4A3E) * Afterwards.Length)];
}
