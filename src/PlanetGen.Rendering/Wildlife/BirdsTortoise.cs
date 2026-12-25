using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The tortoise: a domed shell of raised plates, a neck that reaches out, and legs like pillars.</summary>
internal static partial class Birds
{
    /// <param name="Long">Half the length of the shell; Wide and High go with it, all in metres.</param>
    private sealed record Shell(float Long, float Wide, float High, float Head, float Leg, float Eye, uint Plate, uint Middle, uint Seam, uint Hide, float Scale);

    // Outlines of the plates on the shell laid out flat: ahead and to the left, 1 is the rim. The front half and the
    // left side; the others are mirror images.
    private static readonly Vector2[] MiddlePlate = [new(-.17f, -.19f), new(-.17f, .19f), new(0, .28f), new(.17f, .19f), new(.17f, -.19f), new(0, -.28f)];
    private static readonly Vector2[] NextPlate = [new(.17f, -.19f), new(.17f, .19f), new(.335f, .28f), new(.50f, .19f), new(.50f, -.19f), new(.335f, -.28f)];
    private static readonly Vector2[] EndPlate = [new(.50f, -.19f), new(.50f, .19f), new(.65f, .26f), new(.757f, .26f), new(.80f, 0), new(.757f, -.26f), new(.65f, -.26f)];
    private static readonly Vector2[] SidePlate = [new(0, .28f), new(0, .80f), new(.21f, .772f), new(.40f, .693f), new(.335f, .28f), new(.17f, .19f)];
    private static readonly Vector2[] ShoulderPlate = [new(.335f, .28f), new(.40f, .693f), new(.60f, .53f), new(.757f, .26f), new(.65f, .26f), new(.50f, .19f)];

    private static KitMesh Tortoise(int who, int lod, Motion motion, float phase, float stride)
    {
        Shell f = who switch
        {
            0 => new(.29f, .215f, .235f, .100f, .046f, .0075f, Rgb(.62f, .49f, .27f), Rgb(.80f, .67f, .38f), Rgb(.24f, .19f, .13f), Rgb(.58f, .52f, .40f), .86f),
            1 => new(.32f, .225f, .235f, .112f, .052f, .0078f, Rgb(.56f, .43f, .24f), Rgb(.74f, .60f, .34f), Rgb(.21f, .17f, .12f), Rgb(.60f, .53f, .40f), 1),
            2 => new(.29f, .220f, .250f, .102f, .047f, .0075f, Rgb(.42f, .35f, .22f), Rgb(.82f, .70f, .36f), Rgb(.15f, .13f, .10f), Rgb(.47f, .43f, .34f), .92f),
            _ => new(.29f, .245f, .215f, .150f, .050f, .0125f, Rgb(.72f, .60f, .34f), Rgb(.48f, .36f, .20f), Rgb(.26f, .20f, .13f), Rgb(.66f, .58f, .42f), .30f)
        };
        stride /= f.Scale;
        var m = new BirdMesh("Tortoise") { Grain = who == 3 ? 4.5f : 1.7f };
        float a = MathF.Tau * phase;
        bool goes = motion == Motion.Walk, eats = motion == Motion.Feed;

        // The shell is carried over the feet, rocking from one side to the other.
        float under = goes ? .105f + .004f * MathF.Cos(2 * a) : .080f + .0015f * MathF.Sin(a);
        Matrix4x4 size = Matrix4x4.CreateScale(f.Scale);
        Matrix4x4 shell = Matrix4x4.CreateRotationX(Rad(eats ? 4 : -1.5f)) * Matrix4x4.CreateRotationZ(Rad(goes ? 2.6f * MathF.Sin(a + .5f) : 0)) * Matrix4x4.CreateTranslation(0, under, 0);
        m.Frame = shell * size;
        DrawShell(m, f, lod);

        float down = eats ? Keyed([.78f, 1, .94f, 1, 1, .96f, 1, .82f], phase) : 0, look = goes ? 0 : Keyed([0, .3f, 1, 1, .8f, .2f, -.5f, -.4f], phase);
        DrawNeck(m, f, lod, goes ? new(.115f, 4, -4) : eats ? Reaching(f, under, down) : new(.10f + .012f * look, 16 + 4 * look, 2), eats ? 5 * MathF.Sin(a) : 18 * look,
                 eats ? Keyed([10, 0, 12, 0, 0, 12, 0, 12], phase) : 0);
        m.Skin = KitMaterial.Reptile;
        Vector3 stub = new(0, .035f, -f.Long * .82f);
        if (lod < 2) m.Rod([stub, stub + new Vector3(.006f * MathF.Sin(a), -.030f, -.075f), stub + new Vector3(.012f * MathF.Sin(a), -.062f, -.105f)], [.024f, .014f, 0], lod == 0 ? 5 : 3, _ => f.Hide, sharpEnd: true);

        m.Frame = size;
        for (int i = 0; i < 4; i++)
        {
            bool fore = i < 2;
            int sign = i % 2 == 0 ? 1 : -1;
            Vector3 root = Vector3.Transform(new Vector3(sign * f.Wide * .56f, .060f, f.Long * (fore ? .58f : -.56f)), shell);
            Vector3 foot = new(sign * f.Wide * (fore ? .86f : .74f), 0, f.Long * (fore ? .72f : -.62f));
            float bent = 0;
            if (goes)
            {
                // One foot after the other, three always on the ground.
                var (ahead, through, stance) = Limbs.Step(phase + (i switch { 0 => .75f, 1 => .25f, 2 => 0, _ => .5f }), stride, .75f);
                foot.Z += ahead;
                foot.Y = .034f * MathF.Sin(MathF.PI * through);
                bent = through > 0 ? 28 * (1 - through) : 20 * Smooth(.7f, 1, stance);
            }
            DrawPillar(m, f, root, foot, sign, fore, bent, lod);
        }
        return m.Mesh;
    }

    /// <summary>From the shell laid out flat to its dome: steep at the sides, flaring a little at the rim.</summary>
    private static Vector3 OnShell(Shell f, Vector2 at, float lift)
    {
        float r = MathF.Min(1, at.Length()), angle = r * MathF.PI / 2;
        Vector2 way = r > 1e-4f ? at / at.Length() : default;
        float wide = MathF.Pow(MathF.Sin(angle), .84f) + .045f * Smooth(.80f, 1, r), high = MathF.Pow(MathF.Max(0, MathF.Cos(angle)), 1.25f);
        Vector3 p = new(way.Y * wide * f.Wide, .055f + high * f.High, way.X * wide * f.Long);
        Vector3 n = Vector3.Normalize(new Vector3(p.X / (f.Wide * f.Wide), (p.Y - .055f) / (f.High * f.High) + .3f, p.Z / (f.Long * f.Long)));
        return p + n * lift;
    }

    private static void DrawShell(BirdMesh m, Shell f, int lod)
    {
        m.Skin = KitMaterial.Skin;
        if (lod == 0)
        {
            Plate(MiddlePlate);
            for (int end = -1; end <= 1; end += 2)
            {
                Plate(Turned(NextPlate, end, 1));
                Plate(Turned(EndPlate, end, 1));
                for (int side = -1; side <= 1; side += 2)
                {
                    Plate(Turned(SidePlate, end, side));
                    Plate(Turned(ShoulderPlate, end, side));
                }
            }
        }
        else
        {
            int around = lod == 1 ? 12 : 7;
            float[] at = lod == 1 ? [.86f, .55f, .25f] : [.86f, .5f];
            var dome = new Vector3[(at.Length + 1) * (around + 1)];
            for (int r = 0; r <= at.Length; r++)
            for (int c = 0; c <= around; c++) dome[r * (around + 1) + c] = OnShell(f, r == at.Length ? default : Round(c / (float)around) * at[r], .006f);
            m.Patch(at.Length + 1, around + 1, dome, (r, c) => new Vector2(r * .1f, c * .1f) * m.Grain, (r, c) => r == 0 ? f.Seam : (r + c) % 2 == 0 ? f.Plate : f.Middle, closed: true, pointEnd: true);
        }

        // The rim: a ring of small plates, dark at their seams, then in under it and across the belly.
        int belly = lod == 0 ? 20 : lod == 1 ? 12 : 7, each = lod == 0 ? 3 : 1, rim = belly * each;
        float inner = lod == 0 ? .74f : .84f;
        var p = new Vector3[2 * (rim + 1)];
        for (int c = 0; c <= rim; c++)
        {
            // Its lower edge is straight from seam to seam, like that of the belly it meets.
            float t = (c % each) switch { 0 => 0, 1 => .14f, _ => .86f };
            Vector2 from = Round(c / each / (float)belly), to = Round((c / each + 1) / (float)belly), way = Vector2.Normalize(Vector2.Lerp(from, to, t));
            p[c] = Vector3.Lerp(OnShell(f, from, 0), OnShell(f, to, 0), t) - new Vector3(0, .010f, 0);
            p[rim + 1 + c] = OnShell(f, way * inner, -.008f);
        }
        m.Patch(2, rim + 1, p, (r, c) => new Vector2(r * .06f, c * .04f) * m.Grain, (r, c) => lod > 0 ? Tint.Mix(f.Plate, f.Seam, .4f) : c % each == 0 ? f.Seam : r == 0 ? f.Plate : f.Middle, closed: true);
        var q = new Vector3[(lod == 0 ? 4 : 3) * (belly + 1)];
        int rows = q.Length / (belly + 1);
        for (int c = 0; c <= belly; c++)
        {
            Vector2 way = Round(c / (float)belly);
            Vector3 edge = OnShell(f, way * 1.0f, 0);
            q[belly + 1 + c] = new Vector3(edge.X * .74f, 0, edge.Z * .80f);
            q[(rows - 1) * (belly + 1) + c] = edge - new Vector3(0, .010f, 0);
            if (rows == 4) q[2 * (belly + 1) + c] = new Vector3(edge.X * .90f, .016f, edge.Z * .88f);
        }
        uint pale = Tint.Mix(f.Middle, f.Hide, .4f);
        m.Patch(rows, belly + 1, q, (r, c) => new Vector2(r * .1f, c * .08f) * m.Grain, (r, _) => r == rows - 1 ? f.Seam : pale, closed: true, pointStart: true);

        static Vector2 Round(float t) => new(MathF.Cos(MathF.Tau * t), MathF.Sin(MathF.Tau * t));

        static Vector2[] Turned(Vector2[] plate, int end, int side) => [.. plate.Select(v => new Vector2(v.X * end, v.Y * side))];

        // One plate: a dark edge, a ring that rises, and a middle that is worn smooth.
        void Plate(Vector2[] edge)
        {
            float area = 0;
            for (int i = 0; i < edge.Length; i++) area += edge[i].X * edge[(i + 1) % edge.Length].Y - edge[(i + 1) % edge.Length].X * edge[i].Y;
            if (area < 0) edge = [.. edge.Reverse()];
            Vector2 centre = edge.Aggregate(Vector2.Zero, (s, v) => s + v) / edge.Length;
            int n = edge.Length;
            var v = new Vector3[4 * (n + 1)];
            for (int r = 0; r < 4; r++)
            for (int c = 0; c <= n; c++)
                v[r * (n + 1) + c] = OnShell(f, Vector2.Lerp(edge[c % n], centre, r switch { 0 => 0, 1 => .20f, 2 => .62f, _ => 1 }), r switch { 0 => 0, 1 => .006f, 2 => .013f, _ => .014f });
            m.Patch(4, n + 1, v, (r, c) => (r == 3 ? centre : Vector2.Lerp(edge[c % n], centre, r * .3f)) * (.35f * m.Grain), (r, _) => r switch { 0 => f.Seam, 1 => Tint.Mix(f.Plate, f.Seam, .25f), 2 => f.Middle, _ => Tint.Mix(f.Plate, f.Seam, .35f) },
                    closed: true, pointEnd: true);
        }
    }

    /// <summary>The neck and the head bent so far that the mouth is at the ground when down is 1.</summary>
    private static Vector3 Reaching(Shell f, float under, float down)
    {
        const float far = .150f, head = -38;
        // The shell is tipped forward, which brings the neck lower.
        float drop = .010f + MathF.Sin(Rad(4)) * (f.Long * .84f + far + f.Head) - under - .074f - f.Head * (MathF.Sin(Rad(head)) - .14f);
        return Vector3.Lerp(new(.12f, -10, -18), new(far, MathF.Asin(Math.Clamp(drop / far, -.95f, 0)) * 180 / MathF.PI, head), down);
    }

    /// <param name="neck">How far it is out, the slope of the neck, and that of the head.</param>
    private static void DrawNeck(BirdMesh m, Shell f, int lod, Vector3 neck, float turn, float gape)
    {
        float n = Rad(neck.Y), h = Rad(neck.Z), side = Rad(turn), l = f.Head;
        Vector3 from = new(0, .066f, f.Long * .70f), way = new(MathF.Sin(side * .5f) * MathF.Cos(n), MathF.Sin(n), MathF.Cos(side * .5f) * MathF.Cos(n)), out0 = from + new Vector3(0, .008f, f.Long * .14f);
        Vector3 skull = out0 + way * neck.X, ahead = new(MathF.Sin(side) * MathF.Cos(h), MathF.Sin(h), MathF.Cos(side) * MathF.Cos(h));
        Vector3 left = new(MathF.Cos(side), 0, -MathF.Sin(side)), up = Vector3.Cross(ahead, left);
        uint pale = Tint.Mix(f.Hide, Rgb(.90f, .82f, .62f), .45f), beak = Tint.Scale(f.Hide, .55f);
        BirdSlice Neck(Vector3 at, float r) => new(at, Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way)), Vector3.Cross(way, Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way))), r, r, r * 1.05f);
        BirdSlice Head(float t, float half, float top, float low) => new(skull + ahead * (t * l), left, up, half * l, top * l, low * l);
        BirdSlice[] rows = lod switch
        {
            0 => [Neck(from, .046f), Neck(Vector3.Lerp(out0, skull, .25f), .040f), Neck(Vector3.Lerp(out0, skull, .7f), .034f), Head(.05f, .34f, .30f, .24f), Head(.28f, .43f, .36f, .16f), Head(.52f, .40f, .35f, .10f), Head(.76f, .27f, .27f, .08f), Head(.93f, .15f, .16f, .10f)],
            1 => [Neck(from, .044f), Head(0, .34f, .30f, .28f), Head(.45f, .41f, .36f, .24f), Head(.85f, .22f, .20f, .20f)],
            _ => [Neck(from, .044f), Head(.4f, .40f, .34f, .26f)]
        };
        m.Skin = KitMaterial.Reptile;
        m.Grain *= 1.6f;
        m.Loft(rows, lod == 0 ? 10 : lod == 1 ? 6 : 4, (r, a) => lod == 0 && r >= 6 ? beak : a > .6f ? pale : f.Hide, r => r * .035f, .26f, null, skull + ahead * (l * 1.0f) - up * (l * .06f));
        if (lod < 2)
        {
            // The lower jaw hinges at the back of the head.
            float g = Rad(gape);
            Vector3 jaw = ahead * MathF.Cos(g) - up * MathF.Sin(g), over = Vector3.Cross(jaw, left);
            if (lod == 0)
                m.Loft([new(skull + jaw * (.12f * l) - over * (.10f * l), left, over, .37f * l, .03f * l, .20f * l), new(skull + jaw * (.50f * l) - over * (.09f * l), left, over, .35f * l, .02f * l, .18f * l), new(skull + jaw * (.84f * l) - over * (.09f * l), left, over, .18f * l, .02f * l, .11f * l)],
                       8, (r, a) => a < .1f ? Rgb(.78f, .50f, .46f) : r == 2 ? beak : pale, r => r * .03f, .2f, skull - ahead * (.1f * l) - up * (.06f * l), skull + jaw * (.96f * l) - over * (.10f * l));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                BirdSlice c = rows[lod == 0 ? 5 : 2];
                Vector3 at = c.At(sign > 0 ? 1.62f : .38f), outward = Vector3.Normalize(left * sign + up * .25f + ahead * .25f);
                DrawReptileEye(m, at - outward * (f.Eye * .2f), outward, (ahead, left, up), f.Eye, Rgb(.20f, .15f, .10f), f.Hide, lod);
                if (lod == 0) m.Dome(skull + ahead * (.955f * l) + left * (sign * .055f * l) + up * (.095f * l), ahead + up * .8f, up, .028f * l, .010f * l, 5, [(1, Black)], rise: [-.5f, 1]);
            }
        }
        m.Grain /= 1.6f;
    }

    /// <summary>A leg like a pillar with thick scales, bent outward, on a round foot with blunt claws.</summary>
    private static void DrawPillar(BirdMesh m, Shell f, Vector3 root, Vector3 foot, int sign, bool fore, float bent, int lod)
    {
        float r = f.Leg, b = Rad(bent);
        m.Skin = KitMaterial.Reptile;
        // It rolls over the front of the foot as it leaves the ground.
        Vector3 ankle = foot + new Vector3(0, .030f + r * .55f * MathF.Sin(b), -r * .4f * MathF.Sin(b)), knee = Vector3.Lerp(root, ankle, .52f) + new Vector3(sign * .022f, .004f, fore ? .024f : -.004f);
        uint dark = Tint.Scale(f.Hide, .78f), claw = Rgb(.36f, .31f, .24f);
        if (lod == 2)
        {
            m.Rod([root, foot], [r, r * .8f], 3, i => i == 0 ? f.Hide : dark);
            return;
        }
        Vector3 toe = foot + new Vector3(0, .003f + r * .10f * MathF.Sin(b), 0), inside = root + new Vector3(-sign * .03f, .02f, 0);
        if (lod == 1) m.Rod([inside, knee, ankle, toe], [r, r * 1.02f, r * .85f, r * .9f], 5, _ => f.Hide);
        else
            m.Rod([inside, root, knee, Vector3.Lerp(knee, ankle, .6f), ankle, toe, toe + new Vector3(0, -.002f, 0)], [r * .9f, r * 1.05f, r * 1.04f, r * .84f, r * .86f, r * .96f, 0], 8, i => i >= 5 ? dark : f.Hide, sharpEnd: true, flat: fore ? .84f : 1);
        if (lod > 0) return;
        m.Skin = KitMaterial.Skin;
        int claws = fore ? 5 : 4;
        for (int k = 0; k < claws; k++)
        {
            float way = Rad((k / (claws - 1f) - .5f) * 116 + sign * 16);
            Vector3 along = new(MathF.Sin(way), 0, MathF.Cos(way)), at = toe + along * (r * .74f) + new Vector3(0, r * .20f, 0);
            m.Rod([at, at + along * (r * .44f) - new Vector3(0, r * .17f, 0)], [r * .22f, 0], 4, i => i == 0 ? claw : Tint.Scale(claw, .8f), sharpEnd: true);
        }
        // Big scales down the front of the fore legs.
        if (!fore) return;
        m.Skin = KitMaterial.Skin;
        uint scale = Tint.Mix(f.Hide, Rgb(.92f, .82f, .60f), .35f);
        for (int k = 0; k < 6; k++)
        {
            Vector3 at = Vector3.Lerp(knee, ankle, k / 2 * .36f) + new Vector3((k % 2 * 2 - 1) * r * .42f + sign * r * .1f, 0, r * .46f);
            Spike(m, at, -Vector3.UnitY, Vector3.Normalize(new Vector3((k % 2 * 2 - 1) * .4f, 0, 1)), r * .66f, r * .64f, r * .46f, -.40f, scale, Tint.Scale(scale, .8f));
        }
    }
}
