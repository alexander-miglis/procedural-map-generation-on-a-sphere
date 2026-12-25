using System.Numerics;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// What has no surface: smoke over the chimneys, the plumes of volcanoes, the fires of the lighthouses,
/// and the white water a ship leaves behind her.
///
/// None of it has a memory. A puff's place is worked out from the time and its number, so a plume looks
/// the same however one came to it. Sources are queued every frame, measured from the eye in double
/// precision; the puffs of each are made in the vertex shader.
/// </summary>
public sealed class Vapour : IDisposable
{
    private const int SourceFloats = 20, WakeSteps = 24, FireParts = 9;

    /// <summary>Sources of one sort: how many quads each is drawn with.</summary>
    private sealed class Batch(int repeat, int room)
    {
        public readonly int Repeat = repeat, Room = room;
        public readonly List<float> Queued = new();
        public uint Vao, Buffer;
    }

    private readonly GL _gl;
    private readonly Batch _chimneys = new(12, 2500), _craters = new(56, 32), _wakes = new(1, 400), _fires = new(FireParts, 400);
    private Batch[] All => [_chimneys, _craters, _wakes, _fires];
    private Vec3 _eye, _camera;
    private double _pixelAngle;

    /// <summary>Where the wind blows, degrees clockwise from north, and how hard, m/s.</summary>
    public double WindDirection = 25, WindSpeed = 8;

    public int Sources { get; private set; }

    public Vapour(GL gl)
    {
        _gl = gl;
        foreach (Batch b in All)
        {
            b.Vao = gl.GenVertexArray();
            b.Buffer = gl.GenBuffer();
            gl.BindVertexArray(b.Vao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, b.Buffer);
            unsafe
            {
                gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(b.Room * SourceFloats * sizeof(float)), null, BufferUsageARB.StreamDraw);
                for (uint i = 0; i < SourceFloats / 4; i++)
                {
                    gl.EnableVertexAttribArray(i);
                    gl.VertexAttribPointer(i, 4, VertexAttribPointerType.Float, false, SourceFloats * sizeof(float), (void*)(i * 4 * sizeof(float)));
                    gl.VertexAttribDivisor(i, (uint)b.Repeat);
                }
            }
        }
        gl.BindVertexArray(0);
    }

    /// <param name="camera">The point of the ground the camera stands over.</param>
    /// <param name="altitude">Metres of the eye above the sea.</param>
    /// <param name="pixelAngle">Radians to a pixel.</param>
    public void Begin(Vec3 camera, double altitude, double pixelAngle)
    {
        Smoking = false;
        _smokers.Clear();
        _camera = camera;
        _eye = camera * (Geo.Radius + altitude);
        _pixelAngle = pixelAngle;
        foreach (Batch b in All) b.Queued.Clear();
        _lamps.Clear();
        _glows.Clear();
    }

    private static void Add(Batch to, Vec3 rel, float kind, Vec3 up, float seed, Vec3 aim, float reach, Vector4 look, Vector4 tint)
    {
        if (to.Queued.Count >= to.Room * SourceFloats) return;
        ReadOnlySpan<float> source =
        [
            (float)rel.X, (float)rel.Y, (float)rel.Z, kind, (float)up.X, (float)up.Y, (float)up.Z, seed,
            (float)aim.X, (float)aim.Y, (float)aim.Z, reach, look.X, look.Y, look.Z, look.W, tint.X, tint.Y, tint.Z, tint.W
        ];
        to.Queued.AddRange(source);
    }

    private Vec3 Downwind(Vec3 at)
    {
        Vec3.TangentFrame(at, out Vec3 east, out Vec3 north);
        double a = WindDirection * Math.PI / 180;
        return north * Math.Cos(a) + east * Math.Sin(a);
    }

    /// <summary>A hearth's smoke. <paramref name="mouth"/> is in metres from the planet's middle.</summary>
    public void Chimney(Vec3 mouth, float seed, float fire = 1)
    {
        Vec3 rel = mouth - _eye;
        double away = rel.Length;
        if (away > 1400) return;
        Vec3 up = mouth.Normalized();
        // A breeze lays the smoke over; in a gale there is hardly any to see.
        double rise = 15 / (1 + WindSpeed * 0.12), drift = 4 + WindSpeed * 1.5;
        float thick = (float)(0.52 * (1 - Geo.Smooth(900, 1400, away)) * (0.6 + 0.7 * Geo.Hash((long)(seed * 1e6), 3)) * (0.25 + 0.75 * fire));
        Add(_chimneys, rel, 0, up, seed, Downwind(up) * drift, (float)rise, new(0.22f, 2.6f, thick, 11), new(0.80f, 0.80f, 0.83f, 0));
    }

    /// <summary>Whether anything smokes down on the sea floor.</summary>
    public bool Smoking { get; private set; }

    /// <summary>What boils out of a hot spring in the deep, black with ore. <paramref name="mouth"/> is in metres from the planet's middle.</summary>
    public void Smoker(Vec3 mouth, float seed)
    {
        Vec3 rel = mouth - _eye;
        if (rel.Length > 90) return;
        Smoking = true;
        _smokers.Add((rel, mouth.Normalized(), seed));
    }

    private readonly List<(Vec3 Rel, Vec3 Up, float Seed)> _smokers = new();

    /// <summary>The far ones first, for they are dark and the near ones are in front of them.</summary>
    private void Smoulder()
    {
        _chimneys.Queued.Clear();
        foreach (var (rel, up, seed) in _smokers.OrderByDescending(s => s.Rel.LengthSquared))
        {
            float thick = (float)(0.85 * (1 - Geo.Smooth(60, 90, rel.Length)));
            Vector4 ore = new(0.20f, 0.185f, 0.17f, 0);
            // There is no wind down there, but the whole sea creeps along. It leaves the mouth in a jet, and billows out over that.
            Add(_chimneys, rel, 0, up, seed, Downwind(up) * 2.2, 7 + 3 * seed, new(0.16f, 1.5f, thick, 9), ore);
            Add(_chimneys, rel - up * 0.1, 0, up, seed + 0.31f, Downwind(up) * 0.12, 1.9f + seed, new(0.13f, 0.42f, Math.Min(1, thick * 1.15f), 4.5f), ore);
        }
        _smokers.Clear();
    }

    /// <summary>The breath of a whale. <paramref name="hole"/> is in metres from the planet's middle.</summary>
    /// <param name="high">Metres it goes up.</param>
    /// <param name="much">How far into it, 0..1 and back.</param>
    public void Spout(Vec3 hole, float seed, double high, double much)
    {
        Vec3 rel = hole - _eye;
        double away = rel.Length;
        if (away > 3000) return;
        float thick = (float)(0.62 * much * (1 - Geo.Smooth(2000, 3000, away)));
        Add(_chimneys, rel, 0, hole.Normalized(), seed, Downwind(hole.Normalized()) * (0.5 + 0.12 * WindSpeed), (float)high, new((float)(0.05 * high), (float)(0.42 * high), thick, 1.6f), new(0.95f, 0.97f, 1.0f, 0));
    }

    /// <summary>The fires the sea mirrors: from the eye, metres, nearest first.</summary>
    private readonly List<Vec3> _lamps = new();

    /// <summary>How many of them the sea is drawn with.</summary>
    public const int MostLamps = 4;

    /// <summary>Writes the nearest fires for <see cref="LampGlsl"/>: from the eye, in planet radii.</summary>
    public int Lamps(Span<float> to)
    {
        int n = 0;
        foreach (Vec3 rel in _lamps.OrderBy(l => l.LengthSquared).Take(MostLamps))
        {
            to[n * 3] = (float)(rel.X / Geo.Radius);
            to[n * 3 + 1] = (float)(rel.Y / Geo.Radius);
            to[n * 3 + 2] = (float)(rel.Z / Geo.Radius);
            n++;
        }
        return n;
    }

    /// <summary>A signal fire. <paramref name="grate"/> is in metres from the planet's middle.</summary>
    public void Beacon(Vec3 grate, float seed)
    {
        Vec3 rel = grate - _eye;
        double away = rel.Length;
        if (away > Seamarks.Seen) return;
        if (_lamps.Exists(l => (l - rel).LengthSquared < 100)) return;
        _lamps.Add(rel);
        Vec3 up = grate.Normalized();
        float faint = (float)(1 - Geo.Smooth(Seamarks.Seen * 0.6, Seamarks.Seen, away));
        Add(_fires, rel, 3, up, seed, Downwind(up) * Math.Min(WindSpeed * 0.055, 0.8), 1.5f, new((float)_pixelAngle, 0.5f, faint, 0), new(1, 0.52f, 0.17f, 1));
        if (away > 9000) return;
        // By day it is the smoke that ships see, so the keeper throws on something wet.
        double rise = 46 / (1 + WindSpeed * 0.10), drift = 12 + WindSpeed * 4.5;
        Add(_chimneys, rel + up * 1.4, 0, up, seed, Downwind(up) * drift, (float)rise, new(0.45f, 7.5f, (float)(0.55 * (1 - Geo.Smooth(6000, 9000, away))), 17), new(0.50f, 0.48f, 0.47f, 0.5f));
    }

    /// <summary>Fires near enough to light what is around them: from the eye, metres, and a number to flicker by.</summary>
    private readonly List<(Vec3 Rel, float Seed)> _glows = new();

    /// <summary>How many of them anything is lit by, and from how far off that can be seen.</summary>
    public const int MostGlows = 8;
    private const double GlowSeen = 260;

    /// <summary>Writes the nearest fires for the light they throw: from the eye in metres, and how brightly each burns just now.</summary>
    public int Glows(Span<float> to, double seconds)
    {
        int n = 0;
        foreach (var (rel, seed) in _glows.OrderBy(g => g.Rel.LengthSquared).Take(MostGlows))
        {
            double t = seconds * 1.7 + seed * 40, faint = 1 - Geo.Smooth(GlowSeen * 0.6, GlowSeen, rel.Length);
            to[n * 4] = (float)rel.X;
            to[n * 4 + 1] = (float)rel.Y;
            to[n * 4 + 2] = (float)rel.Z;
            to[n * 4 + 3] = (float)(faint * (0.86 + 0.08 * Math.Sin(t * 5.3) + 0.06 * Math.Sin(t * 12.7 + 1.3)));
            n++;
        }
        return n;
    }

    /// <summary>How far into the night it is under the camera, 0..1. Torches are lit by it.</summary>
    public double Dark;

    /// <summary>A torch by a gate or a door. <paramref name="head"/> is in metres from the planet's middle.</summary>
    public void Torch(Vec3 head, float seed)
    {
        Vec3 rel = head - _eye;
        double away = rel.Length;
        if (away > 2600) return;
        if (away < GlowSeen) _glows.Add((rel, seed));
        Vec3 up = head.Normalized();
        Add(_fires, rel, 3, up, seed, Downwind(up) * Math.Min(WindSpeed * 0.02, 0.25), 0.34f, new((float)_pixelAngle, 0.105f, (float)(Dark * (1 - Geo.Smooth(1400, 2600, away))), 0), new(1, 0.52f, 0.17f, 1));
    }

    /// <summary>A fire on the ground, to cook on and sit by. <paramref name="grate"/> is in metres from the planet's middle.</summary>
    public void Campfire(Vec3 grate, float seed)
    {
        Vec3 rel = grate - _eye;
        double away = rel.Length;
        if (away > 9000) return;
        if (away < GlowSeen) _glows.Add((rel, seed));
        Vec3 up = grate.Normalized();
        Add(_fires, rel, 3, up, seed, Downwind(up) * Math.Min(WindSpeed * 0.03, 0.4), 0.62f, new((float)_pixelAngle, 0.21f, (float)(1 - Geo.Smooth(5000, 9000, away)), 0), new(1, 0.52f, 0.17f, 1));
        if (away > 1400) return;
        double rise = 13 / (1 + WindSpeed * 0.12), drift = 3 + WindSpeed * 1.4;
        Add(_chimneys, rel + up * 0.7, 0, up, seed, Downwind(up) * drift, (float)rise, new(0.16f, 2.1f, (float)(0.30 * (1 - Geo.Smooth(900, 1400, away))), 11), new(0.72f, 0.72f, 0.74f, 0.35f));
    }

    /// <summary>The plumes of the volcanoes in reach.</summary>
    /// <param name="marks">Every landmark of the planet.</param>
    /// <param name="level">Height of the drawn ground there above the sea, metres.</param>
    public void Volcanoes(IReadOnlyList<Landmark> marks, Func<Vec3, double> level)
    {
        foreach (Landmark m in marks)
        {
            if (!m.IsVolcanic || m.Activity < 0.45 || m.Crater <= 0) continue;
            double away = Geo.Meters(m.Center, _camera);
            if (away > 500_000) continue;
            // Cinder cones burn out after one eruption. A few still steam a little.
            bool cone = m.Kind == LandmarkKind.CinderCone;
            if (cone && m.Seed > 0.3) continue;
            double power = cone ? 0.05 : (m.Activity - 0.35) / 0.65, size = Math.Max(m.Crater, 60) * (cone ? 0.6 : 1);
            Vec3 at = m.Center * (Geo.Radius + level(m.Center));
            float thick = (float)((0.25 + 0.5 * power) * (1 - Geo.Smooth(350_000, 500_000, away)));
            // Steam from the quiet ones is white; ash is not.
            float pale = (float)(0.82 - 0.50 * power);
            Add(_craters, at - _eye, 0, m.Center, (float)m.Seed, Downwind(m.Center) * (size * 6 + 5200 * power * (0.4 + WindSpeed * 0.07)),
                (float)(size * 2.5 + 3600 * power), new((float)(size * 0.42), (float)(size * 1.2 + 1300 * power), thick, (float)(150 + 220 * power)),
                new(pale, pale * 0.97f, pale * 0.95f, (float)power));
        }
    }

    /// <summary>The white water along a vessel under way and behind her.</summary>
    /// <param name="bow">Where her stem cuts the water, a unit vector.</param>
    /// <param name="level">Height of the water, metres; at sea the waves are added.</param>
    /// <param name="hull">Her length along the water, metres.</param>
    public void Wake(Vec3 bow, double level, Vec3 forward, double hull, double beam, double speed, bool atSea, float seed)
    {
        Vec3 rel = bow * (Geo.Radius + level) - _eye;
        double away = rel.Length;
        if (away > 5000 || beam < away * _pixelAngle * 0.5) return;
        double length = hull + Math.Min(6 + speed * 14, 90), thick = Math.Clamp(speed / 4.5, 0.2, 1) * (1 - Geo.Smooth(3500, 5000, away));
        Add(_wakes, rel, atSea ? 2 : 1, bow, seed, forward, (float)length, new((float)(beam * 0.5), (float)speed, (float)thick, (float)hull), new(0.93f, 0.96f, 0.97f, 0));
    }

    /// <summary>Draws it all over the finished picture. Blending on, depth writes off.</summary>
    /// <param name="underWater">Only what there is of it on the sea floor.</param>
    public unsafe void Draw(bool underWater = false)
    {
        Sources = 0;
        if (underWater) Smoulder();
        foreach (Batch b in underWater ? new[] { _chimneys } : new[] { _wakes, _craters, _chimneys, _fires })
        {
            int count = b.Queued.Count / SourceFloats;
            if (count == 0) continue;
            Sources += count;
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, b.Buffer);
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(b.Room * SourceFloats * sizeof(float)), null, BufferUsageARB.StreamDraw);
            fixed (float* p = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(b.Queued))
                _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(b.Queued.Count * sizeof(float)), p);
            _gl.BindVertexArray(b.Vao);
            // Fire adds its own light to the picture; how much it hides comes with the colour.
            if (b == _fires) _gl.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
            _gl.DrawArraysInstanced(PrimitiveType.TriangleStrip, 0, b == _wakes ? 2 * (WakeSteps + 1) : 4u, (uint)(count * b.Repeat));
        }
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        foreach (Batch b in All)
        {
            _gl.DeleteBuffer(b.Buffer);
            _gl.DeleteVertexArray(b.Vao);
        }
    }

    // ---------------------------------------------------------------- shaders

    /// <summary>For whatever draws water: the signal fires in it. Needs ShadeGlsl.</summary>
    public const string LampGlsl = """

        const int MAX_LAMPS = 4;
        uniform int  uLamps;
        uniform vec3 uLamp[MAX_LAMPS];      // from the eye, planet radii
        uniform float uFlicker;

        /// Their light in a mirror at rel that looks along r.
        vec3 lampGlitter(vec3 rel, vec3 r, vec3 up, float gloss) {
            if (uLamps == 0) return vec3(0.0);
            float dark = 1.0 - 0.96 * daylightAt(up);
            float sum = 0.0;
            for (int i = 0; i < MAX_LAMPS; i++) {
                if (i >= uLamps) break;
                vec3 to = uLamp[i] - rel;
                float off = length(to) * R_METERS;
                sum += pow(max(dot(r, to) * R_METERS / max(off, 1.0), 0.0), gloss) * exp(-length(uLamp[i]) * R_METERS / 11000.0) / (1.0 + off / 2600.0);
            }
            return vec3(1.0, 0.52, 0.17) * (sum * 1.6 * dark * uFlicker);
        }
        """;

    /// <summary>Needs FrameGlsl, NoiseGlsl, PyramidGlsl and OceanGlsl before it.</summary>
    public const string VertexMain = """

        layout(location = 0) in vec4 iFrom;    // from the eye to the source, metres; 0 smoke, 1 wake inland, 2 wake at sea, 3 fire
        layout(location = 1) in vec4 iUp;      // and seed
        layout(location = 2) in vec4 iAim;     // smoke: how far the wind takes it; wake: ahead. And rise, or length
        layout(location = 3) in vec4 iLook;    // smoke: first radius, last radius, thickness, life. Wake: half beam, speed, thickness, length of hull. Fire: radians to a pixel, half width, strength
        layout(location = 4) in vec4 iTint;    // and how much fire lights it from below
        uniform mat4 uViewProj;
        uniform float uEyeLevel;
        uniform float uClock;
        out vec3 vRel;
        out vec2 vAt;                          // smoke: across the puff, -1..1. Wake: across, metres; astern, metres
        out vec2 vPattern;                     // a frame for the noise that travels with the water, or with the puff
        out vec3 vUp;
        flat out vec4 vLook;
        flat out vec4 vTint;
        flat out float vHull;
        flat out float vKind;

        float hashV(float n) { return fract(sin(n * 12.9898) * 43758.5453); }

        void main() {
            vKind = iFrom.w;
            vUp = iUp.xyz;
            vTint = iTint;
            vHull = iLook.w;
            vec3 p;
            if (iFrom.w < 0.5) {
                int puffs = iLook.w > 100.0 ? 56 : 12;
                float turn = uClock / iLook.w + float(gl_InstanceID % puffs) / float(puffs) + iUp.w * 7.0;
                float age = fract(turn), id = floor(turn) * 3.7 + float(gl_InstanceID % puffs) + iUp.w * 91.0;
                float size = mix(iLook.x, iLook.y, pow(age, 0.75)) * (0.75 + 0.5 * hashV(id));
                // Hot smoke goes up first and is taken by the wind after.
                float risen = (1.0 - exp(-2.6 * age)) / (1.0 - exp(-2.6));
                vec3 side = normalize(cross(iUp.xyz, iAim.xyz + iUp.yzx * 1e-3));
                p = iFrom.xyz + iUp.xyz * (iAim.w * risen) + iAim.xyz * pow(age, 1.35);
                p += (side * (hashV(id + 3.1) - 0.5) + iUp.xyz * (hashV(id + 5.3) - 0.5)) * size * 1.1 * smoothstep(0.0, 0.25, age);
                vec2 corner = vec2(gl_VertexID & 1, gl_VertexID >> 1) * 2.0 - 1.0;
                vec3 view = normalize(p), right = normalize(cross(view, iUp.xyz + view.yzx * 1e-3)), over = cross(right, view);
                p += (right * corner.x + over * corner.y) * size;
                vAt = corner;
                vPattern = vec2(hashV(id + 9.7), hashV(id + 1.9)) * 60.0;
                float fades = smoothstep(0.0, 0.07, age) * pow(1.0 - age, 1.4);
                vLook = vec4(iLook.z * fades, pow(1.0 - age, 5.0), age, size);
            } else if (iFrom.w > 2.5) {
                // Seven tongues that rise and go out, and two glows: the air close about it, and the
                // point of light it is from far away.
                int part = gl_InstanceID % 9;
                float away = length(iFrom.xyz);
                vec2 corner = vec2(gl_VertexID & 1, gl_VertexID >> 1) * 2.0 - 1.0;
                vec3 view = iFrom.xyz / away, right = normalize(cross(view, iUp.xyz + view.yzx * 1e-3)), over = cross(right, view);
                if (part < 7) {
                    float turn = uClock * 1.55 + float(part) / 7.0 + iUp.w * 13.0;
                    float age = fract(turn), id = floor(turn) * 5.1 + float(part) * 17.0 + iUp.w * 91.0;
                    float wide = iLook.y * (0.62 + 0.5 * hashV(id)) * (1.0 - 0.45 * age), tall = wide * (1.5 + 1.1 * hashV(id + 2.0));
                    vec3 side = normalize(cross(iUp.xyz, iAim.xyz + iUp.yzx * 1e-3)), ahead = cross(side, iUp.xyz);
                    p = iFrom.xyz + iUp.xyz * (iAim.w * age * (0.55 + 0.6 * hashV(id + 4.0))) + iAim.xyz * age * age * 1.6;
                    p += (side * (hashV(id + 6.0) - 0.5) + ahead * (hashV(id + 8.0) - 0.5)) * iLook.y * 1.1 * (1.0 - age);
                    p += right * (corner.x * wide) + iUp.xyz * ((corner.y + 0.55) * tall);
                    vLook = vec4(iLook.z * smoothstep(0.0, 0.12, age) * (1.0 - smoothstep(0.55, 1.0, age)), age, 0.0, away);
                    vPattern = vec2(hashV(id + 9.7) * 40.0, uClock * 2.2 + hashV(id));
                } else {
                    // A camp fire is the same thing, only smaller.
                    float size = (part == 7 ? 4.8 : max(2.2, 5.5 * iLook.x * away)) * min(1.0, iLook.y * 2.0);
                    p = iFrom.xyz + iUp.xyz * min(0.5, iLook.y) + (right * corner.x + over * corner.y) * size - view * (part == 7 ? min(0.8, away * 0.1) : 4.0);
                    vLook = vec4(iLook.z, 0.0, float(part - 6), away);
                    vPattern = vec2(uClock, iUp.w * 91.0);
                }
                vAt = corner;
            } else {
                // From just ahead of the stem back along the hull, and then farther and farther apart.
                int row = gl_VertexID >> 1;
                float back = float(row - 10) / 14.0;
                float s = row <= 10 ? mix(-0.8, vHull, float(row) / 10.0) : vHull + back * back * (iAim.w - vHull);
                float across = float(gl_VertexID & 1) * 2.0 - 1.0, half_ = iLook.x + 1.2 + max(s, 0.0) * 0.20;
                vec3 side = normalize(cross(iUp.xyz, iAim.xyz));
                p = iFrom.xyz - iAim.xyz * s + side * (across * half_);
                vec3 sd = (p + camPos * uEyeLevel) / 6371000.0;
                vec2 t = vec2(dot(sd, east), dot(sd, north));
                vec2 en = pyrAnchorOff + t * (1.0 + dot(t, t) / 6.0);
                if (iFrom.w > 1.5) {
                    Ocean o = oceanAt((en - pyrAnchorOff) * R_METERS, waterDepthAt(en, 2.0 / R_METERS), shoreAt(en), 0.0);
                    p += iUp.xyz * (o.height + 0.04);
                } else p += iUp.xyz * 0.03;
                vAt = vec2(across * half_, s);
                vPattern = en * 6371000.0;
                vLook = vec4(iLook.z, iAim.w, iLook.x, iLook.y);
            }
            vRel = p / 6371000.0;
            gl_Position = uViewProj * vec4(vRel, 1.0);
        }
        """;

    public const string FragmentMain = """

        out vec4 fragColor;
        in vec3 vRel;
        in vec2 vAt, vPattern;
        in vec3 vUp;
        flat in vec4 vLook;
        flat in vec4 vTint;
        flat in float vKind;
        flat in float vHull;
        uniform sampler2D depthTex;

        float h2(vec2 p) { p = fract(p * vec2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x); }
        float soft2(vec2 p) {
            vec2 i = floor(p), f = p - i;
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y);
        }
        float billow(vec2 p) { return soft2(p) * 0.5 + soft2(p * 2.1 + 7.7) * 0.28 + soft2(p * 4.3 + 3.1) * 0.15 + soft2(p * 8.9) * 0.07; }

        void main() {
            float dist = length(vRel);
            float behind = distOf(texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r) - dist;
            if (behind <= 0.0) discard;
            vec3 view = vRel / dist, up = normalize(vUp);
            float alpha;
            vec3 light;
            if (vKind > 2.5) {
                // Some light is lost in the air, more of it in fog, and none is hazed over.
                float through = 1.0 - fogOf(dist, cameraAltitude(), cameraAltitude() + dot(vRel, camPos));
                float dark = 1.0 - daylightAt(up);
                vec3 fire;
                alpha = 0.0;
                if (vLook.z < 0.5) {
                    // A tongue: broad at the foot, drawn to a ragged point.
                    float y = vAt.y * 0.5 + 0.5, lick = billow(vec2(vAt.x * 1.7 + vPattern.x, y * 1.6 - vPattern.y)) - 0.5;
                    float half_ = mix(0.72, 0.04, pow(y, 0.8)) * smoothstep(-0.02, 0.18, y);
                    float body = smoothstep(half_ + 0.16, half_ * 0.35, abs(vAt.x + lick * 0.9 * y));
                    if (body * vLook.x < 0.004) discard;
                    float heat = clamp(body * (1.25 - 0.75 * y) - 0.35 * vLook.y, 0.0, 1.0);
                    fire = mix(vec3(0.85, 0.16, 0.02), vec3(1.0, 0.78, 0.30), smoothstep(0.15, 0.85, heat)) * (body * vLook.x * mix(0.95, 1.25, dark));
                    alpha = body * vLook.x * 0.75;
                } else {
                    float r = length(vAt), flicker = 0.86 + 0.28 * (soft2(vec2(vPattern.x * 5.0, vPattern.y)) - 0.5) + 0.2 * (soft2(vec2(vPattern.x * 13.0, vPattern.y + 9.0)) - 0.5);
                    if (r > 1.0) discard;
                    float glow = vLook.z < 1.5 ? 0.42 * pow(1.0 - r, 2.2) * (1.0 - smoothstep(300.0, 1500.0, vLook.w))
                                               : (1.5 * exp(-r * r * 14.0) + 0.30 * pow(1.0 - r, 2.0)) * smoothstep(120.0, 700.0, vLook.w);
                    fire = vTint.rgb * (glow * vLook.x * flicker * mix(vLook.z < 1.5 ? 0.0 : 0.10, 1.0, dark));
                }
                fragColor = vec4(fire * through, alpha * through);
                return;
            }
            if (vKind < 0.5) {
                float r = length(vAt);
                if (r > 1.0) discard;
                float cloud = billow(vAt * 1.9 + vPattern);
                float body = smoothstep(1.0, 0.25, r + (cloud - 0.5) * 0.9);
                alpha = vLook.x * body * clamp(behind * 6371000.0 / (vLook.w * 0.6), 0.0, 1.0);
                // Shaded as if each puff were round, and lumpy.
                vec3 right = normalize(cross(view, up + view.yzx * 1e-3)), over = cross(right, view);
                vec3 n = normalize(right * vAt.x + over * vAt.y - view * sqrt(max(1.0 - r * r, 0.05)) + (cloud - 0.5) * up);
                float sunlit = clamp(dot(n, sunWorld) * 0.6 + 0.4, 0.0, 1.0) * daylightAt(up) * cloudSun(vRel * 6371000.0);
                light = daylit(ambientAt(up) * 1.30, sunlit) * 1.08 + moonLight(n, up);
                light += vec3(1.0, 0.34, 0.08) * (2.2 * vTint.w * vLook.y * (1.0 - 0.75 * daylightAt(up)));
                // Down on the sea floor nothing but the lamp shows it.
                if (uDiver.x > 0.0) light = (light * daylightDown(-uDiver.x) + 2.2 * lampLight(vRel * 6371000.0, n) * (0.55 + 0.9 * cloud)) * exp(-seaMurk() * dist * 6371000.0);
            } else {
                if (underLid(dist)) discard;
                float s = vAt.y, x = abs(vAt.x), along = clamp(s / vHull, 0.0, 1.0), astern = s - vHull, tail = vLook.y - vHull;
                // Lace against the planking, most of it where the bow parts the water.
                float side = vLook.z * 0.92 * pow(max(1.0 - pow(abs(2.0 * along - 1.0), 2.6), 0.0), 0.7);
                float edge = 0.22 + 0.10 * vLook.w;
                float lace = exp(-pow(max(x - side, 0.0) / edge, 2.0)) * mix(1.0, 0.45, smoothstep(0.05, 0.6, along))
                           * smoothstep(-0.7, 0.1, s) * (1.0 - smoothstep(0.0, 1.5, astern));
                // The bow wave: an arm to either side that soon runs out of white.
                float off = (x - vLook.z * 0.35 - max(s, 0.0) * 0.17) / (0.30 + 0.035 * max(s, 0.0));
                float arm = exp(-off * off) * exp(-max(s, 0.0) / (3.0 + 2.6 * vLook.w)) * smoothstep(-0.5, 0.8, s);
                // Astern a narrow band of broken water that closes up behind her.
                float wash = exp(-pow(x / (vLook.z * (0.55 + 0.35 * clamp(astern / tail, 0.0, 1.0))), 2.0))
                           * smoothstep(-0.8, 1.2, astern) * exp(-max(astern, 0.0) / (tail * 0.30));
                float much = clamp(max(max(0.85 * lace, 0.80 * arm), 0.78 * wash), 0.0, 1.0) * (1.0 - smoothstep(0.35, 1.0, astern / tail));
                // Bubbles gather in strings and rings and leave clear water between, more of it as they burst.
                float fine = 1.0 - smoothstep(0.15, 0.7, dist * 6371000.0 * 0.0016);
                float web = abs(billow(vPattern * 1.3) - 0.5) * 2.0, small = abs(billow(vPattern * 4.1 + 31.0) - 0.5) * 2.0;
                float strings = 1.0 - mix(web, 0.6 * web + 0.6 * small, fine);
                alpha = vLook.x * smoothstep(1.02 - much, 1.45 - 0.55 * much, strings) * mix(0.55, 0.95, much);
                light = daylit(ambientAt(up), daylightAt(up) * max(dot(up, sunWorld), 0.0) * mix(0.24, 1.0, cloudSun(vRel * 6371000.0))) + moonLight(up, up);
            }
            if (alpha < 0.003) discard;
            vec3 color = uDiver.x > 0.0 ? vTint.rgb * light : mix(vTint.rgb * light, hazeColor(view), fogOf(dist, cameraAltitude(), cameraAltitude() + dot(vRel, camPos)));
            fragColor = vec4(color, alpha);
        }
        """;
}
