using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>
/// Assigns each region a blend of terrain archetypes from the planet's own tectonics and climate
/// (PLAN.md 2.1). Weights rather than hard identities, so neighbouring country transitions rather
/// than switching.
///
/// This is the single source of truth: the atlas bake and any tooling both query it, so a region
/// can never be classified one way for rendering and another way for anything else.
/// </summary>
public sealed class ArchetypeClassifier
{
    public readonly record struct Weights(double Alpine, double Dunes, double Mesa, double Badlands)
    {
        /// <summary>Ordinary rolling country -- whatever the named archetypes do not claim.</summary>
        public double Rolling => Math.Clamp(1 - (Alpine + Dunes + Mesa + Badlands), 0, 1);

        public string Dominant
        {
            get
            {
                double best = Rolling;
                string name = "rolling";
                if (Alpine > best) { best = Alpine; name = "alpine"; }
                if (Dunes > best) { best = Dunes; name = "dunes"; }
                if (Mesa > best) { best = Mesa; name = "mesa"; }
                if (Badlands > best) { name = "badlands"; }
                return name;
            }
        }
    }

    private readonly Planet _planet;
    private readonly SimplexNoise3D _variety;

    public ArchetypeClassifier(Planet planet)
    {
        _planet = planet;
        _variety = new SimplexNoise3D(planet.Options.Seed ^ 0x5EC7);
    }

    /// <summary>Archetype blend for a region.</summary>
    public Weights Of(int region)
    {
        double elevation = _planet.RegionElevation[region];
        double moisture = _planet.RegionMoisture[region];
        double temperature = _planet.RegionTemperature[region];

        // A slow mask so climate does not decide everything: neighbouring regions of equal
        // moisture still differ, which is what stops whole continents looking uniform.
        double mask = 0.5 + 0.5 * _variety.Fbm(_planet.Mesh.RegionXyz[region], 3, 3.1);
        double dry = Math.Clamp((1 - moisture) * (0.55 + 0.9 * mask), 0, 1);

        double alpine = Smoothstep(0.34, 0.78, elevation);
        double lowland = 1 - Smoothstep(0.10, 0.38, elevation);
        double upland = Smoothstep(0.14, 0.44, elevation) * (1 - alpine);
        double hot = Smoothstep(0.55, 0.85, temperature);

        double dunes = dry * dry * hot * lowland;
        double mesa = dry * upland * (1 - dunes) * Smoothstep(0.35, 0.75, mask);
        // Badlands used to require mid elevations while also requiring "not upland", which the
        // same elevations create -- the two factors cancelled and it never won anywhere.
        double badlands = dry * Smoothstep(0.03, 0.17, elevation) * (1 - alpine) * (1 - dunes)
                        * Smoothstep(0.60, 0.20, mask);

        // Land only, and never claiming more than the whole budget.
        double land = Smoothstep(-0.02, 0.05, elevation);
        double total = alpine + dunes + mesa + badlands;
        double scale = land * (total > 1 ? 1 / total : 1);

        return new Weights(
            Math.Clamp(alpine * scale, 0, 1),
            Math.Clamp(dunes * scale, 0, 1),
            Math.Clamp(mesa * scale, 0, 1),
            Math.Clamp(badlands * scale, 0, 1));
    }

    private static double Smoothstep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / (edge1 - edge0), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
