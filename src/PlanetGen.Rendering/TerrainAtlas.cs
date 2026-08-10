using PlanetGen.Core.Generation;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// The GPU-side representation of a planet: its fields and river network baked into sampleable
/// textures, plus the biome colour lookup table. Built once per planet (and river threshold) and
/// reused for every frame.
/// </summary>
public sealed class TerrainAtlas : IDisposable
{
    public SKImage Fields { get; }
    public SKImage BiomeLut { get; }
    public SKImage Rivers { get; }
    public SKImage Archetypes { get; }

    private TerrainAtlas(SKImage fields, SKImage lut, SKImage rivers, SKImage archetypes)
    {
        Fields = fields;
        BiomeLut = lut;
        Rivers = rivers;
        Archetypes = archetypes;
    }

    public static TerrainAtlas Build(Planet planet, IReadOnlyList<RiverPolyline> rivers)
    {
        using var fields = FieldTexture.BakeFields(planet, HydraulicErosion.For(planet));
        using var lut = FieldTexture.BakeBiomeLut();
        using var riverBitmap = FieldTexture.BakeRivers(rivers);
        using var archetypes = FieldTexture.BakeArchetypes(planet);
        return new TerrainAtlas(
            SKImage.FromBitmap(fields),
            SKImage.FromBitmap(lut),
            SKImage.FromBitmap(riverBitmap),
            SKImage.FromBitmap(archetypes));
    }

    public void Dispose()
    {
        Fields.Dispose();
        BiomeLut.Dispose();
        Rivers.Dispose();
        Archetypes.Dispose();
    }
}
