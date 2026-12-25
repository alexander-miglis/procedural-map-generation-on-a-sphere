using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A bird in one pose: where everything is, and the skin over trunk, neck and head.</summary>
internal static partial class Birds
{
    /// <summary>Where a foot is and which way its toes point: 0 flat on the ground, below 0 hanging.</summary>
    private struct Footing
    {
        public Vector3 At;
        public float Toes;
    }

    /// <summary>All that differs from one pose to the next. Degrees and metres.</summary>
    private struct Stance
    {
        /// <summary>The middle of the trunk, its slope, and how it leans and sways to the side.</summary>
        public Vector3 At;
        public float Pitch, Roll, Sway;
        /// <summary>Slopes of the neck, of the head, and how far the head is turned to the left.</summary>
        public float[] Neck;
        public float Head, Turn;
        public bool Spread;
        /// <summary>Height of the arm and the hand over level, how far the wing is closed, how it is twisted and its feathers bend.</summary>
        public float Arm, Hand, Fold, Twist, Bend, Stroke;
        /// <summary>Slope of the tail against the trunk, and how far it is fanned, 0 .. 1.</summary>
        public float Tail, Fan;
        /// <summary>The legs are drawn up into the feathers of the belly.</summary>
        public bool Tucked;
        public Footing Left, Right;
        /// <summary>For a kind that has something of its own to move.</summary>
        public float Special;
    }

    private sealed class Figure
    {
        private const int Steps = 48;
        public readonly Form F;
        public readonly Stance P;
        private readonly float[] _x, _top, _low, _half;
        private readonly Vector3[] _path = new Vector3[Steps + 1];

        public Figure(Form f, Stance p)
        {
            (F, P) = (f, p);
            Trunk t = f.Trunk;
            float low = f.NeckLow > 0 ? f.NeckLow : 0;
            float b = f.Body, n = b + f.Neck, h = f.Head, hd = f.HeadDeep / 2, hw = f.HeadWide / 2;
            _x = [.. Enumerable.Range(0, 7).Select(i => b * i / 6f), b + f.Neck / 2, n, n + h * .25f, n + h * .5f, n + h * .75f, n + h];
            Beak k = f.Beak;
            float[] End(float[] trunk, float size) => [.. trunk.Take(6).Select(v => v * size), low > 0 ? low : trunk[6] * size];
            _top = [.. End(t.Top, f.Deep), f.NeckMid, f.NeckTop, hd * f.Crown[0], hd * f.Crown[1], hd * f.Crown[2], k.Up[0] * k.Depth / 2 * 1.12f];
            _low = [.. End(t.Low, f.Deep), f.NeckMid * 1.06f, f.NeckTop, hd * f.Throat[0], hd * f.Throat[1], hd * f.Throat[2], k.Down[0] * k.Depth / 2 * 1.12f];
            _half = [.. End(t.Half, f.Wide / 2), f.NeckMid, f.NeckTop, hw * f.Cheek[0], hw * f.Cheek[1], hw * f.Cheek[2], k.Wide[0] * k.Width / 2 * 1.12f];

            _path[0] = Trunkline(1);
            for (int i = 0; i < Steps; i++)
            {
                float s = 1 + 2 * (i + 0.5f) / Steps;
                _path[i + 1] = _path[i] + Along(s) * ((s < 2 ? f.Neck : f.Head) * 2 / Steps);
            }
        }

        /// <summary>From the body's own frame (its middle, X left, Y back, Z ahead) to where it is.</summary>
        public Vector3 InBody(Vector3 v) => P.At + Limbs.Pitch(v, Rad(P.Pitch));

        public Vector3 BodyWay(Vector3 v) => Limbs.Pitch(v, Rad(P.Pitch));

        /// <summary>Leaning and swaying, for all but the legs.</summary>
        public Matrix4x4 Lean => Matrix4x4.CreateTranslation(-P.At) * Matrix4x4.CreateRotationZ(Rad(P.Roll)) * Matrix4x4.CreateTranslation(P.At + new Vector3(P.Sway, 0, 0));

        /// <summary>Height of the middle line over the body's axis, in the body's frame.</summary>
        public float Axis(float s) => F.Rise * F.Deep * Smooth(.45f, 1, s);

        private Vector3 Trunkline(float s) => InBody(new Vector3(0, Axis(s), (s - .5f) * F.Body));

        private float Angle(float s)
        {
            if (s < 1) return Rad(Mix(P.Pitch, P.Neck[0], Smooth(.55f, 1.02f, s)));
            if (s < 2) return Rad(Curve(P.Neck, s - 1));
            return Rad(Mix(P.Neck[3], P.Head, Smooth(1.95f, 2.42f, s)));
        }

        private float Turned(float s) => Rad(P.Turn) * Smooth(1.45f, 2.2f, s);

        /// <summary>Which way the middle line runs.</summary>
        public Vector3 Along(float s)
        {
            float a = Angle(s), y = Turned(s);
            return new Vector3(MathF.Sin(y) * MathF.Cos(a), MathF.Sin(a), MathF.Cos(y) * MathF.Cos(a));
        }

        public Vector3 Middle(float s)
        {
            if (s <= 1) return Trunkline(s);
            float x = MathF.Min((s - 1) / 2, 1) * Steps;
            int i = Math.Min((int)x, Steps - 1);
            return Vector3.Lerp(_path[i], _path[i + 1], x - i);
        }

        /// <summary>Metres along the middle line, the same in every pose.</summary>
        public float Metres(float s) => s < 1 ? s * F.Body : s < 2 ? F.Body + (s - 1) * F.Neck : F.Body + F.Neck + (s - 2) * F.Head;

        /// <summary>How thick it is above, below and to the sides.</summary>
        public (float Top, float Low, float Half) Radii(float s)
        {
            float x = Metres(s);
            return (Line(_top, x), Line(_low, x), Line(_half, x));
        }

        /// <summary>A smooth line through the measurements that never swings past any of them.</summary>
        private float Line(float[] y, float x)
        {
            int i = 0;
            while (i < _x.Length - 2 && x > _x[i + 1]) i++;
            float D(int k) => (y[k + 1] - y[k]) / (_x[k + 1] - _x[k]);
            float T(int k)
            {
                if (k == 0) return D(0);
                if (k == _x.Length - 1) return D(k - 1);
                float a = D(k - 1), b = D(k);
                return a * b <= 0 ? 0 : 2 * a * b / (a + b);
            }
            float w = _x[i + 1] - _x[i], f = Math.Clamp((x - _x[i]) / w, 0, 1), f2 = f * f, f3 = f2 * f;
            return y[i] * (2 * f3 - 3 * f2 + 1) + T(i) * w * (f3 - 2 * f2 + f) + y[i + 1] * (3 * f2 - 2 * f3) + T(i + 1) * w * (f3 - f2);
        }

        public BirdSlice Slice(float s)
        {
            Vector3 d = Along(s);
            float y = Turned(s);
            Vector3 side = new(MathF.Cos(y), 0, -MathF.Sin(y));
            var (top, low, half) = Radii(s);
            return new BirdSlice(Middle(s), side, Vector3.Cross(d, side), half, top, low);
        }

        /// <summary>A place on the skin and which way is out there. Sign 1 is the left side.</summary>
        public (Vector3 At, Vector3 Out) Skin(float s, float round, int sign)
        {
            BirdSlice c = Slice(s);
            float a = sign > 0 ? 2 - round : round, sin = -MathF.Sin(a * MathF.PI), cos = MathF.Cos(a * MathF.PI);
            Vector3 n = c.Side * (sin / c.Half) + c.Up * (cos / (cos > 0 ? c.Top : c.Bottom));
            // The skin narrows or widens along the way.
            Vector3 along = Slice(MathF.Min(s + .04f, 3)).At(a) - Slice(s - .04f).At(a);
            n = Vector3.Normalize(n);
            along = Vector3.Normalize(along);
            return (c.At(a), Vector3.Normalize(n - along * Vector3.Dot(n, along)));
        }

        // ---- the skin ----

        public void DrawTrunk(BirdMesh m, int lod)
        {
            bool small = F.Body < .13f;
            var at = new List<(float S, float Ask)>();
            void Row(float s) => at.Add((s, s));
            float[] trunk = lod switch
            {
                0 when small => [0, .16f, .36f, .56f, .74f, .92f],
                0 => [0, .08f, .2f, .34f, .48f, .61f, .73f, .84f, .95f],
                1 => [0, .3f, .62f, .9f],
                _ => [.12f, .55f, .88f]
            };
            foreach (float s in trunk) Row(s);
            int neck = lod == 2 ? F.Flight.Max() - F.Flight.Min() > 200 ? 3 : F.Neck > F.Body * .45f ? 2 : 1 : (int)MathF.Ceiling(F.Neck / (F.NeckMid + F.NeckTop) / (lod == 0 ? .62f : 1.9f));
            neck = Math.Clamp(neck, lod == 2 ? 0 : 1, lod == 0 ? 12 : 4);
            for (int i = 0; i < neck; i++) Row(1 + (i + 0.6f) / (neck + 0.1f));
            foreach (float s in lod switch
                     {
                         0 when small => (float[])[2.12f, 2.34f, 2.56f, 2.78f, 2.97f],
                         0 => [2.10f, 2.24f, 2.40f, 2.56f, 2.72f, 2.87f, 2.98f],
                         1 => [2.18f, 2.55f, 2.95f],
                         _ => [2.45f]
                     }) Row(s);
            if (lod == 0)
                foreach (float cut in F.Bare < 3 ? F.Cuts.Append(F.Bare) : F.Cuts)
                {
                    float room = cut < 1 ? .035f : cut < 2 ? .25f / neck : .05f;
                    at.RemoveAll(r => MathF.Abs(r.S - cut) < room && r.S == r.Ask);
                    at.Add((cut, cut - .002f));
                    at.Add((cut, cut + .002f));
                }
            at.Sort((a, b) => a.Ask.CompareTo(b.Ask));

            var rows = at.Select(r => Slice(r.S)).ToArray();
            // Few cuts through a bent neck would cross one another, unless each halves the angle where it is.
            if (lod == 2)
                for (int i = 1; i < rows.Length; i++)
                {
                    Vector3 on = Vector3.Normalize((i + 1 < rows.Length ? rows[i + 1].Centre : Middle(3)) - rows[i - 1].Centre);
                    Vector3 side = Vector3.Normalize(rows[i].Side - on * Vector3.Dot(rows[i].Side, on));
                    rows[i] = rows[i] with { Side = side, Up = Vector3.Cross(on, side) };
                }
            int sides = lod == 0 ? small ? 8 : F.Body > .5f ? 14 : 12 : lod == 1 ? 6 : 4;
            // Finer where it is thinner, as feathers are.
            float girth = MathF.PI * (F.Deep + F.Wide) / 2, u = 0;
            var along = new float[rows.Length];
            for (int i = 1; i < rows.Length; i++)
            {
                var (top, low, half) = Radii(at[i].S);
                along[i] = u += (Metres(at[i].S) - Metres(at[i - 1].S)) * Math.Clamp(girth / (MathF.PI * ((top + low) / 2 + half)), 1, 3);
            }
            Vector3 rump = InBody(new Vector3(0, .04f * F.Deep, -.5f * F.Body - .10f * F.Deep));
            BirdSlice face = Slice(3);
            Vector3 end = face.Centre + Along(3) * (F.Beak.Length * .06f);
            m.Skin = F.Plumage;
            m.Loft(rows, sides, (r, a) => F.Coat(at[r].Ask, a), r => along[r], girth, rump, end,
                   r => at[r].S == at[r + 1].S, F.Line == null || lod > 0 ? null : r => F.Line(at[r].S),
                   F.Bare < 3 ? r => at[r].Ask > F.Bare ? KitMaterial.Skin : F.Plumage : null);
        }
    }
}
