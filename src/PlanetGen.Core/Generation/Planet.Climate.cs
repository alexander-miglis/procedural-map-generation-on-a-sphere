using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

public sealed partial class Planet
{
    /// <summary>
    /// Temperature falls off from the equator to the poles and again with altitude. The lapse rate
    /// is what puts permanent snow on high ground even in the tropics.
    /// </summary>
    private void AssignTemperature()
    {
        int n = Mesh.RegionCount;
        var temperature = new double[n];
        RegionTemperature = temperature;

        double falloff = Math.Max(0.05, Options.TemperatureLatitudeFalloff);
        double pole = Options.PoleTemperature;
        double span = Options.EquatorTemperature - pole;
        double lapse = Options.TemperatureLapseRate;
        double offset = Options.TemperatureOffset;

        Work.ForRanges(n, (from, to) =>
        {
            for (int r = from; r < to; r++)
            {
                double lat = Mesh.RegionXyz[r].Latitude;
                double t = pole + span * Math.Pow(Math.Max(0, Math.Cos(lat)), falloff);

                if (RegionElevation[r] > 0) t -= lapse * RegionElevation[r];

                temperature[r] = Math.Clamp(t + offset, 0.0, 1.0);
            }
        });
    }

    /// <summary>
    /// A cheap but well-behaved rainfall model. Wind blows moisture across the surface; the ocean
    /// tops it up, and it rains out at a base rate plus an orographic bonus wherever the air has to
    /// climb. Iterating the advection carries moisture inland and leaves dry rain shadows behind
    /// mountain ranges, which is the effect that makes a map read as plausible.
    /// </summary>
    private void AssignMoisture()
    {
        int n = Mesh.RegionCount;
        RegionWind = new Vec3[n];

        // 1. Wind field.
        double windAngle = Options.WindAngleDegrees * Math.PI / 180.0;
        bool uniformWind = Options.WindModel == WindModel.Uniform;
        double uniformU = Math.Cos(windAngle), uniformV = Math.Sin(windAngle);
        double bands = Options.WindBands, tilt = Options.WindPolewardTilt;

        Work.ForRanges(n, (from, to) =>
        {
            for (int r = from; r < to; r++)
            {
                Vec3 p = Mesh.RegionXyz[r];
                Vec3.TangentFrame(p, out Vec3 east, out Vec3 north);

                double u, v;
                if (uniformWind)
                {
                    u = uniformU;
                    v = uniformV;
                }
                else
                {
                    double lat = p.Latitude;
                    // Alternating bands: easterly trades near the equator, westerlies further out.
                    u = -Math.Cos(bands * lat);
                    v = tilt * Math.Sign(lat);
                }

                Vec3 w = east * u + north * v;
                RegionWind[r] = w.LengthSquared > 1e-12 ? w.Normalized() : east;
            }
        });

        // 2. For every region find the two neighbours it receives air from, weighted by how well
        //    they line up with the wind. Doing this once turns advection into a cheap sparse blend.
        var up0 = new int[n];
        var up1 = new int[n];
        var w0 = new double[n];
        var w1 = new double[n];

        Work.ForRanges(n, (from, to) =>
        {
            for (int r = from; r < to; r++)
            {
                Vec3 p = Mesh.RegionXyz[r];
                Vec3 upwind = -RegionWind[r];

                int best0 = -1, best1 = -1;
                double score0 = 0, score1 = 0;

                foreach (int nb in Mesh.NeighborsOf(r))
                {
                    Vec3 d = (Mesh.RegionXyz[nb] - p).TangentTo(p);
                    if (d.LengthSquared < 1e-18) continue;
                    double score = d.Normalized().Dot(upwind);
                    if (score <= 0) continue;

                    if (score > score0) { best1 = best0; score1 = score0; best0 = nb; score0 = score; }
                    else if (score > score1) { best1 = nb; score1 = score; }
                }

                double total = score0 + score1;
                up0[r] = best0; up1[r] = best1;
                w0[r] = total > 0 ? score0 / total : 0;
                w1[r] = total > 0 ? score1 / total : 0;
            }
        });

        // 3. Iterate the advection to a steady state.
        //
        //    One iteration moves air one region downwind, so both the number of iterations and the
        //    per-step rainout have to scale with the mesh spacing. Otherwise raising the point
        //    count would silently turn every continent into a desert.
        double spacing = 2.0 / Math.Sqrt(n);
        double baseRainPerStep = Math.Clamp(Options.BaseRainRate * spacing, 0, 1);

        var humidity = new double[n];
        var next = new double[n];
        var rain = new double[n];

        var landElevation = new double[n];
        var isWater = new bool[n];
        for (int r = 0; r < n; r++)
        {
            isWater[r] = RegionElevation[r] < 0;
            landElevation[r] = Math.Max(0, RegionElevation[r]);
            humidity[r] = isWater[r] ? Options.Evaporation : 0;
        }

        // Rising air responds to the broad shape of the land, not to single-cell noise. Driving
        // the orographic term from the raw field makes every random bump rain, which strips the
        // air within a few cells of any coast and leaves the interior uniformly dead.
        double[] relief = SmoothField(landElevation, 2);

        int iterations = Options.MoistureIterations > 0
            ? Options.MoistureIterations
            : (int)Math.Clamp(2.5 / spacing, 60, 500);

        // Hoisted out of the inner loop: these are property reads on a reference type, and this
        // loop runs iterations * regions times.
        double evaporation = Options.Evaporation;
        double orographic = Options.OrographicRain;

        // Convergence check cadence. The field relaxes geometrically, so it is usually settled
        // well before the iteration cap; testing every step would cost more than it saves.
        const int checkEvery = 16;
        const double settled = 1e-5;
        bool autoStop = Options.MoistureIterations <= 0;

        // Max is associative and exact in floating point, so the reduction -- and therefore the
        // iteration at which the loop stops -- does not depend on how the range was split.
        double maxDelta = 0;
        object deltaLock = new();

        for (int iter = 0; iter < iterations; iter++)
        {
            double[] source = humidity, target = next;
            bool measure = autoStop && iter % checkEvery == checkEvery - 1;

            // Jacobi iteration: element r reads only `source` and writes only element r of the
            // outputs, so splitting the range across threads cannot change the result.
            Work.ForRanges(n, (from, to) =>
            {
                double localDelta = 0;
                for (int r = from; r < to; r++)
                {
                    int a = up0[r], b = up1[r];
                    double incoming = 0, upRelief = 0;
                    if (a >= 0) { incoming += w0[r] * source[a]; upRelief += w0[r] * relief[a]; }
                    if (b >= 0) { incoming += w1[r] * source[b]; upRelief += w1[r] * relief[b]; }

                    // Air over water is topped back up towards saturation.
                    if (isWater[r]) incoming = Math.Max(incoming, evaporation);

                    // The orographic term is already a per-step elevation gain, so needs no
                    // scaling. Cap the total so no single cell wrings the air completely dry.
                    double lift = Math.Max(0, relief[r] - upRelief);
                    double fraction = Math.Clamp(baseRainPerStep + orographic * lift, 0, 0.6);

                    double wet = incoming * fraction;
                    rain[r] = wet;
                    double updated = incoming - wet;
                    if (measure)
                    {
                        double change = Math.Abs(updated - target[r]);
                        if (change > localDelta) localDelta = change;
                    }
                    target[r] = updated;
                }

                if (measure)
                {
                    lock (deltaLock)
                        if (localDelta > maxDelta) maxDelta = localDelta;
                }
            });

            (humidity, next) = (next, humidity);

            if (measure)
            {
                // `target` held the state from two iterations ago, so this compares like with like.
                if (maxDelta < settled) break;
                maxDelta = 0;
            }
        }

        // 4. Report the humidity still being carried, not the instantaneous rain rate.
        //
        //    Rain rate spikes by two orders of magnitude on the first land cell of every coast and
        //    collapses immediately inland, which makes for a useless biome input. Carried humidity
        //    falls off smoothly with distance from the sea and still drops sharply on the lee side
        //    of a mountain range, so rain shadows survive without the coastal ringing.
        double saturation = Math.Max(1e-6, Options.Evaporation);

        RegionMoisture = new double[n];
        double gamma = Math.Max(0.05, Options.MoistureGamma);
        for (int r = 0; r < n; r++)
        {
            double m = isWater[r] ? 1.0 : Math.Clamp(humidity[r] / saturation, 0, 1);
            RegionMoisture[r] = Math.Pow(m, gamma);
        }
    }

    /// <summary>Averages a per-region field with its neighbours a few times.</summary>
    private double[] SmoothField(double[] field, int passes)
    {
        int n = Mesh.RegionCount;
        var current = (double[])field.Clone();
        var scratch = new double[n];

        for (int pass = 0; pass < passes; pass++)
        {
            double[] source = current, target = scratch;
            Work.ForRanges(n, (from, to) =>
            {
                for (int r = from; r < to; r++)
                {
                    double sum = source[r];
                    int count = 1;
                    foreach (int nb in Mesh.NeighborsOf(r)) { sum += source[nb]; count++; }
                    target[r] = sum / count;
                }
            });
            (current, scratch) = (scratch, current);
        }

        return current;
    }
}
