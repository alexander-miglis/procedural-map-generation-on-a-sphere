using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

public sealed partial class Planet
{
    /// <summary>
    /// Picks plate seed regions and grows them outwards with a randomised flood fill, so plate
    /// outlines end up ragged rather than perfectly Voronoi-shaped. Each plate gets a random
    /// rotation axis (its drift) and a coin flip for oceanic vs continental crust.
    /// </summary>
    private void AssignPlates()
    {
        int n = Mesh.RegionCount;
        var rng = new Rng(Options.Seed ^ 0x21A7E5);

        int plateCount = Math.Clamp(Options.PlateCount, 2, Math.Max(2, n / 8));

        // Distinct seed regions.
        var roots = new List<int>(plateCount);
        var used = new HashSet<int>();
        int attempts = 0;
        while (roots.Count < plateCount && attempts++ < plateCount * 200)
        {
            int r = rng.NextInt(n);
            if (used.Add(r)) roots.Add(r);
        }
        plateCount = roots.Count;

        PlateRootRegion = roots.ToArray();
        PlateIsOceanic = new bool[plateCount];
        PlateAxis = new Vec3[plateCount];
        for (int p = 0; p < plateCount; p++)
        {
            PlateIsOceanic[p] = rng.NextDouble() < Options.OceanicPlateFraction;
            PlateAxis[p] = rng.NextUnitVector();
        }

        // Randomised BFS: every region joins the plate that reaches it first.
        RegionPlate = new int[n];
        Array.Fill(RegionPlate, -1);

        var queue = new List<int>(n);
        for (int p = 0; p < plateCount; p++)
        {
            RegionPlate[roots[p]] = p;
            queue.Add(roots[p]);
        }

        for (int head = 0; head < queue.Count; head++)
        {
            int pos = head + rng.NextInt(queue.Count - head);
            (queue[head], queue[pos]) = (queue[pos], queue[head]);
            int current = queue[head];

            foreach (int nb in Mesh.NeighborsOf(current))
            {
                if (RegionPlate[nb] != -1) continue;
                RegionPlate[nb] = RegionPlate[current];
                queue.Add(nb);
            }
        }

        // Isolated regions (shouldn't happen on a closed mesh, but be safe).
        for (int r = 0; r < n; r++)
            if (RegionPlate[r] < 0) RegionPlate[r] = 0;
    }

    /// <summary>Drift velocity of the plate owning <paramref name="r"/>, at that region's position.</summary>
    public Vec3 PlateVelocity(int r)
    {
        Vec3 p = Mesh.RegionXyz[r];
        return PlateAxis[RegionPlate[r]].Cross(p) * Options.PlateSpeed;
    }
}
