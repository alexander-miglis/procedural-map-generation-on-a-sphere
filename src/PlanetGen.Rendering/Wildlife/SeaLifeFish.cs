using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A fin in the middle line. Places along the body and heights are in lengths of the fish.</summary>
internal sealed record Fin(double From, double To, Line Height)
{
    /// <summary>On the belly instead of the back.</summary>
    public bool Below { get; init; }

    /// <summary>How far back its rays lean, for each length that they are high.</summary>
    public double Lean { get; init; } = 0.6;

    /// <summary>Stiff spines with the membrane cut out between them. 0: soft rays.</summary>
    public int Spines { get; init; }

    public int Columns { get; init; } = 9;
    public int Rows { get; init; } = 3;

    /// <summary>Colours at the root and at the edge; none: those of the fish's fins.</summary>
    public uint? Root { get; init; }
    public uint? Tip { get; init; }

    /// <summary>Another colour from this height up, with a crisp line below it.</summary>
    public uint? Rim { get; init; }
    public double RimFrom { get; init; } = 0.85;

    /// <summary>How far the membrane is cut in between spines.</summary>
    public double Notch { get; init; } = 0.22;

    public double Thick { get; init; } = 0.0035;

    /// <summary>Beats from side to side by this much of its height.</summary>
    public double Scull { get; init; }

    /// <summary>What else is painted on it.</summary>
    public Action<Flesh>? Marks { get; init; }

    /// <summary>Not worth drawing in the middle distance.</summary>
    public bool Small { get; init; }
}

/// <summary>One of a pair of fins.</summary>
/// <param name="S">Where its root is along the body.</param>
/// <param name="H">And how high up the body, -1..1.</param>
internal sealed record Paddle(double S, double H, double Length, double Width)
{
    /// <summary>Degrees: 0 lies back along the body, 90 stands straight out.</summary>
    public double Out { get; init; } = 30;

    /// <summary>Degrees that the tip hangs below the root.</summary>
    public double Droop { get; init; } = 15;

    /// <summary>Degrees: 0 stands on edge as a perch's, 90 lies level as a shark's.</summary>
    public double Level { get; init; }

    /// <summary>Its width from the root to the tip.</summary>
    public Line Shape { get; init; } = Fan;

    /// <summary>How far the tip is swept back, in its lengths.</summary>
    public double Sweep { get; init; }

    /// <summary>Degrees it swings to either side as it rows, and how many strokes to a beat of the tail.</summary>
    public double Row { get; init; } = 6;
    public int Strokes { get; init; } = 1;

    /// <summary>How round its end is.</summary>
    public double Blunt { get; init; } = 0.25;

    public double Thick { get; init; } = 0.0035;
    public int Columns { get; init; } = 7;
    public int Rows { get; init; } = 4;

    /// <summary>How far in it is cut between its rays.</summary>
    public double Notch { get; init; }

    public uint? Root { get; init; }
    public uint? Tip { get; init; }
    public uint? Rim { get; init; }
    public double RimFrom { get; init; } = 0.85;

    /// <summary>What else is painted on it.</summary>
    public Action<Flesh>? Marks { get; init; }

    public static readonly Line Fan = new(0, 0.32, 0.3, 0.7, 0.65, 1, 0.88, 0.9, 1, 0.6),
        Leaf = new(0, 0.5, 0.35, 1, 0.7, 0.85, 1, 0.25),
        Sickle = new(0, 1, 0.3, 0.8, 0.65, 0.48, 0.9, 0.2, 1, 0.04);
}

/// <summary>A tail fin.</summary>
/// <param name="Span">Half its height.</param>
/// <param name="Fork">How far in the middle is cut out, in lengths of the fish; below nothing it bulges.</param>
internal sealed record Tail(double Span, double Fork)
{
    /// <summary>The upper and the lower lobe against the span.</summary>
    public double Upper { get; init; } = 1;
    public double Lower { get; init; } = 1;

    /// <summary>How much further back the upper lobe reaches than the lower.</summary>
    public double Skew { get; init; }

    /// <summary>Under 1 the lobes spread at once, over 1 they leave the body in a curve.</summary>
    public double Flare { get; init; } = 0.85;

    /// <summary>1 is a sharp V, 2 a round one.</summary>
    public double Bay { get; init; } = 1.3;

    /// <summary>How round the corners are.</summary>
    public double Round { get; init; }

    public int Columns { get; init; } = 13;
    public double Thick { get; init; } = 0.004;
    public uint? Root { get; init; }
    public uint? Tip { get; init; }
    public uint? Rim { get; init; }
    public double RimFrom { get; init; } = 0.85;

    /// <summary>What else is painted on it.</summary>
    public Action<Flesh>? Marks { get; init; }
}

/// <summary>
/// The measurements of a fish. Lengths are parts of its whole length, from the snout to the tips of its tail; heights on the
/// body run from -1, the belly, to 1, the back.
/// </summary>
internal sealed record Fish
{
    /// <summary>Metres.</summary>
    public required double Length { get; init; }
    public required Line Top { get; init; }
    public required Line Bottom { get; init; }
    public required Line Wide { get; init; }
    public double Ridge { get; init; } = 1.1;
    public double Keel { get; init; } = 1.15;
    public double Waist { get; init; } = 0.52;

    /// <summary>Where the flesh ends inside the tail fin.</summary>
    public double Stock { get; init; } = 0.86;

    public int Rows { get; init; } = 15;
    public int Sides { get; init; } = 12;

    /// <summary>
    /// Where the rows of corners are, for a pattern whose edges lie along them: near by, in the middle distance and far away, where
    /// a colour is that of a whole row and fades to the next.
    /// </summary>
    public double[]? Stations { get; init; }
    public double[]? FarStations { get; init; }
    public double[]? LastStations { get; init; }

    /// <summary>How far back a row is bent at (along, up).</summary>
    public Func<float, float, float>? Skew { get; init; }

    // Colours, 0xRRGGBB
    public required uint Back { get; init; }
    public required uint Flank { get; init; }
    public required uint Belly { get; init; }
    public double BackTo { get; init; } = 0.45;
    public double BellyFrom { get; init; } = -0.45;
    public double Blend { get; init; } = 0.3;
    public uint Fins { get; init; } = 0x8A8F86;
    public uint FinTips { get; init; } = 0xA9ADA2;

    /// <summary>Metres across one of its scales. 0: bare skin.</summary>
    public double Scales { get; init; } = 0.006;

    /// <summary>What bare skin is made of, and repeats of its texture against its true size.</summary>
    public KitMaterial Hide { get; init; } = KitMaterial.Skin;
    public double Grain { get; init; }

    public (double S, double H, double Radius) Eye { get; init; } = (0.08, 0.2, 0.02);
    public uint Iris { get; init; } = 0xC9C2A0;
    public double Pupil { get; init; } = 0.55;

    /// <summary>The corner of the mouth, along and up in lengths, and half how far it stands open at the lips.</summary>
    public (double S, double Y, double Gape) Mouth { get; init; } = (0.05, -0.01, 0.003);
    public uint? Lips { get; init; }

    /// <summary>For a mouth that stands wide open instead: how far back its corners are.</summary>
    public double Gape { get; init; }
    public uint Throat { get; init; } = 0x2A1210;

    /// <summary>Fins of flesh, as a shark has, not of rays.</summary>
    public bool Fleshy { get; init; }

    /// <summary>The hind edge of the gill cover. 0: none.</summary>
    public double Gill { get; init; } = 0.21;

    /// <summary>The line along its side: s, h, s, h.</summary>
    public Line? Lateral { get; init; }
    public uint LateralInk { get; init; } = 0x50544E;

    public Fin[] Median { get; init; } = [];
    public Paddle? Pectoral { get; init; }
    public Paddle? Pelvic { get; init; }
    public Tail? Caudal { get; init; }

    // How it swims
    /// <summary>How far the tail swings to either side.</summary>
    public double Swing { get; init; } = 0.09;

    /// <summary>What of that the head does.</summary>
    public double Head { get; init; } = 0.14;

    /// <summary>Where the body begins to bend.</summary>
    public double Bends { get; init; } = 0.15;
    public double Waves { get; init; } = 0.95;

    /// <summary>Lengths covered with each beat.</summary>
    public double Reach { get; init; } = 0.7;

    /// <summary>Its pattern, laid over the plain colours of the body.</summary>
    public Action<Flesh, Hull>? Marks { get; init; }

    /// <summary>Whatever else there is: whiskers, teeth, lights. Gets the phase.</summary>
    public Action<Flesh, Hull, float>? More { get; init; }

    /// <summary>Lies on its left side, as a flounder does. Both eyes are on the other one.</summary>
    public bool Flat { get; init; }

    /// <summary>A whale's tail: it lies level and beats up and down.</summary>
    public bool Whale { get; init; }

    // What tells one from another of its kind
    /// <summary>Its size, against the length above. The pattern is laid out at that length, and so is the same whatever the size.</summary>
    public double Size { get; init; } = 1;

    /// <summary>How deep and broad it is, against the measurements above.</summary>
    public double Stout { get; init; } = 1;

    /// <summary>How light its colours are.</summary>
    public double Shade { get; init; } = 1;

    /// <summary>A large head on a short body.</summary>
    public bool Young { get; init; }
}

/// <summary>Draws any fish that is built like a fish.</summary>
internal static class SeaLifeFish
{
    /// <summary>Metres across the scales in the texture as it is.</summary>
    private const float ScaleInTexture = 0.0114f;

    /// <param name="glide">Out of the water on spread fins, stiff.</param>
    /// <param name="bend">What its body does, if it is not swimming.</param>
    /// <param name="rest">And what is done to it after that.</param>
    public static KitMesh Draw(string name, Fish f, int lod, float phase, bool glide = false, Wave? bend = null, Func<Vector3, Vector3>? rest = null)
    {
        var m = new Flesh(lod);
        float length = (float)f.Length;
        var hull = new Hull
        {
            Length = length, Top = f.Top, Bottom = f.Bottom, Wide = f.Wide, Ridge = (float)f.Ridge, Keel = (float)f.Keel, Waist = new Line(0, f.Waist), Gape = (float)f.Gape
        };

        Body(m, f, hull);
        if (f.Caudal is { } tail) Caudal(m, f, hull, tail);
        foreach (Fin fin in f.Median)
            if (lod == 0 || !fin.Small) Median(m, f, hull, fin, phase);
        if (f.Pectoral is { } arm) Pair(m, f, hull, arm, phase);
        if (f.Pelvic is { } leg && lod < 2) Pair(m, f, hull, leg, phase);
        if (lod < 2) Eyes(m, f, hull);
        f.More?.Invoke(m, hull, phase);
        if (f.Young || f.Stout != 1)
            m.MoveAll(p =>
            {
                float s = hull.Along(p.Z), t = Math.Clamp(s, 0, 1), head = f.Young ? 0.13f * Smooth(0.50f, 0.10f, s) : 0;
                float wide = (1 + ((float)f.Stout - 1) * Smooth(0, 0.35f, t) * Smooth(0.95f, 0.65f, t)) * (1 + head);
                // The head takes up more of the length, the rest makes room for it.
                return new Vector3(p.X * wide, p.Y * wide, p.Z - (f.Young ? 0.030f * MathF.Sin(MathF.PI * MathF.Pow(t, 0.6f)) * length : 0));
            });

        float swing = (float)f.Swing * (glide ? 0.12f : 1), head = (float)f.Head, bends = (float)f.Bends;
        var wave = new Wave(length, hull.Centre, phase, s =>
        {
            float t = MathF.Max(0, (s - bends) / (1 - bends));
            return swing * (head + (1 - head) * t * MathF.Sqrt(t));
        }, (float)f.Waves, f.Whale);
        m.MoveAll((bend ?? wave).Bend);
        if (f.Size != 1) m.MoveAll(p => p * (float)f.Size);
        if (rest != null) m.MoveAll(rest);
        // The side with the eyes, which is its right, goes up.
        if (f.Flat) m.MoveAll(p => new Vector3(p.Y, -p.X, p.Z));
        return m.Finish(name, (float)f.Shade);
    }

    /// <summary>Fewer of something far away.</summary>
    public static int Fewer(int lod, int near, int mid, int far) => lod switch { 0 => near, 1 => mid, _ => far };

    private static void Body(Flesh m, Fish f, Hull hull)
    {
        bool bare = f.Scales <= 0;
        m.Begin(bare ? f.Hide : KitMaterial.Scale);
        float stock = (float)f.Stock, end = f.Caudal is { } t ? Math.Clamp(1 - (float)t.Fork - 0.004f, stock + 0.006f, stock + 0.03f) : stock + 0.03f, scale = f.Grain > 0 ? (float)f.Grain : bare ? 1.5f / MathF.Max(0.3f, hull.Length) : ScaleInTexture / (float)f.Scales;
        int rows = Fewer(m.Lod, f.Rows + 1, Math.Max(9, f.Rows * 45 / 100), 7), sides = Fewer(m.Lod, f.Sides, 8, 4);
        double[]? stations = m.Lod switch { 0 => f.Stations, 1 => f.FarStations, _ => f.LastStations };
        hull.Draw(m, end, rows, sides, scale, m.Lod == 2 ? 1.2f : 1.6f, stations?.Select(s => (float)s).ToArray(), stations is null || m.Lod == 2 ? null : f.Skew, 0.3f, stock - 0.006f, f.Whale);

        Vector4 back = Hex(f.Back), flank = Hex(f.Flank), belly = Hex(f.Belly);
        float blend = (float)f.Blend, high = (float)f.BackTo, low = (float)f.BellyFrom;
        m.Paint((p, _) => Mix(Mix(belly, flank, Smooth(low - blend, low + blend, p.H)), back, Smooth(high - blend, high + blend, p.H)));
        f.Marks?.Invoke(m, hull);
        if (f.Gape > 0) m.Paint(Hex(f.Throat), p => p.Row < 0.0055f && p.S > 0);
        if (m.Lod == 2) return;

        // The gill cover: a lid whose edge stands off the body, with a shadow behind it.
        float gill = (float)f.Gill;
        float Lid(Spot p) => p.S - gill + 0.030f * p.H * p.H + 0.012f * p.H;
        bool gilled = gill > 0 && m.Lod == 0;
        if (gilled)
        {
            m.Band(Lid, 0, 0.0055f, (_, c) => Dim(c, 0.6f), p => p.H > -0.93f && p.H < 0.62f && MathF.Abs(Lid(p)) < 0.06f);
        }
        // Without a lid the scales begin at a row of corners.
        double bald = gill > 0 ? gill : f.Gill <= 0 && stations != null ? stations.First(s => s > 0.12) : 0.15;
        if (!bare) m.Paint((_, c) => c, p => gilled ? Lid(p) < 0 : p.Row < bald, KitMaterial.Skin);

        float corner = f.Gape > 0 ? 0 : (float)f.Mouth.S, front = hull.Middle(0), deep = (float)f.Mouth.Y, gape = (float)f.Mouth.Gape;
        // How far off the line of the mouth, in half widths of it.
        float Lip(Spot p) => (p.P.Y / hull.Length - front - (deep - front) * p.S / corner)
                             / (gape * MathF.Max(0.22f, 1 - p.S / corner));
        if (corner > 0 && m.Lod == 0)
        {
            bool Near(Spot p) => p.S < corner * 1.05f;
            if (f.Lips is { } lips)
            {
                float Rim(Spot p) => MathF.Abs(p.P.Y / hull.Length - front - (deep - front) * p.S / corner) - gape * 2.6f;
                m.Patch(p => -Rim(p), Hex(lips), Near);
            }
            m.Cut(Lip, -1, Near);
            m.Cut(Lip, 1, Near);
            m.Cut(p => p.S, corner, p => MathF.Abs(Lip(p)) < 4 && MathF.Abs(p.S - corner) < 0.03f);
            m.Paint(Hex(0x2A1C1A), p => MathF.Abs(Lip(p)) < 1 && p.S < corner);
        }
        if (m.Lod == 0)
            m.Raise(p =>
            {
                float lid = Lid(p), up = 0;
                if (gilled && lid <= 0.003f && p.H > -0.97f && p.H < 0.66f) up += 0.0045f * Smooth(-0.07f, 0, lid);
                if (corner > 0 && p.S < corner && MathF.Abs(Lip(p)) < 0.8f) up -= 0.003f;
                return up * hull.Length;
            });

        if (f.Lateral is { } side && m.Lod == 0)
            Inlay.Stripe(m, hull, side, gill + 0.01f, (float)f.Stock, new Line(0, 0.0022, 1, 0.0016), Hex(f.LateralInk), 9);
    }

    /// <summary>Rays: every other column a little darker, and paler towards the edge.</summary>
    private static Brush Rays(uint root, uint tip, int columns)
    {
        Vector4 a = Hex(root), b = Hex(tip);
        return (p, _) => Dim(Mix(a, b, p.H), columns < 2 ? 1 : 0.93f + 0.09f * MathF.Cos(MathF.PI * p.S * (columns - 1)));
    }

    private static float FinTexture(Fish f) => 1.3f / (float)f.Length;

    /// <summary>Thick in the middle and nothing at the edge. The root is closed as well, unless there is nothing but root and edge.</summary>
    private static float Edge(float s, float h, int columns, int rows) =>
        h >= 1 || h <= 0 && rows > 2 || s is <= 0 or >= 1 && columns > 2 ? 0 : 1 - h * h * h;

    /// <summary>Rows out along a fin: one of them lies along the rim, if that has a colour of its own.</summary>
    private static float[]? FinRows(int lod, uint? rim, double from, ref int rows)
    {
        if (rim is null || lod == 2) return null;
        rows = lod == 0 && rows > 3 ? 4 : 3;
        return rows == 4 ? [0, (float)from * 0.5f, (float)from, 1] : [0, (float)from, 1];
    }

    private static void Caudal(Flesh m, Fish f, Hull hull, Tail t)
    {
        m.Begin(f.Fleshy ? KitMaterial.Skin : KitMaterial.Fur);
        float root = (float)f.Stock - 0.012f, up = (hull.Top[root] - hull.Middle(root)) * 0.96f, down = (hull.Middle(root) - hull.Bottom[root]) * 0.96f,
              middle = hull.Middle(root), span = (float)t.Span;
        Vector3 At(float s, float h)
        {
            float q = 1 - 2 * s, a = MathF.Abs(q), lobe = span * (float)(q > 0 ? t.Upper : t.Lower);
            float reach = 1 - (float)t.Fork * (1 - MathF.Pow(a, (float)t.Bay)) - (float)t.Round * MathF.Pow(a, 3) - (q < 0 ? (float)t.Skew * a : 0);
            float from = q * (f.Whale ? hull.Wide[root] : q > 0 ? up : down), to = q * lobe * (1 - 0.10f * (float)Math.Min(1, t.Round * 8) * a * a);
            float aside = from + (to - from) * MathF.Pow(h, (float)t.Flare), z = hull.Centre - root - (reach - root) * h;
            return (f.Whale ? new Vector3(aside, middle, z) : new Vector3(0, middle + aside, z)) * hull.Length;
        }
        int columns = Fewer(m.Lod, t.Columns, 5, 3), rows = Fewer(m.Lod, 4, 2, 2);
        float thick = MathF.Max(0.0006f, (float)t.Thick * hull.Length);
        float[]? steps = FinRows(m.Lod, t.Rim, t.RimFrom, ref rows);
        m.Leaf(columns, rows, At, (s, h) => thick * Edge(s, h, columns, rows), f.Whale ? Vector3.UnitY : Vector3.UnitX, FinTexture(f), steps);
        m.Paint(Rays(t.Root ?? f.Fins, t.Tip ?? f.FinTips, f.Fleshy ? 1 : columns));
        if (t.Rim is { } rim) m.Paint(Hex(rim), p => p.H > (float)t.RimFrom);
        t.Marks?.Invoke(m);
    }

    private static void Median(Flesh m, Fish f, Hull hull, Fin fin, float phase)
    {
        m.Begin(f.Fleshy ? KitMaterial.Skin : KitMaterial.Fur);
        float from = (float)fin.From, to = (float)fin.To, sign = fin.Below ? -1 : 1, lean = (float)fin.Lean;
        bool spined = fin.Spines > 0 && m.Lod == 0;
        int columns = spined ? 2 * fin.Spines + 1 : Fewer(m.Lod, fin.Columns, Math.Min(4, fin.Columns), 3), rows = Fewer(m.Lod, fin.Rows, 2, 2);
        float deep = m.Lod > 0 ? 0.022f : rows == 2 ? 0.010f : 0.006f;
        Vector3 At(float s, float h)
        {
            float at = from + (to - from) * s, high = fin.Height[s];
            if (spined && ((int)MathF.Round(s * (columns - 1)) & 1) == 1) high *= 1 - (float)fin.Notch;
            else if (fin.Spines > 0 && !spined) high *= 1 - 0.5f * (float)fin.Notch;
            float root = fin.Below ? hull.Bottom[at] : hull.Top[at];
            // It grows out of the flesh, not off it: deeper down where the body is only roughly round.
            return new Vector3(0, root - sign * deep + sign * (high + deep) * h, hull.Centre - at - lean * high * h) * hull.Length;
        }
        float thick = MathF.Max(0.0005f, (float)fin.Thick * hull.Length);
        float[]? steps = FinRows(m.Lod, fin.Rim, fin.RimFrom, ref rows);
        m.Leaf(columns, rows, At, (s, h) => thick * Edge(s, h, columns, rows), Vector3.UnitX, FinTexture(f), steps);
        m.Paint(Rays(fin.Root ?? f.Fins, fin.Tip ?? f.FinTips, f.Fleshy ? 1 : columns));
        if (fin.Rim is { } rim) m.Paint(Hex(rim), p => p.H > (float)fin.RimFrom);
        fin.Marks?.Invoke(m);
        if (fin.Scull > 0)
            m.Move((p, at) => at + new Vector3((float)fin.Scull * hull.Length * p.H * fin.Height[p.S] * MathF.Sin(MathF.Tau * (0.7f * p.S - phase)), 0, 0));
    }

    private static void Pair(Flesh m, Fish f, Hull hull, Paddle a, float phase)
    {
        const float degree = MathF.PI / 180;
        float splay = (float)a.Out * degree, droop = (float)a.Droop * degree, level = (float)a.Level * degree, length = (float)a.Length * hull.Length,
              width = (float)a.Width * hull.Length, sweep = (float)a.Sweep,
              // A narrow tip has no room to be round.
              blunt = (float)a.Blunt * MathF.Min(1, 2.2f * a.Shape[1]);
        int columns = Fewer(m.Lod, a.Columns, 3, 2), rows = Fewer(m.Lod, a.Rows, 3, 2);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(f.Fleshy ? KitMaterial.Skin : KitMaterial.Fur);
            Vector3 root = hull.On((float)a.S, (float)a.H, side);
            root.X *= 0.94f;
            Vector3 outward = Vector3.Normalize(new Vector3(MathF.Sin(splay) * MathF.Cos(droop) * side, -MathF.Sin(droop), -MathF.Cos(splay)));
            Vector3 edge = Vector3.Normalize(-Vector3.UnitY + outward * outward.Y), flat = Vector3.Normalize(-Vector3.UnitZ + outward * outward.Z);
            Vector3 chord = Vector3.Normalize(edge * MathF.Cos(level) + (MathF.Abs(level) < 1e-3f ? Vector3.Zero : flat * MathF.Sin(level)));
            chord = Vector3.Normalize(chord - outward * Vector3.Dot(chord, outward));
            Vector3 normal = Vector3.Normalize(Vector3.Cross(chord, outward));
            Vector3 At(float s, float h)
            {
                if (a.Notch > 0 && (m.Lod > 0 || ((int)MathF.Round(s * (columns - 1)) & 1) == 1)) h *= 1 - (m.Lod > 0 ? 0.7f : 1) * (float)a.Notch * h;
                float c = s - 0.5f, end = h * (1 - blunt * 4 * c * c * h);
                return root + outward * (length * end) + chord * (width * (c * a.Shape[h] + sweep * h * h));
            }
            float thick = MathF.Max(0.0005f, (float)a.Thick * hull.Length);
            float[]? steps = FinRows(m.Lod, a.Rim, a.RimFrom, ref rows);
            m.Leaf(columns, rows, At, (s, h) => thick * Edge(s, h, columns, rows) * MathF.Sqrt(columns > 2 ? 4 * s * (1 - s) : 1), normal, FinTexture(f), steps);
            m.Paint(Rays(a.Root ?? f.Fins, a.Tip ?? f.FinTips, f.Fleshy ? 1 : columns));
            a.Marks?.Invoke(m);
            if (a.Rim is { } rim) m.Paint(Hex(rim), p => p.H > (float)a.RimFrom);
            float beat = (float)a.Row * degree;
            // It swings about its root, the tip after the rest.
            m.Move((_, at) =>
            {
                float far = Math.Clamp(Vector3.Dot(at - root, outward) / length, 0, 1);
                return root + Vector3.Transform(at - root, Matrix4x4.CreateFromAxisAngle(chord, side * beat * (0.6f + 0.4f * far) * MathF.Sin(MathF.Tau * (a.Strokes * phase - 0.14f * far))));
            });
        }
    }

    private static void Eyes(Flesh m, Fish f, Hull hull)
    {
        float s = (float)f.Eye.S, h = (float)f.Eye.H, r = (float)f.Eye.Radius * hull.Length;
        if (r <= 0) return;
        if (f.Flat)
        {
            Eye(m, hull.On(s, h, -1), hull.Normal(s, h, -1), r, Hex(f.Iris), (float)f.Pupil, 0.9f);
            Eye(m, hull.On(s + 0.012f, h - 0.62f, -1), hull.Normal(s, h - 0.62f, -1), r, Hex(f.Iris), (float)f.Pupil, 0.9f);
            return;
        }
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            Eye(m, hull.On(s, h, side), hull.Normal(s, h, side), r, Hex(f.Iris), (float)f.Pupil);
    }

    /// <summary>An eye set into a head: a dome with an iris, a pupil with a crisp edge, a dark lid round it and a glint.</summary>
    /// <param name="pupil">Its size against the eye.</param>
    /// <param name="dome">How far it stands out, in its radius.</param>
    public static void Eye(Flesh m, Vector3 at, Vector3 normal, float r, Vector4 iris, float pupil = 0.55f, float dome = 0.34f)
    {
        m.Begin(KitMaterial.Skin);
        if (m.Lod == 2) return;
        Vector3 up = Vector3.Normalize(Vector3.UnitY - normal * normal.Y), ahead = Vector3.Cross(up, normal);
        if (ahead.Z < 0) ahead = -ahead;
        bool left = Vector3.Dot(Vector3.Cross(ahead, up), normal) > 0;
        at -= normal * (r * 0.12f);
        int sides = Fewer(m.Lod, 10, 4, 4);
        float[] ring = m.Lod == 0 ? [0, pupil, 0.9f, 1.03f] : [0, 1.05f];
        Vector4 black = Hex(0x0A0A0C);
        m.Grid(ring.Length, sides, (i, k) =>
               {
                   float a = MathF.Tau * k / sides, q = ring[i];
                   float lift = q > 1 ? -0.5f : dome * MathF.Sqrt(MathF.Max(0, 1 - q * q * 0.95f));
                   return at + (ahead * MathF.Cos(a) + up * MathF.Sin(a)) * (q * r) + normal * (lift * r);
               },
               (i, k) => new(ring[i] * 0.01f, k * 0.002f), (i, _) => new(ring[i], 0), wrap: true, flip: !left);
        if (m.Lod == 1)
        {
            m.Paint((p, _) => p.S > 0.5f ? Mix(iris, black, 0.45f) : black);
            return;
        }
        m.Paint((p, _) => p.S > 1 ? Dim(iris, 0.15f) : Dim(iris, p.S > pupil + 0.01f ? 0.62f : 1));
        m.Paint(black, p => p.S < pupil);
        m.Begin(KitMaterial.Skin);
        Vector3 glint = at + (ahead * 0.22f + up * 0.30f) * r + normal * ((dome * 0.93f + 0.06f) * r);
        m.Patch(glint, Vector3.Normalize(normal + (ahead * 0.2f + up * 0.3f) * dome), ahead, r * 0.15f, r * 0.12f, 4);
        m.Paint(Hex(0xF4F8FA));
    }
}
