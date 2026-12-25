using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;

namespace PlanetGen.Core.Society;

/// <summary>What merchants and their ships are called, in the manner of their people.</summary>
public static class TradeNames
{
    private sealed record Tongue(string[] Men, string[] Women, Func<Func<int, double>, bool, string, string> Byname,
                                 string Male, string Female, string[] SaintsHe, string[] SaintsShe, string[] Ships);

    private static readonly string[] EnglishTrades = { "Mercer", "Draper", "Chapman", "Woolman", "Carter", "Vintner", "Chandler", "Fuller", "Webb", "Cooper", "Salter", "Skinner" };
    private static readonly string[] FrenchNames = { "le Roux", "le Drapier", "Marchand", "le Riche", "Boucher", "le Saunier", "Mercier", "le Blanc", "Pelletier", "Tonnelier" };
    private static readonly string[] SlavicBynames = { "Kupets", "Bogatyi", "Rybnikov", "Solyanik", "Medovar", "Kozhevnik", "Bely", "Skornyak" };

    private static readonly Tongue[] Tongues =
    {
        new(new[] { "Thomas", "William", "John", "Richard", "Geoffrey", "Walter", "Hugh", "Roger", "Ralph", "Simon", "Adam", "Gilbert" },
            new[] { "Alice", "Margery", "Agnes", "Joan", "Emma", "Maud", "Isolde", "Cecily" },
            (h, _, home) => h(1) < 0.55 ? Pick(EnglishTrades, h(2)) : "of " + home,
            "Saint", "Saint", new[] { "George", "Edmund", "Cuthbert", "Nicholas", "Swithin" }, new[] { "Hilda", "Bride", "Margaret", "Katherine" },
            new[] { "Trinity", "Maudelayne", "Grace Dieu", "Good Pilgrim", "Christopher", "Rose", "White Hart", "Peter and Paul", "Blithe", "Swan", "Gabriel" }),
        new(new[] { "Olaf", "Sigurd", "Harald", "Eirik", "Knut", "Leif", "Torstein", "Gunnar", "Ivar", "Ketil", "Haakon", "Orm" },
            new[] { "Astrid", "Gudrun", "Ragnhild", "Sigrid", "Ingrid", "Thora" },
            (h, woman, _) => Genitive(Pick(new[] { "Olaf", "Sigurd", "Harald", "Eirik", "Knut", "Leif", "Torstein", "Gunnar", "Ivar", "Ketil", "Haakon", "Orm" }, h(2))) + (woman ? "dottir" : "son"),
            "Saint", "Saint", new[] { "Olaf", "Hallvard", "Magnus", "Nikolas", "Erik" }, new[] { "Sunniva", "Birgitta", "Karin" },
            new[] { "Sea Mare", "Long Serpent", "Raven", "Bear of the Waves", "Reindeer", "Wave Goat", "Sea Bird", "Crane", "Bison", "North Star", "Halfmoon" }),
        new(new[] { "Jehan", "Guillaume", "Pierre", "Robert", "Etienne", "Gautier", "Raoul", "Philippe", "Thibaut", "Colin", "Jacques", "Renaud" },
            new[] { "Jehanne", "Marguerite", "Alix", "Perrette", "Blanche", "Isabeau" },
            (h, _, home) => h(1) < 0.6 ? Pick(FrenchNames, h(2)) : (IsVowel(Plain(home)[0]) ? "d'" : "de ") + Plain(home),
            "Saint", "Sainte", new[] { "Denis", "Martin", "Michel", "Malo", "Louis", "Yves" }, new[] { "Anne", "Catherine", "Genevieve", "Marie" },
            new[] { "Belle Marie", "Fleur de Lys", "Esperance", "Bonne Aventure", "Licorne", "Notre Dame", "Coq d'Or", "Madeleine", "Rose des Vents" }),
        new(new[] { "Sadko", "Ivan", "Mikhail", "Boris", "Yuri", "Vasili", "Gleb", "Dmitri", "Afanasy", "Fyodor", "Stepan", "Luka" },
            new[] { "Marfa", "Olga", "Anna", "Yelena", "Darya", "Ksenia" },
            (h, woman, _) => h(1) < 0.7 ? Pick(new[] { "Ivanov", "Mikhailov", "Borisov", "Petrov", "Stepanov", "Fyodorov", "Romanov", "Danilov", "Semyonov" }, h(2)) + (woman ? "na" : "ich") : Pick(SlavicBynames, h(2)),
            "Saint", "Saint", new[] { "Nikola", "Boris", "Georgi", "Ilya", "Andrei" }, new[] { "Olga", "Paraskeva", "Varvara" },
            new[] { "Falcon", "Firebird", "Sturgeon", "White Swan", "Golden Cockerel", "Archangel", "Mother Volna", "Sea King", "Sable", "Bogatyr" }),
        new(new[] { "Pero", "Garcia", "Alfonso", "Rodrigo", "Diego", "Martin", "Lope", "Gonzalo", "Jaume", "Ramon", "Fernando", "Nuno" },
            new[] { "Ines", "Urraca", "Leonor", "Beatriz", "Teresa", "Elvira" },
            (h, _, home) => h(1) < 0.65 ? Pick(new[] { "Martinez", "Gonzalez", "Perez", "Lopez", "Sanchez", "Ruiz", "Fernandez", "Dias", "Nunes", "Ferrer" }, h(2)) : "de " + Plain(home),
            "San", "Santa", new[] { "Telmo", "Jorge", "Pedro", "Vicente", "Juan" }, new[] { "Maria", "Clara", "Barbara", "Lucia", "Catalina" },
            new[] { "Estrella", "Gaviota", "Buena Ventura", "Concepcion", "Paloma", "Trinidad", "Esperanza", "Golondrina", "Dos Hermanos" })
    };

    private static Tongue Of(Culture people) => Tongues[(int)people % Tongues.Length];

    /// <summary>Somebody who trades on their own account. One in seven is a woman, most of them widows with the business in hand.</summary>
    /// <param name="key">Any number; the same one is always the same person.</param>
    /// <param name="home">Where they live, for those who are called after it.</param>
    public static (string Name, bool Woman) Merchant(Culture people, long key, string home)
    {
        Tongue t = Of(people);
        double H(int c) => Geo.Hash(key, 0x3E7C, c);
        bool woman = H(5) < 0.14;
        return ($"{Pick(woman ? t.Women : t.Men, H(0))} {t.Byname(H, woman, home)}", woman);
    }

    /// <summary>A ship's name. Those of one people on one lane are all different until the names run out.</summary>
    /// <param name="people">Whose ship it is.</param>
    /// <param name="line">The lane it sails, or any other number they should be different within.</param>
    /// <param name="k">Which ship.</param>
    public static string Ship(Culture people, long line, int k)
    {
        Tongue t = Of(people);
        int he = t.SaintsHe.Length, she = t.SaintsShe.Length, all = he + she + t.Ships.Length;
        // Seven has nothing in common with any of the lengths, so this goes through the whole list.
        int i = (int)((Geo.Hash(line, 0x51E9) * all + 7L * k) % all);
        return i < he ? $"{t.Male} {t.SaintsHe[i]}" : i < he + she ? $"{t.Female} {t.SaintsShe[i - he]}" : t.Ships[i - he - she];
    }

    /// <summary>A place's name without the "North" or "Old" that tells it from its namesakes.</summary>
    internal static string Plain(string place) => place[(place.LastIndexOf(' ') + 1)..];

    private static T Pick<T>(T[] from, double at) => from[Math.Min((int)(at * from.Length), from.Length - 1)];

    private static string Genitive(string name) => name.EndsWith('s') ? name : name + "s";

    private static bool IsVowel(char c) => "AEIOUaeiou".Contains(c);

    // ---------------------------------------------------------------- great routes

    /// <summary>What a great route is called after what it carries: by land first, by sea after.</summary>
    internal static (string[] Land, string[] Sea) RouteNames(Good good) => good switch
    {
        Good.Grain => (new[] { "Corn Road", "Harvest Way" }, new[] { "Corn Passage", "Granary Run" }),
        Good.Flour => (new[] { "Millers' Way" }, new[] { "Millers' Passage" }),
        Good.Ale => (new[] { "Brewers' Road" }, new[] { "Brewers' Passage" }),
        Good.Wine => (new[] { "Wine Road", "Vintners' Way" }, new[] { "Wine Passage", "Vintage Run" }),
        Good.OliveOil => (new[] { "Oil Road", "Olive Way" }, new[] { "Oil Passage" }),
        Good.SaltFish => (new[] { "Herring Road", "Lenten Way" }, new[] { "Herring Run", "Stockfish Passage" }),
        Good.Salt => (new[] { "Salt Road", "White Way" }, new[] { "Salt Passage", "Bay Salt Run" }),
        Good.Honey => (new[] { "Amber Road", "Candle Way" }, new[] { "Amber Passage", "Beeswax Run" }),
        Good.Spices => (new[] { "Spice Road", "Pepper Way" }, new[] { "Spice Passage", "Pepper Run" }),
        Good.Wool => (new[] { "Wool Way", "Fleece Road" }, new[] { "Wool Passage", "Staple Run" }),
        Good.Cloth => (new[] { "Drapers' Road", "Scarlet Way" }, new[] { "Cloth Passage", "Drapers' Run" }),
        Good.Linen => (new[] { "Flax Road", "Linen Way" }, new[] { "Linen Passage" }),
        Good.Silk => (new[] { "Silk Road", "Mulberry Way" }, new[] { "Silk Passage", "Mulberry Run" }),
        Good.Dyes => (new[] { "Woad Road", "Madder Way" }, new[] { "Scarlet Passage" }),
        Good.Furs => (new[] { "Sable Road", "Ermine Way" }, new[] { "Fur Passage", "Sable Run" }),
        Good.Hides => (new[] { "Tanners' Road", "Oxhide Way" }, new[] { "Hide Passage" }),
        Good.Timber => (new[] { "Timber Road" }, new[] { "Mast Passage", "Oak Run" }),
        Good.Tar => (new[] { "Tar Road" }, new[] { "Pitch Passage" }),
        Good.Stone => (new[] { "Masons' Way" }, new[] { "Stone Passage" }),
        Good.Iron => (new[] { "Iron Road", "Smiths' Way" }, new[] { "Iron Passage" }),
        Good.Copper => (new[] { "Copper Road", "Red Way" }, new[] { "Copper Passage" }),
        Good.Silver => (new[] { "Silver Road", "Miners' Way" }, new[] { "Silver Passage", "Treasure Run" }),
        Good.Tools => (new[] { "Armourers' Road", "Cutlers' Way" }, new[] { "Steel Passage" }),
        Good.Pottery => (new[] { "Potters' Way" }, new[] { "Potters' Passage" }),
        Good.Books => (new[] { "Scholars' Road" }, new[] { "Scholars' Passage" }),
        Good.Horses => (new[] { "Horse Road", "Drovers' Way" }, new[] { "Horse Passage" }),
        _ => (new[] { "Merchants' Road" }, new[] { "Merchants' Passage" })
    };
}
