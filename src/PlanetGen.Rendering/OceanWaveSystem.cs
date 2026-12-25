namespace PlanetGen.Rendering;

/// <summary>One Gerstner component: a single travelling wave train.</summary>
public readonly record struct GerstnerWave(
    double DirEast, double DirNorth,
    double WavenumberPerMetre,   // k = 2*pi / wavelength
    double AmplitudeMetres,
    double AngularSpeed,         // omega = 2*pi / period
    double Steepness,            // Gerstner Q: how far crests pinch forward
    double Phase,
    int Group);

/// <summary>
/// A swell group: a slow envelope that rises and falls across the whole wave field. Groups with
/// slightly different periods beat against each other, which is what produces sets -- a few small
/// waves, a couple of medium ones, then the big one -- instead of metronomic identical breakers.
/// </summary>
public readonly record struct WaveGroup(
    double DirEast, double DirNorth,
    double AngularSpeed,          // temporal frequency of the envelope
    double WavenumberPerMetre,    // spatial frequency, travelling at the group velocity
    double Phase,
    double Weight);

/// <summary>
/// Builds the ocean's wave field deterministically from the world seed and the current
/// <see cref="SeaState"/>.
///
/// Everything is derived, nothing is authored: wavelengths come from the deep-water dispersion
/// relation (L = g T^2 / 2pi, so period alone fixes wavelength and speed and they can never
/// disagree), amplitudes share out the significant wave height the wind implies, and directions
/// scatter around the swell and wind headings by an amount that widens as the sea gets confused.
/// The same seed and sea state always produce the same ocean; the simulation's only other input
/// is continuous time.
/// </summary>
public sealed class OceanWaveSystem
{
    /// <summary>Hard ceiling; must match MAX_WAVES in the shader.</summary>
    public const int MaxWaves = 16;
    public const int MaxGroups = 4;

    private const double Gravity = 9.81;

    public IReadOnlyList<GerstnerWave> Waves { get; }
    public IReadOnlyList<WaveGroup> Groups { get; }

    /// <summary>Total Gerstner steepness across the field: 1 is the folding limit.</summary>
    public double TotalSteepness { get; }

    private OceanWaveSystem(List<GerstnerWave> waves, List<WaveGroup> groups, double steepness)
    {
        Waves = waves;
        Groups = groups;
        TotalSteepness = steepness;
    }

    /// <summary>
    /// Generates the wave field. <paramref name="waveCount"/> is clamped into 6..16; twelve
    /// components in three groups is the default, which is enough for the sea to stop looking
    /// periodic and few enough to evaluate several times a pixel.
    /// </summary>
    public static OceanWaveSystem Build(int planetSeed, int oceanSeed, SeaState sea, int waveCount = 15)
    {
        waveCount = Math.Clamp(waveCount, 6, MaxWaves);
        var rng = new Rng(Hash(planetSeed, oceanSeed, 0x0CEA));

        // Five rungs per group rather than four: the fifth reaches sub-metre wavelengths, which
        // is the texture you see under your own feet. Anything coarser leaves close water looking
        // like a polished sheet no matter how tall the swell is.
        int groupCount = Math.Clamp(waveCount / 5, 2, MaxGroups);
        int perGroup = Math.Min(waveCount / groupCount, 5);
        waveCount = perGroup * groupCount;

        double swellDir = sea.PrimarySwellDirectionDegrees * Math.PI / 180.0;
        double windDir = sea.WindDirectionDegrees * Math.PI / 180.0;
        double storm = Math.Clamp(sea.StormStrength, 0, 1);

        // A confused sea spreads; a clean swell arrives from one direction. Storms widen it further.
        double spread = (0.18 + 0.42 * storm) * Math.PI;

        // Group 0 is the wind sea, and its period comes from the WIND, not from the swell: a
        // 9 m/s breeze raises about a 5 s wave (roughly 40 m), and that -- not the long swell
        // rolling under it -- is what the eye actually reads as the texture of water. Giving
        // every group the swell's period made a technically-correct 1.7 m sea that looked like
        // polished glass, because 1.7 m spread over 190 m wavelengths is a 0.3 degree slope.
        // The remaining groups are swell, straddling the dominant period.
        double windSeaPeriod = Math.Clamp(0.55 * sea.WindSpeed, 1.8, 12.0);
        var periodScale = new[] { 1.0, 0.78, 1.0, 1.28 };   // group 0 overridden below

        var waves = new List<GerstnerWave>(waveCount);
        var groups = new List<WaveGroup>(groupCount);

        // Energy share per group. The wind sea carries most of it -- that is what makes a sea
        // look windy -- and the swell groups divide the rest.
        var groupWeight = new double[groupCount];
        double weightSum = 0;
        for (int g = 0; g < groupCount; g++)
        {
            groupWeight[g] = g == 0 ? 1.35 : 0.55 + 0.25 * rng.NextDouble();
            weightSum += groupWeight[g];
        }

        double hs = sea.SignificantHeightMeters;

        for (int g = 0; g < groupCount; g++)
        {
            double period = (g == 0 ? windSeaPeriod : sea.PrimarySwellPeriod * periodScale[g])
                          * (0.94 + 0.12 * rng.NextDouble());
            // Longer swell holds its heading; short wind chop follows the wind and scatters more.
            double follow = Math.Clamp((period - 6.0) / 8.0, 0, 1);
            double baseDir = swellDir + (windDir - swellDir) * (1.0 - follow);
            double groupDir = baseDir + rng.Range(-0.25, 0.25) * spread;

            double groupShare = groupWeight[g] / weightSum;
            // Each group is a ladder, not a cluster. A real sea runs from the swell all the way
            // down to the chop the wind is raising on top of it, and that is most of what the eye
            // reads as water: a set of components within +-16% of one period is a single wave
            // train, and a single wave train at swell wavelengths looks like polished glass.
            // Periods step down geometrically, so an 11 s group also carries 6.8 s, 4.2 s and
            // 2.6 s -- 190 m down to 10 m.
            double[] rung = { 1.0, 0.62, 0.385, 0.24, 0.15 };
            // Significant height is 4x the surface's standard deviation and the components are
            // independent, so their amplitudes add in QUADRATURE, not linearly. Summing them
            // linearly (as an amplitude "budget") under-drives every component by the square root
            // of their number, which is the other half of why the first sea came out flat.
            double sumSq = 0;
            for (int i = 0; i < perGroup; i++)
            {
                double r = Math.Pow(rung[i % rung.Length], 1.5);
                sumSq += r * r;
            }
            double groupHs = hs * Math.Sqrt(groupWeight[g] / weightSum);
            double ampScale = groupHs / (Math.Sqrt(8.0) * Math.Sqrt(sumSq));

            for (int i = 0; i < perGroup; i++)
            {
                double step = rung[i % rung.Length] * (1.0 + rng.Range(-0.09, 0.09));
                double p = period * step;
                double omega = 2 * Math.PI / p;
                double wavelength = Gravity * p * p / (2 * Math.PI);   // deep-water dispersion
                double k = 2 * Math.PI / wavelength;

                // Short waves are the wind's, and the wind's sea is far more spread than swell:
                // chop fans out around the heading while the long swell holds its line.
                double chop = 1.0 - Math.Clamp((p - 2.0) / 8.0, 0, 1);
                double localSpread = spread * (0.35 + 1.15 * chop);
                double offset = rng.Range(-1.0, 1.0);
                double dir = groupDir + offset * Math.Abs(offset) * localSpread
                           + (windDir - groupDir) * 0.55 * chop;

                // Energy falls with wavelength as L^0.75, so the short rungs come out slightly
                // steeper than the long ones -- which is what chop on top of swell looks like.
                double amp = ampScale * Math.Pow(step, 1.5);

                waves.Add(new GerstnerWave(
                    Math.Sin(dir), Math.Cos(dir),
                    k, amp, omega,
                    0,                                  // filled in below, once the total is known
                    rng.Range(0, 2 * Math.PI),
                    g));
            }

            // The envelope travels at the group velocity, which in deep water is half the phase
            // speed -- that is why sets visibly roll through a swell more slowly than the crests do.
            double dominantK = 2 * Math.PI / (Gravity * period * period / (2 * Math.PI));
            double phaseSpeed = (2 * Math.PI / period) / dominantK;
            double envelopeK = dominantK / 11.0;
            groups.Add(new WaveGroup(
                Math.Sin(groupDir), Math.Cos(groupDir),
                envelopeK * phaseSpeed * 0.5,
                envelopeK,
                rng.Range(0, 2 * Math.PI),
                groupShare));
        }

        // Steepness is shared out so the SUM of Q*k*A over the field reaches a known total. That
        // total is the field's folding limit -- at 1 the surface pinches into a cusp -- which is
        // what makes the same number usable as the whitecap and breaking driver downstream.
        double totalSteep = 0.52 + 0.34 * storm;
        var sized = new List<GerstnerWave>(waves.Count);
        double norm = 0;
        foreach (var w in waves) norm += w.WavenumberPerMetre * w.AmplitudeMetres;
        foreach (var w in waves)
        {
            double ka = w.WavenumberPerMetre * w.AmplitudeMetres;
            double q = norm > 1e-9 ? totalSteep * (ka / norm) / Math.Max(ka, 1e-9) : 0;
            sized.Add(w with { Steepness = q });
        }

        return new OceanWaveSystem(sized, groups, totalSteep);
    }

    /// <summary>
    /// The same sea, its phases set so that at this moment and place it lies as <paramref name="before"/>
    /// does. A wave's phase is its speed times all the time that has passed: change the wind a little
    /// after an hour, and without this every crest would leap to somewhere else.
    /// </summary>
    public OceanWaveSystem Following(OceanWaveSystem before, double eastMetres, double northMetres, double seconds)
    {
        if (before.Waves.Count != Waves.Count || before.Groups.Count != Groups.Count) return this;
        static double Turn(double x) => x - Math.Floor(x / (2 * Math.PI)) * (2 * Math.PI);
        var waves = Waves.Select((w, i) =>
        {
            GerstnerWave o = before.Waves[i];
            double Along(GerstnerWave v) => v.WavenumberPerMetre * (v.DirEast * eastMetres + v.DirNorth * northMetres);
            return w with { Phase = Turn(o.Phase + Along(o) - Along(w) + (w.AngularSpeed - o.AngularSpeed) * seconds) };
        }).ToList();
        var groups = Groups.Select((g, i) =>
            g with { Phase = Turn(before.Groups[i].Phase + (g.AngularSpeed - before.Groups[i].AngularSpeed) * seconds) }).ToList();
        return new OceanWaveSystem(waves, groups, TotalSteepness);
    }

    /// <summary>
    /// Flattens the field into the four uniform arrays the shader reads. Layout:
    /// waveA = (dir.e, dir.n, k, amplitude); waveB = (omega, Q, phase, group);
    /// groupP = (omega, phase, k, weight); groupD = (dir.e, dir.n).
    /// </summary>
    public void Pack(float[] waveA, float[] waveB, float[] groupP, float[] groupD)
    {
        for (int i = 0; i < Waves.Count && i < MaxWaves; i++)
        {
            var w = Waves[i];
            waveA[i * 4 + 0] = (float)w.DirEast;
            waveA[i * 4 + 1] = (float)w.DirNorth;
            waveA[i * 4 + 2] = (float)w.WavenumberPerMetre;
            waveA[i * 4 + 3] = (float)w.AmplitudeMetres;
            waveB[i * 4 + 0] = (float)w.AngularSpeed;
            waveB[i * 4 + 1] = (float)w.Steepness;
            waveB[i * 4 + 2] = (float)w.Phase;
            waveB[i * 4 + 3] = w.Group;
        }
        for (int g = 0; g < Groups.Count && g < MaxGroups; g++)
        {
            var q = Groups[g];
            groupP[g * 4 + 0] = (float)q.AngularSpeed;
            groupP[g * 4 + 1] = (float)q.Phase;
            groupP[g * 4 + 2] = (float)q.WavenumberPerMetre;
            groupP[g * 4 + 3] = (float)q.Weight;
            groupD[g * 2 + 0] = (float)q.DirEast;
            groupD[g * 2 + 1] = (float)q.DirNorth;
        }
    }

    private static uint Hash(params int[] values)
    {
        uint h = 2166136261;
        foreach (int v in values)
        {
            h ^= (uint)v;
            h *= 16777619;
        }
        return h;
    }

    /// <summary>xorshift32: small, fast and identical on every machine, which is the whole point.</summary>
    private struct Rng
    {
        private uint _s;
        public Rng(uint seed) => _s = seed == 0 ? 0x9E3779B9 : seed;

        public double NextDouble()
        {
            _s ^= _s << 13;
            _s ^= _s >> 17;
            _s ^= _s << 5;
            return (_s & 0xFFFFFF) / (double)0x1000000;
        }

        public double Range(double lo, double hi) => lo + (hi - lo) * NextDouble();
    }
}
