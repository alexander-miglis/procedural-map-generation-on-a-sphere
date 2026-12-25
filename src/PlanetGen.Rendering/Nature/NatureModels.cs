using System.Numerics;

namespace PlanetGen.Rendering.Nature;

/// <summary>A plant or stone, ready to draw.</summary>
/// <param name="Size">What the sizes of <see cref="Wilderness"/> mean for it, in the model's own metres.</param>
/// <param name="Radius">Of the upright cylinder it fits in.</param>
/// <param name="Height">Of that cylinder.</param>
/// <param name="Leans">Whether it lies along the ground instead of standing upright.</param>
public sealed record NatureModel(Plant Plant, float Size, float Radius, float Height, bool Leans, PlantMesh Fine, PlantMesh Coarse);

/// <summary>Grows one of each. A tenth of a second's work, done once.</summary>
public static class NatureModels
{
    public static NatureModel[] All()
    {
        var models = new NatureModel[Plants.Models];
        Parallel.For(0, models.Length, i =>
        {
            var (plant, variant) = Plants.Of(i);
            int seed = 1000 + i * 37;
            PlantMesh fine = Build(plant, variant, seed, true, out float size), coarse = Build(plant, variant, seed, false, out _);
            var corners = fine.Corners.Select(c => c.At).ToList();
            float radius = corners.Max(c => new Vector2(c.X, c.Z).Length()), height = corners.Max(c => c.Y);
            bool leans = Plants.IsStone(plant) || plant is Plant.Log or Plant.Brushwood or Plant.Vine;
            models[i] = new NatureModel(plant, size, radius, height, leans, fine, coarse);
        });
        return models;
    }

    private static PlantMesh Build(Plant plant, int v, int seed, bool fine, out float size)
    {
        PlantMesh Crown(TreeGrower.Crown c, out float s) { s = c.Height; return TreeGrower.Broad(c, seed, fine); }
        switch (plant)
        {
            case Plant.Spruce:
                size = 24;
                return TreeGrower.Spire(24, v == 0 ? 3.5f : v == 1 ? 2.8f : 4.1f, v == 1 ? 3.2f : 1.2f, 0.27f, v == 1 ? 25 : 28, Skin.Spruce, Skin.BarkConifer, v == 2 ? 0.50f : 0.34f, 0.34f, seed, fine, 0.98f);
            case Plant.Pine:
                return Crown(new(22, v == 0 ? 3.9f : 3.2f, v == 0 ? 9.5f : 7.5f, 13, 3, 1.55f, Skin.Pine, Skin.BarkPine, 0.30f, 1.30f, 620, Flat: 0.50f, Cone: v == 0 ? 0.30f : 0.62f, LeafBright: 1.12f), out size);
            case Plant.Oak:
                return Crown(new(18, v == 0 ? 7.6f : v == 1 ? 6.6f : 7.0f, v == 2 ? 4.6f : 3.4f, v == 1 ? 11 : 13, 4, 2.35f, Skin.Oak, Skin.BarkBroad, 0.46f, 1.45f, 880, Flat: 0.72f, Lean: 0.03f, LeafBright: 0.94f), out size);
            case Plant.Beech:
                return Crown(new(23, v == 0 ? 6.0f : 5.2f, v == 0 ? 5.5f : 7.5f, 14, 4, 2.1f, Skin.Beech, Skin.BarkBroad, 0.40f, 1.45f, 900, Flat: 0.80f, Bright: 1.22f, LeafBright: 0.88f), out size);
            case Plant.Birch:
                return Crown(new(17, v == 0 ? 3.0f : 2.6f, v == 0 ? 4.2f : 5.4f, 12, 3, 1.35f, Skin.Birch, Skin.BarkBirch, 0.17f, 1.25f, 560, Flat: 1.0f, Hang: 0.35f, Cone: 0.42f, Lean: 0.035f, LeafBright: 0.98f), out size);
            case Plant.Kapok:
                return Crown(new(44, v == 0 ? 14 : 12, 27, 17, 4, 4.0f, Skin.Jungle, Skin.BarkBroad, 0.95f, 2.9f, 860, Flat: 0.55f, Umbrella: 0.85f, Buttress: 1.1f, Bright: 1.35f, LeafBright: 0.86f), out size);
            case Plant.Jungle:
                return Crown(new(25, v == 0 ? 6.4f : v == 1 ? 5.4f : 7.0f, v == 0 ? 9f : v == 1 ? 12 : 7, 13, 4, 2.4f, v == 1 ? Skin.Broadleaf : Skin.Jungle, Skin.BarkBroad, 0.36f, 1.95f, 760, Flat: 0.72f, Umbrella: v == 2 ? 0.7f : 0, Buttress: 0.35f, Bright: 1.2f, LeafBright: v == 1 ? 1.2f : 0.95f), out size);
            case Plant.Palm:
                size = 14;
                return TreeGrower.Palm(14, v == 0 ? 4.3f : 3.8f, v == 0 ? 24 : 20, v == 0 ? 0.16f : 0.30f, seed, fine);
            case Plant.Acacia:
                return Crown(new(9, v == 0 ? 6.2f : 5.0f, 4.6f, 14, 3, 1.35f, Skin.Feather, Skin.BarkBroad, 0.24f, 1.25f, 620, Flat: 0.42f, Umbrella: 0.55f, Lean: 0.09f, LeafBright: 0.90f), out size);
            case Plant.Willow:
                return Crown(new(13, v == 0 ? 6.0f : 5.0f, 2.2f, 13, 4, 1.9f, Skin.Willow, Skin.BarkBroad, 0.42f, 1.75f, 780, Flat: 0.95f, Hang: 1.0f, Lean: 0.06f, LeafBright: 0.92f), out size);
            case Plant.SwampCypress:
                return Crown(new(21, v == 0 ? 3.6f : 4.4f, 6.5f, 15, 3, 1.6f, Skin.Heath, Skin.BarkConifer, 0.42f, 1.30f, 640, Flat: 0.62f, Cone: 0.70f, Hang: 0.4f, Buttress: 0.9f, Bright: 1.25f, LeafBright: 0.80f), out size);
            case Plant.Snag:
                size = 11;
                return TreeGrower.Snag(11, v == 1 ? 0.34f : 0.22f, v == 1 ? 5 : 11, v != 1, seed, fine);
            case Plant.StonePine:
                return Crown(new(15, 6.0f, 9.5f, 15, 3, 1.75f, Skin.Pine, Skin.BarkPine, 0.36f, 1.35f, 700, Flat: 0.48f, Umbrella: 0.75f, Lean: 0.05f, LeafBright: 1.10f), out size);
            case Plant.Cypress:
                size = 14;
                return TreeGrower.Pillar(14, 1.15f, 0.20f, Skin.Heath, Skin.BarkConifer, seed, fine, 0.62f);
            case Plant.Apple:
                return Crown(new(4.6f, v == 0 ? 2.4f : 2.0f, 1.35f, 8, 3, 0.95f, Skin.Apple, Skin.BarkBroad, 0.13f, 0.80f, 330, Flat: 0.80f, Lean: 0.06f, LeafBright: 0.92f), out size);
            case Plant.Olive:
                return Crown(new(6.5f, 3.2f, 1.9f, 9, 3, 1.15f, Skin.Willow, Skin.BarkBroad, 0.30f, 0.85f, 420, Flat: 0.72f, Lean: 0.10f, Bright: 1.1f, LeafBright: 0.80f), out size);

            case Plant.Bush: size = 2; return SmallPlants.Bush(2, v == 0 ? 1.25f : 0.95f, v == 0 ? Skin.Oak : Skin.Birch, 0.72f, 130, seed, fine, 0.88f);
            case Plant.Heath: size = 1.2f; return SmallPlants.Bush(1.2f, v == 0 ? 0.95f : 0.62f, Skin.Heath, 0.55f, 105, seed, fine, 0.82f);
            case Plant.BroadBush: size = 2; return SmallPlants.Bush(2, 1.25f, v == 0 ? Skin.Broadleaf : Skin.Jungle, 1.05f, 64, seed, fine, v == 0 ? 1.25f : 0.95f);
            case Plant.Brushwood: size = 2; return SmallPlants.Brushwood(2, seed, fine);
            case Plant.Vine: size = 1.5f; return SmallPlants.Vine(3.9f, 1.5f, seed, fine);
            case Plant.Log: size = 8; return SmallPlants.Log(v == 1 ? 6 : 8, v == 0 ? 0.62f : v == 1 ? 0.52f : 0.44f, v == 1, seed, fine);
            case Plant.Stump: size = 0.8f; return SmallPlants.Stump(v == 0 ? 0.55f : 0.95f, 0.72f, v == 0, seed, fine);
            case Plant.Reeds: size = 2; return SmallPlants.Sward(2, 0.85f, 12, 1.15f, Skin.Reed, seed, fine, v == 0 ? 1 : 0.9f);
            case Plant.Cattails: size = 2; return SmallPlants.Sward(2, 0.70f, 9, 1.15f, Skin.Cattail, seed, fine, 1);
            case Plant.Fern: size = 0.8f; return SmallPlants.Fern(0.8f, v == 0 ? 11 : 8, seed, fine);
            case Plant.Sedge: size = 0.6f; return SmallPlants.Tuft(0.6f, 0.95f, 0.10f, 7, 0.35f, Skin.Sedge, seed, fine, v == 0 ? 0.95f : 0.82f);
            case Plant.Grass: size = 0.5f; return SmallPlants.Turf(0.5f, v == 0 ? 0.62f : v == 1 ? 0.75f : 0.45f, v == 0 ? 13 : v == 1 ? 17 : 8, Skin.Grass, seed, fine, 0.97f + 0.06f * v);
            case Plant.Herb: size = 0.4f; return SmallPlants.Rosette(0.4f, seed, fine);

            case Plant.Boulder:
                size = 2;
                return RockCutter.Stone(v == 0 ? new(2.1f, 1.6f, 1.7f) : v == 1 ? new(2.0f, 2.1f, 1.5f) : new(2.2f, 1.3f, 1.6f), 11 + v * 3, 0.16f, 0.30f, seed, fine ? 4 : 2);
            case Plant.Erratic:
                size = 2;
                return RockCutter.Stone(v == 0 ? new(2.1f, 1.55f, 1.8f) : new(2.2f, 1.35f, 1.6f), 9 + v * 3, 0.72f, 0.28f, seed, fine ? 4 : 2);
            case Plant.Slab:
                size = 2;
                return RockCutter.Stone(v == 0 ? new(2.3f, 0.85f, 1.7f) : new(2.4f, 0.65f, 1.5f), 12, 0.12f, 0.36f, seed, fine ? 4 : 2);
            default:
                size = 1;
                return RockCutter.Handful(v == 0 ? 15 : v == 1 ? 10 : 20, v == 1 ? 0.25f : 0.75f, seed, fine);
        }
    }
}
