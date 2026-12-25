using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>
/// The children of the place, from five to thirteen. Those of a few houses run together, and have a piece of the
/// street that is theirs. Few go to school, for the mornings; some have beasts to mind or water to fetch, and at
/// eleven or so many are put to a trade. All of them are home before dark.
/// </summary>
public sealed partial class TownLife
{
    private const int FirstOut = 5, Grown = 14;

    private sealed class Gang
    {
        public readonly List<int> Members = new();
        /// <summary>Room that no other gang has, the best of it first.</summary>
        public readonly List<Ground> Grounds = new();
        /// <summary>A doorstep, for quiet games.</summary>
        public Ground? Step;
    }

    private sealed class School
    {
        public required Ground Ground;
        public required int Teacher;
        /// <summary>The petty school of some goodwife, for the small ones, girls and boys.</summary>
        public required bool Petty;
        public bool Afternoons;
        public string Where = "";
        public readonly List<int> Pupils = new();
        public Game? Forms;
    }

    private sealed record Round(Game[] Games, Dictionary<int, (Game Game, int Seat)> Places);

    private readonly List<Gang> _gangs = new();
    private readonly List<School> _schools = new();
    private readonly ConcurrentDictionary<(int Gang, int Day, int Round), Round> _rounds = new();
    private readonly ConcurrentDictionary<(int School, int Day, int Half), Game> _lessons = new();
    private readonly ConcurrentDictionary<(int Child, int Day, int Half), Game> _minding = new();
    /// <summary>Where an apprentice stands, out of the way of everybody else who works there.</summary>
    private readonly Dictionary<int, Spot> _elbows = new();
    private Clearance? _clear;
    private readonly ConcurrentDictionary<(Spot, int), Spot> _beside = new();
    private readonly Dictionary<int, (Ground Ground, string Name)> _pasture = new();

    // ---------------------------------------------------------------- room to play in

    /// <summary>Metres to the nearest thing that is built, up to four.</summary>
    private sealed class Clearance
    {
        private const double Cell = 12, Most = 4;
        private readonly Dictionary<(int, int), List<(double X, double Y, double Sin, double Cos, double W, double D)>> _at = new();

        public Clearance(IReadOnlyList<Placement> buildings, LocalFrame frame)
        {
            foreach (Placement p in buildings)
            {
                var (w, d) = Footprint.Of(p.What, p.Length);
                if (w <= 0 || p.What == Structure.Rubble) continue;
                var (x, y) = frame.ToLocal(p.At);
                double s = Math.Sin(p.Heading), c = Math.Cos(p.Heading), rx = (Math.Abs(c) * w + Math.Abs(s) * d) / 2 + Most, ry = (Math.Abs(s) * w + Math.Abs(c) * d) / 2 + Most;
                for (int i = (int)Math.Floor((x - rx) / Cell); i <= (int)Math.Floor((x + rx) / Cell); i++)
                    for (int j = (int)Math.Floor((y - ry) / Cell); j <= (int)Math.Floor((y + ry) / Cell); j++)
                    {
                        if (!_at.TryGetValue((i, j), out var here)) _at[(i, j)] = here = new();
                        here.Add((x, y, s, c, w / 2, d / 2));
                    }
            }
        }

        public double At(double x, double y)
        {
            double least = Most;
            if (_at.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell)), out var here))
                foreach (var b in here)
                {
                    double dx = x - b.X, dy = y - b.Y, across = Math.Max(0, Math.Abs(dx * b.Cos - dy * b.Sin) - b.W), along = Math.Max(0, Math.Abs(dx * b.Sin + dy * b.Cos) - b.D);
                    least = Math.Min(least, Math.Sqrt(across * across + along * along));
                }
            return least;
        }
    }

    /// <summary>The longest free strip about a point that runs one way, or nothing if there is no room there.</summary>
    /// <param name="wide">Half of the width that is wanted. It gets less where there is less, down to <paramref name="least"/>.</param>
    private static Ground? Strip(Clearance clear, double x, double y, double heading, double wide, double least, double most, double shortest)
    {
        double w = Math.Min(wide, clear.At(x, y) - 0.25);
        if (w < least) return null;
        double s = Math.Sin(heading), c = Math.Cos(heading);
        double Far(double way, double width)
        {
            double d = 0;
            while (d < most && clear.At(x + s * way * (d + 0.6), y + c * way * (d + 0.6)) > width + 0.2) d += 0.6;
            return d;
        }
        double ahead = Far(1, w), behind = Far(-1, w);
        if (ahead + behind < 2 * shortest && w > least * 1.3)
        {
            w = least;
            (ahead, behind) = (Far(1, w), Far(-1, w));
        }
        if (ahead + behind < 2 * shortest) return null;
        double mid = (ahead - behind) / 2;
        return new Ground(x + s * mid, y + c * mid, heading, (ahead + behind) / 2, w);
    }

    // ---------------------------------------------------------------- who belongs where

    private void Gather()
    {
        Clearance clear = _clear!;
        // What has been given away already, so that no two games run through one another.
        var taken = new Dictionary<(int, int), List<Ground>>();
        bool Free(Ground g)
        {
            double r = g.Long + 1;
            for (int i = (int)Math.Floor((g.X - r - 8) / 16); i <= (int)Math.Floor((g.X + r + 8) / 16); i++)
                for (int j = (int)Math.Floor((g.Y - r - 8) / 16); j <= (int)Math.Floor((g.Y + r + 8) / 16); j++)
                    if (taken.TryGetValue((i, j), out var here))
                        foreach (Ground o in here)
                            if ((o.X - g.X) * (o.X - g.X) + (o.Y - g.Y) * (o.Y - g.Y) < (o.Long + 1 + r) * (o.Long + 1 + r)) return false;
            return true;
        }
        void Take(Ground g)
        {
            var key = ((int)Math.Floor(g.X / 16), (int)Math.Floor(g.Y / 16));
            if (!taken.TryGetValue(key, out var here)) taken[key] = here = new();
            here.Add(g);
        }

        FoundSchools(clear, Free, Take);
        Apprentice();
        SendOut();

        // ---- the rest run in gangs, house by house as they were counted
        Gang? gang = null;
        Spot? first = null;
        foreach (Household h in _homes)
            foreach (int i in h.Members)
            {
                Citizen c = _people[i];
                if (c.Age is < FirstOut or >= Grown || c.Living != Living.Play) continue;
                if (gang == null || gang.Members.Count >= 7 || Between(first!, h.Door) > 85)
                {
                    // Two make no gang: they go along with those next door.
                    if (gang is { Members.Count: < 3 } && _gangs.Count > 1 && Between(first!, _people[_gangs[^2].Members[0]].House) < 130)
                    {
                        _gangs.RemoveAt(_gangs.Count - 1);
                        foreach (int k in gang.Members) { _people[k].Gang = _gangs.Count - 1; _gangs[^1].Members.Add(k); }
                    }
                    gang = new Gang();
                    _gangs.Add(gang);
                    first = h.Door;
                    var (_, depth) = Footprint.Of(_buildings[h.Building].What);
                    if (_buildings[h.Building].What.IsHouse())
                    {
                        Spot step = By(h.Building, -1.9, depth / 2 + 1.0, 0, "home");
                        gang.Step = new Ground(step.X, step.Y, step.Heading, 0.8, 1);
                    }
                }
                c.Gang = _gangs.Count - 1;
                gang.Members.Add(i);
            }

        // ---- and each looks for its ground, some way from its doors
        var found = new Ground[_gangs.Count][];
        Parallel.For(0, _gangs.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
        {
            Spot at = _people[_gangs[g].Members[0]].House;
            var good = new List<(Ground Ground, double Worth)>();
            for (int k = 0; k < 14; k++)
            {
                double a = H(g, 170, k) * 2 * Math.PI, r = 8 + 72 * H(g, 171, k);
                int node = _ways.Nearest(at.X + Math.Sin(a) * r, at.Y + Math.Cos(a) * r, 24).Node;
                if (node < 0) continue;
                var (x, y) = _ways.Local(node);
                if (Strip(clear, x, y, _ways.Heading(node), Math.Min(_ways.HalfWidth(node) + 0.4, 3), 0.95, 7, 2.6) is { } ground)
                    good.Add((ground, Math.Min(ground.Long, 6) * Math.Min(ground.Wide, 2.4) - 0.05 * Math.Sqrt((x - at.X) * (x - at.X) + (y - at.Y) * (y - at.Y))));
            }
            // Not where one gets to only by a long way round.
            found[g] = [.. good.OrderByDescending(q => q.Worth).Select(q => q.Ground).Take(6).Where(q => _ways.Path(at.Node, Node(q.X, q.Y)) is { } way && Along(way) < 25 + 1.35 * Math.Sqrt((q.X - at.X) * (q.X - at.X) + (q.Y - at.Y) * (q.Y - at.Y)))];
        });
        for (int pass = 0; pass < 2; pass++)
            for (int g = 0; g < _gangs.Count; g++)
                foreach (Ground ground in found[g])
                    if (_gangs[g].Grounds.Count <= pass && Free(ground))
                    {
                        Take(ground);
                        _gangs[g].Grounds.Add(ground);
                    }
    }

    private double Along(List<int> way)
    {
        double sum = 0;
        for (int k = 1; k < way.Count; k++)
        {
            var (ax, ay) = _ways.Local(way[k - 1]);
            var (bx, by) = _ways.Local(way[k]);
            sum += Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        }
        return sum;
    }

    /// <summary>A priest or a goodwife with a class before them, by the church in good air, and whoever's parents can spare them.</summary>
    private void FoundSchools(Clearance clear, Func<Ground, bool> free, Action<Ground> take)
    {
        if (Place.Kind == PlaceKind.Farm) return;
        for (int b = 0; b < _buildings.Count; b++)
        {
            if (_buildings[b].What is not (Structure.Church or Structure.Chapel or Structure.Cathedral)) continue;
            Citizen? priest = _people.Where(c => c.Home >= 0 && _homes[c.Home].Building == b && c is { Role: Role.Priest, Living: Living.Altar }).Skip(_buildings[b].What == Structure.Cathedral ? 2 : 0).FirstOrDefault();
            if (priest == null) continue;
            var (width, depth) = Footprint.Of(_buildings[b].What);
            var tries = new List<(Spot At, double Turn)>();
            int one = H(b, 172) < 0.5 ? 1 : -1;
            foreach (int s in (int[])[one, -one])
            {
                tries.Add((By(b, s * (width / 2 + 1.2), depth / 2 + 3.4, 0, ""), Math.PI / 2));
                tries.Add((By(b, s * (width / 2 + 3.0), depth / 2 - 4.5, 0, ""), 0));
                tries.Add((By(b, s * (width / 2 + 3.0), 0, 0, ""), 0));
            }
            Found(tries.Select(q => (q.At.X, q.At.Y, q.At.Heading + q.Turn)), priest, false, Called(_buildings[b].What));
        }
        // Where there are townsfolk with pennies to spare, some widow teaches the little ones their letters and their stitches.
        if (Place.Population >= 1500)
            foreach (Citizen c in _people)
                if (c is { Role: Role.Elder, Woman: true, Home: >= 0 } && H(c.Index, 173) < 0.035 && _buildings[_homes[c.Home].Building].What.IsHouse())
                    Found([], c, true, "the step of Goodwife " + PersonNames.Given(Place.Culture, true, _key ^ c.Index));

        void Found(IEnumerable<(double X, double Y, double Heading)> tries, Citizen teacher, bool petty, string where)
        {
            Ground? ground = null;
            double wide = petty ? 1.1 : 1.45;
            foreach (var (x, y, heading) in tries)
                if (Strip(clear, x, y, heading, wide, 0.95, 3.4, 2.5) is { } g && free(g)) { ground = g; break; }
            if (ground == null)
                for (int k = 0; k < 8 && ground == null; k++)
                {
                    double a = 2 * Math.PI * H(teacher.Index, 174, k), r = 5 + 5 * k;
                    int node = _ways.Nearest(teacher.House.X + Math.Sin(a) * r, teacher.House.Y + Math.Cos(a) * r, 24).Node;
                    if (node < 0) continue;
                    var (x, y) = _ways.Local(node);
                    if (Strip(clear, x, y, _ways.Heading(node), wide, 0.95, 3.4, 2.5) is { } g && free(g)) ground = g;
                }
            if (ground is not { } here) return;
            take(here);
            teacher.School = _schools.Count;
            _schools.Add(new School { Ground = here, Teacher = teacher.Index, Petty = petty, Where = where, Afternoons = !petty && Place.Population >= 2500 });
        }

        if (_schools.Count == 0) return;
        double learned = 0.16 + 0.40 * Geo.Smooth(600, 20_000, Place.Population);
        foreach (Citizen c in _people)
        {
            if (c.Age is < FirstOut or >= Grown || c.Living != Living.Play || c.Home < 0) continue;
            bool small = c.Age < 8;
            double chance = small ? learned * 0.5 : c.Woman ? 0 : learned * (_buildings[_homes[c.Home].Building].What.IsRich() ? 2 : 1);
            if (H(c.Index, 175) >= chance) continue;
            int best = -1;
            double near = 150;
            for (int s = 0; s < _schools.Count; s++)
            {
                School school = _schools[s];
                if (school.Petty != small && !(small && !c.Woman && _schools.All(q => !q.Petty)) || school.Pupils.Count >= (school.Petty ? 6 : 12)) continue;
                double d = Math.Sqrt((school.Ground.X - c.House.X) * (school.Ground.X - c.House.X) + (school.Ground.Y - c.House.Y) * (school.Ground.Y - c.House.Y));
                if (d < near) (near, best) = (d, s);
            }
            if (best < 0) continue;
            c.School = best;
            _schools[best].Pupils.Add(c.Index);
            c.Trade = _schools[best].Petty ? "learns letters from a goodwife" : "scholar at " + _schools[best].Where;
        }
        // Whoever has nobody to teach goes about their own business.
        for (int s = 0; s < _schools.Count; s++)
        {
            School school = _schools[s];
            if (school.Pupils.Count == 0) { _people[school.Teacher].School = -1; continue; }
            // The small ones in front.
            school.Pupils.Sort((a, q) => (_people[a].Age, a).CompareTo((_people[q].Age, q)));
            school.Forms = LessonOf(s, 0, 0, everybody: true);
        }
    }

    /// <summary>At eleven or so, to whoever has their bench, their anvil or their stall where one can see it.</summary>
    private void Apprentice()
    {
        var masters = new Pool();
        foreach (Citizen m in _people)
            if (m.Living is Living.Forge or Living.Stall || m.Living == Living.Bench && AtTheDoor(m) && (Crafts.Contains(m.Trade) || Chores.Contains(m.Trade))) masters.Add(m, m.Work);
        var busy = _people.Where(m => m.Living is Living.Forge or Living.Stall or Living.Bench).Select(m => m.Work).Concat(_stalls.SelectMany(s => s.Buyers)).ToLookup(s => ((int)Math.Floor(s.X / 3), (int)Math.Floor(s.Y / 3)));
        foreach (Citizen c in _people)
        {
            if (c.Age is < 11 or >= Grown || c.Living != Living.Play || c.School >= 0 || H(c.Index, 176) > (c.Woman ? 0.3 : 0.55)) continue;
            if (masters.Take(c.House.X, c.House.Y) is not { } m) break;
            if (Between(m.Work, c.House) > 260) continue;
            c.Master = m.Index;
            // At the master's elbow, wherever there is most room for them.
            double most = -1;
            for (int k = 0; k < 10; k++)
            {
                double a = m.Work.Heading + 0.9 + k * 0.5, r = k % 2 == 0 ? 0.95 : 1.15, x = m.Work.X + Math.Sin(a) * r, y = m.Work.Y + Math.Cos(a) * r;
                double room = 2 * Math.Min(0.5, _clear!.At(x, y));
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                        foreach (Spot o in busy[((int)Math.Floor(x / 3) + i, (int)Math.Floor(y / 3) + j)]) room = Math.Min(room, Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y)));
                foreach (Spot o in _elbows.Values)
                    if (o.Building == m.Work.Building && Math.Abs(o.X - x) < 2) room = Math.Min(room, Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y)));
                if (room <= most) continue;
                most = room;
                _elbows[c.Index] = new Spot { X = x, Y = y, Heading = Math.Atan2(m.Work.X + 0.9 * Math.Sin(m.Work.Heading) - x, m.Work.Y + 0.9 * Math.Cos(m.Work.Heading) - y), Node = m.Work.Node, Building = m.Work.Building, Name = m.Living switch { Living.Forge => "the smithy", Living.Stall => "the market", _ => "the workshop" } };
            }
            c.Living = Living.Apprentice;
            c.Trade = m.Living switch
            {
                Living.Forge => "blows the bellows at the smithy", Living.Stall => "helps at a stall, where the master " + m.Trade,
                _ => $"{(m.Woman ? "learns from" : "apprentice to")} {("aeiou".Contains(m.Trade[0]) ? "an" : "a")} {m.Trade}"
            };
        }
    }

    /// <summary>Beasts and crops to be minded, and a few whom nobody minds.</summary>
    private void SendOut()
    {
        var given = new HashSet<int>();
        bool Fits(int f) => _fields[f].At.Min(q => (q.X - _fields[f].X) * (q.X - _fields[f].X) + (q.Y - _fields[f].Y) * (q.Y - _fields[f].Y)) > 1.5 * 1.5;
        if (_fields.Count > 0)
            foreach (Citizen c in _people)
            {
                if (c.Age is < 7 or >= Grown || c.Living != Living.Play || c.School >= 0) continue;
                int best = -1;
                double near = 400 * 400;
                for (int f = 0; f < _fields.Count; f++)
                {
                    double d = (_fields[f].X - c.House.X) * (_fields[f].X - c.House.X) + (_fields[f].Y - c.House.Y) * (_fields[f].Y - c.House.Y);
                    if (d < near && !given.Contains(f) && Fits(f)) (near, best) = (d, f);
                }
                if (best < 0) continue;
                given.Add(best);
                _pasture[c.Index] = (new Ground(_fields[best].X, _fields[best].Y, _fields[best].At[0].Heading, 5.5, 3), _fields[best].At[0].Name);
            }

        if (Place.Kind == PlaceKind.Farm || Place.Population < 600 || _begging.Count == 0) return;
        for (int k = 0, want = 1 + _people.Count / 700; k < want; k++)
        {
            Citizen c = _people[(int)(H(k, 177) * _people.Count)];
            if (c.Age is < 9 or >= Grown || c.Living != Living.Play || c.School >= 0 || _pasture.ContainsKey(c.Index)) continue;
            c.Living = Living.Urchin;
            c.Trade = H(c.Index, 178) < 0.6 || _stalls.Count == 0 ? "begs for bread" : "runs with cutpurses, so they say";
        }
    }

    /// <summary>Whether somebody who works at a bench has it out in the street.</summary>
    private bool AtTheDoor(Citizen c) => H(c.Index, 69) < 0.5 * Room;

    // ---------------------------------------------------------------- lessons

    private static bool Teaches(Weekday week, int half, School school) =>
        week != Weekday.Sunday && (half == 0 || school.Afternoons && week is not (Weekday.Wednesday or Weekday.Saturday));

    private const double LessonFrom = 7.9, LessonTo = 11, SecondFrom = 13.2, SecondTo = 15.7;

    /// <summary>A half of a day at school, or a third: what the choir sings after it.</summary>
    private Game LessonOf(int school, int day, int half, bool everybody = false)
    {
        Game Make((int School, int Day, int Half) key)
        {
            School s = _schools[key.School];
            bool choir = key.Half == 2;
            var who = new List<int> { s.Teacher };
            foreach (int i in s.Pupils)
                if (choir ? !_people[i].Woman && who.Count < 6 && H(i, 179) < 0.7 : everybody || H(i, 180, key.Day) > 0.07) who.Add(i);
            double from = key.Day * 24.0 + (choir ? 11.05 : key.Half == 0 ? LessonFrom : SecondFrom);
            return new Game(choir ? Play.Choir : Play.Lesson, s.Ground, [.. who], from, 0.7, _key ^ (800_000L + key.School * 7 + key.Half), choir ? "practising a psalm" : s.Petty ? "learning letters and stitches" : "learning letters", s.Where, Node);
        }
        if (everybody) return Make((school, day, half));
        if (_lessons.Count > 20_000) _lessons.Clear();
        return _lessons.GetOrAdd((school, day, half), Make);
    }

    private int Node(double x, double y) => _ways.Nearest(x, y, 260).Node;

    /// <summary>The teacher's side of it, or a pupil's.</summary>
    private bool AtSchool(Citizen c, int day, Itinerary p, int half)
    {
        School school = _schools[c.School];
        Weekday week = WorldTime.WeekdayOf(day);
        if (school.Pupils.Count == 0 || !Teaches(week, half == 2 ? 0 : half, school) || half == 2 && (school.Petty || week is Weekday.Saturday)) return false;
        Game g = LessonOf(c.School, day, half);
        int seat = Array.IndexOf(g.Who, c.Index);
        if (seat < 0 || half == 2 && g.Players < 4) return false;
        // First comes the master, and the last of them comes running.
        double from = g.From + (seat == 0 ? -0.05 : 0.12 * H(c.Index, 181, day)), to = p.T0 + (half switch { 0 => LessonTo, 1 => SecondTo, _ => 11.75 }) - (seat == 0 ? 0 : 0.03 * H(c.Index, 182, day));
        bool late = seat > 0 && half == 0 && H(c.Index, 183, day) < 0.3;
        return Join(p, g, seat, from, to, seat > 0 ? Small.Game(g.Kind) : half == 2 ? Small.TeachingToSing : Small.Teaching, 0.65, Doing.Learn, late ? Doing.Run : Doing.Walk, late ? 2.2 : 0);
    }

    /// <summary>In a game or a lesson until an hour, telling now of this and now of that; to look at, it is all one thing.</summary>
    private static bool Join(Itinerary p, Game g, int seat, double from, double to, Pack about, double each, Doing then, Doing going, double speed)
    {
        double there = Math.Max(from, p.Free + p.Walk(g.Seats[seat], speed));
        int n = Math.Max(1, (int)((to - there) / each + 0.5));
        for (int k = 0; k < n; k++)
            if (!p.Take(about, out Bit bit) || !p.Go(g.Seats[seat], k == 0 ? from : 0, there + (to - there) * (k + 1) / n, then, bit.What, going, speed: speed, game: g, seat: seat)) return k > 0;
        return true;
    }

    // ---------------------------------------------------------------- their days

    private enum Chore : byte { None, Water, Wood, Flock, Crows, Mother, Indoors }

    private Chore ChoreOf(Citizen c, int day, int half)
    {
        double roll = H(c.Index, 184, day * 2L + half);
        if (WorldTime.WeekdayOf(day) == Weekday.Sunday) return half == 0 || roll < 0.05 ? Chore.Indoors : Chore.None;
        if (c.Age < 7) return roll < 0.30 && MotherOf(c) != null ? Chore.Mother : roll < 0.36 ? Chore.Indoors : Chore.None;
        bool country = Place.Kind <= PlaceKind.Hamlet;
        // Whoever has far to go stays out there all day, so that is settled in the morning.
        if (_pasture.TryGetValue(c.Index, out var land) && (FarOut(c, land.Ground) ? H(c.Index, 184, day * 2L) : roll) < (country ? 0.6 : 0.5)) return land.Name is "the meadow" or "the orchard" ? Chore.Flock : H(c.Index, 185) < 0.5 ? Chore.Flock : Chore.Crows;
        if (_wells.Count > 0 && roll < 0.47 && roll > 0.40) return Chore.Water;
        if (roll > 0.92) return Chore.Wood;
        return roll > 0.88 ? Chore.Indoors : Chore.None;
    }

    private static bool FarOut(Citizen c, Ground g) => (g.X - c.House.X) * (g.X - c.House.X) + (g.Y - c.House.Y) * (g.Y - c.House.Y) > 110 * 110;

    private Citizen? MotherOf(Citizen c)
    {
        if (c.Home < 0) return null;
        List<int> home = _homes[c.Home].Members;
        return home.Count > 1 && _people[home[1]] is { Woman: true, Living: Living.House } m && m.Age > c.Age + 14 ? m : null;
    }

    private bool Busy(Citizen c, int day, int half)
    {
        if (c.School >= 0 && Teaches(WorldTime.WeekdayOf(day), half, _schools[c.School])) return true;
        return ChoreOf(c, day, half) != Chore.None;
    }

    private static readonly (double From, double To)[] Rounds5 = [(8.4, 9.7), (9.8, 11.1), (13.2, 14.5), (14.6, 15.8), (15.9, 17.0)];

    private void Childhood(Citizen c, int day, double pace, Itinerary p, double t0)
    {
        bool mass = p.Sunday && c.Church != null && H(c.Home, 186, day) < 0.85;
        // Those with a long way to the fields have theirs as they go.
        Chore first = ChoreOf(c, day, 0);
        bool early = first is Chore.Flock or Chore.Crows && FarOut(c, _pasture[c.Index].Ground);
        p.Free = t0 + 5.9 + 0.7 * p.R(63);
        if (mass)
        {
            double at = t0 + 8.8 + 0.2 * H(c.Home, 187, day);
            p.Free = Math.Max(t0 + Dawn + 0.1, Math.Min(p.Free, at - p.Walk(c.Church!) - 0.6));
            GetUp(at - p.Walk(c.Church!));
            if (p.Go(c.Church!, at, at + 0.8, Doing.Kneel, "at mass with the family")) p.Fill(Hours.Mass, c.Church!, t0 + 11.05 + 0.15 * H(c.Home, 197, day), 0.7);
        }
        else if (!early) GetUp(t0 + 8);

        for (int half = 0; half < 2; half++)
        {
            double from = t0 + (half == 0 ? 8.3 : 13.2), to = t0 + (half == 0 ? p.Sunday ? 11.3 : 11.1 : 17);
            bool school = false;
            if (!p.Sunday || half == 1)
            {
                school = c.School >= 0 && Teaches(WorldTime.WeekdayOf(day), half, _schools[c.School]);
                Chore chore = school ? Chore.None : ChoreOf(c, day, half);
                if (school)
                {
                    // Those who are not there lie in bed, or say that they should.
                    if (!AtSchool(c, day, p, half)) p.Fill(Small.Poorly, c.House, to, 0.5);
                    else if (half == 0) AtSchool(c, day, p, 2);
                }
                if (school && half == 0) { }
                else if (chore == Chore.None) PlayOut(c, day, half, p);
                else if (chore == Chore.Indoors) p.Fill(c.Age < 7 ? Small.Poorly : Small.Helping, c.House, to, 0.5);
                else if (chore == Chore.Mother) Follow(c, MotherOf(c)!, day, pace, p, from, to);
                else if (chore is Chore.Flock or Chore.Crows)
                {
                    bool all = FarOut(c, _pasture[c.Index].Ground);
                    Mind(c, day, half, p, from, all ? t0 + 16.4 : to, chore);
                    // Bread and cheese in their pocket.
                    if (all) break;
                }
                else if (chore is Chore.Water or Chore.Wood) FetchAndCarry(c, day, half, p, from, to, chore);
            }
            if (half == 1) break;
            // Whoever has sat still all morning runs home.
            double noon = Math.Max(p.Free + p.Walk(c.House, school ? 2.0 : 0), Math.Max(to, TableAt(p, 1) - 0.4));
            if (p.Take(Small.BeforeTable, out Bit bit)) p.Go(c.House, 0, Math.Min(noon, t0 + 13), Doing.Sit, bit.What, school ? Doing.Run : Doing.Walk, speed: school ? 2.0 : 0);
            p.One(Small.Table, c.House, noon + 0.5);
            p.Fill(Small.AfterTable, c.House, t0 + 13.1, 0.3);
        }

        double supper = TableAt(p, 2), bed = t0 + 19.2 + 0.05 * (c.Age - 5) + 0.4 * p.R(102);
        p.Fill(Small.Yard, c.House, supper - 0.4, 0.5);
        p.One(Small.Supper, c.House, Math.Max(supper, p.Free) + 0.35);
        p.Fill(Small.Evening, c.House, bed - 0.35, 0.4);
        p.Fill(Small.Bedtime, c.House, Math.Max(bed, p.Free + 0.3), 0.18);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep", must: true);

        void GetUp(double until)
        {
            double at = p.Free, left = until - at;
            p.One(Small.Waking, c.House, at + 0.12 * left);
            p.One(Small.Washing, c.House, at + 0.28 * left);
            p.One(Small.Breakfast, c.House, at + 0.5 * left);
            p.Fill(Small.Chores, c.House, until, 0.35);
        }
    }

    /// <summary>All the rounds of a morning or an afternoon.</summary>
    private void PlayOut(Citizen c, int day, int half, Itinerary p)
    {
        for (int r = half * 2; r < (half == 0 ? 2 : 5); r++)
        {
            var (from, to) = (p.T0 + Rounds5[r].From, p.T0 + Rounds5[r].To);
            if (p.Free > to - 0.3) continue;
            if (!RoundOf(c.Gang, day, r).Places.TryGetValue(c.Index, out var place)) { p.Fill(Small.Yard, c.House, to, 0.6); continue; }
            Join(p, place.Game, place.Seat, from + 0.09 * H(c.Index, 188, day * 8L + r), to, Small.Game(place.Game.Kind), 0.45, Doing.Stand,
                 place.Game.Kind switch { Play.Hoops => Doing.Hoop, Play.Horses => Doing.Gallop, _ => Doing.Run }, 2.1);
        }
    }

    /// <summary>What a gang is at, and which of them are in it.</summary>
    private Round RoundOf(int gang, int day, int round)
    {
        if (_rounds.Count > 25_000) _rounds.Clear();
        return _rounds.GetOrAdd((gang, day, round), key =>
        {
            Gang g = _gangs[key.Gang];
            int half = key.Round < 2 ? 0 : 1;
            long who = key.Gang + 5_000_000L, when = key.Day * 8L + key.Round;
            var here = g.Members.Where(i => !Busy(_people[i], key.Day, half)).OrderBy(i => (_people[i].Age, i)).ToList();
            var games = new List<Game>();
            var places = new Dictionary<int, (Game, int)>();
            if (here.Count == 0) return new Round([], places);

            void Begin(List<int> players, Ground? ground, int which)
            {
                double roll = H(who, 190 + which, when), size = players.Average(i => Tall(_people[i]));
                Play kind = Choose(players, ground, H(who, 192 + which, when), roll);
                if (kind is Play.Doll) ground = g.Step;
                if (ground is not { } at) return;
                int most = kind switch { Play.Hoops => 3, Play.Horses => 4, Play.Bones => 4, Play.Doll => 3, Play.Swords => 5, _ => 8 };
                // Whoever is one too many finds something else to do close by.
                int[] team = [.. players.Take(most)];
                var game = new Game(kind, at, team, key.Day * 24.0 + Rounds5[key.Round].From, size, _key ^ (who * 64 + when * 2 + which), Telling(kind), half == 0 && at.Wide > 2.6 ? "the square" : "the street", Node);
                games.Add(game);
                for (int i = 0; i < team.Length; i++) places[team[i]] = (game, i);
            }

            int turn = (int)InTurn(key.Day + key.Round, 2);
            Ground? one = g.Grounds.Count == 0 ? g.Step : g.Grounds[turn % g.Grounds.Count], two = g.Grounds.Count > 1 ? g.Grounds[(turn + 1) % g.Grounds.Count] : g.Step;
            // The big ones and the small ones each on their own, more often than not.
            if (here.Count >= 5 && H(who, 189, when) < 0.65 || here.Count == 4 && _people[here[^1]].Age - _people[here[0]].Age > 5)
            {
                Begin(here.Take(here.Count / 2).ToList(), two, 1);
                Begin(here.Skip(here.Count / 2).ToList(), one, 0);
            }
            else Begin(here, one, 0);
            return new Round([.. games], places);
        });
    }

    /// <summary>How tall a child is beside somebody grown.</summary>
    private static double Tall(Citizen c) => Stature.Height(c.Age) / 1.7;

    private Play Choose(List<int> players, Ground? ground, double which, double roll)
    {
        int n = players.Count, girls = players.Count(i => _people[i].Woman);
        double age = players.Average(i => _people[i].Age);
        bool room = ground is { Long: > 2.5 };
        double wide = ground?.Wide ?? 0;
        Span<double> want = stackalloc double[8];
        want[(int)Play.Tag] = room && n >= 3 ? 1.6 : room && n == 2 ? 0.5 : 0;
        want[(int)Play.Hoops] = room && ground!.Value.Long > 3.4 && n <= 4 ? 1.2 : 0;
        want[(int)Play.Horses] = room && n <= 4 && age < 9.5 ? 1.2 : 0;
        want[(int)Play.Ring] = n is >= 4 and <= 8 && wide > Game.RingOf(n) + 0.15 ? girls > 1 ? 2.4 : 1.0 : 0;
        want[(int)Play.Swords] = room && n - girls >= 2 && girls <= 1 && n <= 5 && age > 6.5 ? 1.8 : 0;
        want[(int)Play.Bones] = n is >= 2 and <= 4 && ground != null ? 0.8 : 0;
        want[(int)Play.Ball] = room && n >= 3 && wide > 1.3 ? 1.6 : 0;
        want[(int)Play.Doll] = girls > 0 && n <= 3 && age < 9.5 ? 1.1 : 0;
        double sum = 0;
        foreach (double w in want) sum += w;
        if (sum <= 0) return n is >= 2 and <= 4 ? Play.Bones : Play.Doll;
        double at = (which * 0.7 + roll * 0.3) % 1 * sum;
        for (int k = 0; k < want.Length; k++)
        {
            at -= want[k];
            if (at < 0) return (Play)k;
        }
        return Play.Bones;
    }

    private static string Telling(Play kind) => kind switch
    {
        Play.Tag => "playing tag", Play.Hoops => "bowling a hoop", Play.Horses => "riding a hobby horse", Play.Ring => "dancing in a ring", Play.Swords => "fighting a duel with wooden swords",
        Play.Bones => "playing at knucklebones", Play.Ball => "kicking a ball about", Play.Doll => "minding a doll on the doorstep", Play.Crows => "scaring the crows off the corn", Play.Flock => "minding the sheep",
        _ => "at play"
    };

    /// <summary>All of a morning or an afternoon out in a field.</summary>
    private void Mind(Citizen c, int day, int half, Itinerary p, double from, double to, Chore chore)
    {
        var land = _pasture[c.Index];
        if (_minding.Count > 5_000) _minding.Clear();
        Game g = _minding.GetOrAdd((c.Index, day, half), k => new Game(chore == Chore.Flock ? Play.Flock : Play.Crows, land.Ground, [k.Child], k.Day * 24.0 + (k.Half == 0 ? 8.3 : 13.2), Tall(c),
                                                                       _key ^ (6_000_000L + k.Child), Telling(chore == Chore.Flock ? Play.Flock : Play.Crows), land.Name, Node));
        Join(p, g, 0, from, to, Small.Game(g.Kind), 0.6, Doing.Stand, chore == Chore.Flock ? Doing.Drive : Doing.Walk, 0);
    }

    /// <summary>To the well and home, or out for sticks and home, until it is enough.</summary>
    private void FetchAndCarry(Citizen c, int day, int half, Itinerary p, double from, double to, Chore chore)
    {
        Spot? there = null;
        if (chore == Chore.Water)
        {
            Spot[]? well = _wells.Where(w => Between(w[0], c.House) < 190).MinBy(w => Between(w[0], c.House));
            // Beside those whose turn it is.
            if (well != null) there = ByTheWell(well, c.Index);
        }
        else if (Around(c.House.X, c.House.Y, 150, c.Index, day, 70 + half) is >= 0 and var node) there = On(node, 3 + c.Index % (3 * Rounds));
        if (there == null || p.Walk(c.House, there) > 1)
        {
            p.Fill(Small.Helping, c.House, to, 0.5);
            return;
        }
        Spot home = c.Home >= 0 ? Beside(_homes[c.Home].Front, c.Index) : c.House;
        bool water = chore == Chore.Water;
        Pack out_ = water ? Small.AtTheWell : Small.AfterSticks, back = water ? Small.WithWater : Small.WithSticks;
        Doing empty = water ? Doing.Fetch : Doing.Walk, full = water ? Doing.Fetch : Doing.Gather;
        for (int k = 0; k < 8 && p.Free < to - 0.5; k++)
        {
            double before = p.Free, at = from + 0.5 * H(c.Index, 193, day);
            if (p.Take(out_, out Bit bit))
                if (k == 0) p.Go(there, at, at + 0.15, bit.How, bit.What, empty);
                else p.Next(there, 0.12, bit.How, bit.What, empty);
            if (p.Take(back, out bit)) p.Next(home, 0.1, bit.How, bit.What, full);
            if (p.Free <= before) break;
        }
    }

    /// <summary>Wherever their mother goes, within reach of her skirts.</summary>
    private void Follow(Citizen c, Citizen mother, int day, double pace, Itinerary p, double from, double to)
    {
        Itinerary hers = p.Other;
        PlanDay(mother, day, pace, hers);
        bool together = false;
        double said = 0;
        for (int k = 1; k < hers.Legs.Count; k++)
        {
            Leg leg = hers.Legs[k];
            if (leg.Depart < Math.Max(from, p.Free) || leg.Depart > to - 0.3 || leg.Going is not (Doing.Walk or Doing.Carry)) continue;
            // They set out together, or not at all.
            together |= ReferenceEquals(leg.From, c.House);
            double until = Math.Min(k + 1 < hers.Legs.Count ? hers.Legs[k + 1].Depart : to, to);
            if (!together || until <= leg.Arrive) continue;
            Spot at = leg.To.Indoors ? leg.To : Beside(leg.To, c.Index);
            // Not every time that she takes up something else.
            if (ReferenceEquals(at, p.Here) && leg.Arrive - said < 0.45) { p.Free = until; continue; }
            if (!p.Take(Small.Skirts, out Bit bit)) return;
            said = leg.Arrive;
            p.With(at, leg.Depart, leg.Arrive, until, leg.To.Indoors ? Doing.Sit : c.Woman && leg.Then == Doing.Sweep ? Doing.Doll : until - leg.Arrive > 0.5 ? Doing.SitGround : Doing.Stand, bit.What, (float)(leg.Lane + 0.55));
        }
    }

    /// <summary>A place of a child's own next to a grown-up's.</summary>
    private Spot Beside(Spot of, int who) => _beside.GetOrAdd((of, who % 4), k =>
    {
        double r = 0.85 + 0.25 * (k.Item2 / 2), a = 0;
        // On the side they like best, unless there is a wall.
        foreach (double turn in (double[])[1.45, 0.9, 0.4, -0.2])
        {
            a = of.Heading + (k.Item2 % 2 == 0 ? turn : -turn) + (k.Item2 > 1 ? 0.35 : 0);
            if (of.Indoors || _clear!.At(of.X + Math.Sin(a) * r, of.Y + Math.Cos(a) * r) > 0.25) break;
        }
        return new Spot { X = of.X + Math.Sin(a) * r, Y = of.Y + Math.Cos(a) * r, Heading = of.Heading + (k.Item2 % 2 == 0 ? -0.3 : 0.3), Indoors = of.Indoors, Node = of.Node, Building = of.Building, Name = of.Name };
    });

    /// <summary>With a pail, a step behind those who draw.</summary>
    private Spot ByTheWell(Spot[] well, int who) => _beside.GetOrAdd((well[who % well.Length], 4 + who / 16 % 4), k =>
    {
        Spot of = k.Item1;
        double mx = well.Average(s => s.X), my = well.Average(s => s.Y), a = Math.Atan2(of.X - mx, of.Y - my), aside = (k.Item2 - 5.5) * 0.6, back = 0.75;
        return new Spot { X = of.X + Math.Sin(a) * back + Math.Cos(a) * aside, Y = of.Y + Math.Cos(a) * back - Math.Sin(a) * aside, Heading = a + Math.PI, Node = of.Node, Building = of.Building, Name = of.Name };
    });

    /// <summary>At the elbow of whoever teaches them, and off for whatever is wanted.</summary>
    private void LearnTrade(Citizen c, int day, Itinerary p, double t0)
    {
        Citizen m = _people[c.Master];
        double noon = t0 + 11.9 + 0.3 * H(c.Index, 194, day), end = t0 + 17, wake = t0 + 5.7 + 0.5 * p.R(63);
        Spot at = _elbows[c.Index];
        bool stall = m.Living == Living.Stall;
        if (p.Sunday)
        {
            double mass = t0 + 8.9;
            Morning(c.Church == null ? t0 + 9 : mass - p.Walk(c.Church));
            if (c.Church != null && p.Go(c.Church, mass, mass + 0.8, Doing.Kneel, "at mass with the family")) p.Fill(Hours.Mass, c.Church, t0 + 11.1, 0.7);
            p.Fill(Small.Helping, c.House, t0 + 12.2, 0.5);
            p.One(Small.Table, c.House, t0 + 12.8);
            p.Fill(Small.Yard, c.House, t0 + 17, 0.7, Small.Chores, 0.4);
        }
        else if (!stall || p.Market || H(m.Work.Building, 71, day) <= 0.5)
        {
            Pack steps = stall ? Small.AtTheStall : m.Living == Living.Forge ? Small.AtTheForge : Small.AtTheBench;
            Morning(t0 + 7.3 - p.Walk(at));
            Spell(steps, noon);
            Dine();
            p.Fill(steps, at, p.Free + p.Walk(at) + 0.4, 0.4);
            Spell(steps, stall ? t0 + 16.4 : end);
        }
        else
        {
            Morning(t0 + 8);
            p.Fill(Trade.StallShut, c.House, noon, 0.6);
            Dine();
            p.Fill(Trade.StallShut, c.House, end, 0.6);
        }
        double supper = TableAt(p, 2);
        p.Fill(Small.Yard, c.House, supper - 0.2, 0.5, Small.Chores, 0.5);
        p.One(Small.Supper, c.House, Math.Max(supper, p.Free) + 0.35);
        p.Fill(Small.Evening, c.House, t0 + 19.9, 0.45);
        p.Fill(Small.Bedtime, c.House, Math.Max(p.Free, t0 + 19.9) + 0.4, 0.2);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep", must: true);

        void Morning(double until)
        {
            p.Free = Math.Max(t0 + Dawn + 0.1, Math.Min(wake, until - 0.7));
            double from = p.Free, left = until - from;
            p.One(Small.Waking, c.House, from + 0.15 * left);
            p.One(Small.Washing, c.House, from + 0.4 * left);
            p.One(Small.Breakfast, c.House, from + 0.75 * left);
            p.One(Small.Chores, c.House, until);
        }
        void Dine()
        {
            p.One(Small.Table, c.House, noon + p.Walk(c.House) + 0.45);
            p.One(Small.AfterTable, c.House, noon + 0.9);
        }
        void Spell(Pack steps, double to)
        {
            for (int k = 0; k < 9 && p.Free < to - 0.4; k++)
            {
                double roll = H(c.Index, 195, day * 32L + k + (to > noon ? 16 : 0)), before = p.Free;
                if (roll < 0.17 && _wells.Count > 0 && _wells.MinBy(w => Between(w[0], at)) is { } well && p.Walk(ByTheWell(well, c.Index)) < 0.8)
                {
                    p.Next(ByTheWell(well, c.Index), 0.06, Doing.Stand, "drawing water for the shop", Doing.Fetch);
                    if (p.Take(steps, out Bit bit)) p.Next(at, 0.2, bit.How, bit.What, Doing.Fetch);
                }
                else if (roll < 0.3 && Around(at.X, at.Y, 90, c.Index, day, 80 + k) is >= 0 and var node && p.Walk(On(node, 3 + c.Index % (3 * Rounds))) < 0.8)
                {
                    p.Next(On(node, 3 + c.Index % (3 * Rounds)), 0.06, Doing.Talk, "on an errand for the shop", Doing.Carry);
                    p.One(steps, at, p.Free + p.Walk(at) + 0.2);
                }
                p.Fill(steps, at, Math.Min(to, p.Free + p.Walk(at) + 0.8 + 0.5 * roll), 0.45);
                if (p.Free <= before) break;
            }
        }
    }

    /// <summary>A few whom nobody minds, where people have their hands in their purses.</summary>
    private void RunWild(Citizen c, int day, Itinerary p, double t0)
    {
        bool begs = c.Trade == "begs for bread";
        p.Free = t0 + 6.5 + 0.5 * p.R(63);
        for (int k = 0; k < 5; k++)
        {
            double from = t0 + 8.2 + k * 1.75, to = from + 1.6;
            Spot at;
            if (begs)
            {
                Spot pitch = _begging[(int)InTurn(c.Index + day * 5L + k, _begging.Count)];
                at = Beside(pitch, c.Index);
                if (Between(at, c.House) > 400) at = Beside(_begging.MinBy(b => Between(b, c.House))!, c.Index);
            }
            else
            {
                // One of the nearer ones.
                Counter stall = _stalls[0];
                for (int tries = 0; tries < 6; tries++)
                    if (_stalls[(int)(H(c.Index, 196, day * 64L + k * 8 + tries) * _stalls.Count)] is var other && (tries == 0 || Between(other.Keeper, c.House) < Between(stall.Keeper, c.House))) stall = other;
                at = Beside(stall.Buyers[k % 3], c.Index);
            }
            Pack pack = begs ? Small.Begging : Small.Astray;
            // Where the crowds are too far off there are still the streets round about.
            if (p.Walk(c.House, at) > 1.2 && Around(c.House.X, c.House.Y, 120, c.Index, day, 90 + k) is >= 0 and var node) (at, pack) = (On(node, 3 + c.Index % (3 * Rounds)), Small.Roaming);
            if (k == 0) p.Fill(Small.Loose, c.House, from - p.Walk(at), 0.3);
            if (p.Take(pack, out Bit bit) && p.Go(at, from, from + 0.5, bit.How, bit.What, !begs && k % 3 == 1 ? Doing.Run : Doing.Walk)) p.Fill(pack, at, to, 0.5);
        }
        p.Fill(Small.Hiding, c.House, Math.Max(p.Free + p.Walk(c.House) + 0.6, t0 + 19), 0.5);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep", must: true);
    }
}
