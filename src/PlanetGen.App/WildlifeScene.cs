using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Medieval;
using PlanetGen.Rendering.Nature;
using PlanetGen.Rendering.Wildlife;

namespace PlanetGen.App;

/// <summary>
/// The wild animals around the camera, on land, in the air and in the sea.
///
/// Whether there is a herd or a shoal somewhere, of what and how many, follows from the place alone, so
/// they are there again when one comes back. Where each of them is and what it is at follows from that
/// and the clock. The one thing remembered is a fright. Places are looked at on a thread of their own;
/// until that is done the animals of a moment ago stay in view.
/// </summary>
public sealed partial class WildlifeScene
{
    /// <summary>Somewhere a group goes: metres east and north of its own middle, and the height of the ground, or the sea floor.</summary>
    /// <param name="Room">Metres that they can spread out from it, in eight directions from north round by the east.</param>
    internal readonly record struct Post(double X, double Y, double Height, float[]? Room = null);

    /// <summary>Animals of a kind that belong together.</summary>
    internal sealed class Group
    {
        public required Habit Habit;
        public required long Seed;
        public required LocalFrame Frame;
        public required Vec3 At;
        public required int Count;
        public required Habitat Place;
        public required Post[] Posts;
        /// <summary>Metres that its members keep from one another.</summary>
        public double Apart;
        /// <summary>On the water instead of on the ground.</summary>
        public bool Afloat;
        /// <summary>Metres under the surface, for those in open water; over the ground, for those in the air.</summary>
        public double Deep;
        /// <summary>How wide it roams, metres.</summary>
        public double Roams;

        // The last fright: when, from where to where it moved the whole group, and which way.
        public double Alarm = double.NegativeInfinity, FromX, FromY, ToX, ToY;
        public double Takes;

        public double H(long what, long which = 0) => Geo.Hash(Seed, what, which);
        public double Floor => Posts[0].Height;
    }

    /// <summary>An animal as it was drawn, for finding out who was clicked on.</summary>
    /// <param name="Lift">For what is drawn on the ground wherever that is: how far over it. Not a number for the rest.</param>
    public readonly record struct Met(Habit Habit, int Individual, Motion Motion, Vec3 At, double Level, double Wide, double High, int Company, double Lift);

    private enum Kind { Bands, Small, Water, Beaches, Air, Flights, Flutter, Shoals, Reef, Bottom, Roamers, Whales }

    /// <param name="Range">How far off they are looked for, metres.</param>
    /// <param name="Cell">About how far apart the places are where there may be some.</param>
    /// <param name="Often">Of the places that suit them, how many are taken.</param>
    /// <param name="Slab">For open water: metres of depth that are looked at as one.</param>
    private sealed record Layer(Kind Kind, Way[] Ways, double Range, double Cell, double Often, double Slab = 0)
    {
        public readonly ConcurrentDictionary<(long, int), Group?> Known = new();
        public Group[] Shown = [];
        public Vec3 Center;
        public double Depth;
        public bool Looked;
    }

    private readonly Layer[] _layers =
    [
        new(Kind.Bands, [Way.Band], 1500, 270, 0.62),
        new(Kind.Small, [Way.Small], 260, 75, 0.45),
        new(Kind.Water, [Way.Fowl], 420, 95, 0.40),
        new(Kind.Beaches, [Way.Colony], 1300, 330, 0.75),
        new(Kind.Air, [Way.Soarer], 1500, 420, 0.75),
        new(Kind.Flights, [Way.Flight], 2600, 1100, 0.45),
        new(Kind.Flutter, [Way.Flutter], 40, 8, 0.55),
        new(Kind.Shoals, [Way.Shoal, Way.Drifter], 110, 30, 0.5, 26),
        new(Kind.Reef, [Way.Reef], 42, 7, 0.9),
        new(Kind.Bottom, [Way.Bottom], 34, 10, 0.45),
        new(Kind.Roamers, [Way.Roamer], 190, 105, 0.42, 40),
        new(Kind.Whales, [Way.Whale], 2600, 800, 0.62)
    ];

    private SurfaceQuery? _ground;
    private WorkedLand? _worked;
    private Task? _looking;
    private readonly List<Met> _seen = new();
    private readonly Dictionary<int, KitModel> _models = new();
    private long _lastMoved;
    private Vec3 _lastEye;
    private double _speed;

    /// <summary>Everybody drawn in the last frame.</summary>
    public IReadOnlyList<Met> Seen => _seen;

    public string Census => $"{_seen.Count} animals of {_seen.Select(s => s.Habit.Kind).Distinct().Count()} kinds" + string.Concat(_seen.GroupBy(s => s.Habit).Select(k => (k.Key, Met: k.MinBy(m => Geo.Meters(m.At, _eye)))).OrderBy(k => Geo.Meters(k.Met.At, _eye)).Take(5)
        .Select(k => $", {k.Key.Name.ToLowerInvariant()} {k.Key.Way} {Geo.Meters(k.Met.At, _eye):0} m off and {LevelOf(k.Met) - _eyeLevel:0.0} up"));

    /// <summary>
    /// How finely to ask after the ground. At nine octaves a quarter of the land is more than two metres off, and there are cliffs that
    /// it knows nothing of; at twelve hardly any of it is, for a sixth more time.
    /// </summary>
    private const int Fine = 12;

    /// <summary>Where the camera is, for what follows.</summary>
    private Vec3 _eye;
    private double _eyeLevel, _overGround, _dive, _dark, _seconds;
    private bool _still;

    // ---------------------------------------------------------------- looking about

    /// <summary>
    /// Finds out who lives around a point, if that is not known yet.
    /// </summary>
    /// <param name="worked">What people have made of the land, or null where that is not known or not shown.</param>
    /// <param name="overGround">Metres of the eye above the ground, or the sea.</param>
    /// <param name="dive">Metres of the eye below the sea.</param>
    /// <param name="wait">For a still picture: everybody has to be there at once.</param>
    public void LookAbout(SurfaceQuery ground, WorkedLand? worked, Vec3 eye, double overGround, double dive, bool wait)
    {
        if (_looking is { IsCompleted: false })
        {
            if (!wait) return;
            _looking.Wait();
        }
        if (_looking is { IsFaulted: true }) throw _looking.Exception!.GetBaseException();
        bool other = !ReferenceEquals(ground, _ground), others = !ReferenceEquals(worked, _worked);
        (_ground, _worked) = (ground, worked);
        var due = new List<Layer>();
        foreach (Layer l in _layers)
        {
            bool sea = l.Kind is Kind.Shoals or Kind.Reef or Kind.Bottom or Kind.Roamers;
            if (other || others && !sea) { l.Known.Clear(); l.Looked = false; }
            if (other) l.Shown = [];
            // Nothing small is to be seen from high up, and next to nothing under water from above it.
            double tallest = sea ? 45 : l.Kind is Kind.Small or Kind.Flutter ? 120 : l.Kind is Kind.Water ? 350 : 2200;
            if (overGround > tallest || dive > 0 && !sea && l.Kind != Kind.Whales) { l.Shown = []; l.Looked = false; continue; }
            if (l.Looked && Geo.Meters(l.Center, eye) < l.Range * 0.12 && Math.Abs(l.Depth - dive) < Math.Max(l.Slab * 0.3, 4)) continue;
            due.Add(l);
        }
        if (due.Count == 0) return;
        void Look()
        {
            foreach (Layer l in due) Survey(l, ground, worked, eye, dive);
        }
        if (wait) Look();
        else _looking = Task.Factory.StartNew(Look, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private static void Survey(Layer l, SurfaceQuery ground, WorkedLand? worked, Vec3 eye, double dive)
    {
        var shown = new List<Group>();
        foreach (var (at, key) in Geo.Strewn(eye, l.Range, l.Cell, 7100 + (int)l.Kind))
        {
            int first = 0, last = 0;
            if (l.Slab > 0)
            {
                // Open water is looked at in slabs, those that the eye is in or next to.
                double far = l.Range * 0.45;
                first = (int)Math.Floor(Math.Max(0, dive - far) / l.Slab);
                last = dive > 0 ? (int)Math.Floor((dive + far) / l.Slab) : 0;
            }
            for (int slab = first; slab <= last; slab++)
            {
                if (!l.Known.TryGetValue((key, slab), out Group? g)) l.Known[(key, slab)] = g = Settle(l, ground, worked, at, key, slab);
                if (g != null) shown.Add(g);
            }
        }
        if (l.Known.Count > 6000)
        {
            var keep = shown.ToHashSet();
            foreach (var (k, g) in l.Known) if (g == null || !keep.Contains(g)) l.Known.TryRemove(k, out _);
        }
        (l.Center, l.Depth, l.Looked) = (eye, dive, true);
        Volatile.Write(ref l.Shown, shown.ToArray());
    }

    /// <summary>Who, if anybody, is at home at one place.</summary>
    private static Group? Settle(Layer l, SurfaceQuery ground, WorkedLand? worked, Vec3 at, long key, int slab)
    {
        long seed = key * 31 + (int)l.Kind * 7919L + slab * 104729L;
        double H(long what, long which = 0) => Geo.Hash(seed, what, which);
        double luck = H(1);
        if (luck > l.Often) return null;

        const int octaves = Fine;
        GrowingSite site = ground.SiteAt(at, octaves);
        if (l.Kind == Kind.Beaches)
        {
            // Down to the water, or up to it, whichever way the sea is.
            if (Math.Abs(site.Coast) > 420) return null;
            for (int i = 0; i < 4 && Math.Abs(site.Coast - 14) > 5; i++)
            {
                double e = ground.SiteAt(Geo.Offset(at, Math.PI / 2, 12), octaves).Coast - site.Coast, n = ground.SiteAt(Geo.Offset(at, 0, 12), octaves).Coast - site.Coast;
                if (e * e + n * n < 1e-4) return null;
                at = Geo.Offset(at, Math.Atan2(e, n), Math.Clamp(14 - site.Coast, -200, 200));
                site = ground.SiteAt(at, octaves);
            }
            if (site.Height < 0.3 || site.Coast is < 4 or > 45) return null;
        }
        bool sea = l.Kind is Kind.Shoals or Kind.Reef or Kind.Bottom or Kind.Roamers or Kind.Whales;
        if (sea && site.Height > -1.2 || l.Kind is Kind.Bands or Kind.Small or Kind.Flutter && site.Height < 0.5) return null;

        double slope = 0;
        if (!sea)
        {
            double e = ground.SiteAt(Geo.Offset(at, Math.PI / 2, 25), octaves).Height - site.Height, n = ground.SiteAt(Geo.Offset(at, 0, 25), octaves).Height - site.Height;
            slope = Math.Sqrt(e * e + n * n) / 25;
            // Where nobody could stand, let alone lie down.
            if (l.Kind is Kind.Bands or Kind.Small or Kind.Water or Kind.Beaches && slope > (l.Kind == Kind.Beaches ? 0.32 : 0.85)) return null;
        }
        WoodNoise? woods = l.Kind == Kind.Bands || l.Kind == Kind.Water && site.Height > 0.5 ? new WoodNoise(ground, at) : null;
        if (woods != null && Wooded(woods, at, site, slope) > 0.3)
            // Out into the open, if there is any near: that is where the grass is.
            for (int i = 0; i < 7; i++)
            {
                Vec3 clearing = Geo.Offset(at, H(8, i) * Math.Tau, 25 + 80 * H(9, i));
                GrowingSite there = ground.SiteAt(clearing, octaves);
                if (there.Height < 0.5 || Math.Abs(there.Height - site.Height) > 45 || Wooded(woods, clearing, there, slope) > 0.3) continue;
                (at, site) = (clearing, there);
                break;
            }
        var place = Habitat.Of(site, slope, at.Z < 0);
        double depth = l.Slab > 0 ? (slab + H(2)) * l.Slab : -1;
        if (depth >= 0 && depth > place.Depth - 1) return null;
        if (Ecology.Draw(place, l.Ways, luck, H(3), l.Often, depth) is not { } habit) return null;
        if (slope > 0.5 && habit.Way is Way.Band or Way.Small && !Climbs(habit.Kind)) return null;
        if (!sea && l.Kind is not (Kind.Air or Kind.Flights) && !Free(worked, at, habit, l.Kind)) return null;
        if (!OfThePlains(habit.Kind)) woods = null;
        if (woods != null && Wooded(woods, at, site, slope) > 0.3) return null;
        if (habit.Way == Way.Colony || habit.Way == Way.Fowl && !OfTheWoods(habit.Kind) && site.Height > 0)
        {
            woods = new WoodNoise(ground, at);
            if (Wooded(woods, at, site, slope) > 0.25) return null;
        }

        var g = new Group
        {
            Habit = habit, Seed = seed, Frame = new LocalFrame(at), At = at, Place = place, Posts = [new Post(0, 0, site.Height)],
            Count = habit.Least + (int)((habit.Most - habit.Least + 1) * Math.Pow(H(4), 1.4)), Deep = depth
        };
        Post PostAt(double x, double y) => new(x, y, ground.SiteAt(g.Frame.ToWorld(x, y), octaves).Height);
        // The ground is drawn with corners some way apart, so what stands at the foot of a wall would be drawn part of the way up it.
        bool Walled(Post p)
        {
            for (int k = 0; k < 4; k++)
            {
                if (Math.Abs(PostAt(p.X + (k - 1) % 2 * 3.5, p.Y + (k - 2) % 2 * 3.5).Height - p.Height) > 3.2) return true;
                // Herds and packs, that wander about, keep further off.
                if (habit.Way == Way.Band && !Climbs(habit.Kind) && Math.Abs(PostAt(p.X + (k - 1) % 2 * 9, p.Y + (k - 2) % 2 * 9).Height - p.Height) > 6.5) return true;
            }
            return false;
        }
        switch (habit.Way)
        {
            case Way.Band or Way.Small or Way.Fowl or Way.Colony or Way.Bottom:
            {
                g.Afloat = habit.Way == Way.Fowl && site.Height < -0.25 && Fauna.Can(habit.Kind, Motion.Swim);
                g.Apart = habit.Length * (habit.Way == Way.Colony ? 0.75 : 1.25) + (habit.Way == Way.Band ? 1.2 : habit.Way == Way.Colony ? 0.1 : 0.35);
                // All of them have to find room to stand, and not on the wall of a cliff.
                double steep = Climbs(habit.Kind) ? 0.9 : habit.Way is Way.Colony or Way.Bottom ? 0.6 : 0.45, wide = g.Apart * (0.84 * Math.Sqrt(g.Count) + 0.4);
                float[] Room(Post p)
                {
                    var room = new float[8];
                    for (int k = 0; k < room.Length; k++)
                    {
                        double a = k * Math.Tau / room.Length, last = p.Height, step = wide / 3;
                        for (int s = 1; s <= 3; s++)
                        {
                            Post q = PostAt(p.X + Math.Sin(a) * step * s, p.Y + Math.Cos(a) * step * s);
                            if (habit.Way == Way.Bottom ? q.Height > -1 : g.Afloat ? q.Height > -0.25 : q.Height < 0.4) break;
                            if (!g.Afloat && Math.Abs(q.Height - last) > 0.2 + step * steep) { if (!Climbs(habit.Kind)) room[k] = Math.Max(0, room[k] - 1.5f); break; }
                            (last, room[k]) = (q.Height, (float)(step * s));
                        }
                    }
                    return room;
                }
                // How many can stand there without treading on one another.
                double Holds(float[] room) => 0.5 + room.Sum(r => r * r) * Math.PI / 8 / (0.84 * 0.84 * Math.PI * g.Apart * g.Apart) * 1.35;
                bool ashore = !g.Afloat && habit.Way != Way.Bottom && !Climbs(habit.Kind);
                if (ashore && Walled(g.Posts[0])) return null;
                float[] here = Room(g.Posts[0]);
                if (Holds(here) < habit.Least * 0.7) return null;
                g.Count = Math.Max(1, Math.Min(g.Count, (int)Math.Ceiling(Holds(here) * 1.3)));
                g.Posts[0] = g.Posts[0] with { Room = here };
                // On their feet they go no further in one go than they can in a minute.
                double far = habit.Way switch { Way.Band => Math.Min(110, habit.Pace * 55), Way.Colony => 6, Way.Bottom => 3.5, _ => Math.Min(28, habit.Pace * 35) };
                var posts = new List<Post> { g.Posts[0] };
                for (int i = 0; i < 10 && posts.Count < 7; i++)
                {
                    double a = H(10, i) * Math.Tau, r = far * (0.35 + 0.65 * H(11, i));
                    Post p = PostAt(Math.Sin(a) * r, Math.Cos(a) * r);
                    bool wet = p.Height < (g.Afloat ? -0.25 : 0.4);
                    if (habit.Way != Way.Bottom && wet != g.Afloat || habit.Way == Way.Bottom && p.Height > -1) continue;
                    if (Math.Abs(p.Height - site.Height) > r * steep * 0.85) continue;
                    // Nor over the edge of anything on the way there, wherever they come from.
                    bool sheer = false;
                    if (!g.Afloat)
                        foreach (Post o in posts)
                            for (int k = 1; k < 4 && !sheer; k++)
                            {
                                double long_ = Math.Sqrt((p.X - o.X) * (p.X - o.X) + (p.Y - o.Y) * (p.Y - o.Y));
                                Post q = PostAt(o.X + (p.X - o.X) * k / 4, o.Y + (p.Y - o.Y) * k / 4);
                                sheer = Math.Abs(q.Height - o.Height - (p.Height - o.Height) * k / 4) > 0.4 + long_ * 0.25 * steep;
                            }
                    if (sheer || ashore && Walled(p)) continue;
                    float[] room = Room(p);
                    if (Holds(room) < g.Count * 0.6) continue;
                    p = p with { Room = room };
                    if (habit.Way != Way.Bottom && !Free(worked, g.Frame.ToWorld(p.X, p.Y), habit, l.Kind)) continue;
                    if (woods != null && Wooded(woods, g.Frame.ToWorld(p.X, p.Y), site, slope) > 0.4) continue;
                    posts.Add(p);
                }
                g.Posts = posts.ToArray();
                g.Roams = far;
                break;
            }
            case Way.Soarer or Way.Flight:
            {
                g.Roams = habit.Way == Way.Flight && habit.From >= 80 ? 2400 : habit.From < 12 && habit.Length < 0.3 ? 22 + 20 * H(5) : 26 + 34 * H(5) + habit.Length * 26;
                g.Deep = habit.From + (habit.To - habit.From) * H(6);
                g.Apart = habit.Length * 1.6;
                double a = H(7) * Math.Tau;
                // The ground under the way they go, so that they clear it.
                double most = Math.Min(g.Roams, 1600);
                g.Posts = [.. Enumerable.Range(-2, 5).Select(i => PostAt(Math.Sin(a) * most * i / 2, Math.Cos(a) * most * i / 2)), PostAt(Math.Cos(a) * most, -Math.Sin(a) * most), PostAt(-Math.Cos(a) * most, Math.Sin(a) * most)];
                break;
            }
            case Way.Shoal or Way.Roamer or Way.Drifter or Way.Whale:
            {
                g.Apart = habit.Length * (habit.Way == Way.Shoal ? 1.15 : 1.5) + (habit.Way is Way.Drifter ? 1.1 : 0.04);
                g.Roams = habit.Way switch
                {
                    Way.Shoal => 9 + 14 * H(5) + 6 * habit.Length, Way.Roamer => 22 + 30 * H(5) + 3 * habit.Length,
                    Way.Whale => 90 + 160 * H(5) + 6 * habit.Length, _ => 3
                };
                if (habit.Way == Way.Whale) g.Deep = habit.From + (habit.To - habit.From) * H(6);
                // Over the shallowest of the ground they pass, or they would swim through the rest of it.
                double shallowest = site.Height, r = g.Roams * 1.15;
                for (int i = 0; i < 6; i++) shallowest = Math.Max(shallowest, PostAt(Math.Sin(i * Math.Tau / 6) * r, Math.Cos(i * Math.Tau / 6) * r).Height);
                double body = Math.Max(0.35 * habit.Length, 0.3), room = -shallowest - 0.8 - body;
                if (room < 0.8 + body * 0.6) return null;
                g.Posts = [new Post(0, 0, shallowest)];
                g.Deep = Math.Clamp(g.Deep, Math.Min(1.1 + body * 0.6, room), room);
                break;
            }
            case Way.Reef:
                g.Apart = 0.25 + habit.Length * 0.9;
                g.Roams = Math.Min(4.5, 0.5 + habit.Length * 4.5);
                break;
        }
        return g;
    }

    private static bool Climbs(Species kind) => kind is Species.Ibex or Species.Chamois or Species.SnowLeopard or Species.Iguana or Species.Raven or Species.Puffin or Species.Cormorant;

    /// <summary>Those that want to see who is coming, and never go in among trees.</summary>
    private static bool OfThePlains(Species kind) => kind is Species.WildHorse or Species.Saiga or Species.Wisent or Species.Zebra or Species.Wildebeest or Species.Gazelle
        or Species.Oryx or Species.Cheetah or Species.Ostrich or Species.Rhinoceros or Species.Dromedary or Species.BactrianCamel or Species.MuskOx or Species.Reindeer or Species.Warthog;

    /// <summary>Birds that are at home on the ground among trees.</summary>
    private static bool OfTheWoods(Species kind) => kind is Species.Grouse or Species.Peafowl or Species.Pigeon or Species.Sparrow or Species.Raven or Species.Iguana;

    /// <summary>How thick the trees stand, 0..1.</summary>
    private static double Wooded(WoodNoise woods, Vec3 at, GrowingSite s, double slope)
    {
        double share = Woodland.Share(s.Temperature, s.Moisture, slope, s.Coast, s.Rocky, s.Ash, s.Valley);
        return share < 0.004 ? 0 : Woodland.Cover(share, woods.Cover(at, 0, Woodland.Octaves));
    }

    /// <summary>Whether people have left a place to the animals.</summary>
    private static bool Free(WorkedLand? worked, Vec3 at, Habit habit, Kind kind)
    {
        if (worked is null) return true;
        double keep = kind == Kind.Bands ? 14 : kind == Kind.Flutter ? 0.4 : 3;
        WorkedLand.Spot s = worked.Near(at, 40).At(at, kind == Kind.Bands ? 25 : 2);
        if (s.Way < keep || s.Field is { Town: true }) return false;
        // Herds keep off the fields; whoever is small enough to be shooed away does not.
        if (s.Field is not null && kind == Kind.Bands && habit.Length > 0.9) return false;
        return s.Water > (kind == Kind.Flutter ? 0 : habit.Length * 0.6);
    }

    // ---------------------------------------------------------------- drawing

    /// <param name="kit">Between Begin and End.</param>
    /// <param name="seconds">Of the clock on the wall.</param>
    /// <param name="eye">Under the camera, and <paramref name="eyeLevel"/> metres of it above the sea.</param>
    /// <param name="dark">0 by day to 1 at night.</param>
    /// <param name="clear">Metres that can be seen through the water.</param>
    /// <param name="still">For a still picture: nobody takes fright.</param>
    public void Queue(KitRenderer kit, double seconds, Vec3 eye, double eyeLevel, double overGround, double dive, double dark, double clear, bool still)
    {
        _seen.Clear();
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double dt = Math.Max(1e-4, System.Diagnostics.Stopwatch.GetElapsedTime(_lastMoved, now).TotalSeconds);
        // Somebody who has just been taken here from the other side of the world did not come running.
        double haste = Geo.Meters(eye, _lastEye) / dt;
        if (dt < 0.5 && haste < 500) _speed += (haste - _speed) * Math.Min(1, dt * 6);
        else _speed = 0;
        (_lastMoved, _lastEye) = (now, eye);
        (_eye, _eyeLevel, _overGround, _dive, _dark, _seconds, _still) = (eye, eyeLevel, overGround, dive, dark, seconds, still);

        foreach (Layer l in _layers)
        {
            bool sea = l.Kind is Kind.Shoals or Kind.Reef or Kind.Bottom or Kind.Roamers;
            double range = sea ? Math.Min(l.Range, dive > 0 ? clear : clear * 0.6) : dive > 0 ? clear : l.Range;
            foreach (Group g in Volatile.Read(ref l.Shown))
            {
                // By night most are asleep somewhere out of sight; a few are only then about.
                if (g.Habit.ByNight ? dark < 0.35 + 0.4 * g.H(8) : dark > 0.35 + 0.4 * g.H(8) && l.Kind is Kind.Air or Kind.Flights or Kind.Flutter) continue;
                double away = Geo.Meters(g.At, eye);
                // How far from the middle any of them can get, by the way they go about.
                double reach = g.Habit.Way switch { Way.Soarer => 2.6, Way.Flight or Way.Shoal or Way.Roamer or Way.Whale => 1.6, _ => 1 };
                if (away > range + reach * g.Roams) continue;
                double size = reach * g.Roams + g.Apart * Math.Sqrt(g.Count) + g.Habit.Length + Math.Abs(g.ToX) + Math.Abs(g.ToY);
                double level = l.Kind switch
                {
                    Kind.Air or Kind.Flights => Highest(g) + g.Deep, Kind.Shoals or Kind.Roamers or Kind.Whales => -g.Deep, _ => Math.Max(g.Floor, g.Afloat ? 0 : -1e9)
                };
                if (g.Roams < 2000 && kit.Sees(g.At, level, size + 30) < 0) continue;
                switch (g.Habit.Way)
                {
                    case Way.Soarer: Soar(kit, g); break;
                    case Way.Flight when g.Habit.From >= 80: Cross(kit, g); break;
                    case Way.Flight or Way.Shoal or Way.Roamer: Swarm(kit, g, range); break;
                    case Way.Whale: Blow(kit, g); break;
                    case Way.Drifter: Drift(kit, g, range); break;
                    case Way.Reef: Hover(kit, g, range); break;
                    case Way.Flutter: Flit(kit, g); break;
                    default: Roam(kit, g, sea ? range : double.MaxValue); break;
                }
            }
        }
    }

    /// <summary>Which of the four of its kind somebody is: the first a male, a young one here and there.</summary>
    private static int IndividualOf(Group g, int i)
        => i == 0 && g.H(20) < 0.7 ? 1 : g.Count > 2 && i > 1 && g.H(21, i) < 0.17 ? 3 : g.Count <= 2 && i == 0 ? (int)(g.H(22) * 3) : g.H(23, i) < 0.12 ? 1 : (int)(g.H(24, i) * 2) * 2;

    /// <summary>What it does instead of something it never does.</summary>
    private static Motion Fit(Species kind, Motion wanted)
    {
        if (Fauna.Can(kind, wanted)) return wanted;
        ReadOnlySpan<Motion> instead = wanted switch
        {
            Motion.Feed or Motion.Lie => [Motion.Stand, Motion.Lie, Motion.Swim, Motion.Fly],
            Motion.Stand => [Motion.Lie, Motion.Swim, Motion.Fly],
            Motion.Walk or Motion.Run => [Motion.Run, Motion.Walk, Motion.Swim, Motion.Fly, Motion.Stand, Motion.Lie],
            Motion.Fly or Motion.Glide => [Motion.Glide, Motion.Fly, Motion.Run, Motion.Walk, Motion.Stand],
            _ => [Motion.Swim, Motion.Walk, Motion.Lie, Motion.Stand]
        };
        foreach (Motion m in instead) if (Fauna.Can(kind, m)) return m;
        return wanted;
    }

    private KitModel Model(KitRenderer kit, Habit habit, int individual, Motion from, Motion to)
    {
        int key = (((int)habit.Kind * 8 + individual) * 16 + (int)from) * 16 + (int)to;
        if (_models.TryGetValue(key, out KitModel? model)) return model;
        Species kind = habit.Kind;
        double size = habit.Length * (individual == 3 ? 0.65 : 1);
        return _models[key] = kit.Living((kind, individual, from, to), lod => from == to ? Fauna.Cycle(kind, individual, lod, from) : Between(kind, individual, lod, from, to), (float)(size * 0.5));
    }

    /// <summary>The eight steps on the way from the start of one motion to the start of another.</summary>
    private static KitMesh[] Between(Species kind, int individual, int lod, Motion from, Motion to)
    {
        KitMesh a = Fauna.Pose(kind, individual, lod, from, 0), b = Fauna.Pose(kind, individual, lod, to, 0);
        var steps = new KitMesh[Creatures.PosesPerCycle];
        bool alike = a.Vertices.Count == b.Vertices.Count && a.Indices.Count == b.Indices.Count;
        for (int i = 0; i < steps.Length; i++)
        {
            float t = i / (steps.Length - 1f);
            t = t * t * (3 - 2 * t);
            if (!alike) { steps[i] = a; continue; }
            var m = new KitMesh { Name = a.Name };
            for (int v = 0; v < a.Vertices.Count; v++)
            {
                KitVertex p = a.Vertices[v], q = b.Vertices[v];
                m.Vertices.Add(p with { Position = System.Numerics.Vector3.Lerp(p.Position, q.Position, t), Normal = System.Numerics.Vector3.Lerp(p.Normal, q.Normal, t) });
            }
            m.Indices.AddRange(a.Indices);
            steps[i] = m;
        }
        return steps;
    }

    /// <summary>Puts one of them in the picture.</summary>
    /// <param name="x">Metres east and north of the middle of the group.</param>
    /// <param name="heading">Radians clockwise from north; <paramref name="pitch"/> up, <paramref name="roll"/> over to the right.</param>
    /// <param name="cycles">How often it has been through the motion.</param>
    private void Put(KitRenderer kit, Group g, int i, Motion motion, Motion to, double cycles, double x, double y, double level, double heading, double pitch, double roll,
                     float ground, double lift, double range = double.MaxValue)
    {
        int who = IndividualOf(g, i);
        Vec3 at = g.Frame.ToWorld(x, y), flat = g.Frame.Y * Math.Cos(heading) + g.Frame.X * Math.Sin(heading), forward = flat, up = at;
        if (pitch != 0)
        {
            forward = flat * Math.Cos(pitch) + at * Math.Sin(pitch);
            up = at * Math.Cos(pitch) - flat * Math.Sin(pitch);
        }
        if (roll != 0)
        {
            Vec3 right = forward.Cross(up);
            up = up * Math.Cos(roll) + right * Math.Sin(roll);
        }
        double size = 0.92 + 0.16 * g.H(30, i);
        int light = 236 + (int)(19 * g.H(31, i));
        var place = new KitPlace
        {
            At = at, Level = level, Forward = forward, Up = up, Scale = (float)size, StretchX = 1, Tint = (uint)(light | light << 8 | light << 16), Seed = (float)g.H(32, i),
            Ground = ground, Lift = (float)lift, Pose = motion == to ? (float)((cycles - Math.Floor(cycles)) * 8) : (float)(Math.Clamp(cycles, 0, 0.999) * 7)
        };
        kit.Add(Model(kit, g.Habit, who, motion, to), place, range);
        double length = g.Habit.Length * size * (who == 3 ? 0.65 : 1);
        if (Geo.Meters(at, _eye) < 900) _seen.Add(new Met(g.Habit, who, motion, at, level + (ground == KitPlace.Afoot ? lift : 0), length, length * 0.6, g.Count, ground is KitPlace.Afoot or KitPlace.Stepping ? lift : double.NaN));
    }

    /// <summary>How long a motion takes to come round again, seconds, at a speed.</summary>
    private static double Beat(Habit habit, Motion motion, double speed)
    {
        double stride = Fauna.Stride(habit.Kind, motion), small = Math.Sqrt(Math.Clamp(habit.Length, 0.04, 20));
        return motion switch
        {
            Motion.Stand => 3.2 + 1.2 * small, Motion.Lie => 4.2 + small, Motion.Feed => 1.4 + 1.6 * small, Motion.Glide => 3 + small,
            _ when stride > 0 && speed > 0 => Math.Max(stride / speed, 0.1),
            Motion.Fly => Math.Max(0.12, 0.55 * small), Motion.Swim => Math.Max(0.35, 1.1 * small), _ => 0.8 * small + 0.2
        };
    }

    // ---------------------------------------------------------------- finding out who that is

    /// <summary>Whoever a line of sight runs into first, and how far off they are.</summary>
    internal (Met Who, double Distance)? Pick(in SightLine line)
    {
        (Met, double)? found = null;
        double nearest = double.MaxValue;
        foreach (Met m in _seen)
        {
            // A little generous with the small ones, or nobody would ever hit them.
            double away = Geo.Meters(m.At, _eye), slack = away * 0.008;
            bool stands = m.Motion is not (Motion.Swim or Motion.Fly or Motion.Glide);
            double wide = Math.Max(m.Wide * 0.55, slack);
            // Asking after the ground costs something, so only for those in the right direction.
            if (double.IsNaN(line.Meets(m.At, m.Level - 100, wide, 200))) continue;
            if (line.Meets(m.At, LevelOf(m) - (stands ? 0 : m.High / 2) - slack, wide, m.High + 2 * slack) is var d && d < nearest) (found, nearest) = ((m, d), d);
        }
        return found;
    }

    /// <summary>How high somebody is drawn. The ground that is drawn is not quite the one that can be asked after, but by the camera the difference is known.</summary>
    private double LevelOf(in Met m)
    {
        if (double.IsNaN(m.Lift) || _ground is null) return m.Level;
        double off = _dive > 0 ? 0 : _eyeLevel - _overGround - Math.Max(0, _ground.SiteAt(_eye, Fine).Height);
        return _ground.SiteAt(m.At, Fine).Height + off + m.Lift;
    }

    /// <summary>
    /// Which way to look, in degrees, from where the last picture was taken, to have the nearest of a kind in the middle of the next,
    /// with those that keep it company. Null if there is none to be seen.
    /// </summary>
    public (double Heading, double Pitch)? Towards(Habit wanted, Vec3 from)
    {
        if (Geo.Meters(from, _eye) > 3) return null;
        Vec3 east = new Vec3(-from.Y, from.X, 0).Normalized(), north = from.Cross(east), sum = default;
        Met? first = null;
        double nearest = wanted.Way is Way.Flight or Way.Whale ? 900 : 160;
        foreach (Met m in _seen)
            if (m.Habit == wanted && Geo.Meters(m.At, from) is var d && d < nearest) (first, nearest) = (m, d);
        if (first is not { } near) return null;
        // Not the middle of a whole herd, which may be a gap, but of those around the nearest.
        double around = 1.2 * wanted.Length + 0.35 * nearest;
        int asked = 0;
        foreach (Met m in _seen)
        {
            if (m.Habit != wanted || Geo.Meters(m.At, near.At) > around || ++asked > 12) continue;
            double stands = m.Motion is Motion.Swim or Motion.Fly or Motion.Glide ? 0 : 0.4;
            Vec3 way = m.At * (Geo.Radius + LevelOf(m) + stands * m.High) - from * (Geo.Radius + _eyeLevel);
            sum += way.Normalized();
        }
        if (sum.LengthSquared < 1e-9) return null;
        sum = sum.Normalized();
        double heading = Math.Atan2(sum.Dot(east), sum.Dot(north)) * 180 / Math.PI, pitch = Math.Asin(Math.Clamp(sum.Dot(from), -1, 1)) * 180 / Math.PI;
        return (heading, Math.Clamp(pitch, -80, 60));
    }
}
