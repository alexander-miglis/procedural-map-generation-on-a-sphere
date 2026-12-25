using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>What a mammal has besides its hide: feet, eyes, ears, nose, horns, tufts and marks.</summary>
internal static partial class Mammals
{
    private sealed partial class Builder
    {
        // ---- small things that sit on something ----

        /// <summary>Places along a tube for each metre there.</summary>
        private static float Rate(Part a, float s, float phi)
        {
            float low = MathF.Max(0, s - 0.1f), high = MathF.Min(a.Last + (a.End > 0 ? 0.95f : 0), s + 0.1f);
            return (high - low) / MathF.Max(1e-5f, Vector3.Distance(a.Point(high, phi), a.Point(low, phi)));
        }

        private static float Turn(Part a, float s, float phi) =>
            0.1f / MathF.Max(1e-5f, Vector3.Distance(a.Point(s, phi + 0.05f), a.Point(s, phi - 0.05f)));

        /// <summary>A flat mark on the hide: a spot, a nostril, a nail.</summary>
        /// <param name="along">Half its length and <paramref name="around"/> half its width, metres.</param>
        public void Blot(Part a, float s, float phi, float along, float around, uint tint, int sides = 6, float lift = 0.0015f, float slant = 0,
                         KitMaterial? skin = null, uint? middle = null)
        {
            // Broad ones reach over an edge of the hide.
            lift = MathF.Max(lift, 0.14f * MathF.Min(along, around));
            float ds = along * Rate(a, s, phi), df = around * Turn(a, s, phi);
            Corner At(float u, float v, uint c)
            {
                Corner k = Flat(a, s + ds * u, phi + df * v, u == 0 && v == 0 ? lift : lift * 0.35f, c);
                k.Skin = skin ?? a.Skin;
                return k;
            }
            uint centre = Add(At(0, 0, middle ?? tint)), first = 0;
            for (int i = 0; i < sides; i++)
            {
                float t = MathF.Tau * i / sides, u = MathF.Cos(t), v = MathF.Sin(t);
                uint c = Add(At(u - slant * v, v, tint));
                if (i == 0) first = c;
            }
            // Along, then around, turns outward.
            for (int i = 0; i < sides; i++) Triangle(centre, first + (uint)i, first + (uint)((i + 1) % sides));
        }

        /// <summary>A line drawn on the hide through places (s, phi), thinning out at both ends.</summary>
        public void Line(Part a, ReadOnlySpan<Vector2> places, float width, uint tint, float lift = 0.0009f)
        {
            // Twice as fine as it is given, to keep to the hide.
            var path = new Vector2[2 * places.Length - 1];
            for (int i = 0; i < path.Length; i++) path[i] = (places[i / 2] + places[(i + 1) / 2]) / 2;
            lift = MathF.Max(lift, 0.4f * width);
            uint before = 0;
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (path.Length - 1f), w = width * (0.35f + 0.65f * MathF.Min(1, 4 * t * (1 - t) + 0.2f));
                Vector2 way = path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)];
                float rs = Rate(a, path[i].X, path[i].Y), rf = Turn(a, path[i].X, path[i].Y);
                // Across the line, in metres, and back into places.
                Vector2 m = Vector2.Normalize(new Vector2(way.X / rs, way.Y / rf)), q = new(-m.Y, m.X);
                uint l = Add(Flat(a, path[i].X + q.X * w * rs, path[i].Y + q.Y * w * rf, lift, tint));
                uint r = Add(Flat(a, path[i].X - q.X * w * rs, path[i].Y - q.Y * w * rf, lift, tint));
                if (i > 0)
                {
                    Triangle(before + 1, r, l);
                    Triangle(before + 1, l, before);
                }
                before = l;
            }
        }

        /// <summary>
        /// A tuft of hair: a leaf with two sides that comes out of the coat, lies along it and hangs. It has the colour of the
        /// coat at its root and is lit as that is, so that many of them are fur and not splinters.
        /// </summary>
        /// <param name="back">Direction, in shares: along the hide towards the start of the tube, out from it, straight down.</param>
        public void Lock(Part a, float s, float phi, float length, float width, Vector3 back, uint tint, uint? tip = null, float bend = 0.35f)
        {
            Corner root = On(a, s, phi, -0.22f * width);
            root.Skin = KitMaterial.Fur;
            root.Stiff = true;
            Vector3 along = -a.At(s).T, way = Vector3.Normalize(along * back.X + root.N * back.Y - Vector3.UnitY * back.Z);
            Vector3 side = Vector3.Normalize(Vector3.Cross(way, root.N) + new Vector3(1e-4f, 0, 0)), up = Vector3.Cross(side, way);
            Vector3 later = Vector3.Normalize(way - (Vector3.UnitY + root.N * 0.3f) * bend);
            Vector3 middle = root.P + way * (length * 0.45f), end = middle + later * (length * 0.55f);
            uint last = tip ?? Tint.Scale(tint, 0.8f);
            uint Place(Vector3 p, float across, Vector3 light, uint c, float u)
            {
                Corner q = root;
                q.P = p + side * (across * width);
                q.N = Vector3.Normalize(light + side * (across * 0.8f) + way * (u * 0.3f));
                q.Tint = c;
                q.Uv = new Vector2(u * length, across * width) * a.Hair;
                return Add(q);
            }
            uint r0 = Place(root.P, -0.45f, root.N, root.Tint, 0), l0 = Place(root.P, 0.45f, root.N, root.Tint, 0);
            uint r1 = Place(middle, -0.5f, root.N, tint, 0.45f), l1 = Place(middle, 0.5f, root.N, tint, 0.45f), point = Place(end, 0, root.N, last, 1);
            Triangle(r0, l0, l1);
            Triangle(r0, l1, r1);
            Triangle(r1, l1, point);
            // The underside has a keel, and is in the shade.
            uint dim = Tint.Scale(tint, 0.7f), dark = Tint.Scale(root.Tint, 0.7f), under = Place(middle - up * (0.12f * width), 0, -up, dim, 0.45f);
            uint b0 = Place(root.P, -0.45f, -up, dark, 0), b1 = Place(root.P, 0.45f, -up, dark, 0), c0 = Place(middle, -0.5f, -up, dim, 0.45f), c1 = Place(middle, 0.5f, -up, dim, 0.45f);
            uint tail = Place(end, 0, -up, Tint.Scale(last, 0.7f), 1);
            Triangle(b1, b0, under);
            Triangle(b0, c0, under);
            Triangle(c0, tail, under);
            Triangle(tail, c1, under);
            Triangle(c1, b1, under);
        }

        /// <summary>Hair that stands up along the back of a tube: a hogged mane, the bristles of a boar.</summary>
        public void Crest(Part a, float from, float to, int pieces, Func<float, float> height, float width, Func<float, uint> tint, float rough = 0.25f,
                          KitMaterial skin = KitMaterial.Fur, float lean = 0)
        {
            if (Lod > 0) pieces = Lod == 1 ? Math.Max(3, pieces / 3) : 2;
            // The fewer the pieces, the further they stand off a hollow neck.
            float root = Lod switch { 0 => 0.3f, 1 => 0.8f, _ => 1.3f };
            uint before = 0;
            for (int i = 0; i <= pieces; i++)
            {
                float t = i / (float)pieces, s = float.Lerp(from, to, t), w = width * (i == 0 || i == pieces ? 0.4f : 1), f = w * Turn(a, s, 0);
                // Both ends run out into the coat.
                float up = height(t) * (1 + rough * Rough(i, 5, 11) * 2) * (i == 0 || i == pieces ? 0.12f : 1);
                Corner r = On(a, s, -f, 0, tint(t)), l = On(a, s, f, 0, tint(t)), top = On(a, s, 0, 0, tint(t));
                Vector3 side = a.At(s).S;
                r.Stiff = l.Stiff = top.Stiff = true;
                r.P -= top.N * (root * up);
                l.P -= top.N * (root * up);
                r.N = -side;
                l.N = side;
                top.P += top.N * up - a.At(s).T * (lean * up);
                Corner topR = top, topL = top;
                (topR.N, topL.N) = (Vector3.Normalize(top.N - side), Vector3.Normalize(top.N + side));
                (r.Skin, l.Skin, topR.Skin, topL.Skin) = (skin, skin, skin, skin);
                topR.Uv = r.Uv - new Vector2(0, up * a.Hair);
                topL.Uv = l.Uv + new Vector2(0, up * a.Hair);
                uint first = Add(r);
                Add(topR);
                Add(topL);
                Add(l);
                if (i > 0)
                    foreach (uint c in (ReadOnlySpan<uint>)[0, 2])
                    {
                        Triangle(before + c, first + c, first + c + 1);
                        Triangle(before + c, first + c + 1, before + c + 1);
                    }
                before = first;
            }
        }

        /// <summary>A tube that is not hide and does not bend: a horn, a tooth, a claw, a toe.</summary>
        /// <param name="at">Where on its bones it is fixed.</param>
        public Part Stick(Row row, float at, ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radius, int sides, Func<float, uint> tint,
                          KitMaterial skin = KitMaterial.Skin, float flat = 1, Vector3? aside = null, float end = 0.6f, float start = 0.2f, int finer = 1, float hair = 1)
        {
            var keys = new Key[path.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                float r = radius[Math.Min(i, radius.Length - 1)];
                keys[i] = new Key(path[i], r, r, r * flat, at);
            }
            var part = new Part
            {
                Kind = Kind.Other, Bones = (int)row, Keys = keys, End = end, Start = start, Caps = 1, Skin = skin, Hair = hair,
                Paint = (in Spot s) => tint(s.S), Aside = aside ?? Vector3.UnitX, Asides = aside is null ? Untwisted(path) : null
            };
            part.Ready();
            float[] rings = Even(part, (int)part.Last * finer);
            // Far away the end of the tip is the tip.
            if (Lod == 2 && rings.Length > 2 && radius[^1] < 0.5f * radius[0]) rings = rings[..^1];
            Lay(part, rings, sides);
            return part;
        }

        /// <summary>For each point of a path a direction across it, which turns no more than the path does.</summary>
        private static Vector3[] Untwisted(ReadOnlySpan<Vector3> path)
        {
            var across = new Vector3[path.Length];
            Vector3 first = Vector3.Normalize(path[1] - path[0]);
            Vector3 side = MathF.Abs(first.X) < 0.8f ? Vector3.UnitX : Vector3.UnitZ;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 along = Vector3.Normalize(path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]);
                side = Vector3.Normalize(side - along * Vector3.Dot(along, side));
                across[i] = side;
            }
            return across;
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));

        /// <summary>A pair of horns, or the beams of a pair of antlers.</summary>
        /// <param name="path">From the root of the left one, as the head is held at rest: out, up and ahead, in heights at the withers.</param>
        /// <param name="radius">At each of those places, in the same measure.</param>
        /// <param name="ridge">Depth of the rings on it, as a share of its thickness.</param>
        /// <param name="flat">Width of a section against its depth, for a blade.</param>
        public void Horns(float a, float phi, ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radius, Func<float, uint> tint, int pieces = 8, float ridge = 0, int sides = 7,
                          float flat = 1, bool one = false, Vector3? aside = null)
        {
            if (Lod == 1) (pieces, sides, ridge) = (Math.Max(2, path.Length > 5 ? pieces / 2 : pieces / 3), sides < 6 ? 3 : 4, 0);
            if (Lod == 2) (pieces, sides, ridge) = path.Length > 5 ? (3, 4, 0) : (2, 3, 0);
            if (ridge > 0) pieces *= 2;
            Vector3[] given = path.ToArray();
            float[] thick = radius.ToArray();
            foreach (float side in one ? (ReadOnlySpan<float>)[1] : [1, -1])
            {
                Vector3 root = On(Head, Place(Head, a), side * phi).P;
                var at = new Vector3[pieces + 1];
                var r = new float[pieces + 1];
                for (int i = 0; i <= pieces; i++)
                {
                    float t = i / (float)pieces * (given.Length - 1);
                    int k = Math.Min((int)t, given.Length - 2);
                    t -= k;
                    Vector3 p = Curve(given[Math.Max(0, k - 1)], given[k], given[k + 1], given[Math.Min(given.Length - 1, k + 2)], t);
                    at[i] = root + p * new Vector3(side, 1, 1) * Size;
                    r[i] = float.Lerp(thick[Math.Min(k, thick.Length - 1)], thick[Math.Min(k + 1, thick.Length - 1)], t) * Size;
                    if (ridge > 0 && i > 0 && i < pieces - 2) r[i] *= 1 + ((i & 1) == 0 ? ridge : -ridge);
                }
                Vector3? across = aside is { } v ? v * new Vector3(side, 1, 1) : null;
                Stick(Row.Head, 0.9f, at, r, sides, tint, flat: flat, aside: across, end: 0.4f);
            }
        }

        /// <summary>Rows of tufts on both sides of a tube.</summary>
        /// <param name="s">Between these places along the tube.</param>
        /// <param name="phi">Between these angles from the back.</param>
        public void Mane(Part a, Vector2 s, Vector2 phi, int rows, int columns, float length, float width, Vector3 back, Func<float, float, uint> tint, float bend = 0.35f)
        {
            if (Lod > 0) return;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    {
                        float u = columns == 1 ? 0.5f : (c + 0.5f * (r & 1)) / (columns - 0.5f), v = rows == 1 ? 0.5f : r / (rows - 1f);
                        float along = float.Lerp(s.X, s.Y, Math.Clamp(v + Rough(r, c, side) * 0.7f / rows, 0, 1)), round = float.Lerp(phi.X, phi.Y, u) + Rough(c, r, side + 5) * 0.12f;
                        uint t = tint(u, v);
                        Lock(a, along, side * round, length * Size * (1 + 0.6f * Rough(r, c, side + 9)), width * Size, back, Tint.Scale(t, 1 + 0.25f * Rough(r, c, side + 3)), Tint.Scale(t, 0.75f), bend);
                    }
        }

        /// <summary>Light spots in rows along the flanks.</summary>
        public void Spots(uint tint, float size, Vector2 s, ReadOnlySpan<float> rows, int each)
        {
            if (Lod > 0) return;
            for (int r = 0; r < rows.Length; r++)
                for (int i = 0; i < each; i++)
                    foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    {
                        float at = float.Lerp(s.X, s.Y, (i + 0.5f * (r & 1) + 0.5f * Rough(i, r, side)) / each) * Trunk.Last, k = size * Size * (1 + 0.6f * Rough(i, r, side + 2));
                        Blot(Trunk, Math.Clamp(at, 0.3f, Trunk.Last - 0.3f), side * (rows[r] + 0.12f * Rough(r, i, side + 4)), k * 1.15f, k, tint, 5, 0.002f);
                    }
        }

        /// <summary>A hump on the back: a cone of its own that runs into it.</summary>
        /// <param name="from">Foot and top of it, (z, y) in heights at the withers.</param>
        /// <param name="along">Half its length at the foot and <paramref name="half"/> half its width, in the same measure.</param>
        public Part Hump(Vector2 from, Vector2 to, float along, float half, Func<float, uint> tint)
        {
            var keys = new Key[5];
            ReadOnlySpan<float> share = [1, 1, 0.95f, 0.82f, 0.57f];
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                Vector2 p = Vector2.Lerp(from, to, t) * Size;
                keys[i] = new Key(new Vector3(0, p.Y, p.X), along * share[i] * Size, along * share[i] * Size, half * share[i] * Size, Rig.OnSpine(p.X));
            }
            var hump = new Part { Kind = Kind.Other, Bones = (int)Row.Spine, Keys = keys, Start = 0, End = 0.75f, Caps = 2, Hair = Form.Hair, Shag = Form.Shag, Paint = (in Spot s) => tint(s.S) };
            Join(Trunk, hump, 0.15f * Size);
            Add(hump, Even(hump, Lod == 0 ? 5 : Lod == 1 ? 2 : 1), Lod == 0 ? 10 : Lod == 1 ? 6 : 4);
            return hump;
        }

        // ---- the face ----

        /// <summary>A place on the head in metres: lengths of the head from the poll to the nose, up from its axis, and out to the left.</summary>
        public Vector3 Skull(float ahead, float up, float left) => Poll + (Ahead * ahead + Up * up + Vector3.UnitX * left) * Long;

        /// <summary>Both eyes, with their lids.</summary>
        /// <param name="a">Lengths of the head from the poll.</param>
        /// <param name="r">Radius of the ball, metres.</param>
        /// <param name="ring">Colour of the hide around it; 0 leaves that alone.</param>
        /// <param name="forward">How far the eyes look ahead rather than aside.</param>
        public void Eyes(float a, float phi, float r, uint ring = 0, float forward = 0.25f, uint? iris = null, float lids = 1)
        {
            if (Lod == 2) return;
            // The eyes grow less than the skull does, the ears a little more.
            r *= MathF.Min(1, Little * 1.12f);
            float s = Place(Head, a);
            uint dark = Tint.Rgb(0.035f, 0.03f, 0.03f), brown = iris ?? Coat.Iris;
            foreach (float side in (ReadOnlySpan<float>)[1, -1])
            {
                Corner seat = On(Head, s, side * phi);
                seat.At = 0.9f;
                seat.SecondShare = seat.ThirdShare = 0;
                if (Lod == 1)
                {
                    Blot(Head, s, side * phi, r * 1.3f, r * 1.1f, dark, 4, 0.004f, 0, KitMaterial.Skin);
                    continue;
                }
                Vector3 look = Vector3.Normalize(seat.N + Ahead * forward), centre = seat.P - look * (r * 0.62f);
                // Up and along the lid.
                Vector3 up = Vector3.Normalize(Up - look * Vector3.Dot(Up, look)), along = Vector3.Cross(up, look);
                Corner Ball(float from, float about, float radius, uint tint, KitMaterial skin)
                {
                    Vector3 n = look * MathF.Cos(from) + (along * MathF.Cos(about) + up * MathF.Sin(about)) * MathF.Sin(from);
                    Corner c = seat;
                    (c.P, c.N, c.Tint, c.Skin, c.Uv) = (centre + n * radius, n, tint, skin, new Vector2(from, about) * r);
                    return c;
                }
                uint[] Ring(int count, Func<int, Corner> corner)
                {
                    var ring = new uint[count + 1];
                    for (int i = 0; i < count; i++) ring[i] = Add(corner(i));
                    ring[count] = ring[0];
                    return ring;
                }
                void Between(uint[] inner, uint[] outer)
                {
                    for (int i = 0; i + 1 < inner.Length; i++)
                    {
                        Triangle(inner[i], outer[i], outer[i + 1]);
                        Triangle(inner[i], outer[i + 1], inner[i + 1]);
                    }
                }
                const int n = 8;
                float Around(int i) => MathF.Tau * i / n;
                uint pole = Add(Ball(0, 0, r, dark, KitMaterial.Skin));
                uint[] pupil = Ring(n, i => Ball(0.42f, Around(i), r, Tint.Mix(dark, brown, 0.45f), KitMaterial.Skin));
                uint[] edge = Ring(n, i => Ball(0.85f, Around(i), r, brown, KitMaterial.Skin)), rim = Ring(n, i => Ball(1.35f, Around(i), r, dark, KitMaterial.Skin));
                for (int i = 0; i < n; i++) Triangle(pole, pupil[i], pupil[i + 1]);
                Between(pupil, edge);
                Between(edge, rim);

                // The lids are open like an almond: least at the corners, more below than above.
                float Open(int i)
                {
                    float v = MathF.Sin(Around(i)), u = MathF.Abs(MathF.Cos(Around(i)));
                    return float.Lerp(v > 0 ? 0.72f : 0.95f, 1.15f, u * u) / lids;
                }
                uint coat = ring != 0 ? ring : seat.Tint;
                uint[] lash = Ring(n, i => Ball(Open(i), Around(i), r * 1.005f, Coat.Lid, KitMaterial.Skin));
                uint[] lid = Ring(n, i => Ball(Open(i) + 0.16f, Around(i), r * 1.14f, Tint.Mix(Coat.Lid, coat, 0.6f), Head.Skin));
                uint[] brow = Ring(n, i => Ball(2.05f, Around(i), r * 1.32f, coat, Head.Skin));
                Between(lash, lid);
                Between(lid, brow);

                // The sky in it.
                uint white = Tint.Rgb(0.95f, 0.97f, 1);
                Vector3 spot = Vector3.Normalize(look + up * 0.40f + Ahead * 0.12f), wide = Vector3.Normalize(Vector3.Cross(up, spot)), high = Vector3.Cross(spot, wide);
                Corner Light(Vector3 off)
                {
                    Corner c = seat;
                    (c.P, c.N, c.Tint, c.Skin) = (centre + (spot * 1.03f + off * 0.15f) * r, spot, white, KitMaterial.Skin);
                    return c;
                }
                uint g = Add(Light(wide));
                Add(Light(high));
                Add(Light(-wide));
                Add(Light(-high));
                Triangle(g, g + 1, g + 2);
                Triangle(g, g + 2, g + 3);
            }
        }

        /// <summary>Both ears: leaves of skin, rolled forward at the sides.</summary>
        /// <param name="way">Where the left one points: out, up and ahead of the head.</param>
        /// <param name="open">Where its hollow side faces.</param>
        /// <param name="shape">Half its width at five places from the root to the tip, in lengths of the ear.</param>
        public void Ears(float a, float phi, float length, Vector3 way, Vector3 open, float[] shape, uint? tip = null, float cup = 0.7f, float thick = 0.16f,
                         float curve = 0, float point = 0.5f, KitMaterial? skin = null, int finer = 1, float start = 0.3f)
        {
            length *= MathF.Min(1, Little * 0.95f);
            if (Lod == 2 && length < 0.3f * Size) return;
            float s = Place(Head, a);
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? 1 : -1;
                Row row = k == 0 ? Row.EarLeft : Row.EarRight;
                Vector3 InHead(Vector3 v) => Vector3.Normalize(Vector3.UnitX * (side * v.X) + Up * v.Y + Ahead * v.Z);
                Vector3 to = InHead(way), face = InHead(open);
                face = Vector3.Normalize(face - to * Vector3.Dot(face, to));
                Vector3 back = -face, across = Vector3.Cross(back, to), root = On(Head, s, side * phi).P - to * (length * 0.10f);
                Vector3 At(float t) => root + to * (length * 1.1f * t) + face * (curve * length * t * t);
                Rig.Rest[(int)row] = [root, At(1)];
                uint black = tip ?? 0;
                var ear = new Part
                {
                    Kind = Kind.Ear, Bones = (int)row, Aside = across, Cup = cup, Start = start, End = point, Skin = skin ?? KitMaterial.Fur, Hair = Form.Hair * 1.6f, Caps = 1,
                    Paint = (in Spot p) => tip is null ? Coat.At(p) : Tint.Mix(Coat.At(p), black, Ease((p.S - 0.72f) / 0.12f)),
                    Keys = [.. shape.Select((w, i) =>
                    {
                        float t = i / (shape.Length - 1f), half = w * length;
                        return new Key(At(t), half * thick + 0.001f, half * thick + 0.001f, half, t);
                    })]
                };
                Join(ear, Head, 0.02f * Size);
                Add(ear, Lod == 2 ? [0.6f, 0.7f * ear.Last] : Even(ear, Lod == 0 ? (int)ear.Last * finer : 2), Lod == 0 ? 8 : 4);
            }
        }

        /// <summary>Nostrils, and the line between the lips.</summary>
        /// <param name="nostril">Lengths of the head, angle, half length and half width in metres; none if the length is 0.</param>
        /// <param name="mouth">From the corner of the mouth to under the nose: (lengths of the head, angle).</param>
        public void Snout(Vector4 nostril, ReadOnlySpan<Vector2> mouth, float lip, uint? inside = null)
        {
            if (Lod > 0) return;
            nostril = nostril with { Z = nostril.Z * Little, W = nostril.W * Little };
            lip *= Little;
            uint dark = inside ?? Tint.Scale(Coat.Nose, 0.45f);
            foreach (float side in (ReadOnlySpan<float>)[1, -1])
            {
                if (nostril.Z > 0) Blot(Head, Place(Head, nostril.X), side * nostril.Y, nostril.Z, nostril.W, dark, 6, 0.0012f, 0.4f * side, KitMaterial.Skin);
                if (mouth.Length > 1)
                {
                    var path = new Vector2[mouth.Length];
                    for (int i = 0; i < path.Length; i++) path[i] = new Vector2(Place(Head, mouth[i].X), side * mouth[i].Y);
                    Line(Head, path, lip, Tint.Mix(dark, Coat.Chin, 0.15f));
                }
            }
        }

        // ---- feet ----

        private void Feet()
        {
            if (Lod == 2) return;
            float h = Size;
            Vector3 toe = Form.Toe * h;
            for (int i = 0; i < 4; i++)
            {
                bool hind = i < 2;
                Row row = (Row)((int)Row.HindLeft + i);
                Vector3[] j = Rig.Rest[(int)row]!;
                Vector3 tip = j[4];
                float side = (i & 1) == 0 ? 1 : -1, small = hind && Form.Foot is Foot.Cloven or Foot.Hoof ? 0.93f : 1;
                switch (Form.Foot)
                {
                    case Foot.Hoof:
                    case Foot.Cloven:
                    {
                        bool two = Form.Foot == Foot.Cloven && Lod == 0;
                        foreach (float half in two ? (ReadOnlySpan<float>)[1, -1] : [0])
                        {
                            float w = toe.Y * small * (two ? 0.27f : 0.5f), l = toe.X * small / 2;
                            var foot = new Vector3(tip.X + half * w * 1.08f, 0, tip.Z - l * 0.95f);
                            Vector3 top = foot + new Vector3(-half * w * 0.12f, toe.Z, -l * 0.42f);
                            uint c = Coat.Foot;
                            var claw = new Part
                            {
                                Kind = Kind.Other, Bones = (int)row, Axis = -Vector3.UnitY, Start = 0.1f, End = 0, Caps = 1, Skin = KitMaterial.Skin,
                                Paint = (in Spot s) => s.S > 0.99f ? Tint.Scale(c, 0.7f) : Tint.Scale(c, 1.25f - 0.35f * s.S),
                                Keys = [new Key(top, l * 0.72f, l * 0.64f, w * 0.84f, 3.9f), new Key(foot, l, l * 0.92f, w, 3.9f, two ? 1.25f : 1)]
                            };
                            claw.Ready();
                            Lay(claw, [0, 1], Lod > 0 ? 5 : two ? 6 : 9);
                        }
                        if (two && Form.Dewclaws)
                            foreach (float half in (ReadOnlySpan<float>)[1, -1])
                            {
                                Vector3 at = Vector3.Lerp(j[3], tip, 0.12f) + new Vector3(half * toe.Y * 0.30f, 0, -toe.X * 0.36f);
                                Stick(row, 3.5f, [at, at + new Vector3(half * 0.002f, -toe.Z * 0.75f, -toe.X * 0.10f)], [toe.Y * 0.17f, toe.Y * 0.07f], 3, _ => Coat.Foot, start: 0.4f);
                            }
                        break;
                    }
                    case Foot.Paw:
                    case Foot.Hand:
                        if (Lod > 0) break;
                        for (int k = 0; k < 4; k++)
                        {
                            // Four in an arc, the middle two ahead.
                            float u = (k - 1.5f) / 1.5f, ahead = (1 - u * u) * toe.X * 0.45f;
                            Vector3 at = new(tip.X + side * 0.04f * toe.Y + u * toe.Y * 1.5f, toe.Z * 0.94f, tip.Z - toe.X * 0.55f + ahead);
                            Vector3 way = Vector3.Normalize(new Vector3(u * 0.22f, -0.12f, 1));
                            uint c = Coat.At(new Spot(hind ? Kind.Hind : Kind.Fore, 1, 0, 1, 4, at, Vector3.UnitZ));
                            Stick(row, 3.9f, [at, at + way * toe.X * 0.6f], [toe.Z, toe.Z * 0.92f], 5, s => Tint.Scale(c, 1 - 0.12f * s), Legs[i].Skin, toe.Y / toe.Z * 0.92f,
                                  end: 0.9f, start: 0.6f, hair: Form.Hair * 2);
                            if (Form.Claws > 0)
                            {
                                float l = Form.Claws * h;
                                Vector3 root = at + way * (toe.X * 0.62f + toe.Z * 0.65f) + new Vector3(0, toe.Z * 0.15f, 0);
                                Stick(row, 3.9f, [root, root + way * l * 0.6f + new Vector3(0, -l * 0.1f, 0), root + way * l + new Vector3(0, -MathF.Min(l * 0.55f, root.Y * 0.95f), 0)],
                                      [toe.Z * 0.24f, toe.Z * 0.18f, 0.001f], 4, _ => Coat.Foot, end: 0.1f, start: 0.3f);
                            }
                        }
                        break;
                    case Foot.Pad:
                    {
                        // Two broad toes on one cushion.
                        foreach (float half in (ReadOnlySpan<float>)[1, -1])
                        {
                            Vector3 at = new(tip.X + half * toe.Y * 0.36f, toe.Z * 0.48f, tip.Z - toe.X * 0.48f);
                            uint c = Coat.Lower;
                            Stick(row, 3.9f, [at, at + new Vector3(half * toe.Y * 0.03f, 0, toe.X * 0.30f), at + new Vector3(half * toe.Y * 0.08f, -toe.Z * 0.12f, toe.X * 0.72f)], [toe.Z * 0.40f, toe.Z * 0.48f, toe.Z * 0.34f], Lod == 0 ? 6 : 5, _ => c, KitMaterial.Fur,
                                  toe.Y / toe.Z, end: 0.6f, start: 0.7f);
                            if (Lod == 0)
                            {
                                Vector3 nail = at + new Vector3(half * toe.Y * 0.09f, toe.Z * 0.02f, toe.X * 0.86f);
                                Stick(row, 3.9f, [nail, nail + new Vector3(0, -toe.Z * 0.18f, toe.X * 0.20f)], [toe.Z * 0.17f, toe.Z * 0.08f], 5, _ => Coat.Foot, flat: 1.8f);
                            }
                        }
                        break;
                    }
                    case Foot.Pillar:
                        if (Lod > 0) break;
                        for (int k = 0; k < Form.Nails; k++)
                        {
                            float u = Form.Nails == 1 ? 0 : (k / (Form.Nails - 1f) - 0.5f) * 1.9f;
                            Blot(Legs[i], Legs[i].Last - 0.35f, u, toe.Z * 0.5f, toe.Y * 0.5f, Coat.Foot, 7, 0.008f, 0, KitMaterial.Skin, Tint.Scale(Coat.Foot, 1.15f));
                        }
                        break;
                }
            }
        }
    }
}
