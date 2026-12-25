using System.Numerics;
using System.Runtime.InteropServices;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What a corner of a person is made of; the shader has a branch for each. Kit is any <see cref="KitMaterial"/>.</summary>
public enum PersonStuff : byte { Skin, Eye, Hair, Fringe, Wool, Linen, Leather, Fur, Mail, Steel, Quilt, Silk, Brass, Straw, Kit }

/// <summary>One corner as the graphics card gets it.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PersonVertex
{
    public Vector3 At;
    public sbyte Nx, Ny, Nz;
    /// <summary>How much sky it sees, 255 for all.</summary>
    public byte Open;
    public ushort U, V;
    /// <summary>Metres along and across the weave.</summary>
    public Half X, Y;
    public byte B0, B1, B2, B3, W0, W1, W2, W3;
    public byte Stuff, Layer, Tint, Flags;
    public const int Size = 36;
}

/// <summary>Everything one person is made of in one piece, so that it takes one call to draw.</summary>
public sealed class PersonMesh
{
    public PersonVertex[] Vertices = [];
    /// <summary>Triangles for close by and for a little further off, over the same corners.</summary>
    public ushort[] Near = [], Low = [];
    /// <summary>0xBBGGRR; a corner's Tint says which.</summary>
    public uint[] Tints = [];
}

/// <summary>Puts parts together into one mesh.</summary>
internal sealed class PersonStitcher(PersonRig rig, int body)
{
    private readonly List<PersonVertex> _corners = new(24000);
    private readonly List<ushort> _near = new(90000), _low = new(30000);
    private readonly List<uint> _tints = [];
    /// <summary>Corners of what is turned in at the rims: that looks along the cloth, and nothing lies under it.</summary>
    private readonly List<bool> _rim = new(24000);
    private readonly float _scale = rig.ScaleOf(body);

    /// <summary>Places of this person's own face, in the numbering that hair, beards and hats are fitted to.</summary>
    public Vector3[] Face = [];

    public byte Tint(uint colour)
    {
        colour &= 0xFFFFFF;
        int at = _tints.IndexOf(colour);
        if (at < 0) { at = _tints.Count; _tints.Add(colour); }
        return (byte)at;
    }

    /// <summary>What a corner is made of: <paramref name="Layer"/> is which picture (of a skin, of hair, of folds; 255 for none), <paramref name="Flags"/> whatever else the shader wants to know of it.</summary>
    internal readonly record struct Of(PersonStuff Stuff, byte Layer, byte Tint, byte Flags = 0);

    /// <summary>What a piece is made of, given its number and a place on it in metres of somebody 1.7 m tall, which may be moved; null to leave it off.</summary>
    internal delegate Of? Cut(int piece, ref Vector3 at);

    public void Add(PersonAssets.Part part, Of of, float grow = 0) => Add(part, (int _, ref Vector3 _) => of, grow);

    /// <param name="grow">Metres to put it further out.</param>
    /// <param name="off">For what hangs on a face, by height: how much of its distance from the skin it keeps. Hair under a hat has none.</param>
    /// <param name="roots">For a face, how much hair shows in the skin of the scalp and of the beard.</param>
    public void Add(PersonAssets.Part part, Cut cut, float grow = 0, Func<float, float>? off = null, Vector2 roots = default)
    {
        Vector3[] at;
        if (part.Of.Length > 0 && part.Kind == "face")
        {
            at = new Vector3[part.Of.Length];
            for (int i = 0; i < at.Length; i++) at[i] = Face[part.Of[i]];
        }
        else if (part.On.Length > 0)
        {
            at = new Vector3[part.Off.Length];
            for (int i = 0; i < at.Length; i++) at[i] = PersonAssets.Hung(part, Face, i, off?.Invoke(part.High[i]) ?? 1);
        }
        else if (part.At.Length > body && part.At[body] is { } made) at = made;
        else return;

        var normal = new Vector3[at.Length];
        for (int t = 0; t < part.Tri.Length; t += 3)
        {
            int a = part.Place[part.Tri[t]], b = part.Place[part.Tri[t + 1]], c = part.Place[part.Tri[t + 2]];
            Vector3 n = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
            normal[a] += n;
            normal[b] += n;
            normal[c] += n;
        }
        (byte[] bones, byte[] share) = part.At.Length > 0 ? rig.Hang(part, body) : (part.Bones, part.Share);

        if (_corners.Count + part.Place.Length > ushort.MaxValue) return;
        var number = new int[part.Place.Length];
        for (int i = 0; i < part.Place.Length; i++)
        {
            int p = part.Place[i];
            Vector3 n = normal[p].LengthSquared() > 0 ? Vector3.Normalize(normal[p]) : Vector3.UnitY, place = (at[p] + n * grow) * _scale;
            int piece = part.Piece.Length > 0 ? part.Piece[i] : 0;
            if (cut(piece, ref place) is not { } of) { number[i] = -1; continue; }
            number[i] = _corners.Count;
            var v = new PersonVertex
            {
                At = place, Nx = (sbyte)MathF.Round(n.X * 127), Ny = (sbyte)MathF.Round(n.Y * 127), Nz = (sbyte)MathF.Round(n.Z * 127),
                // What is turned in is seen at the rim, where the light is.
                Open = piece == PersonPiece.Turned ? (byte)225 : part.Open.Length > 0 ? part.Open[p] : (byte)255, U = part.Uv[i * 2], V = part.Uv[i * 2 + 1],
                B0 = bones[p * 4], B1 = bones[p * 4 + 1], B2 = bones[p * 4 + 2], B3 = bones[p * 4 + 3],
                W0 = share[p * 4], W1 = share[p * 4 + 1], W2 = share[p * 4 + 2], W3 = share[p * 4 + 3],
                Stuff = (byte)of.Stuff, Layer = of.Layer, Tint = of.Tint, Flags = of.Flags
            };
            if (part.Metres.Length > 0) (v.X, v.Y) = (part.Metres[i * 2], part.Metres[i * 2 + 1]);
            if (part.Kind == "face") (v.X, v.Y) = ((Half)((float)v.X * roots.X), (Half)((float)v.Y * roots.Y));
            _corners.Add(v);
            _rim.Add(piece == PersonPiece.Turned);
        }
        void Triangles(ushort[] from, List<ushort> to)
        {
            for (int t = 0; t < from.Length; t += 3)
            {
                int a = number[from[t]], b = number[from[t + 1]], c = number[from[t + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                to.Add((ushort)a);
                to.Add((ushort)b);
                to.Add((ushort)c);
            }
        }
        Triangles(part.Tri, _near);
        Triangles(part.Low, _low);
    }

    /// <summary>How many corners there are so far.</summary>
    public int Count => _corners.Count;

    /// <summary>
    /// Pushes whatever was put on before the corner <paramref name="outer"/> in under what was put on from there. Every
    /// garment was draped over the bare body or one other, and here they are worn in any order: where two lie closer than
    /// cloth is thick, the inner one would show through. It is covered there, so nobody sees that it has given way.
    /// What is well inside, away from every edge one could look in at, is left out altogether: then it cannot come through
    /// in a movement either.
    /// </summary>
    /// <param name="head">For what is worn on a head: that was fitted to the face already, whose skin stays where it is, or is left out.</param>
    /// <param name="shoulders">Whether it comes down over the shoulders: what is worn there gives way to it as to a coat.</param>
    /// <param name="beside">How far outside its edges things still give way: cloth that comes out under a hem does, but not all round a belt.</param>
    /// <param name="reach">How far out of the other a place can be and still belong under it, metres.</param>
    /// <param name="ears">Whether ears that stand out through it are left out; a kerchief is tied behind them.</param>
    public void Tuck(int outer, bool head, bool shoulders, float beside, float reach = 0.045f, float under = 0.006f, bool ears = true)
    {
        int count = _corners.Count - outer;
        if (count < 3 || outer == 0) return;
        Span<PersonVertex> all = CollectionsMarshal.AsSpan(_corners);
        Vector3 low = new(9), high = new(-9);
        for (int i = outer; i < all.Length; i++)
        {
            low = Vector3.Min(low, all[i].At);
            high = Vector3.Max(high, all[i].At);
        }
        float cell = MathF.Max(0.05f, reach);
        low -= new Vector3(cell);
        int nx = (int)((high.X - low.X) / cell) + 2, ny = (int)((high.Y - low.Y) / cell) + 2, nz = (int)((high.Z - low.Z) / cell) + 2;
        (int X, int Y, int Z) Cell(Vector3 p) => ((int)MathF.Floor((p.X - low.X) / cell), (int)MathF.Floor((p.Y - low.Y) / cell), (int)MathF.Floor((p.Z - low.Z) / cell));
        var first = new int[nx * ny * nz + 1];
        for (int i = outer; i < all.Length; i++)
        {
            var (x, y, z) = Cell(all[i].At);
            first[(z * ny + y) * nx + x + 1]++;
        }
        for (int i = 1; i < first.Length; i++) first[i] += first[i - 1];
        var order = new int[count];
        var next = (int[])first.Clone();
        for (int i = outer; i < all.Length; i++)
        {
            var (x, y, z) = Cell(all[i].At);
            order[next[(z * ny + y) * nx + x]++] = i;
        }

        (byte[] rings, int[] place, int[] faceStart, int[] faces) = Lie(outer);
        bool[] hidden = new bool[outer], ear = new bool[outer];
        Vector3 earAt = rig.Joint(body, "head") + new Vector3(0.055f, -0.012f, 0.02f);
        Span<(int Bone, float Share)> goes = stackalloc (int, float)[12];
        bool Hangs(in PersonVertex v) => v.B0 >= rig.FirstSkirt && v.W0 > 0 || v.B1 >= rig.FirstSkirt && v.W1 > 0 || v.B2 >= rig.FirstSkirt && v.W2 > 0 || v.B3 >= rig.FirstSkirt && v.W3 > 0;
        static Vector3 Normal(in PersonVertex v) => new Vector3(v.Nx, v.Ny, v.Nz) / 127;
        for (int i = 0; i < outer; i++)
        {
            ref PersonVertex v = ref all[i];
            if ((PersonStuff)v.Stuff is PersonStuff.Eye or PersonStuff.Hair or PersonStuff.Fringe or PersonStuff.Kit) continue;
            bool skin = v.Stuff == (byte)PersonStuff.Skin, face = head && skin && rig.IsHead(v.B0);
            if (head && !shoulders && v.At.Y < rig.Throat(body) + 0.04f) continue;
            // And no collar pulls at a chin or an ear.
            if (!head && skin && rig.IsHead(v.B0)) continue;
            var (cx, cy, cz) = Cell(v.At);
            if (cx < -1 || cy < -1 || cz < -1 || cx > nx || cy > ny || cz > nz) continue;
            float best = reach * reach * 1.4f;
            int at = -1;
            for (int z = Math.Max(0, cz - 1); z <= Math.Min(nz - 1, cz + 1); z++)
                for (int y = Math.Max(0, cy - 1); y <= Math.Min(ny - 1, cy + 1); y++)
                    for (int x = Math.Max(0, cx - 1); x <= Math.Min(nx - 1, cx + 1); x++)
                        for (int k = first[(z * ny + y) * nx + x], to = first[(z * ny + y) * nx + x + 1]; k < to; k++)
                        {
                            if (_rim[order[k]]) continue;
                            float d2 = Vector3.DistanceSquared(all[order[k]].At, v.At);
                            if (d2 < best) (best, at) = (d2, order[k]);
                        }
            if (at < 0) continue;
            // The face it lies under, of those about the nearest corner, and where on that.
            (float d, Vector3 on, Vector3 w, int f) face_ = (float.MaxValue, default, default, -1);
            for (int k = faceStart[place[at - outer]]; k < faceStart[place[at - outer] + 1]; k++)
            {
                int t = faces[k];
                if (_rim[_near[t]] || _rim[_near[t + 1]] || _rim[_near[t + 2]]) continue;
                (Vector3 on, Vector3 w) = Closest(v.At, all[_near[t]].At, all[_near[t + 1]].At, all[_near[t + 2]].At);
                float d = Vector3.DistanceSquared(on, v.At);
                if (d < face_.d) face_ = (d, on, w, t);
            }
            if (face_.f < 0) continue;
            ref PersonVertex a = ref all[_near[face_.f]], b = ref all[_near[face_.f + 1]], c = ref all[_near[face_.f + 2]];
            int inward = Math.Min(rings[_near[face_.f] - outer], Math.Min(rings[_near[face_.f + 1] - outer], rings[_near[face_.f + 2] - outer]));
            bool edge = inward < 3;
            // At a rim the corners look half inward already, for the sake of the light.
            Vector3 n = Vector3.Normalize(edge ? Vector3.Cross(b.At - a.At, c.At - a.At) : Normal(a) * face_.w.X + Normal(b) * face_.w.Y + Normal(c) * face_.w.Z);
            // What is turned in at the edge of an inner garment looks away from its cloth, and goes under with it all the same.
            // Two skirts that hang one before the other do so however either is folded.
            bool hang = Hangs(v) && Hangs(a);
            if (!_rim[i] && !face && Vector3.Dot(n, Normal(v)) < (hang ? -0.2f : 0.3f)) continue;
            float over = Vector3.Dot(v.At - face_.on, n);
            // Beside it is only what is past its edge: in a deep fold the way to the nearest face and the smooth normal there are far apart.
            bool within = inward > 0 && !skin;
            float aside = within ? 0 : MathF.Sqrt(MathF.Max(0, face_.d - over * over));
            // A strap presses skin in by no more than a finger.
            if (over > MathF.Min(reach, skin && a.Layer == 255 ? 0.010f : skin || rig.IsArm(v.B0) ? 0.045f : 0.08f) || aside > beside) continue;
            // An ear that stands out through a wimple is under it all the same, however near its edge.
            ear[i] = ears && face && over > -0.001f && aside < 0.012f && MathF.Abs(n.X) > 0.4f && v.At.Y > earAt.Y && MathF.Abs(v.At.X) > earAt.X && v.At.Z < earAt.Z;
            // A belt goes with the hips and a cloak with the wind: what is more than a hand inside is not worth a belt that comes out through it.
            ear[i] |= v.Layer == 255 && (PersonStuff)v.Stuff is PersonStuff.Leather or PersonStuff.Brass && !skin && inward > 0 && aside < 0.012f;
            // Sleeves are rolled up, and what is under the roll is seen; of arms the outfit knows how much to leave.
            hidden[i] = (!edge || hang && inward > 0 || !skin && inward > 1 && v.At.Y > rig.Throat(body) - 0.35f) && aside < 0.012f && !(skin && MathF.Abs(v.At.X) > 0.2f);
            // What comes out from under a rim is still a little below it there, and higher the further it goes.
            // Skirts have folds, and a face from fold to fold cuts through the hollow between them: they go further in.
            float down = (hang ? 0.026f : a.Layer == 255 ? 0.001f : _rim[i] || skin ? under + 0.004f : under) - 0.7f * MathF.Max(0, aside - 0.004f);
            if (face) continue;
            if (over >= -down) v.At = within ? face_.on - n * down : v.At - n * (over + down);
            // Of what is deeper in only a skirt goes along: it would come through its apron with the first step.
            else if (!hang) continue;
            // A strap lies on a neck and does not carry it.
            if (aside > 0.012f || skin && a.Layer == 255) continue;
            // It also moves with what lies on it; but an arm goes its own way under a cape.
            if (rig.IsArm(v.B0) && !rig.IsArm(a.B0)) continue;
            int used = 0;
            Mix(goes, ref used, a, face_.w.X);
            Mix(goes, ref used, b, face_.w.Y);
            Mix(goes, ref used, c, face_.w.Z);
            goes[..used].Sort((x, y) => y.Share.CompareTo(x.Share));
            while (used < 4) goes[used++] = (0, 0);
            float sum = goes[0].Share + goes[1].Share + goes[2].Share + goes[3].Share;
            (v.B1, v.B2, v.B3) = ((byte)goes[1].Bone, (byte)goes[2].Bone, (byte)goes[3].Bone);
            (v.W1, v.W2, v.W3) = ((byte)(goes[1].Share / sum * 255), (byte)(goes[2].Share / sum * 255), (byte)(goes[3].Share / sum * 255));
            (v.B0, v.W0) = ((byte)goes[0].Bone, (byte)(255 - v.W1 - v.W2 - v.W3));
        }
        LeaveOut(_near, hidden, ear);
        LeaveOut(_low, hidden, ear);
    }

    private static void Mix(Span<(int Bone, float Share)> goes, ref int used, in PersonVertex v, float share)
    {
        Mix(goes, ref used, v.B0, v.W0 * share);
        Mix(goes, ref used, v.B1, v.W1 * share);
        Mix(goes, ref used, v.B2, v.W2 * share);
        Mix(goes, ref used, v.B3, v.W3 * share);
    }

    private static void Mix(Span<(int Bone, float Share)> goes, ref int used, int bone, float share)
    {
        if (share <= 0) return;
        for (int i = 0; i < used; i++)
            if (goes[i].Bone == bone) { goes[i].Share += share; return; }
        goes[used++] = (bone, share);
    }

    /// <summary>The place on a triangle nearest to another, and how much of each corner is in it.</summary>
    private static (Vector3 On, Vector3 Share) Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d00 = ab.LengthSquared(), d01 = Vector3.Dot(ab, ac), d11 = ac.LengthSquared(), d20 = Vector3.Dot(ap, ab), d21 = Vector3.Dot(ap, ac), all = d00 * d11 - d01 * d01;
        if (all > 1e-14f)
        {
            float v = (d11 * d20 - d01 * d21) / all, w = (d00 * d21 - d01 * d20) / all;
            if (v >= 0 && w >= 0 && v + w <= 1) return (a + ab * v + ac * w, new Vector3(1 - v - w, v, w));
        }
        // Beside it: the nearest place on its three sides.
        static (float D, float T) Side(Vector3 p, Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float t = Math.Clamp(Vector3.Dot(p - from, way) / MathF.Max(way.LengthSquared(), 1e-14f), 0, 1);
            return (Vector3.DistanceSquared(p, from + way * t), t);
        }
        (float D, float T) x = Side(p, a, b), y = Side(p, b, c), z = Side(p, c, a);
        Vector3 share = x.D <= y.D && x.D <= z.D ? new(1 - x.T, x.T, 0) : y.D <= z.D ? new(0, 1 - y.T, y.T) : new(z.T, 0, 1 - z.T);
        return (a * share.X + b * share.Y + c * share.Z, share);
    }

    /// <summary>Takes out triangles of which every corner is hidden, or any is of an ear.</summary>
    private static void LeaveOut(List<ushort> triangles, bool[] hidden, bool[] ear)
    {
        bool Gone(int i) => i < hidden.Length && hidden[i];
        bool Ear(int i) => i < ear.Length && ear[i];
        int to = 0;
        for (int t = 0; t < triangles.Count; t += 3)
        {
            if (Gone(triangles[t]) && Gone(triangles[t + 1]) && Gone(triangles[t + 2]) || Ear(triangles[t]) || Ear(triangles[t + 1]) || Ear(triangles[t + 2])) continue;
            for (int k = 0; k < 3; k++) triangles[to++] = triangles[t + k];
        }
        triangles.RemoveRange(to, triangles.Count - to);
    }

    /// <summary>
    /// How the cloth from the corner <paramref name="outer"/> on hangs together: for every corner how many faces it is from
    /// where that ends, 3 for that and more, and which place it is; and for every place the faces round it.
    /// </summary>
    private (byte[] Inward, int[] Place, int[] FaceStart, int[] Faces) Lie(int outer)
    {
        // Corners that differ only in the picture are one place.
        var places = new Dictionary<Vector3, int>(_corners.Count - outer);
        var place = new int[_corners.Count - outer];
        for (int i = 0; i < place.Length; i++)
            if (!places.TryGetValue(_corners[outer + i].At, out place[i])) places.Add(_corners[outer + i].At, place[i] = places.Count);
        var sides = new Dictionary<(int, int), int>(place.Length * 3);
        int from = 0;
        while (from < _near.Count && _near[from] < outer) from += 3;
        for (int t = from; t < _near.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = place[_near[t + k] - outer], b = place[_near[t + (k + 1) % 3] - outer];
                CollectionsMarshal.GetValueRefOrAddDefault(sides, (Math.Min(a, b), Math.Max(a, b)), out _)++;
            }
        var inward = new byte[places.Count];
        Array.Fill(inward, (byte)3);
        foreach (((int a, int b), int count) in sides)
            if (count == 1) inward[a] = inward[b] = 0;
        for (int i = 0; i < place.Length; i++)
            // Belts and straps, which have no folds, are nothing one can be well inside of.
            if (_rim[outer + i] || _corners[outer + i].Layer == 255) inward[place[i]] = 0;
        for (byte ring = 1; ring < 3; ring++)
            foreach ((int a, int b) in sides.Keys)
            {
                if (inward[a] == ring - 1) inward[b] = Math.Min(inward[b], ring);
                if (inward[b] == ring - 1) inward[a] = Math.Min(inward[a], ring);
            }
        var start = new int[places.Count + 1];
        for (int t = from; t < _near.Count; t++) start[place[_near[t] - outer] + 1]++;
        for (int i = 1; i < start.Length; i++) start[i] += start[i - 1];
        var faces = new int[_near.Count - from];
        var next = (int[])start.Clone();
        for (int t = from; t < _near.Count; t++) faces[next[place[_near[t] - outer]]++] = t - t % 3;
        return (Array.ConvertAll(place, p => inward[p]), place, start, faces);
    }

    /// <summary>Something out of the kit that one bone carries.</summary>
    /// <param name="at">Where it goes from where it is, metres of somebody 1.7 m tall.</param>
    public void Add(KitMesh mesh, int bone, Vector3 at)
    {
        int first = _corners.Count;
        if (first + mesh.Vertices.Count > ushort.MaxValue) return;
        _rim.AddRange(Enumerable.Repeat(false, mesh.Vertices.Count));
        foreach (KitVertex k in mesh.Vertices)
            _corners.Add(new PersonVertex
            {
                At = k.Position + at, Nx = (sbyte)MathF.Round(k.Normal.X * 127), Ny = (sbyte)MathF.Round(k.Normal.Y * 127), Nz = (sbyte)MathF.Round(k.Normal.Z * 127), Open = 240,
                X = (Half)k.Uv.X, Y = (Half)k.Uv.Y, B0 = (byte)bone, W0 = 255, Stuff = (byte)PersonStuff.Kit, Layer = (byte)k.Material, Tint = Tint(k.Tint)
            });
        foreach (uint t in mesh.Indices)
        {
            _near.Add((ushort)(first + t));
            _low.Add((ushort)(first + t));
        }
    }

    public PersonMesh Done() => new() { Vertices = [.. _corners], Near = [.. _near], Low = [.. _low], Tints = [.. _tints] };
}
