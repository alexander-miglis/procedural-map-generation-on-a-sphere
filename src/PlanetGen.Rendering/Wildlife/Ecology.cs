using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using static PlanetGen.Core.Generation.Biome;
using static PlanetGen.Rendering.Wildlife.Way;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>How a kind of animal spends its days, which decides how it is spread and moved.</summary>
public enum Way : byte
{
    /// <summary>In the open, and seen from afar.</summary>
    Band,
    /// <summary>Small or shy, met with at close quarters.</summary>
    Small,
    /// <summary>Birds on the ground, by the water and on it.</summary>
    Fowl,
    /// <summary>Birds that circle, on still wings for the most part.</summary>
    Soarer,
    /// <summary>Birds that cross the sky together.</summary>
    Flight,
    /// <summary>On a beach in numbers.</summary>
    Colony,
    /// <summary>From flower to flower.</summary>
    Flutter,
    /// <summary>Small fish in open water, all of one mind.</summary>
    Shoal,
    /// <summary>Fish that stay by their stretch of the sea floor.</summary>
    Reef,
    /// <summary>On the sea floor itself.</summary>
    Bottom,
    /// <summary>Large things on a long way through open water.</summary>
    Roamer,
    /// <summary>The same, but they have to come up for air.</summary>
    Whale,
    /// <summary>Adrift.</summary>
    Drifter
}

/// <summary>What a place is like for whoever might live there. Heights are metres, and negative on the sea floor.</summary>
public readonly record struct Habitat(double Height, double Coast, double Rocky, double Ash, double Moisture, double Temperature, double Valley, double Slope,
                                      Biome Biome, bool South)
{
    public double Depth => Math.Max(0, -Height);

    public static Habitat Of(GrowingSite s, double slope, bool south)
    {
        // Biomes.Classify counts in the field's units, where the first of these ends a beach and the others the shelf.
        Biome biome = s.Height >= 0 ? s.Coast < 60 && s.Rocky < 0.5 && s.Temperature >= Biomes.IceTemperature ? Beach : Biomes.Classify(1, s.Moisture, s.Temperature)
                    : s.Temperature < 0.08 ? SeaIce : s.Height < -400 ? DeepOcean : s.Height < -60 ? Ocean : ShallowWater;
        return new Habitat(s.Height, s.Coast, s.Rocky, s.Ash + s.Heat, s.Moisture, s.Temperature, s.Valley, slope, biome, south);
    }
}

/// <summary>One kind of animal: where it lives, how many go together, and what somebody who asks is told.</summary>
/// <param name="Length">Metres, nose to tail.</param>
/// <param name="Least">The fewest that go together, and <paramref name="Most"/> the most.</param>
/// <param name="Pace">Metres a second, in no hurry.</param>
/// <param name="Haste">Metres a second when something is after it, or 0 if it does not run from anybody.</param>
/// <param name="Likes">0 where it is never found, more the commoner it is.</param>
public sealed record Habit(Species Kind, Way Way, string Name, string Note, double Length, int Least, int Most, double Pace, double Haste, Func<Habitat, double> Likes)
{
    public bool ByNight { get; init; }
    /// <summary>How far under the surface it swims, metres. For birds, how high they fly.</summary>
    public double From { get; init; }
    public double To { get; init; }
}

/// <summary>
/// Which animals live where. Every kind has a taste of its own for warmth, rain, height, woods, water and
/// the depth of the sea; what is found at a place is drawn from those that like it there, the ones that
/// like it best most often.
/// </summary>
public static class Ecology
{
    private static double Warm(Habitat h) => Geo.Smooth(0.55, 0.66, h.Temperature);
    private static double Cool(Habitat h) => 1 - Warm(h);
    private static double Between(double x, double a, double b, double soft) => Geo.Smooth(a - soft, a + soft, x) * (1 - Geo.Smooth(b - soft, b + soft, x));
    private static double In(Habitat h, params ReadOnlySpan<(Biome Where, double Much)> places)
    {
        foreach (var (where, much) in places)
            if (where == h.Biome) return much;
        return 0;
    }

    /// <summary>Mountain country: high, or steep. The land here goes several times as high as we are used to.</summary>
    private static double Alpine(Habitat h) => Math.Max(Geo.Smooth(6000, 11000, h.Height), Geo.Smooth(0.35, 0.7, h.Slope) * Geo.Smooth(600, 2500, h.Height));
    private static double Lowland(Habitat h) => (1 - Geo.Smooth(8000, 14000, h.Height)) * (1 - Geo.Smooth(0.3, 0.6, h.Slope));
    private static double Shore(Habitat h, double metres) => 1 - Geo.Smooth(metres * 0.6, metres, Math.Abs(h.Coast));
    private static double River(Habitat h) => Geo.Smooth(0.15, 0.6, h.Valley);
    private static double Savanna(Habitat h) => Warm(h) * Lowland(h) * In(h, (Grassland, 1), (TropicalSeasonalForest, 0.16), (Shrubland, 0.45));
    private static double Jungle(Habitat h) => In(h, (TropicalRainForest, 1), (TropicalSeasonalForest, 0.5));
    private static double Woods(Habitat h) => Cool(h) * In(h, (TemperateDeciduousForest, 1), (TemperateRainForest, 0.9), (Taiga, 0.7), (Shrubland, 0.4), (Grassland, 0.25));
    private static double Steppe(Habitat h) => Cool(h) * Lowland(h) * In(h, (Grassland, 1), (Shrubland, 0.6), (TemperateDesert, 0.6));
    private static double Desert(Habitat h) => In(h, (SubtropicalDesert, 1), (TemperateDesert, 0.35 * Warm(h) + 0.1));
    private static double Polar(Habitat h) => In(h, (Tundra, 1), (Snow, 0.7), (Ice, 0.35), (Bare, 0.4 * (1 - Geo.Smooth(0.2, 0.3, h.Temperature))));

    // The sea, by warmth and by how far down the bottom is.
    private static double Tropic(Habitat h) => Geo.Smooth(0.58, 0.68, h.Temperature);
    private static double Mild(Habitat h) => Between(h.Temperature, 0.24, 0.62, 0.04);
    private static double Icy(Habitat h) => 1 - Geo.Smooth(0.20, 0.30, h.Temperature);
    private static double Shelf(Habitat h, double deep = 200) => 1 - Geo.Smooth(0.7 * deep, 1.2 * deep, h.Depth);
    private static double High(Habitat h) => Geo.Smooth(120, 320, h.Depth);

    public static readonly IReadOnlyList<Habit> All =
    [
        // ---------------------------------------------------------------- mammals of the land
        new(Species.RedDeer, Band, "Red deer", "The stag keeps his hinds together and roars at anybody who comes for them.", 2.0, 3, 10, 1.3, 13, h => 1.1 * Woods(h) * (1 - 0.7 * Alpine(h))),
        new(Species.RoeDeer, Band, "Roe deer", "Lives at the edge of the wood and barks like a dog when it is startled.", 1.2, 1, 4, 1.1, 14, h => 0.9 * Woods(h) * Lowland(h)),
        new(Species.FallowDeer, Band, "Fallow deer", "The spots are gone by winter. Lords keep them in parks.", 1.5, 4, 12, 1.2, 13, h => 0.6 * Cool(h) * In(h, (TemperateDeciduousForest, 1), (Shrubland, 0.6), (Grassland, 0.5)) * Lowland(h)),
        new(Species.Reindeer, Band, "Reindeer", "Always on the move. The only deer whose cows have antlers too.", 1.9, 8, 24, 1.4, 12, h => 1.5 * In(h, (Tundra, 1), (Snow, 0.6), (Taiga, 0.4))),
        new(Species.Moose, Band, "Moose", "Stands in the bog up to its shoulders and eats what grows on the bottom.", 2.7, 1, 2, 1.2, 12, h => 0.7 * In(h, (Taiga, 1), (TemperateRainForest, 0.4)) * Lowland(h)),
        new(Species.WildBoar, Band, "Wild boar", "Ploughs up a meadow overnight. A sow with piglets gives way to nobody.", 1.5, 3, 9, 1.1, 10, h => 0.8 * Woods(h) * In(h, (TemperateDeciduousForest, 1), (TemperateRainForest, 0.7), (Shrubland, 0.6), (Grassland, 0.3)) * Lowland(h)),
        new(Species.Wisent, Band, "Wisent", "The bison of the old forests, as heavy as an ox team.", 2.9, 4, 11, 1.0, 11, h => 0.45 * Cool(h) * In(h, (TemperateDeciduousForest, 1), (Grassland, 0.7), (Taiga, 0.4)) * Lowland(h)),
        new(Species.WildHorse, Band, "Wild horses", "A stallion, his mares and their foals. Nobody has ever put a saddle on them.", 2.2, 5, 14, 1.4, 15, h => 1.0 * Steppe(h)),
        new(Species.Wolf, Band, "Wolves", "A family that hunts together. They have seen you long before you saw them.", 1.6, 3, 7, 1.9, 0, h => 0.32 * Math.Max(Woods(h), 0.8 * In(h, (Tundra, 1), (Taiga, 1), (Snow, 0.4)))),
        new(Species.RedFox, Small, "Red fox", "Listens for mice under the grass, and jumps.", 1.1, 1, 1, 1.2, 11, h => 0.8 * Cool(h) * In(h, (TemperateDeciduousForest, 1), (Shrubland, 1), (Grassland, 0.8), (Taiga, 0.6), (TemperateRainForest, 0.6))),
        new(Species.ArcticFox, Small, "Arctic fox", "Follows the bears for what they leave.", 0.9, 1, 1, 1.2, 10, h => 1.2 * Polar(h)),
        new(Species.BrownBear, Band, "Brown bear", "Eats berries, roots and salmon all summer and sleeps all winter.", 2.1, 1, 2, 1.1, 0, h => 0.3 * In(h, (Taiga, 1), (TemperateRainForest, 1), (TemperateDeciduousForest, 0.4))),
        new(Species.PolarBear, Band, "Polar bear", "Waits at a hole in the ice for a seal to breathe.", 2.5, 1, 2, 1.3, 0, h => h.South ? 0 : 1.2 * In(h, (Ice, 1), (Snow, 0.6), (Beach, 0.6 * Icy(h))) * (0.15 + Shore(h, 2500))),
        new(Species.Badger, Small, "Badger", "Digs a sett its grandchildren will still live in. Out at night.", 0.8, 1, 2, 0.8, 6, h => 0.6 * Cool(h) * In(h, (TemperateDeciduousForest, 1), (Shrubland, 0.6), (Grassland, 0.3))) { ByNight = true },
        new(Species.Hare, Small, "Hare", "Sits tight until you nearly step on it, then runs in zigzags.", 0.6, 1, 3, 0.9, 16, h => 1.2 * Cool(h) * In(h, (Grassland, 1), (Shrubland, 0.9), (TemperateDeciduousForest, 0.4), (TemperateDesert, 0.4))),
        new(Species.ArcticHare, Small, "Arctic hare", "White the whole year round where the summer is too short to change.", 0.6, 1, 6, 0.9, 16, h => 1.3 * Polar(h)),
        new(Species.Lynx, Small, "Lynx", "Goes about without a sound on feet like snowshoes.", 1.0, 1, 1, 1.0, 12, h => 0.25 * In(h, (Taiga, 1), (TemperateRainForest, 0.6), (TemperateDeciduousForest, 0.4))),
        new(Species.Beaver, Small, "Beaver", "Fells trees to make a lake to live in.", 0.9, 1, 3, 0.6, 3, h => 2.2 * River(h) * Cool(h) * In(h, (Taiga, 1), (TemperateDeciduousForest, 1), (TemperateRainForest, 0.8))),
        new(Species.Ibex, Band, "Ibex", "Climbs where no dog can follow. The old bucks carry horns a metre long.", 1.4, 4, 11, 0.9, 8, h => 1.6 * Alpine(h) * In(h, (Bare, 1), (Tundra, 0.7), (Shrubland, 0.7), (Grassland, 0.7), (TemperateDesert, 0.7), (TemperateDeciduousForest, 0.5), (Taiga, 0.4))),
        new(Species.Chamois, Band, "Chamois", "Whistles when it sees you, and the whole slope is empty.", 1.2, 4, 12, 1.0, 11, h => 1.5 * Alpine(h) * Cool(h) * In(h, (Bare, 0.7), (Grassland, 1), (TemperateDeciduousForest, 1), (TemperateRainForest, 1), (Taiga, 0.8), (Shrubland, 0.7))),
        new(Species.SnowLeopard, Small, "Snow leopard", "Hardly anybody has ever seen one. You have.", 1.9, 1, 1, 0.9, 13, h => 0.3 * Alpine(h) * In(h, (Bare, 1), (Snow, 1), (Tundra, 1), (TemperateDesert, 0.6))),
        new(Species.MuskOx, Band, "Musk oxen", "Stand in a ring with their horns outward when wolves come, the calves in the middle.", 2.2, 5, 14, 0.8, 0, h => 0.9 * In(h, (Tundra, 1), (Snow, 0.6), (Bare, 0.4 * Icy(h)))),
        new(Species.Saiga, Band, "Saiga", "That nose warms the winter air and keeps out the summer dust.", 1.3, 8, 26, 1.5, 18, h => 0.9 * Cool(h) * Lowland(h) * In(h, (TemperateDesert, 1), (Grassland, 0.5))),
        new(Species.BactrianCamel, Band, "Wild camels", "Two humps of fat, and salt water will do to drink.", 3.0, 3, 9, 1.2, 9, h => 0.7 * Cool(h) * Lowland(h) * In(h, (TemperateDesert, 1))),
        new(Species.Dromedary, Band, "Dromedaries", "Go a week without water, then drink a barrel of it.", 2.9, 3, 9, 1.2, 9, h => 0.6 * Warm(h) * Lowland(h) * Desert(h)),
        new(Species.Oryx, Band, "Oryx", "Lets its blood grow hot in the day and cools it at night, to save the sweat.", 1.8, 4, 12, 1.2, 15, h => 0.9 * Desert(h) * Lowland(h)),
        new(Species.Gazelle, Band, "Gazelles", "Leap straight up when they see a cheetah: do not bother, I am faster.", 1.1, 8, 26, 1.3, 20, h => 1.1 * Savanna(h) + 0.5 * Desert(h) * Warm(h) * Lowland(h)),
        new(Species.Fennec, Small, "Fennec", "Hears a beetle walk under the sand.", 0.5, 1, 4, 0.9, 9, h => 1.2 * Desert(h)) { ByNight = true },
        new(Species.Elephant, Band, "Elephants", "The oldest cow leads. She remembers where there was water forty years ago.", 6.0, 4, 11, 1.4, 0, h => 0.75 * Savanna(h) + 0.3 * Jungle(h) * Lowland(h)),
        new(Species.Giraffe, Band, "Giraffes", "Sleep half an hour a night, standing.", 4.0, 3, 8, 1.4, 13, h => 0.8 * Savanna(h)),
        new(Species.Zebra, Band, "Zebras", "No two are striped alike, and a foal knows its mother by hers.", 2.3, 6, 20, 1.3, 16, h => 1.2 * Savanna(h)),
        new(Species.Wildebeest, Band, "Wildebeest", "Go where the rain has been, hundreds of thousands of them.", 2.1, 12, 34, 1.4, 16, h => 1.2 * Savanna(h)),
        new(Species.Buffalo, Band, "Buffalo", "Lions think twice. An old bull does not run from anything.", 3.0, 8, 22, 1.1, 0, h => 0.7 * Savanna(h) + 0.2 * Jungle(h) * Lowland(h)),
        new(Species.Rhinoceros, Band, "Rhinoceros", "Sees badly and settles any doubt by charging.", 3.7, 1, 3, 1.0, 0, h => 0.45 * Savanna(h)),
        new(Species.Hippopotamus, Band, "Hippopotamus", "In the water all day, out to graze at night. Kills more people than the lion does.", 3.5, 3, 9, 0.8, 0, h => 3.0 * Warm(h) * River(h) * Lowland(h) * In(h, (Grassland, 1), (TropicalSeasonalForest, 1), (TropicalRainForest, 0.5))),
        new(Species.Warthog, Band, "Warthogs", "Kneel down to graze and run with their tails in the air.", 1.4, 2, 6, 1.0, 13, h => 0.7 * Savanna(h)),
        new(Species.Lion, Band, "Lions", "Asleep for twenty hours of the day. The lionesses do the rest.", 2.6, 3, 8, 1.0, 0, h => 0.45 * Savanna(h)),
        new(Species.Leopard, Small, "Leopard", "Hangs its dinner in a tree, out of the way of the lions.", 2.0, 1, 1, 1.0, 13, h => 0.16 * (Savanna(h) + Jungle(h))),
        new(Species.Cheetah, Band, "Cheetahs", "The fastest there is, for half a minute.", 2.0, 1, 3, 1.2, 25, h => 0.3 * Savanna(h)),
        new(Species.Hyena, Band, "Hyenas", "The females rule. They hunt more of their meat than the lions like to admit.", 1.5, 3, 8, 1.5, 10, h => 0.35 * Savanna(h)),
        new(Species.Baboon, Band, "Baboons", "Post sentries. They let nobody forget who is related to whom.", 1.1, 8, 20, 1.0, 9, h => 0.5 * Savanna(h) + 0.35 * Jungle(h)),
        new(Species.Gorilla, Band, "Gorillas", "The silverback decides when it is time to get up and where to have lunch.", 1.6, 3, 8, 0.7, 0, h => 0.7 * In(h, (TropicalRainForest, 1))),
        new(Species.Tiger, Small, "Tiger", "The stripes are its fingerprint. Likes to swim.", 2.8, 1, 1, 1.1, 0, h => 0.22 * Jungle(h)),
        new(Species.Tapir, Small, "Tapir", "Dives when it is chased, and breathes through its nose.", 2.0, 1, 2, 0.8, 9, h => 0.9 * In(h, (TropicalRainForest, 1))),
        new(Species.Capybara, Small, "Capybaras", "Everybody sits on them: birds, monkeys, their own children.", 1.2, 4, 10, 0.7, 7, h => 0.5 * Jungle(h) + 2.5 * River(h) * Jungle(h)),

        // ---------------------------------------------------------------- birds
        new(Species.Gull, Fowl, "Gulls", "Know the hour the boats come in.", 0.6, 4, 16, 0.6, 8, h => 2.2 * In(h, (Beach, 1)) * Shore(h, 90) + 1.0 * In(h, (ShallowWater, 1)) * Shore(h, 260) * Geo.Smooth(1, 3, h.Depth)),
        new(Species.Gull, Soarer, "Gulls", "Hang on the wind over the edge of the land and see everything.", 0.6, 3, 10, 9, 0, h => 3.0 * Shore(h, 700)) { From = 8, To = 34 },
        new(Species.Puffin, Fowl, "Puffins", "Nest in holes on cliff tops and carry a dozen fish crosswise.", 0.3, 6, 18, 0.4, 12, h => 2.6 * Shore(h, 300) * (0.25 + 0.75 * Math.Max(h.Rocky, Geo.Smooth(0.12, 0.4, h.Slope))) * Between(h.Temperature, 0.08, 0.36, 0.04) * (h.Height > 0 ? 1 : 0.3)),
        new(Species.Cormorant, Fowl, "Cormorants", "Not waterproof, so they dive deeper, and have to hang themselves out to dry.", 0.8, 3, 9, 0.5, 12, h => 0.8 * Shore(h, 110) * (0.4 + 0.6 * h.Rocky)),
        new(Species.Pelican, Fowl, "Pelicans", "Fish in a line, driving the shoal before them.", 1.6, 4, 12, 0.6, 11, h => 1.4 * Shore(h, 130) * Warm(h) * (1 - h.Rocky)),
        new(Species.Albatross, Soarer, "Albatross", "Crosses oceans without a wingbeat, on the wind that the waves throw up.", 1.2, 1, 3, 15, 0, h => 1.6 * High(h) * (1 - Tropic(h))) { From = 3, To = 16 },
        new(Species.Penguin, Colony, "Penguins", "Take turns to stand on the outside of the crowd.", 1.0, 20, 60, 0.4, 0, h => h.South ? 3.0 * Icy(h) * Shore(h, 400) * (h.Height > 0 ? 1 : 0) : 0),
        new(Species.Goose, Fowl, "Geese", "Pair for life. One of them is always looking up.", 0.85, 6, 24, 0.5, 13, h => 0.7 * Cool(h) * Lowland(h) * In(h, (Grassland, 1), (Shrubland, 0.5), (Tundra, 0.8), (Beach, 0.6))),
        new(Species.Goose, Flight, "Geese", "Take turns in front, where the work is.", 0.85, 9, 25, 16, 0, h => 0.8 * Cool(h)) { From = 90, To = 220 },
        new(Species.Swan, Fowl, "Swans", "Belong to the king, whatever the finder says.", 1.4, 2, 5, 0.5, 0, h => 0.8 * Mild(h) * In(h, (ShallowWater, 1)) * Shore(h, 200) * (1 - h.Rocky)),
        new(Species.Duck, Fowl, "Ducks", "The drake has the colours and the duck has the work.", 0.55, 4, 14, 0.45, 13, h => 1.0 * Cool(h) * (1 - Icy(h)) * In(h, (ShallowWater, 1)) * Shore(h, 160) * (1 - 0.7 * h.Rocky)),
        new(Species.Heron, Fowl, "Heron", "Stands still until the fish forget about it.", 0.95, 1, 3, 0.35, 9, h => 1.4 * (River(h) + Shore(h, 60)) * (1 - Icy(h)) * Lowland(h) * (h.Height > -0.6 ? 1 : 0)),
        new(Species.Stork, Fowl, "Storks", "Walk behind the mowers. A nest on the roof is luck for the house.", 1.0, 2, 8, 0.6, 11, h => 0.6 * In(h, (Grassland, 1), (Shrubland, 0.6), (TemperateDeciduousForest, 0.3)) * Lowland(h) * (1 - Icy(h))),
        new(Species.Crane, Fowl, "Cranes", "Dance in spring, and it is catching.", 1.2, 2, 10, 0.6, 11, h => 0.5 * Steppe(h) + 0.4 * In(h, (Tundra, 1), (Taiga, 0.6))),
        new(Species.Crane, Flight, "Cranes", "Heard a mile off, long before anybody sees them.", 1.2, 8, 22, 15, 0, h => 0.5) { From = 140, To = 320 },
        new(Species.Flamingo, Fowl, "Flamingos", "Pink from what they eat. They eat it upside down.", 1.3, 20, 70, 0.4, 13, h => 2.2 * Warm(h) * Shore(h, 60) * (1 - h.Rocky) * (h.Height > -0.7 ? 1 : 0)),
        new(Species.GoldenEagle, Soarer, "Golden eagle", "Sees a hare from two miles up.", 0.9, 1, 2, 12, 0, h => 0.9 * Alpine(h) * (1 - Jungle(h)) + 0.15 * Steppe(h)) { From = 60, To = 190 },
        new(Species.SeaEagle, Soarer, "Sea eagle", "A barn door with a beak. Takes fish off the top of the water.", 0.9, 1, 2, 11, 0, h => 0.7 * Cool(h) * Shore(h, 1500)) { From = 30, To = 110 },
        new(Species.Buzzard, Soarer, "Buzzards", "Mew like cats while they go round and round.", 0.55, 1, 3, 10, 0, h => 0.7 * Woods(h)) { From = 40, To = 130 },
        new(Species.SnowyOwl, Fowl, "Snowy owl", "Hunts by day, as there is no night all summer.", 0.6, 1, 2, 0.3, 11, h => 0.8 * Polar(h)),
        new(Species.Raven, Soarer, "Ravens", "Fly on their backs for the fun of it.", 0.65, 2, 4, 11, 0, h => 0.4 * Cool(h) * (0.4 + Alpine(h)) + 0.4 * Polar(h)) { From = 25, To = 90 },
        new(Species.Raven, Fowl, "Ravens", "Remember a face, and tell the others.", 0.65, 1, 4, 0.5, 11, h => 0.5 * Cool(h) + 0.4 * Polar(h)),
        new(Species.Rook, Fowl, "Rooks", "Walk the furrows in black gowns like so many scholars.", 0.45, 6, 26, 0.5, 11, h => 0.8 * Cool(h) * Lowland(h) * In(h, (Grassland, 1), (Shrubland, 0.7), (TemperateDeciduousForest, 0.7))),
        new(Species.Starling, Flight, "Starlings", "Thousands turn as one, and nobody leads.", 0.21, 60, 140, 14, 0, h => 0.7 * Cool(h) * Lowland(h) * (1 - Icy(h))) { From = 20, To = 70 },
        new(Species.Sparrow, Fowl, "Sparrows", "Quarrel over everything.", 0.15, 6, 18, 0.3, 9, h => 0.6 * Lowland(h) * (1 - Icy(h)) * In(h, (Grassland, 1), (Shrubland, 1), (TemperateDeciduousForest, 0.5), (TemperateDesert, 0.4))),
        new(Species.Pigeon, Fowl, "Pigeons", "Find their way home from anywhere.", 0.33, 5, 20, 0.4, 13, h => 0.35 * Lowland(h) * (1 - Icy(h)) * In(h, (Grassland, 1), (Shrubland, 1), (TemperateDeciduousForest, 1), (SubtropicalDesert, 0.3))),
        new(Species.Swallow, Soarer, "Swallows", "Drink and bathe on the wing. Low swallows mean rain.", 0.18, 5, 14, 11, 0, h => 0.9 * Lowland(h) * Between(h.Temperature, 0.32, 0.86, 0.05)) { From = 2, To = 12 },
        new(Species.Grouse, Fowl, "Grouse", "Explodes from under your feet.", 0.4, 2, 9, 0.4, 14, h => 0.8 * In(h, (Taiga, 0.8), (Tundra, 1), (Shrubland, 0.6 * Cool(h)), (Bare, 0.3 * Cool(h)))),
        new(Species.Vulture, Soarer, "Vultures", "Watch each other: when one goes down, all go down.", 1.0, 3, 9, 10, 0, h => 0.9 * Savanna(h) + 0.8 * Desert(h) * Lowland(h) + 0.3 * Alpine(h) * Warm(h)) { From = 70, To = 220 },
        new(Species.Vulture, Fowl, "Vultures", "Somebody has to do it.", 1.0, 3, 9, 0.5, 9, h => 0.25 * Savanna(h) + 0.25 * Desert(h)),
        new(Species.Ostrich, Band, "Ostriches", "Do not bury their heads. They kick.", 2.2, 3, 10, 1.4, 18, h => 0.7 * Savanna(h) + 0.3 * Desert(h) * Warm(h)),
        new(Species.Macaw, Soarer, "Macaws", "Always in pairs, always shouting.", 0.9, 2, 8, 10, 0, h => 1.3 * In(h, (TropicalRainForest, 1), (TropicalSeasonalForest, 0.4))) { From = 28, To = 50 },
        new(Species.Toucan, Soarer, "Toucans", "The beak weighs next to nothing and is good for keeping cool.", 0.6, 2, 5, 8, 0, h => 0.7 * In(h, (TropicalRainForest, 1))) { From = 28, To = 46 },
        new(Species.Hornbill, Soarer, "Hornbills", "He walls her up in the nest and feeds her through a slit.", 1.0, 2, 4, 9, 0, h => 0.6 * In(h, (TropicalSeasonalForest, 1), (TropicalRainForest, 0.4))) { From = 14, To = 40 },
        new(Species.Peafowl, Small, "Peafowl", "He has a hundred eyes and she has seen them all before.", 1.6, 2, 6, 0.6, 7, h => 0.9 * In(h, (TropicalSeasonalForest, 1), (TropicalRainForest, 0.3))),
        new(Species.Ibis, Fowl, "Ibises", "Were gods once, and made into mummies by the million.", 0.65, 4, 14, 0.5, 11, h => 0.5 * Warm(h) * Lowland(h) * (0.3 + River(h) + Shore(h, 80)) * (h.Height > -0.4 ? 1 : 0)),

        // ---------------------------------------------------------------- reptiles, and a butterfly
        new(Species.Crocodile, Colony, "Crocodiles", "Older than the river. Can wait a year between meals.", 3.8, 2, 7, 0.4, 0, h => 1.2 * Warm(h) * Lowland(h) * (h.Height > 0 ? 1 : 0) * (1 - h.Rocky) * Math.Max(Shore(h, 260) * Jungle(h), 0.25 * Shore(h, 260))),
        new(Species.Tortoise, Small, "Tortoise", "Was here when your grandfather was a boy.", 0.4, 1, 2, 0.12, 0, h => 0.6 * Warm(h) * Lowland(h) * In(h, (Grassland, 0.6), (SubtropicalDesert, 1), (TemperateDesert, 1), (Shrubland, 0.8))),
        new(Species.Iguana, Small, "Iguanas", "Sit in the sun until they are warm enough to move.", 1.4, 1, 4, 0.4, 6, h => 1.0 * Warm(h) * (Jungle(h) + 1.2 * Shore(h, 150) * h.Rocky)),
        new(Species.Monitor, Small, "Monitor", "Tastes the air with a forked tongue, and finds eggs.", 1.6, 1, 1, 0.6, 7, h => 0.5 * Warm(h) * Lowland(h) * (Desert(h) + 0.4 * Jungle(h) + 0.4 * In(h, (Grassland, 1)))),
        new(Species.Viper, Small, "Viper", "Would rather not. Look where you put your feet.", 0.8, 1, 1, 0.25, 0, h => 0.5 * (Desert(h) + 0.4 * Cool(h) * In(h, (Shrubland, 1), (Grassland, 0.4)))),
        new(Species.Butterfly, Flutter, "Butterflies", "Taste with their feet.", 0.06, 1, 3, 0.8, 0, h => Lowland(h) * Geo.Smooth(0.28, 0.42, h.Temperature) * In(h, (Grassland, 1), (Shrubland, 0.9), (TemperateDeciduousForest, 0.8), (TropicalRainForest, 1.2), (TropicalSeasonalForest, 1), (TemperateRainForest, 0.4), (TemperateDesert, 0.2))),

        // ---------------------------------------------------------------- cold and temperate coasts
        new(Species.Herring, Shoal, "Herring", "Whole towns live off it.", 0.28, 70, 170, 0.9, 0, h => 1.4 * Mild(h) * Shelf(h, 300) + 0.4 * Icy(h) * Shelf(h)) { From = 2, To = 60 },
        new(Species.Mackerel, Shoal, "Mackerel", "Has to keep swimming, or it sinks.", 0.36, 40, 100, 1.5, 0, h => 1.0 * Mild(h) * Shelf(h, 400)) { From = 1, To = 45 },
        new(Species.Cod, Reef, "Cod", "Wars will be fought over it.", 0.9, 2, 7, 0.5, 0, h => 1.0 * (Mild(h) + 0.8 * Icy(h)) * Shelf(h, 300)) { From = 0.6, To = 5 },
        new(Species.Pollack, Reef, "Pollack", "Hangs over the kelp and drops into it when a seal goes by.", 0.7, 5, 18, 0.6, 0, h => 0.9 * Mild(h) * Shelf(h, 120) * (0.3 + 0.7 * h.Rocky)) { From = 2, To = 7 },
        new(Species.SeaBass, Reef, "Sea bass", "Comes in with the tide, right up to the surf.", 0.65, 2, 10, 0.6, 0, h => 0.8 * Between(h.Temperature, 0.36, 0.7, 0.04) * Shelf(h, 70)) { From = 0.5, To = 4 },
        new(Species.Wrasse, Reef, "Wrasse", "All are born female. The largest of them turns into the male.", 0.35, 2, 8, 0.35, 0, h => 1.0 * Between(h.Temperature, 0.32, 0.72, 0.04) * Shelf(h, 60) * (0.35 + 0.65 * h.Rocky)) { From = 0.3, To = 2 },
        new(Species.Flounder, Bottom, "Flounder", "One of its eyes has moved round to join the other.", 0.4, 1, 3, 0.3, 1.4, h => 1.0 * (Mild(h) + 0.6 * Icy(h)) * Shelf(h, 150) * (1 - 0.7 * h.Rocky)),
        new(Species.Salmon, Shoal, "Salmon", "On the way back to the stream it was born in.", 0.85, 6, 18, 1.3, 0, h => 0.4 * Mild(h) * Shelf(h, 120) * Shore(h, 2500)) { From = 1, To = 14 },
        new(Species.PolarCod, Shoal, "Polar cod", "Has something in its blood that keeps it from freezing.", 0.24, 40, 100, 0.5, 0, h => 1.8 * Icy(h)) { From = 1, To = 80 },

        // ---------------------------------------------------------------- warm reefs
        new(Species.Clownfish, Reef, "Clownfish", "Never strays more than a yard from its anemone, which stings everybody else.", 0.1, 2, 5, 0.22, 0, h => 1.0 * Tropic(h) * Shelf(h, 40)) { From = 0.2, To = 0.7 },
        new(Species.Angelfish, Reef, "Angelfish", "Grows up in other colours, so that its father does not chase it off.", 0.35, 2, 6, 0.3, 0, h => 1.0 * Tropic(h) * Shelf(h, 60)) { From = 0.4, To = 3 },
        new(Species.Butterflyfish, Reef, "Butterflyfish", "The eye on its tail is there so that you bite the wrong end.", 0.18, 5, 16, 0.3, 0, h => 1.2 * Tropic(h) * Shelf(h, 50)) { From = 0.3, To = 2.5 },
        new(Species.Parrotfish, Reef, "Parrotfish", "Eats the reef and leaves white sand. That beach was once its breakfast.", 0.5, 3, 13, 0.5, 0, h => 1.0 * Tropic(h) * Shelf(h, 40)) { From = 0.3, To = 2 },
        new(Species.BlueTang, Reef, "Blue tangs", "Carry a blade on either side of the tail.", 0.28, 14, 60, 0.5, 0, h => 1.2 * Tropic(h) * Shelf(h, 45)) { From = 0.5, To = 4 },
        new(Species.Snapper, Shoal, "Snappers", "Hang over the reef by day in one yellow cloud.", 0.35, 25, 70, 0.4, 0, h => 1.3 * Tropic(h) * Shelf(h, 120)) { From = 2, To = 30 },
        new(Species.Grouper, Reef, "Grouper", "Follows an octopus about and takes what it flushes out.", 1.3, 1, 1, 0.25, 0, h => 0.35 * Tropic(h) * Shelf(h, 90)) { From = 0.5, To = 2 },
        new(Species.Lionfish, Reef, "Lionfish", "Every one of those feathers is a needle with poison in it.", 0.32, 1, 2, 0.12, 0, h => 0.5 * Tropic(h) * Shelf(h, 60)) { From = 0.3, To = 1.8 },
        new(Species.Pufferfish, Reef, "Pufferfish", "Swallows water until it does not fit in anybody's mouth.", 0.3, 1, 1, 0.2, 0, h => 0.45 * Tropic(h) * Shelf(h, 50)) { From = 0.3, To = 1.5 },
        new(Species.MorayEel, Bottom, "Moray eel", "Has a second pair of jaws in its throat.", 1.5, 1, 1, 0.2, 0, h => 0.35 * Tropic(h) * Shelf(h, 60)),
        new(Species.Barracuda, Roamer, "Barracudas", "Come up behind you to see what you are.", 1.2, 3, 16, 0.8, 0, h => 0.9 * Tropic(h) * Shelf(h, 200)) { From = 2, To = 18 },
        new(Species.ReefShark, Roamer, "Reef sharks", "Patrol the edge. They are not interested in you.", 1.7, 1, 4, 1.0, 0, h => 0.9 * Tropic(h) * Shelf(h, 150)) { From = 3, To = 25 },
        new(Species.Stingray, Bottom, "Stingray", "Lies under the sand with only its eyes out. Shuffle your feet.", 1.6, 1, 2, 0.6, 2, h => 0.6 * (Tropic(h) + 0.3 * Mild(h)) * Shelf(h, 60) * (1 - 0.6 * h.Rocky)),
        new(Species.MantaRay, Roamer, "Manta rays", "Six metres across, and eats what you can hardly see.", 4.0, 1, 4, 1.1, 0, h => 0.6 * Tropic(h) * Shelf(h, 1200)) { From = 2, To = 20 },
        new(Species.SeaTurtle, Roamer, "Sea turtle", "Goes back to lay her eggs on the beach she hatched on.", 1.1, 1, 2, 0.6, 0, h => 0.9 * Tropic(h) * Shelf(h, 300)) { From = 1, To = 12 },
        new(Species.Seahorse, Reef, "Seahorses", "The father carries the young.", 0.13, 1, 2, 0.04, 0, h => 0.35 * (Tropic(h) + 0.4 * Mild(h)) * Shelf(h, 25)) { From = 0.2, To = 0.7 },
        new(Species.Octopus, Bottom, "Octopus", "Three hearts, nine brains, and gone before you can count them.", 0.9, 1, 1, 0.25, 3, h => 0.4 * (Tropic(h) + Mild(h)) * Shelf(h, 100)),

        // ---------------------------------------------------------------- the open sea
        new(Species.Sardine, Shoal, "Sardines", "A ball of ten thousand with everybody after it.", 0.2, 110, 240, 1.0, 0, h => 0.9 * Between(h.Temperature, 0.4, 1.1, 0.05) * Geo.Smooth(30, 120, h.Depth)) { From = 2, To = 60 },
        new(Species.FlyingFish, Shoal, "Flying fish", "Glide a bowshot over the waves, and land on ships.", 0.3, 12, 40, 2.0, 0, h => 0.8 * Tropic(h) * High(h)) { From = 0.6, To = 4 },
        new(Species.Tuna, Roamer, "Tuna", "Warm-blooded, never sleeps, crosses the ocean in a month.", 2.2, 6, 22, 3.0, 0, h => 1.1 * (Tropic(h) + Mild(h)) * High(h)) { From = 3, To = 90 },
        new(Species.Mahi, Roamer, "Dolphinfish", "Gold and green while it is alive, grey a minute after.", 1.1, 3, 10, 1.6, 0, h => 0.8 * Tropic(h) * High(h)) { From = 1, To = 14 },
        new(Species.Swordfish, Roamer, "Swordfish", "Has been found stuck in the planks of ships.", 3.2, 1, 1, 2.0, 0, h => 0.35 * (Tropic(h) + 0.6 * Mild(h)) * High(h)) { From = 4, To = 300 },
        new(Species.Sunfish, Roamer, "Sunfish", "A head with fins. Lies on its side at the surface to get warm.", 2.0, 1, 1, 0.5, 0, h => 0.4 * (Tropic(h) + Mild(h)) * High(h)) { From = 0.8, To = 30 },
        new(Species.BlueShark, Roamer, "Blue sharks", "Go round the whole ocean once a year.", 2.8, 1, 4, 1.0, 0, h => 0.8 * (Tropic(h) + Mild(h)) * High(h)) { From = 2, To = 60 },
        new(Species.GreatWhiteShark, Roamer, "Great white shark", "Puts its head out of the water to have a look at you.", 4.6, 1, 1, 1.2, 0, h => 0.22 * Between(h.Temperature, 0.36, 0.7, 0.05) * Geo.Smooth(12, 40, h.Depth) * Shelf(h, 900)) { From = 2, To = 30 },
        new(Species.Hammerhead, Roamer, "Hammerheads", "Hundreds gather by day over the same seamount, nobody knows why.", 3.0, 3, 14, 1.0, 0, h => 0.4 * Tropic(h) * Geo.Smooth(40, 150, h.Depth)) { From = 8, To = 70 },
        new(Species.WhaleShark, Roamer, "Whale shark", "The largest fish there is. Harmless as a cow.", 10, 1, 1, 0.9, 0, h => 0.3 * Tropic(h) * Geo.Smooth(60, 160, h.Depth)) { From = 2, To = 18 },
        new(Species.Squid, Shoal, "Squid", "Talk to each other in colours.", 0.45, 10, 36, 0.8, 0, h => 0.7 * (Mild(h) + 0.7 * Tropic(h)) * Geo.Smooth(20, 90, h.Depth)) { From = 6, To = 400 },
        new(Species.MoonJelly, Drifter, "Moon jellies", "No heart, no brain, five hundred million years.", 0.35, 8, 34, 0.08, 0, h => 1.0 * (Mild(h) + 0.4 * Icy(h) + 0.3 * Tropic(h))) { From = 1, To = 25 },
        new(Species.LionsMane, Drifter, "Lion's mane jellyfish", "Its tentacles are longer than a whale.", 2.2, 1, 3, 0.1, 0, h => 0.5 * (Icy(h) + 0.7 * Mild(h))) { From = 2, To = 25 },

        // ---------------------------------------------------------------- whales, dolphins, seals
        new(Species.Dolphin, Whale, "Dolphins", "Each has a whistle that is its name.", 2.4, 4, 14, 3.2, 0, h => 1.1 * (Tropic(h) + Mild(h)) * Geo.Smooth(12, 40, h.Depth)) { From = 1, To = 12 },
        new(Species.Porpoise, Whale, "Porpoises", "Shy. Puff like a bellows and are gone.", 1.6, 1, 4, 1.6, 0, h => 0.6 * Mild(h) * Shelf(h) * Geo.Smooth(8, 25, h.Depth)) { From = 1, To = 10 },
        new(Species.Orca, Whale, "Orcas", "The grandmother leads. Every family has its own way of hunting.", 6.5, 3, 8, 2.4, 0, h => 0.4 * (Icy(h) + Mild(h)) * Geo.Smooth(25, 80, h.Depth)) { From = 2, To = 18 },
        new(Species.HumpbackWhale, Whale, "Humpback whales", "All the males of an ocean sing the same song, and change it every year.", 14, 1, 3, 1.6, 0, h => 0.45 * Geo.Smooth(60, 150, h.Depth) * (1 - 0.5 * Icy(h))) { From = 6, To = 24 },
        new(Species.SpermWhale, Whale, "Sperm whales", "Sleep upright, and hunt giant squid in the dark a mile down.", 15, 1, 5, 1.5, 0, h => 0.35 * Geo.Smooth(700, 1400, h.Depth) * (1 - Icy(h))) { From = 8, To = 40 },
        new(Species.BlueWhale, Whale, "Blue whale", "The largest animal that ever lived. A child could crawl through its veins.", 25, 1, 2, 2.0, 0, h => 0.2 * Geo.Smooth(300, 700, h.Depth)) { From = 8, To = 30 },
        new(Species.Narwhal, Whale, "Narwhals", "The horn is a tooth, and sells as a unicorn's.", 4.5, 3, 9, 1.3, 0, h => h.South ? 0 : 1.2 * Icy(h) * Geo.Smooth(40, 110, h.Depth)) { From = 2, To = 20 },
        new(Species.Beluga, Whale, "Belugas", "Sailors called them sea canaries. You can hear them through the hull.", 4.2, 4, 12, 1.2, 0, h => h.South ? 0 : 1.1 * Icy(h) * Geo.Smooth(12, 40, h.Depth)) { From = 1.5, To = 14 },
        new(Species.Seal, Colony, "Seals", "Clumsy here, and very different in the water.", 1.6, 8, 30, 0.4, 0, h => 1.8 * (Icy(h) + 0.6 * Mild(h) * (1 - Geo.Smooth(0.42, 0.52, h.Temperature))) * Shore(h, 200) * (1 - 0.7 * h.Rocky)),
        new(Species.Seal, Whale, "Seals", "Swim up to see who you are.", 1.6, 1, 5, 1.5, 0, h => 0.9 * (Icy(h) + 0.7 * Mild(h) * (1 - Geo.Smooth(0.42, 0.52, h.Temperature))) * Shelf(h, 150)) { From = 1, To = 12 },
        new(Species.Walrus, Colony, "Walruses", "Haul themselves out by their teeth.", 3.0, 8, 26, 0.3, 0, h => h.South ? 0 : 1.2 * Icy(h) * Shore(h, 200) * (1 - 0.7 * h.Rocky)),

        // ---------------------------------------------------------------- the deep
        new(Species.Lanternfish, Shoal, "Lanternfish", "More of them than of any other fish. Each kind has its own pattern of lights.", 0.1, 40, 110, 0.4, 0, h => 1.8 * Geo.Smooth(300, 500, h.Depth)) { From = 180, To = 1100 },
        new(Species.Hatchetfish, Shoal, "Hatchetfish", "Lights up its belly so that it casts no shadow from below.", 0.09, 14, 40, 0.25, 0, h => 1.1 * Geo.Smooth(300, 500, h.Depth)) { From = 180, To = 1300 },
        new(Species.CombJelly, Drifter, "Comb jellies", "Row themselves along with eight rows of rainbows.", 0.18, 6, 22, 0.1, 0, h => 1.0 * Geo.Smooth(150, 300, h.Depth)) { From = 60, To = 1800 },
        new(Species.Anglerfish, Reef, "Anglerfish", "The male bites hold of her and never lets go again.", 0.7, 1, 1, 0.1, 0, h => 0.8 * Geo.Smooth(700, 1000, h.Depth)) { From = 0.8, To = 12 },
        new(Species.Viperfish, Shoal, "Viperfish", "Teeth so long that they do not fit in its mouth.", 0.3, 3, 9, 0.3, 0, h => 0.7 * Geo.Smooth(500, 800, h.Depth)) { From = 400, To = 2400 },
        new(Species.GulperEel, Roamer, "Gulper eel", "Nearly all mouth. Meals are rare down here, and it takes them as they come.", 0.9, 1, 1, 0.25, 0, h => 0.7 * Geo.Smooth(900, 1300, h.Depth)) { From = 700, To = 4000 },
        new(Species.GiantSquid, Roamer, "Giant squid", "The kraken. Eyes as large as plates.", 11, 1, 1, 0.8, 0, h => 0.35 * Geo.Smooth(700, 1000, h.Depth)) { From = 350, To = 1600 },
        new(Species.Coelacanth, Reef, "Coelacanth", "Everybody thought it had died out with the dragons.", 1.6, 1, 3, 0.2, 0, h => 0.5 * Between(h.Depth, 140, 700, 40) * (1 - Icy(h))) { From = 0.6, To = 4 },
        new(Species.DumboOctopus, Reef, "Dumbo octopus", "Flies with its ears, deeper down than any of its kin.", 0.35, 1, 3, 0.15, 0, h => 1.0 * Geo.Smooth(1000, 1600, h.Depth)) { From = 0.4, To = 4 },

        new(Species.Crab, Bottom, "Crabs", "Walk sideways because their knees bend that way.", 0.22, 1, 5, 0.18, 0.9, h => 1.1 * Shelf(h, 700)),
        new(Species.Lobster, Bottom, "Lobster", "Grows for as long as it lives, and nobody knows how long that is.", 0.5, 1, 1, 0.1, 1.2, h => 0.5 * (Mild(h) + 0.4 * Tropic(h)) * Shelf(h, 150) * (0.3 + 0.7 * h.Rocky)),
    ];

    private static readonly ILookup<Way, Habit> ByWay = All.ToLookup(h => h.Way);

    /// <summary>Whoever is found at a place, out of those that live in some way, or nobody.</summary>
    /// <param name="luck">0..1, and <paramref name="which"/> another: whether anybody is there at all, and who.</param>
    /// <param name="depth">For what swims in open water: how far down one is looking, or a negative number for anywhere.</param>
    public static Habit? Draw(Habitat place, ReadOnlySpan<Way> ways, double luck, double which, double often = 1, double depth = -1)
    {
        Span<double> sums = stackalloc double[All.Count];
        Span<int> who = stackalloc int[All.Count];
        double sum = 0;
        int n = 0;
        for (int i = 0; i < All.Count; i++)
        {
            Habit h = All[i];
            if (!ways.Contains(h.Way)) continue;
            double much = Math.Max(0, h.Likes(place));
            if (depth >= 0) much *= depth < h.From || depth > h.To ? 0 : 1;
            if (much < 0.004) continue;
            sums[n] = sum += much;
            who[n++] = i;
        }
        // Where many kinds are at home there are more animals too, but not without end.
        if (n == 0 || luck > often * (1 - Math.Exp(-1.1 * sum))) return null;
        double at = which * sum;
        for (int i = 0; i < n; i++)
            if (at <= sums[i]) return All[who[i]];
        return All[who[n - 1]];
    }

    /// <summary>What there is to tell about a kind.</summary>
    public static Habit Of(Species kind, Way way) => ByWay[way].FirstOrDefault(h => h.Kind == kind) ?? All.First(h => h.Kind == kind);
}
