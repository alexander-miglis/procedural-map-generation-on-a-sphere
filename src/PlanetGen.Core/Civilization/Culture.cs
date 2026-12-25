namespace PlanetGen.Core.Civilization;

/// <summary>
/// The people of a realm: the tongue they name their towns in and the way they build. The order is that
/// of the tongues in <see cref="PlaceNames"/>.
/// </summary>
public enum Culture : byte
{
    /// <summary>Timber frames, flint and pale limestone, Gothic towers with flat battlements.</summary>
    English,
    /// <summary>Tarred timber on stone feet, turf and shingle, dragon heads on the gables.</summary>
    Norse,
    /// <summary>Cream stone under steep blue slate, round towers with pointed hats.</summary>
    French,
    /// <summary>Red brick and white trim, log houses with carved frames, onion domes and tent roofs.</summary>
    Slavic,
    /// <summary>Whitewash and golden stone under low red tiles, horseshoe arches, courtyards with water.</summary>
    Iberian
}
