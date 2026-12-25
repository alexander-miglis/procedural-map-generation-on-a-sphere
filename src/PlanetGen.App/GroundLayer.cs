using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Nature;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// What water and people have done to the ground, stamped into the height pyramid.
///
/// Rivers, canals, lakes, roads and building plots are kept as shapes (<see cref="Earthwork"/>), and
/// each time a pyramid level is made they are drawn over it: first every "no lower than" with MAX
/// blending, then every "no higher than" with MIN. The order of the shapes cannot matter, which is
/// why the same rule on the processor (<see cref="WorkedGround"/>) finds the same ground, and why
/// everything that reads the pyramid -- mesh, normals, shadows, trees, the altitude readout -- needs
/// to know nothing about it.
///
/// Two more textures go with each level: what covers the ground (crops, paving, trodden earth), and
/// how deep inland water stands over it.
/// </summary>
public sealed class GroundLayer : IDisposable
{
    /// <summary>Levels that carry any of this. The coarsest has 256 m texels; a river is thinner.</summary>
    public const int Levels = 10;

    /// <summary>Texels along an edge of the map of fields: finer than the ground, for the straight edges they have.</summary>
    public const int CoverRes = 2 * HeightPyramid.Res;

    private const double WaterRange = 42_000, RoadRange = 15_000, FieldRange = 13_000;

    /// <summary>How far the camera goes before the next piece of country is worked out, metres.</summary>
    private const double Stride = 2200;

    /// <summary>How far off a town may be for its people to be counted, metres: as far as the camera goes before this is done again, and as far as people are seen.</summary>
    private const double PeopleRange = Stride + 700;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SettledLand, Core.Society.TownRegister> Registers = new();

    private const int WorkFloats = 24, WayFloats = WorkFloats, PatchFloats = 9;

    private readonly GL _gl;
    private readonly KitRenderer _kit;
    private readonly uint _fbo, _worksProgram, _patchProgram;
    private readonly uint _worksVao, _worksVbo, _waysVao, _waysVbo, _patchVao, _patchVbo;
    private readonly Dictionary<(uint, string), int> _locations = new();

    private Planet? _planet;
    private LandKey _key;
    private Task<Built>? _pending;
    private Built? _built;

    /// <summary>What covers each texel: kind, heading of its rows, seed. Not to be interpolated.</summary>
    public uint CoverTexture { get; }

    /// <summary>Trodden earth (R) and paving (G), 0..1, with soft edges.</summary>
    public uint WayTexture { get; }

    /// <summary>Metres of inland water over the ground, negative on the banks, and which way it flows.</summary>
    public uint InlandTexture { get; }

    public string? Error { get; }
    public bool Ready => _built != null;

    /// <summary>The camera is somewhere of which there is nothing to show yet.</summary>
    public bool Building => _built == null && _pending != null;
    public SettledLand? Land => _built?.Land;

    /// <summary>What has been built on it.</summary>
    public SettlementScene? Scene => _built?.Scene;
    public TrafficScene? Traffic => _built?.Traffic;
    public PeopleScene? People => _built?.People;

    /// <summary>The same country for whoever sows it: where nothing wild may grow, and the swamps.</summary>
    public WorkedLand? Worked => _built?.Worked;

    /// <summary>Signal fires too far off for the tower they burn on to be there yet.</summary>
    public IReadOnlyList<Seamark> FarLights => _built?.FarLights ?? Array.Empty<Seamark>();

    /// <summary>How long the last piece of country took to work out.</summary>
    public string Timing { get; private set; } = "";

    private sealed record Run(double X, double Y, double Radius, int First, int Count);

    private sealed record Lake(float[] Data, float[] Size, float[] Phase);

    private sealed record Built(SettledLand Land, Core.Society.WorldTime At, LocalFrame Frame, float[] Works, List<Run> WorkRuns, float[] Ways,
                                List<Run> WayRuns, float[] Patches, List<Run> PatchRuns, List<Lake> Lakes, SettlementScene Scene, TrafficScene Traffic, PeopleScene People,
                                IReadOnlyList<Earthwork> Shaped, WorkedLand Worked, IReadOnlyList<Seamark> FarLights, string Timing);

    /// <summary>Everything dug and piled around the camera as it is on the card now. For checking one against the other.</summary>
    public IReadOnlyList<Earthwork> Shaped => _built?.Shaped ?? Array.Empty<Earthwork>();

    public GroundLayer(GL gl, KitRenderer kit)
    {
        _gl = gl;
        _kit = kit;
        _fbo = gl.GenFramebuffer();
        CoverTexture = MakeArray(InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte, TextureMinFilter.Nearest, CoverRes);
        WayTexture = MakeArray(InternalFormat.RG8, PixelFormat.RG, PixelType.UnsignedByte, TextureMinFilter.Linear);
        InlandTexture = MakeArray(InternalFormat.Rgba16f, PixelFormat.Rgba, PixelType.Float, TextureMinFilter.Linear);
        (_worksVao, _worksVbo) = MakeInstanced(WorkFloats);
        (_waysVao, _waysVbo) = MakeInstanced(WayFloats);
        (_patchVao, _patchVbo) = MakePatches();
        try
        {
            _worksProgram = Link(WorksVertex, WorksFragment);
            _patchProgram = Link(PatchVertex, PatchFragment);
        }
        catch (Exception ex) { Error = ex.Message; }
        ClearAll();
    }

    // ---------------------------------------------------------------- keeping up with the camera

    /// <summary>
    /// Takes in country that has been worked out and sends for more when the camera nears the edge.
    /// </summary>
    /// <returns>True when the ground has changed and every pyramid level must be made again.</returns>
    public bool Update(Planet planet, RenderOptions options, Vec3 camera, double altitudeMeters, bool wait)
    {
        if (Error != null) return false;
        LandKey key = LandKey.Of(options);
        bool changed = false;
        if (!ReferenceEquals(planet, _planet) || key != _key)
        {
            changed = _built != null;
            _built = null;
            _pending = null;
            _planet = planet;
            _key = key;
        }

        var now = Core.Society.WorldTime.Of(options.ClockDay, options.ClockHours, options.ClockSpeed);
        // Ground is cleared for camps and battles for a fortnight around, so once a week that is looked at again.
        bool stale = _built == null || Math.Abs(now.Hours - _built.At.Hours) > 6.5 * 24 || Geo.Meters(_built.Frame.Origin, camera) > Stride * Math.Clamp(altitudeMeters / 1500, 1, 6);
        if (_pending == null && stale && altitudeMeters < 60_000)
        {
            RenderOptions copy = options.Clone();
            _pending = Task.Run(() => Build(_kit, planet, copy, camera, now));
        }
        if (wait) _pending?.Wait();
        if (_pending is not { IsCompleted: true } done) return changed;
        _pending = null;
        // Something else was on the screen for a moment. It is asked for again with the next frame.
        if (done.Exception?.GetBaseException() is OperationCanceledException) return changed;
        PeopleScene? before = _built?.People;
        _built = done.Result;
        _built.People.Follow(before);
        Timing = _built.Timing;
        Upload(_worksVbo, _built.Works);
        Upload(_waysVbo, _built.Ways);
        Upload(_patchVbo, _built.Patches);
        return true;
    }

    private static Built Build(KitRenderer kit, Planet planet, RenderOptions options, Vec3 camera, Core.Society.WorldTime now)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var spent = new List<string>();
        void Lap(string what) { spent.Add($"{what} {clock.ElapsedMilliseconds}"); clock.Restart(); }
        SettledLand land = Inhabitants.LandFor(planet, options);
        // Who trades what with whom takes a few seconds, once. By the time there are carts to load it is known.
        if (Core.Society.TradeNetwork.Known(land) == null) Task.Run(() => Core.Society.TradeNetwork.Of(land));
        Lap("land");
        var frame = new LocalFrame(camera);
        var channels = land.Rivers.ChannelsNear(camera, WaterRange);
        var lakes = land.Rivers.LakesNear(camera, WaterRange).ToList();
        var canals = land.Canals.Near(camera, RoadRange);
        var roads = land.Roads.Near(camera, RoadRange);
        Lap("ways");
        var holdings = land.Country.Near(camera, FieldRange);
        Lap("fields");
        var plans = land.Towns.Near(camera, FieldRange);
        Lap("towns");
        var cleared = WarScene.Of(land).Clearings(camera, FieldRange / 2, now);
        Lap("camps");

        var works = new Pile(WorkFloats);
        var shaped = channels.SelectMany(LocalWorks.WorksOf)
                     .Concat(canals.SelectMany(LocalWorks.WorksOf))
                     .Concat(roads.SelectMany(r => r.Earthworks()))
                     .Concat(holdings.SelectMany(h => h.Byways).SelectMany(b => b.Earthworks()))
                     .Concat(holdings.SelectMany(h => h.Earthworks))
                     .Concat(plans.SelectMany(t => t.Earthworks)).ToList();
        foreach (Earthwork w in shaped)
            if (w.Kind != EarthworkKind.Lake)
                works.Add(frame, w.A, w.Extent + 60, Shape(w));
        // Pools go with the strips: they are far more than the lakes, and have no outline of their own.
        var swamps = Wetlands.Of(land).Near(camera, FieldRange);
        foreach (Earthwork w in swamps.SelectMany(s => s.Pools).Select(p => p.Basin)) works.Add(frame, w.A, w.Extent + 60, Shape(w));
        Lap("swamps");

        var ways = new Pile(WayFloats);
        void Way(Vec3 a, Vec3 b, double half, double soft, double worn, double paved)
            => ways.Add(frame, a, Geo.Meters(a, b) + half + soft + 60, Strip(a, b, worn, paved, half, half, 0, soft, 9));
        foreach (Carriageway road in roads)
        {
            double paved = road.Grade == RoadGradeHighway ? 1 : 0;
            for (int i = 1; i < road.Points.Length; i++)
                if (!road.OffGround[i - 1] || !road.OffGround[i])
                    Way(road.Points[i - 1], road.Points[i], road.HalfWidth, 0.9, 1, paved);
        }
        foreach (Carriageway track in holdings.SelectMany(h => h.Byways))
            for (int i = 1; i < track.Points.Length; i++)
                if (!track.OffGround[i - 1] || !track.OffGround[i])
                    Way(track.Points[i - 1], track.Points[i], track.HalfWidth, 0.8, 0.85, 0);
        foreach (Lane lane in plans.SelectMany(t => t.Streets))
            for (int i = 1; i < lane.Points.Length; i++)
                Way(lane.Points[i - 1], lane.Points[i], lane.HalfWidth, 0.7, 0.85, lane.Surface is Cover.Cobbles or Cover.Flagstones ? 1 : 0);

        // Where people walk all day no grass grows: bare earth from the paving to the doorsteps.
        foreach (TownPlan plan in plans)
            foreach (Lane lane in plan.Streets)
                for (int i = 1; i < lane.Points.Length && lane.Surface != Cover.Gravel; i++)
                    Way(lane.Points[i - 1], lane.Points[i], lane.HalfWidth + (plan.Place.Walled ? 2.6 : 1.0), 2.4, 0.72, 0);

        var patches = new Pile(PatchFloats * 3);
        IEnumerable<(Patch, int)> In(int layer, IEnumerable<Patch> some) => some.Select(p => (p, layer));
        // Under all else the towns themselves: nothing to see, but no litter of the woods lies between their houses.
        patches.Layer = -1;
        foreach (TownPlan plan in plans)
        {
            double across = plan.Outline.Length < 3 ? 0 : plan.Outline.Max(c => Geo.Meters(c, plan.Place.Position));
            for (int i = 0; i < plan.Outline.Length && across > 0; i++)
            {
                var triangle = new float[PatchFloats * 3];
                Place(triangle, 0, 3, plan.Place.Position);
                Place(triangle, PatchFloats, PatchFloats + 3, plan.Outline[i]);
                Place(triangle, 2 * PatchFloats, 2 * PatchFloats + 3, plan.Outline[(i + 1) % plan.Outline.Length]);
                patches.Add(frame, plan.Place.Position, across + 30, triangle);
            }
        }
        foreach (var (patch, layer) in In(0, plans.SelectMany(t => t.Pastures)).Concat(In(1, holdings.SelectMany(h => h.Fields)))
                                       .Concat(In(2, plans.SelectMany(t => t.Patches))).Concat(In(3, cleared)))
        {
            patches.Layer = patch.Cover == Cover.Wild ? -1 : layer;
            float kind = (int)patch.Cover, seed = (patch.Seed & 255) / 255f;
            double turn = patch.Heading / Math.PI;
            float heading = (float)(turn - Math.Floor(turn));
            double across = patch.Corners.Max(c => Geo.Meters(c, patch.Corners[0]));
            for (int i = 2; i < patch.Corners.Length; i++)
            {
                var triangle = new float[PatchFloats * 3];
                Corner(triangle, 0, patch.Corners[0]);
                Corner(triangle, 1, patch.Corners[i - 1]);
                Corner(triangle, 2, patch.Corners[i]);
                patches.Add(frame, patch.Corners[0], across + 30, triangle);
            }
            void Corner(float[] to, int at, Vec3 p)
            {
                Place(to, at * PatchFloats, at * PatchFloats + 3, p);
                to[at * PatchFloats + 6] = kind;
                to[at * PatchFloats + 7] = heading;
                to[at * PatchFloats + 8] = seed;
            }
        }

        var basins = lakes.Select(l => l.Basin)
                          .Concat(plans.SelectMany(t => t.Earthworks).Where(w => w.Kind == EarthworkKind.Lake)).Select(b =>
        {
            return new Lake(Shape(b),
                            Enumerable.Range(2, 5).Select(k => (float)Earthwork.OutlineSize(k, b.Seed)).ToArray(),
                            Enumerable.Range(2, 5).Select(k => (float)Earthwork.OutlinePhase(k, b.Seed)).ToArray());
        }).ToList();

        var (w0, w1) = works.Sorted();
        var (y0, y1) = ways.Sorted();
        var (p0, p1) = patches.Sorted();
        Lap("shapes");
        var scene = SettlementScene.Compose(kit, camera, holdings, plans, roads);
        scene.Settle(land.Ground);
        Lap("models");
        var traffic = TrafficScene.Compose(kit, land, camera, holdings, plans, roads, canals, channels, lakes);
        Lap("traffic");
        var places = Registers.GetValue(land, _ => new Core.Society.TownRegister()).Near(land, camera, PeopleRange, holdings, plans, roads);
        scene.Kindle(places);
        var people = PeopleScene.Compose(land, camera, now, places, [.. roads, .. holdings.SelectMany(h => h.Byways)]);
        Lap("people");
        var farLights = land.Lights.Near(camera, Seamarks.Seen + Stride).Where(l => Geo.Meters(l.At, camera) > FieldRange).ToList();
        Lap("lights");
        string timing = $"{string.Join(", ", spent)} ms; {plans.Count} plans, {scene.Count} things built, {works.Count} works, {patches.Count} patches; {traffic.Census}";
        var worked = new WorkedLand(frame, FieldRange, holdings, plans, roads, canals, channels, lakes, swamps, cleared);
        return new Built(land, now, frame, w0, w1, y0, y1, p0, p1, basins, scene, traffic, people,
                         shaped.Concat(lakes.Select(l => l.Basin)).ToList(), worked, farLights, timing);
    }

    private const Core.Civilization.RoadGrade RoadGradeHighway = Core.Civilization.RoadGrade.Highway;

    /// <summary>
    /// The start in two floats a coordinate, since one is only good to 0.4 m on a planet; the end as
    /// an offset from it.
    /// </summary>
    private static float[] Strip(Vec3 a, Vec3 b, double levelA, double levelB, double halfA, double halfB,
                                 double depth, double reach, int kind)
    {
        var d = new float[WorkFloats];
        Place(d, 0, 4, a);
        d[3] = (float)levelA;
        d[7] = (float)levelB;
        d[8] = (float)(b.X - a.X);
        d[9] = (float)(b.Y - a.Y);
        d[10] = (float)(b.Z - a.Z);
        d[11] = (float)halfA;
        d[12] = (float)halfB;
        d[13] = (float)depth;
        d[14] = (float)reach;
        d[15] = kind;
        return d;
    }

    private static float[] Shape(in Earthwork w)
    {
        float[] d = Strip(w.A, w.B, w.LevelA, w.LevelB, w.HalfA, w.HalfB, w.Depth, w.Reach, (int)w.Kind);
        d[16] = (float)w.BankA;
        d[17] = (float)w.BankB;
        d[18] = (float)w.Levee;
        d[19] = (float)w.Plain;
        d[20] = (float)w.FallA;
        d[21] = (float)w.FallB;
        return d;
    }

    private static void Place(float[] to, int high, int low, Vec3 p)
    {
        (to[high], to[low]) = LandmarkField.Split(p.X);
        (to[high + 1], to[low + 1]) = LandmarkField.Split(p.Y);
        (to[high + 2], to[low + 2]) = LandmarkField.Split(p.Z);
    }

    /// <summary>Shapes gathered by the square kilometre they stand in, so a level draws only its own.</summary>
    private sealed class Pile
    {
        private const double Cell = 1000;
        private readonly int _floats;
        private readonly Dictionary<(int Layer, int X, int Y), (List<float> Items, double Radius)> _cells = new();

        /// <summary>What is added from now on is drawn over everything in the layers below.</summary>
        public int Layer { get; set; }

        public Pile(int floats) => _floats = floats;

        public int Count => _cells.Values.Sum(c => c.Items.Count) / _floats;

        public void Add(LocalFrame frame, Vec3 at, double extent, float[] item)
        {
            if (item.Length != _floats) throw new ArgumentException($"{item.Length} numbers where {_floats} belong", nameof(item));
            var (x, y) = frame.ToLocal(at);
            var key = (Layer, (int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell));
            var (items, radius) = _cells.TryGetValue(key, out var cell) ? cell : (new List<float>(), 0.0);
            items.AddRange(item);
            _cells[key] = (items, Math.Max(radius, extent + Cell * 0.71));
        }

        public (float[] Data, List<Run> Runs) Sorted()
        {
            var data = new float[Math.Max(1, Count) * _floats];
            var runs = new List<Run>();
            int next = 0;
            foreach (var (key, cell) in _cells.OrderBy(c => c.Key))
            {
                runs.Add(new Run((key.X + 0.5) * Cell, (key.Y + 0.5) * Cell, cell.Radius, next, cell.Items.Count / _floats));
                cell.Items.CopyTo(data, _floats * next);
                next += cell.Items.Count / _floats;
            }
            return (data, runs);
        }
    }

    // ---------------------------------------------------------------- drawing into a level

    /// <summary>
    /// Stamps everything into one freshly generated level. Leaves its own framebuffer and program
    /// bound; the pyramid sets its state again before the next level.
    /// </summary>
    public void Stamp(int level, uint heights, Vec3 camera, Vec3 east, Vec3 north, double centreE, double centreN,
                      double offE, double offN, double unitMeters)
    {
        if (level >= Levels || Error != null) return;
        double texel = HeightPyramid.SpacingOf(level) * Geo.Radius, half = HeightPyramid.ExtentOf(level) * Geo.Radius;
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, HeightPyramid.Res, HeightPyramid.Res);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);

        if (_built is not { } built)
        {
            Clear(CoverTexture, level, 0);
            Clear(WayTexture, level, 0);
            Clear(InlandTexture, level, -1000);
            return;
        }
        var (cx, cy) = built.Frame.ToLocal(camera);

        void Common(uint program)
        {
            _gl.UseProgram(program);
            _gl.Uniform3(At(program, "camPos"), (float)camera.X, (float)camera.Y, (float)camera.Z);
            _gl.Uniform3(At(program, "camLow"), LandmarkField.Split(camera.X).Low, LandmarkField.Split(camera.Y).Low,
                         LandmarkField.Split(camera.Z).Low);
            _gl.Uniform3(At(program, "east"), (float)east.X, (float)east.Y, (float)east.Z);
            _gl.Uniform3(At(program, "north"), (float)north.X, (float)north.Y, (float)north.Z);
            _gl.Uniform2(At(program, "genShift"), (float)((offE - centreE) * Geo.Radius), (float)((offN - centreN) * Geo.Radius));
            _gl.Uniform1(At(program, "genExtentM"), (float)half);
            _gl.Uniform1(At(program, "texel"), (float)texel);
        }
        void Draw(uint vao, uint vbo, int floats, List<Run> runs, int verticesEach, bool instanced)
        {
            _gl.BindVertexArray(vao);
            int first = 0, count = 0;
            void Flush()
            {
                if (count == 0) return;
                if (instanced)
                {
                    // Pointing the attributes at the first of the run: OpenGL 3.3 has no base instance.
                    PointInstances(vbo, floats, first);
                    _gl.DrawArraysInstanced(PrimitiveType.Triangles, 0, 6, (uint)count);
                }
                else _gl.DrawArrays(PrimitiveType.Triangles, first * verticesEach, (uint)(count * verticesEach));
                count = 0;
            }
            foreach (Run run in runs)
            {
                if (Math.Abs(run.X - cx) > half * 1.02 + run.Radius || Math.Abs(run.Y - cy) > half * 1.02 + run.Radius) continue;
                if (count > 0 && first + count != run.First) Flush();
                if (count == 0) first = run.First;
                count += run.Count;
            }
            Flush();
        }

        Common(_worksProgram);
        _gl.Uniform1(At(_worksProgram, "unitM"), (float)unitMeters);
        _gl.ActiveTexture(TextureUnit.Texture4);
        _gl.Uniform1(At(_worksProgram, "heights"), 4);
        _gl.Uniform1(At(_worksProgram, "genLevel"), level);
        void Works(int pass)
        {
            _gl.Uniform1(At(_worksProgram, "uPass"), pass);
            _gl.Uniform1(At(_worksProgram, "lakeSize"), 5, stackalloc float[5]);
            Draw(_worksVao, _worksVbo, WorkFloats, built.WorkRuns, 6, true);
            DrawLakes(built, cx, cy, half);
        }

        // ---- the ground itself ----
        _gl.BindTexture(TextureTarget.Texture2DArray, 0);
        Target(heights, level);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.One, BlendingFactor.One);
        _gl.ColorMask(true, false, false, false);
        _gl.BlendEquation(BlendEquationModeEXT.Max);
        Works(0);
        _gl.BlendEquation(BlendEquationModeEXT.Min);
        Works(1);
        _gl.BlendEquation(BlendEquationModeEXT.Max);
        Works(5);

        // ---- water: deepest wins, then the current on its own, which cannot be blended ----
        _gl.ColorMask(true, true, true, true);
        Clear(InlandTexture, level, -1000);
        _gl.BindTexture(TextureTarget.Texture2DArray, heights);
        _gl.ColorMask(true, false, false, false);
        _gl.BlendEquation(BlendEquationModeEXT.Max);
        Works(2);
        _gl.Disable(EnableCap.Blend);
        _gl.ColorMask(false, true, true, true);
        Works(3);
        _gl.ColorMask(true, true, true, true);
        _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);

        // ---- trodden and paved ways ----
        Clear(WayTexture, level, 0);
        if (texel < 40)
        {
            _gl.Enable(EnableCap.Blend);
            _gl.BlendEquation(BlendEquationModeEXT.Max);
            _gl.Uniform1(At(_worksProgram, "uPass"), 4);
            Draw(_waysVao, _waysVbo, WayFloats, built.WayRuns, 6, true);
            _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
            _gl.Disable(EnableCap.Blend);
        }

        // ---- fields ----
        Clear(CoverTexture, level, 0);
        Common(_patchProgram);
        _gl.Viewport(0, 0, CoverRes, CoverRes);
        Draw(_patchVao, _patchVbo, 0, built.PatchRuns, 3, false);
        _gl.Viewport(0, 0, HeightPyramid.Res, HeightPyramid.Res);
        _gl.BindVertexArray(0);
    }

    private void DrawLakes(Built built, double cx, double cy, double half)
    {
        if (built.Lakes.Count == 0) return;
        _gl.BindVertexArray(0);
        _gl.BindVertexArray(_lakeVao == 0 ? _lakeVao = _gl.GenVertexArray() : _lakeVao);
        for (uint i = 0; i < WorkFloats / 4; i++) _gl.DisableVertexAttribArray(i);
        foreach (Lake lake in built.Lakes)
        {
            var d = lake.Data;
            for (uint i = 0; i < WorkFloats / 4; i++) _gl.VertexAttrib4(i, d[i * 4], d[i * 4 + 1], d[i * 4 + 2], d[i * 4 + 3]);
            _gl.Uniform1(At(_worksProgram, "lakeSize"), 5, lake.Size.AsSpan());
            _gl.Uniform1(At(_worksProgram, "lakePhase"), 5, lake.Phase.AsSpan());
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
        }
    }

    private uint _lakeVao;

    private void Target(uint texture, int level)
    {
        _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, texture, 0, level);
        _gl.DrawBuffer(DrawBufferMode.ColorAttachment0);
    }

    private void Clear(uint texture, int level, float red)
    {
        Target(texture, level);
        _gl.ClearColor(red, 0, 0, 0);
        _gl.Clear((uint)ClearBufferMask.ColorBufferBit);
        _gl.ClearColor(0, 0, 0, 0);
    }

    private void ClearAll()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        for (int level = 0; level < Levels; level++)
        {
            Clear(CoverTexture, level, 0);
            Clear(WayTexture, level, 0);
            Clear(InlandTexture, level, -1000);
        }
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    // ---------------------------------------------------------------- shaders

    private const string Head = """
        #version 330 core
        uniform vec3 camPos, camLow, east, north;
        uniform vec2 genShift;       // from the camera to the middle of the level, metres, negated
        uniform float genExtentM;    // half the level's width, metres
        const float R_M = 6371000.0;

        // Metres (east, north) of the camera, in the azimuthal map the pyramid is laid out in.
        vec2 metersFrom(vec3 hi, vec3 lo) {
            vec3 rel = (hi - camPos) + (lo - camLow);
            vec2 t = vec2(dot(rel, east), dot(rel, north));
            return t * (1.0 + dot(t, t) / 6.0) * R_M;
        }
        vec4 onLevel(vec2 m) { return vec4((m + genShift) / genExtentM, 0.0, 1.0); }
        """;

    private const string WorksVertex = Head + """

        layout(location = 0) in vec4 a0;   // start, high part; level at the start
        layout(location = 1) in vec4 a1;   // start, low part; level at the end
        layout(location = 2) in vec4 a2;   // end minus start; half width at the start
        layout(location = 3) in vec4 a3;   // half width at the end, depth, reach, kind
        layout(location = 4) in vec4 a4;   // steepness of the rise beside it at start and end, of the fall, and width of the plain
        layout(location = 5) in vec4 a5;   // how steeply a river runs at start and end
        uniform float texel;
        out vec2 vAt;                      // metres along and across, from the start
        flat out vec2 vLevel, vHalf, vDir, vFall;
        flat out vec3 vRest;               // depth, reach, kind
        flat out vec4 vBank;
        flat out float vLen;

        void main() {
            vec2 a = metersFrom(a0.xyz, a1.xyz), b = metersFrom(a0.xyz, a1.xyz + a2.xyz);
            float len = length(b - a);
            vec2 along = len > 0.01 ? (b - a) / len : vec2(1.0, 0.0), aside = vec2(-along.y, along.x);
            vHalf = vec2(a2.w, a3.x);
            float kind = a3.w, reach = a3.z;
            // A river thinner than a texel would break up into puddles.
            if (kind < 1.5) { vHalf = max(vHalf, vec2(0.8 * texel)); reach = max(reach, 2.5 * texel); }
            if (kind > 8.5) { vHalf = max(vHalf, vec2(0.35 * texel)); reach = max(reach, 0.8 * texel); }
            float pad = max(vHalf.x, vHalf.y) * (kind > 1.5 && kind < 2.5 ? 1.75 : 1.0) + reach;
            vec2 corner = vec2(gl_VertexID == 1 || gl_VertexID == 2 || gl_VertexID == 4 ? 1.0 : 0.0,
                               gl_VertexID == 2 || gl_VertexID == 4 || gl_VertexID == 5 ? 1.0 : 0.0);
            vAt = vec2(mix(-pad, len + pad, corner.x), mix(-pad, pad, corner.y));
            vLevel = vec2(a0.w, a1.w);
            vDir = along;
            vRest = vec3(a3.y, reach, kind);
            vBank = a4;
            vFall = a5.xy;
            vLen = len;
            gl_Position = onLevel(a + along * vAt.x + aside * vAt.y);
            // Roads finer than the texels are painted on, not dug.
            if (kind > 2.5 && kind < 3.5 && texel > 6.0) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
            // And pools finer than them left out, or they would come and go as single texels.
            if (kind > 1.5 && kind < 2.5 && vHalf.x < 0.6 * texel) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        }
        """;

    // The same limits as Earthwork.Limits, which explains them.
    private const string WorksFragment = """
        #version 330 core
        in vec2 vAt;
        flat in vec2 vLevel, vHalf, vDir, vFall;
        flat in vec3 vRest;
        flat in vec4 vBank;
        flat in float vLen;
        uniform int uPass;          // 0 lowest, 1 highest, 2 depth of water, 3 its current, 4 ways, 5 causeways
        uniform int genLevel;
        uniform float unitM;
        uniform float lakeSize[5];
        uniform float lakePhase[5];
        uniform sampler2DArray heights;
        layout(location = 0) out vec4 result;

        void main() {
            float t = vLen > 0.01 ? clamp(vAt.x / vLen, 0.0, 1.0) : 0.0;
            vec2 d = vec2(vAt.x - t * vLen, vAt.y);
            float r = length(d), level = mix(vLevel.x, vLevel.y, t), half_ = mix(vHalf.x, vHalf.y, t);
            float depth = vRest.x, reach = vRest.y;
            int kind = int(vRest.z + 0.5);
            if ((kind == 3 || kind == 5) && vLen > 0.01)
                level = mix(vLevel.x, vLevel.y, clamp(vAt.x / vLen, -vHalf.x / vLen, 1.0 + vHalf.x / vLen));
            if (kind == 2) {
                float angle = atan(d.y, d.x), sum = 1.0;
                for (int k = 0; k < 5; k++) sum += lakeSize[k] * cos(float(k + 2) * angle + lakePhase[k]);
                half_ *= sum;
            }
            float edge = r - half_;
            if (edge >= reach) discard;
            if ((uPass == 5) != (kind == 5) && uPass != 4) discard;
            if (uPass == 5) { result = vec4((level - 0.7 * max(0.0, edge)) / unitM, 0.0, 0.0, 0.0); return; }
            if (uPass == 4) {
                float w = 1.0 - smoothstep(-reach * 0.4, reach, edge);
                result = vec4(vLevel.x * w, vLevel.y * w, 0.0, 0.0);
                return;
            }
            if (uPass >= 2) {
                if (kind > 2) discard;
                float ground = texelFetch(heights, ivec3(ivec2(gl_FragCoord.xy), genLevel), 0).r * unitM;
                // Outside the edge it is always dry, even behind a levee where the ground is lower.
                if (uPass == 2) { result = vec4(edge > 0.0 ? min(level - ground, -0.3 * edge) : level - ground, 0.0, 0.0, 0.0); return; }
                if (edge > 0.0) discard;
                float fall = kind == 0 ? mix(vFall.x, vFall.y, t) : 0.0;
                float speed = kind == 0 ? clamp(0.5 + 9.0 * sqrt(max(fall, 0.0)), 0.5, 3.2) : kind == 1 ? 0.1 : 0.0;
                result = vec4(0.0, vDir * speed, clamp(fall * 9.0, 0.0, 1.0));
                return;
            }

            float inside = clamp(1.0 - r / max(half_, 1e-3), 0.0, 1.0);
            float open = edge > 0.0 ? edge / (1.0 - edge / reach) : 0.0;
            float bank = mix(vBank.x, vBank.y, t), levee = vBank.z, plain = vBank.w;
            float lowest = -1e9, highest = 1e9;
            if (kind == 0) {
                highest = edge < 0.0 ? level - depth * sqrt(1.0 - (1.0 - inside) * (1.0 - inside)) 
                    : level + min(0.9, 0.5 * edge) + 0.015 * open + max(0.30, bank) * max(0.0, open - plain);
                if (edge >= 0.0) lowest = level + min(0.7, 0.35 * edge) - max(0.10, levee) * open;
            } else if (kind == 1) {
                highest = edge < 0.0 ? level - depth * min(1.0, -edge / 1.2) : level + min(0.6, edge * 0.8) + 0.5 * max(0.0, open - 5.0);
                if (edge >= 0.0) lowest = level + min(0.6, edge * 0.8) - 0.35 * max(0.0, open - 5.0);
            } else if (kind == 2) {
                highest = edge < 0.0 ? level - depth * smoothstep(0.0, 0.55, inside) - min(1.2, -edge * 0.08) : level + max(0.22, bank) * open;
                if (edge >= 0.0) lowest = level + min(1.0, 0.10 * edge) - max(0.06, levee) * open;
            } else if (kind == 3) {
                highest = level + 0.45 * open;
                lowest = level - 0.55 * open;
            } else {
                highest = level + depth + 0.25 * open;
                lowest = level - depth - 0.25 * open;
            }
            float limit = uPass == 0 ? lowest : highest;
            if (abs(limit) > 1e8) discard;
            result = vec4(limit / unitM, 0.0, 0.0, 0.0);
        }
        """;

    private const string PatchVertex = Head + """

        layout(location = 0) in vec3 aHi;
        layout(location = 1) in vec3 aLo;
        layout(location = 2) in vec3 aWhat;   // kind, heading of the rows over pi, seed
        flat out vec3 vWhat;
        void main() {
            vWhat = aWhat;
            gl_Position = onLevel(metersFrom(aHi, aLo));
        }
        """;

    private const string PatchFragment = """
        #version 330 core
        flat in vec3 vWhat;
        layout(location = 0) out vec4 result;
        void main() { result = vec4(vWhat.x / 255.0, vWhat.yz, 1.0); }
        """;

    // ---------------------------------------------------------------- plumbing

    private int At(uint program, string name)
    {
        if (_locations.TryGetValue((program, name), out int at)) return at;
        return _locations[(program, name)] = _gl.GetUniformLocation(program, name);
    }

    private unsafe uint MakeArray(InternalFormat format, PixelFormat layout, PixelType type, TextureMinFilter filter, int res = HeightPyramid.Res)
    {
        uint t = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, t);
        _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)format, (uint)res, (uint)res, Levels, 0, layout, type, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)filter);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)filter);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return t;
    }

    private unsafe (uint Vao, uint Vbo) MakeInstanced(int floats)
    {
        uint vao = _gl.GenVertexArray(), vbo = _gl.GenBuffer();
        _gl.BindVertexArray(vao);
        PointInstances(vbo, floats, 0);
        for (uint i = 0; i < floats / 4; i++)
        {
            _gl.EnableVertexAttribArray(i);
            _gl.VertexAttribDivisor(i, 1);
        }
        _gl.BindVertexArray(0);
        return (vao, vbo);
    }

    private unsafe void PointInstances(uint vbo, int floats, int first)
    {
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        for (uint i = 0; i < floats / 4; i++)
            _gl.VertexAttribPointer(i, 4, VertexAttribPointerType.Float, false, (uint)(floats * sizeof(float)),
                                    (void*)(((long)first * floats + i * 4) * sizeof(float)));
    }

    private unsafe (uint Vao, uint Vbo) MakePatches()
    {
        uint vao = _gl.GenVertexArray(), vbo = _gl.GenBuffer();
        _gl.BindVertexArray(vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        for (uint i = 0; i < 3; i++)
        {
            _gl.EnableVertexAttribArray(i);
            _gl.VertexAttribPointer(i, 3, VertexAttribPointerType.Float, false, PatchFloats * sizeof(float), (void*)(i * 3 * sizeof(float)));
        }
        _gl.BindVertexArray(0);
        return (vao, vbo);
    }

    private unsafe void Upload(uint buffer, float[] data)
    {
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, buffer);
        fixed (float* p = data)
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(data.Length * sizeof(float)), p, BufferUsageARB.DynamicDraw);
    }

    private uint Link(string vertex, string fragment)
    {
        uint Compile(ShaderType type, string source)
        {
            uint s = _gl.CreateShader(type);
            _gl.ShaderSource(s, source);
            _gl.CompileShader(s);
            _gl.GetShader(s, ShaderParameterName.CompileStatus, out int ok);
            if (ok == 0) throw new InvalidOperationException($"ground layer {type}: {_gl.GetShaderInfoLog(s)}");
            return s;
        }
        uint v = Compile(ShaderType.VertexShader, vertex), f = Compile(ShaderType.FragmentShader, fragment), p = _gl.CreateProgram();
        _gl.AttachShader(p, v);
        _gl.AttachShader(p, f);
        _gl.LinkProgram(p);
        _gl.DeleteShader(v);
        _gl.DeleteShader(f);
        _gl.GetProgram(p, ProgramPropertyARB.LinkStatus, out int linked);
        if (linked == 0) throw new InvalidOperationException($"ground layer link: {_gl.GetProgramInfoLog(p)}");
        return p;
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_fbo);
        foreach (uint t in new[] { CoverTexture, WayTexture, InlandTexture }) _gl.DeleteTexture(t);
        foreach (uint b in new[] { _worksVbo, _waysVbo, _patchVbo }) _gl.DeleteBuffer(b);
        foreach (uint a in new[] { _worksVao, _waysVao, _patchVao, _lakeVao }) if (a != 0) _gl.DeleteVertexArray(a);
        if (_worksProgram != 0) _gl.DeleteProgram(_worksProgram);
        if (_patchProgram != 0) _gl.DeleteProgram(_patchProgram);
    }
}
