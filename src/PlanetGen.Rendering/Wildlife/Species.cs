namespace PlanetGen.Rendering.Wildlife;

/// <summary>Every kind of animal there is, except the ones that people keep.</summary>
public enum Species : byte
{
    // Mammals of the land
    RedDeer, RoeDeer, FallowDeer, Reindeer, Moose, WildBoar, Wisent, WildHorse, Wolf, RedFox, ArcticFox,
    BrownBear, PolarBear, Badger, Hare, ArcticHare, Lynx, Beaver, Ibex, Chamois, SnowLeopard, MuskOx, Saiga,
    BactrianCamel, Dromedary, Oryx, Gazelle, Fennec, Elephant, Giraffe, Zebra, Wildebeest, Buffalo,
    Rhinoceros, Hippopotamus, Warthog, Lion, Leopard, Cheetah, Hyena, Baboon, Gorilla, Tiger, Tapir, Capybara,

    // Birds, reptiles and a butterfly
    Gull, Puffin, Cormorant, Pelican, Albatross, Penguin, Goose, Swan, Duck, Heron, Stork, Crane, Flamingo,
    GoldenEagle, SeaEagle, Buzzard, SnowyOwl, Raven, Rook, Pigeon, Sparrow, Starling, Swallow, Grouse, Vulture,
    Ostrich, Macaw, Toucan, Peafowl, Hornbill, Ibis, Crocodile, Tortoise, Iguana, Monitor, Viper, Butterfly,

    // Fish and everything else that swims
    Herring, Mackerel, Cod, Pollack, SeaBass, Wrasse, Flounder, Salmon, PolarCod,
    Clownfish, Angelfish, Butterflyfish, Parrotfish, BlueTang, Snapper, Grouper, Lionfish, Pufferfish, MorayEel,
    Barracuda, ReefShark, Stingray, MantaRay, SeaTurtle, Seahorse, Octopus,
    Sardine, FlyingFish, Tuna, Mahi, Swordfish, Sunfish, BlueShark, GreatWhiteShark, Hammerhead, WhaleShark,
    Squid, MoonJelly, LionsMane,
    Dolphin, Porpoise, Orca, HumpbackWhale, SpermWhale, BlueWhale, Narwhal, Beluga, Seal, Walrus,
    Lanternfish, Hatchetfish, Anglerfish, Viperfish, GulperEel, GiantSquid, CombJelly, Coelacanth, DumboOctopus,
    Crab, Lobster,
    Trout, Pike, Perch, Carp
}

/// <summary>What an animal is doing. Each is a cycle of eight poses.</summary>
public enum Motion : byte
{
    /// <summary>On its feet, looking about.</summary>
    Stand,
    /// <summary>Head down: grazing, pecking, drinking, tearing at something.</summary>
    Feed,
    Walk,
    /// <summary>Its fastest: a trot, a gallop, bounds.</summary>
    Run,
    /// <summary>Lying down, awake. A seal on its beach, a lion in the shade.</summary>
    Lie,
    /// <summary>Beating its wings.</summary>
    Fly,
    /// <summary>On still wings.</summary>
    Glide,
    /// <summary>Under way in the water: below the surface for what lives there, on it for a duck.</summary>
    Swim
}

/// <summary>What stands on the sea floor and does not go anywhere.</summary>
public enum Growth : byte
{
    Kelp, Bladderwrack, Seagrass, RedWeed,
    BrainCoral, StaghornCoral, TableCoral, PillarCoral, SoftCoral, SeaFan, CoralHead,
    TubeSponge, BarrelSponge, GlassSponge, Anemone, SeaPen, SeaUrchin, Starfish, SeaCucumber, GiantClam, Mussels,
    TubeWorms, BlackSmoker, WeedyBoulder, WhaleBones, Amphorae, Wreck
}
