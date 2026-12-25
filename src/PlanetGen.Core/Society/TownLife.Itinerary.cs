using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

public sealed partial class TownLife
{
    /// <summary>A day being drawn up, one thing after another.</summary>
    private sealed class Itinerary(TownLife town)
    {
        /// <summary>Nobody goes further than this for some small thing: hours on foot and metres.</summary>
        private const double FarHours = 0.6, FarMetres = 170;

        public readonly List<Leg> Legs = new(72);
        public Spot Here = null!;
        /// <summary>When they are done with the last thing.</summary>
        public double Free;
        public Citizen Who = null!;
        public int Day;
        /// <summary>The midnight before it.</summary>
        public double T0;
        public bool Sunday, Market;
        /// <summary>All that is so of them and of this day.</summary>
        public If Have;
        private double _pace, _speed;
        private float _lane;
        private long _self;
        /// <summary>How far each pack has been gone through, by its number, and in which of the days that were drawn up here.</summary>
        private (int Drawn, short At, short Stride)[] _packs = new (int, short, short)[256];
        private int _drawn;
        private Bit[]? _story;
        private int _told;
        private Itinerary? _other;

        /// <summary>For the day of somebody else that this one hangs on.</summary>
        public Itinerary Other => _other ??= new Itinerary(town);

        public void Of(Citizen c, int day)
        {
            (Who, Day, T0, _self) = (c, day, day * 24.0, ((long)day << 24) | (uint)c.Index);
            Weekday week = WorldTime.WeekdayOf(day);
            (Sunday, Market) = (week == Weekday.Sunday, week is Weekday.Wednesday or Weekday.Saturday);
            Have = c.Facts | town.Almanac(day);
            _drawn++;
            (_story, _told) = (town.StoryOf(c, day), Math.Max(0, (int)c.Rank));
        }

        public void Begin(Spot at, double when, Doing doing, string why, double pace, double speed, double lane)
        {
            Legs.Clear();
            (Here, Free, _pace, _speed, _lane) = (at, when, pace, speed, (float)lane);
            Legs.Add(new Leg(when - 1, when - 1, at, at, Doing.Walk, doing, _lane, why));
        }

        /// <summary>Theirs for the day, 0..1.</summary>
        public double R(int what, int which = 0) => town.H(_self, what, which);

        public double Walk(Spot to, double speed = 0) => ReferenceEquals(to, Here) ? 0 : town.OnFoot(Here, to) / (speed > 0 ? speed : _speed) * _pace;
        /// <summary>The same from somewhere they will be.</summary>
        public double Walk(Spot from, Spot to) => ReferenceEquals(from, to) ? 0 : town.OnFoot(from, to) / _speed * _pace;
        public double Seconds(double seconds) => seconds * _pace;

        /// <summary>
        /// Off to do something, arriving at an hour if the way allows. Not if it would be all but over
        /// by the time they were there, unless it must be.
        /// </summary>
        public bool Go(Spot to, double arrive, double until, Doing then, string why, Doing going = Doing.Walk, bool must = false, double speed = 0, float lane = float.NaN,
                       Game? game = null, int seat = 0)
        {
            double walk = Walk(to, speed);
            if (double.IsInfinity(walk))
            {
                if (!must) return false;
                walk = Between(Here, to) / (speed > 0 ? speed : _speed) * _pace;
            }
            double depart = Math.Max(Free, arrive - walk), there = depart + walk;
            if (!must && (there > until - 0.05 || there > arrive + 1.2 && arrive > 0)) return false;
            Legs.Add(new Leg(depart, there, Here, to, going, then, float.IsNaN(lane) ? _lane : lane, why, game, seat));
            Here = to;
            Free = Math.Max(until, there);
            return true;
        }

        /// <summary>At somebody's side: off when they go, there when they are, and to be left when they leave.</summary>
        public void With(Spot to, double depart, double arrive, double until, Doing then, string why, float lane)
        {
            Legs.Add(new Leg(depart, arrive, Here, to, Doing.Walk, then, lane, why));
            Here = to;
            Free = until;
        }

        /// <summary>Straight there, and stay for so long.</summary>
        public bool Next(Spot to, double stay, Doing then, string why, Doing going = Doing.Walk, double speed = 0, float lane = float.NaN)
        {
            double walk = Walk(to, speed);
            return !double.IsInfinity(walk) && Go(to, 0, Free + walk + stay, then, why, going, false, speed, lane);
        }

        // ---------------------------------------------------------------- filling the hours

        /// <summary>The next thing out of a pack that they are the one for, today.</summary>
        public bool Take(Pack pack, out Bit bit)
        {
            if (pack.Id >= _packs.Length) Array.Resize(ref _packs, pack.Id + 64);
            ref var place = ref _packs[pack.Id];
            Bit[] bits = pack.Bits;
            if (place.Drawn != _drawn)
            {
                double a = pack.InOrder ? town.H(Who.Index, 221) : R(222, pack.Mark);
                // The one roll does for both: where to begin and how to go on.
                var (first, stride) = pack.Begin(a, a * 997 % 1, Day);
                place = (_drawn, (short)first, (short)stride);
            }
            int at = place.At, step = place.Stride;
            for (int n = bits.Length; n > 0; n--)
            {
                int here = at;
                at = (at + step) % bits.Length;
                if ((bits[here].If & ~Have) != 0) continue;
                place.At = (short)at;
                bit = bits[here];
                return true;
            }
            bit = default;
            return false;
        }

        /// <summary>What has happened to them, a piece at a time.</summary>
        private bool Tell(out Bit bit)
        {
            bit = default;
            if (_story == null) return false;
            while (_told < _story.Length)
            {
                bit = _story[_told++];
                if ((bit.If & ~Have) == 0) return true;
            }
            return false;
        }

        /// <summary>One thing until an hour. Not if there is no getting there in time, or no getting back.</summary>
        /// <param name="here">Where they are when they are not sent anywhere.</param>
        public bool Do(in Bit bit, Spot here, double until)
        {
            Spot? at = bit.At switch { Where.Here => here, Where.Home => Who.House, Where.Step => OutFront(here), _ => town.SpotFor(bit.At, this) };
            if (at == null) return false;
            double walk = Walk(at);
            if (bit.At > Where.Step && (!Near(at, walk) || Free + 2 * walk + 0.08 > until)) return false;
            // Nor when the next day would find them on the way.
            if (!(Free + walk < Math.Min(until, T0 + Dawn + 24) - 0.04)) return false;
            bool load = bit.How == Doing.Carry;
            Legs.Add(new Leg(Free, Free + walk, Here, at, load ? Doing.Carry : Doing.Walk, load ? Doing.Talk : bit.How, _lane, bit.What));
            Here = at;
            Free = until;
            return true;
        }

        private bool Near(Spot at, double walk) => walk < FarHours && Between(Here, at) < FarMetres;

        /// <summary>Their own piece of the doorstep, if it is their turn to be out.</summary>
        private Spot OutFront(Spot here) => here.Indoors && Who.Front is { } own && R(226, Legs.Count) < town.Doorsteps * (Sunday ? 1.4 : 1) ? own : here;

        /// <summary>
        /// Goes to a place and is busy there until an hour, with one thing after another out of a pack and now and
        /// then something from another, or what they have to tell.
        /// </summary>
        /// <param name="each">Hours that one thing takes, about.</param>
        /// <param name="share">How many of them are from the other pack.</param>
        public void Fill(Pack pack, Spot at, double until, double each, Pack? between = null, double share = 0.25)
        {
            double from = Free + Walk(at), span = until - from;
            if (!(span > 0.09)) return;
            int n = Math.Max(1, (int)(span / each + 0.5)), first = Legs.Count;
            for (int k = 0; k < n; k++)
            {
                double roll = R(224, first + k), end = k == n - 1 ? until : from + span * (k + 0.75 + 0.5 * roll) / n;
                if (end < Free + 0.07) continue;
                if (k > 0 && between != null && roll * 991 % 1 < share && (Tell(out Bit bit) || Take(between, out bit)) && Do(bit, at, end)) continue;
                for (int tries = 0; tries < 3; tries++)
                    if (Take(pack, out bit) && Do(bit, at, end)) break;
            }
        }

        /// <summary>One thing out of a pack.</summary>
        public bool One(Pack pack, Spot at, double until) => Take(pack, out Bit bit) && Do(bit, at, until);

        /// <summary>One of each, evenly.</summary>
        public void Each(ReadOnlySpan<Pack> packs, Spot at, double until)
        {
            double from = Free;
            for (int k = 0; k < packs.Length; k++) One(packs[k], at, from + (until - from) * (k + 1) / packs.Length);
        }

        /// <summary>Out for something and there for a while, if there is time for the way back.</summary>
        public bool Errand(Pack pack, double until, double stay)
        {
            stay *= 0.7 + 0.6 * R(227, Legs.Count);
            for (int tries = 0; tries < 4; tries++)
            {
                if (!Take(pack, out Bit bit)) return false;
                if (bit.At <= Where.Step || town.SpotFor(bit.At, this) is not { } at) continue;
                double walk = Walk(at);
                if (!Near(at, walk) || Free + 2 * walk + stay > until) continue;
                bool load = bit.How == Doing.Carry;
                return Go(at, 0, Free + walk + stay, load ? Doing.Talk : bit.How, bit.What, load ? Doing.Carry : Doing.Walk, must: true);
            }
            return false;
        }
    }
}
