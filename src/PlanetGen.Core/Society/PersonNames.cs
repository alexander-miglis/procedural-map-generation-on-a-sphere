using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;

namespace PlanetGen.Core.Society;

/// <summary>What people are called, in the manner of the country, and what they call their streets.</summary>
public static class PersonNames
{
    private sealed record Tongue(string[] Men, string[] Women, string[] Families, string[] StreetFirst, string[] StreetLast);

    private static string[] Words(string all) => all.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static readonly Tongue English = new(
        Words("John William Thomas Richard Robert Henry Walter Roger Hugh Ralph Adam Simon Geoffrey Gilbert Peter Edmund Alan Stephen Nicholas Matthew Philip Osbert Wat Hob Piers Giles Miles Godric Edwin Alfred Cuthbert Ned Tobias Martin Laurence Bartholomew"),
        Words("Alice Matilda Agnes Margaret Joan Isabel Emma Beatrice Cecily Edith Elizabeth Juliana Mabel Avice Amice Hawise Rose Marjory Sybil Lettice Edda Godiva Ellen Katherine Lucy Petronilla Maud Winifred Annis Tibby Mary Sabina"),
        Words("Smith Miller Baker Cooper Fletcher Turner Weaver Webb Fuller Tanner Carter Chandler Thatcher Mason Shepherd Hayward Reeve Cook Butcher Wright Walker Potter Sawyer Ward Fisher Archer Bowyer Glover Tyler Saddler Attwood Hill Brook Green Marsh Ford Wells Underhill Blackwood Redhead Longfellow Drinkwater Goodman Lightfoot Whitlock Pike Crane Fox Rowe Barlow Hobbs Tull"),
        Words("Baker Tanner Fuller Butcher Cooper Mill Church Castle Silver Bread Fish Swine Friar Candle Rope Hay Wool Honey Pudding Cloister"), Words("Street Lane Row Gate Way Alley"));

    private static readonly Tongue Norse = new(
        Words("Erik Harald Olaf Sven Leif Gunnar Bjorn Ivar Knut Ragnar Sigurd Thorstein Ulf Hakon Arne Asmund Bard Egil Einar Finn Grim Halvard Ketil Magnus Orm Rolf Snorri Steinar Toke Torbjorn Vagn Trygve Skuli Kari Audun Hallvard"),
        Words("Astrid Gudrun Ingrid Sigrid Thora Helga Freydis Ragnhild Gunnhild Solveig Asa Aud Bergljot Dalla Estrid Gro Hallgerd Hild Inga Jorunn Liv Ragna Signe Siv Thyra Tove Tordis Unn Yrsa Ylva Gyda Randi"),
        Words(""),
        Words("Skinner Smed Fisk Kirke Skole Torv Sild Humle Borg Kors Reber Garver Munke Vognmager Brygger Salt Ravn Bryggen Pile Strand"), Words("gata stredet gangen veiten smuget"));

    private static readonly Tongue French = new(
        Words("Jean Guillaume Pierre Robert Henri Philippe Raoul Hugues Gautier Thibaut Etienne Louis Charles Gilles Renaud Baudouin Arnaud Bertrand Colin Denis Enguerrand Foulques Geoffroy Jacques Mathieu Nicolas Olivier Perrin Richard Simon Thierry Yves Martin Lambert Amaury Gaston"),
        Words("Jeanne Marie Alix Marguerite Agnes Isabeau Blanche Catherine Mahaut Aelis Beatrix Clemence Denise Eleonore Emeline Guillemette Helene Heloise Hersent Jacqueline Laurence Lucette Mathilde Nicolette Perrette Petronille Richilde Sibylle Yolande Colette Margot Adele"),
        Words("Lefevre Boulanger Mercier Fournier Charpentier Meunier Tisserand Tonnelier Masson Berger Boucher Chevalier Clerc Couturier Dubois Dupont Dumoulin Duval Forestier Gaultier Lambert Langlois Leblanc Legrand Lemaire Leroux Marchand Moreau Pelletier Petit Potier Rousseau Savetier Tavernier Tessier Vasseur Beaumont Fontaine Laroche Delacroix"),
        Words("Boulangers Tanneurs Bouchers Tisserands Orfevres Tonneliers Drapiers Forgerons Potiers Chapeliers Changeurs Pelletiers Cordeliers Jacobins Teinturiers Verriers"), Words("Rue Ruelle Allee Montee"));

    private static readonly Tongue Slavic = new(
        Words("Ivan Vasily Dmitri Mikhail Boris Yaroslav Vladimir Oleg Igor Gleb Mstislav Fyodor Grigory Nikita Kuzma Danilo Bogdan Miroslav Vsevolod Rostislav Stepan Timofey Yuri Zdislav Wojciech Kazimir Stanislav Prokop Radim Dobrynya Sadko Matvey Luka Foma Yegor Pavel"),
        Words("Olga Anna Maria Yelena Irina Darya Marfa Vasilisa Lyubava Milena Ludmila Dobrava Zofia Jadwiga Bozena Vera Nadezhda Praskovya Agafya Ulyana Tatiana Ksenia Fedora Zlata Yaroslava Predslava Malusha Rada Stana Katarzyna Hana Varvara"),
        Words("Kuznetsov Melnikov Goncharov Kozhev Plotnikov Rybakov Pastukhov Popov Volkov Medvedev Orlov Sokolov Zaitsev Lisitsyn Morozov Belov Chernov Ryzhov Kovalsky Mlynarsky Dubrovin Lesnik Bereznik Ozerov Polyansky Gorsky Ruchyev Tkachev Bondarev Skorokhod Kalashnik Medovar"),
        Words("Goncharnaya Kuznechnaya Kozhevennaya Rybnaya Torgovaya Khlebnaya Polevaya Zamkovaya Mostovaya Solyanaya Lugovaya Nikolskaya Pokrovskaya Varvarka Bolotnaya Lesnaya"), Words("Street Lane"));

    private static readonly Tongue Iberian = new(
        Words("Juan Pedro Alfonso Fernando Diego Rodrigo Garcia Sancho Ramiro Alvaro Gonzalo Martin Lope Nuno Tomas Bernardo Jaime Pere Ramon Arnau Bartolome Domingo Esteban Fadrique Gil Inigo Jorge Lucas Manuel Miguel Pascual Rui Vasco Tello Yago Enrique"),
        Words("Maria Isabel Leonor Beatriz Teresa Urraca Elvira Sancha Constanza Ines Catalina Juana Mencia Blanca Aldonza Berenguela Brianda Clara Estefania Gracia Jimena Lucia Marina Mayor Oria Petronila Sol Toda Violante Yolanda Elisenda Guiomar"),
        Words("Herrero Molinero Zapatero Carpintero Tejedor Pastor Pescador Panadero Cantero Tonelero Alfarero Escudero Sastre Guerrero Caballero Fernandez Rodriguez Gonzalez Lopez Martinez Sanchez Perez Gomez Diaz Alvarez Ruiz Navarro Serrano Castillo Torres Rivera Delgado Rubio Moreno Prieto Vega Campos Fuentes Iglesias Olivares"),
        Words("Herreros Curtidores Plateros Tejedores Panaderos Alfareros Cordoneros Toneleros Carniceros Pescadores Naranjos Olivo Santiago Merced Sol Agua Reyes Monjas"), Words("Calle Callejon Cuesta Travesia"));

    private static Tongue Of(Culture culture) => culture switch
    {
        Culture.Norse => Norse, Culture.French => French, Culture.Slavic => Slavic, Culture.Iberian => Iberian, _ => English
    };

    private static string Pick(string[] from, long seed, long which) => from[(int)(Geo.Hash(seed, which, 501) * from.Length)];

    /// <param name="person">Somebody's own number.</param>
    public static string Given(Culture culture, bool woman, long person) => Pick(woman ? Of(culture).Women : Of(culture).Men, person, 1);

    /// <summary>A family's name; in the north everybody is somebody's child instead.</summary>
    public static string Family(Culture culture, long household, bool woman)
    {
        Tongue t = Of(culture);
        if (culture == Culture.Norse)
        {
            string father = Pick(t.Men, household, 2);
            return father + (father[^1] == 's' ? "" : "s") + (woman ? "dottir" : "son");
        }
        string name = Pick(t.Families, household, 2);
        if (culture != Culture.Slavic || !woman) return name;
        return name.EndsWith("sky") ? name[..^1] + "aya" : name[^1] is 'v' or 'n' ? name + "a" : name;
    }

    public static string Street(Culture culture, long street)
    {
        Tongue t = Of(culture);
        string first = Pick(t.StreetFirst, street, 3), last = Pick(t.StreetLast, street, 4);
        return culture switch
        {
            Culture.Norse => last == "gangen" ? first + "gangen" : first + last,
            Culture.French => $"{last} des {first}",
            Culture.Iberian => first is "Santiago" or "Merced" or "Sol" or "Agua" ? $"{last} de{(first is "Santiago" ? "" : first == "Sol" ? "l" : " la")} {first}" : $"{last} de los {first}",
            _ => $"{first} {last}"
        };
    }
}
