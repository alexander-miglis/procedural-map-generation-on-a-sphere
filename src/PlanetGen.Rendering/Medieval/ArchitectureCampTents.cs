using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What people sleep under in the open: soldiers, their lord, and beggars.
public static partial class Architecture
{
    // ---- Soldiers' tents ----------------------------------------------------------------------------

    /// <summary>
    /// A soldiers' tent on 3 x 4 m: ridge tents, one with a rounded back and one with walls and an awning,
    /// a bell tent, and an old patched one half shut.
    /// </summary>
    private static void SoldiersTent(Mason m, Rng rng, int form)
    {
        uint linen = Times(form switch
        {
            0 => Rgb(1.00f, 0.99f, 0.95f), 1 => Rgb(0.95f, 0.95f, 0.93f), 2 => Rgb(0.98f, 0.88f, 0.70f), 3 => Rgb(0.90f, 0.89f, 0.82f), _ => Rgb(0.84f, 0.76f, 0.62f)
        }, Draw(rng, 0.94f, 1));
        uint wood = CampWood(rng), dye = Times(Dye(rng), 0.95f);
        if (form == 1) BellTent(m, rng, linen, wood, dye);
        else RidgeTent(m, rng, form, linen, wood, dye);
    }

    private static void RidgeTent(Mason m, Rng rng, int form, uint linen, uint wood, uint dye)
    {
        float hw = form switch { 0 => 1.28f, 2 => 1.22f, 3 => 1.25f, _ => 1.15f } * Draw(rng, 0.96f, 1.04f);
        float h = form switch { 0 => 2.05f, 2 => 1.95f, 3 => 2.25f, _ => 1.62f } * Draw(rng, 0.96f, 1.04f);
        float wall = form == 3 ? 0.85f : 0, awning = form == 3 ? 0.95f : 0, back = form == 2 ? 0.75f : 0.06f;
        float zb = form == 2 ? -1.1f : -1.8f, zf = form == 3 ? 0.75f : 1.55f, lean = form == 3 ? 0 : 0.14f, dip = 0.07f;
        uint inside = Times(linen, 0.85f), hem = form is 0 or 3 ? Over(linen, dye) : linen;

        int along = m.Pick(6, 2, 1), up = m.Pick(4, 2, 1);
        // The slope: from the ground or the top of the wall up to the ridge, hanging in a little between.
        Vector3 Slope(int s, float a, float t)
        {
            float middle = 1 - (2 * a - 1) * (2 * a - 1), z = float.Lerp(zb, zf + awning, a);
            float x = (hw + (wall > 0 ? 0.07f : 0)) * (1 - t) - (wall > 0 ? 0.05f : 0.09f) * 4 * t * (1 - t), y = wall + (h - wall) * t;
            if (wall > 0) y -= 0.05f * (1 - t);
            // Pulled out at each peg, drawn in between them.
            if (m.Near && wall == 0) x -= 0.045f * MathF.Pow(MathF.Sin(a * 3 * MathF.PI), 2) * (1 - t);
            return new Vector3(s * x, y - dip * middle * t, z + lean * Math.Max(0, 2 * a - 1) * y / h);
        }
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            // Sewn from three widths of cloth, no two bleached alike.
            int widths = m.Pick(3, 1, 1), n = along / widths;
            for (int k = 0; k < widths; k++)
            {
                var p = new Vector3[n + 1, up + 1];
                for (int i = 0; i <= n; i++) for (int j = 0; j <= up; j++) { float a = (k * n + i) / (float)along; p[i, j] = Slope(s, s > 0 ? 1 - a : a, j / (float)up); }
                uint cloth = Times(linen, m.Near ? 1 - 0.07f * ((k * 2 + (s > 0 ? 1 : 0)) % 3) : 0.96f);
                if (m.Far) m.Both(KitMaterial.Canvas, cloth, p[0, 0], p[n, 0], p[n, up], p[0, up]); else CampCloth(m, KitMaterial.Canvas, cloth, inside, p);
            }
            if (wall == 0) continue;
            int panels = m.Pick(4, 1, 1);
            var side = new Vector3[panels + 1, 2];
            for (int i = 0; i <= panels; i++)
            {
                float a = i / (float)panels, z = s > 0 ? float.Lerp(zf, zb, a) : float.Lerp(zb, zf, a);
                side[i, 0] = new(s * (hw + 0.02f - (i % 2 == 1 ? 0.03f : 0)), 0, z);
                side[i, 1] = new(s * hw, wall + 0.03f, z);
            }
            CampCloth(m, KitMaterial.Canvas, Times(linen, 0.96f), inside, side);
            // A valance of dyed cloth along the eave.
            if (m.Far) continue;
            int tongues = m.Pick(8, 1, 1);
            for (int i = 0; i < tongues; i++)
            {
                Vector3 a = Slope(s, s > 0 ? 1 - i / (float)tongues : i / (float)tongues, 0), b = Slope(s, s > 0 ? 1 - (i + 1f) / tongues : (i + 1f) / tongues, 0);
                Vector3 low = -Vector3.UnitY * (m.Near ? 0.11f : 0.15f), tip = (a + b) / 2 - Vector3.UnitY * 0.2f;
                if (m.Near) { m.Poly(KitMaterial.Cloth, dye, [a + low, tip, b + low, b, a]); m.Poly(KitMaterial.Cloth, Times(dye, 0.8f), [a, b, b + low, tip, a + low]); }
                else m.Both(KitMaterial.Cloth, dye, a + low, b + low, b, a);
            }
        }

        // The section across the tent, from the ground to the ridge, that its two ends are cut to.
        Vector2[] Section(float a)
        {
            var line = new List<Vector2>();
            if (wall > 0) line.Add(new(hw + 0.02f, 0));
            for (int j = 0; j <= up; j++) { Vector3 q = Slope(1, a, j / (float)up); line.Add(new(Math.Max(0, j == 0 && wall > 0 ? hw : q.X), j == 0 && wall > 0 ? wall : q.Y)); }
            return line.ToArray();
        }
        // A door under an awning is cut to the roof where it hangs, a little below the sagging cloth.
        Vector2[] rear = Section(0), front = Section((zf - zb) / (zf + awning - zb));
        if (awning > 0) for (int j = 2; j < front.Length; j++) front[j].Y -= 0.03f;
        {
            int around = form == 2 ? m.Pick(6, 4, 2) : 2;
            var p = new Vector3[around + 1, rear.Length];
            for (int i = 0; i <= around; i++)
                for (int j = 0; j < rear.Length; j++)
                {
                    var (sin, cos) = MathF.SinCos(MathF.PI * i / around);
                    p[i, j] = new(rear[j].X * (i == 0 ? 1 : i == around ? -1 : cos), rear[j].Y, zb - rear[j].X / hw * back * sin);
                }
            CampCloth(m, KitMaterial.Canvas, Times(linen, 0.97f), inside, p);
        }

        // The door: two flaps, each thrown back as far as its owner cared to.
        if (m.Far)
        {
            float z = zf + 0.01f, open = form == 4 ? 0.25f : 0.5f;
            Vector3 top = new(0, front[^1].Y, z + lean);
            float w = front[0].X;
            foreach (var (x0, x1, cloth) in ((float, float, uint)[])[(-open, open, Rgb(0.20f, 0.17f, 0.14f)), (-1, -open, inside), (open, 1, inside)])
            {
                m.Poly(KitMaterial.Canvas, cloth, [new(x0 * w, 0, z), new(x1 * w, 0, z), top]);
                m.Poly(KitMaterial.Canvas, cloth, [top, new(x1 * w, 0, z), new(x0 * w, 0, z)]);
            }
        }
        else
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                var hinge = new Vector3[front.Length];
                var free = new Vector3[front.Length];
                for (int j = 0; j < front.Length; j++)
                {
                    float z = zf + lean * front[j].Y / h;
                    hinge[j] = new(s * front[j].X, front[j].Y, z);
                    free[j] = new(0, front[j].Y, z);
                }
                var (low, high) = form switch { 0 => (s > 0 ? 1.75f : 1.35f, 0.8f), 2 => (s > 0 ? 1.2f : 1.9f, 0.6f), 3 => (s > 0 ? 1.4f : 1.2f, 0.7f), _ => (s > 0 ? 0.06f : 1.2f, s > 0 ? 0.02f : 0.35f) };
                CampFlap(m, KitMaterial.Canvas, Times(linen, 0.98f), inside, hinge, free, low, high, form == 4 && s > 0 ? 1.04f : 0.64f);
            }

        // The hem was dipped with the banner; it also takes the mud.
        if (m.Near && wall == 0 && hem != linen)
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                var p = new Vector3[along + 1, 2];
                for (int i = 0; i <= along; i++) for (int j = 0; j < 2; j++) p[i, j] = Slope(s, s > 0 ? 1 - i / (float)along : i / (float)along, 0.03f + j * 0.055f) + new Vector3(s * 0.008f, 0.004f, 0);
                m.Sheet(KitMaterial.Canvas, hem, p);
            }
        if (form == 4 && !m.Far)
            for (int k = 0; k < m.Pick(5, 3, 0); k++)
            {
                // Patches, sewn on where it had torn.
                int s = k % 2 == 0 ? 1 : -1;
                float a = 0.14f + 0.17f * k, t = 0.2f + 0.13f * (k * 2 % 5), da = 0.055f + 0.02f * (k % 3), dt = 0.08f + 0.03f * (k % 2);
                Vector3 Q(float x, float y) => Slope(s, a + (s > 0 ? -x : x) * da, t + y * dt) + new Vector3(s * 0.016f, 0.012f, 0);
                m.Quad(KitMaterial.Canvas, (k % 3) switch { 0 => Rgb(0.98f, 0.92f, 0.80f), 1 => Rgb(0.62f, 0.54f, 0.44f), _ => Over(linen, dye) }, Q(-1, -1), Q(1, -0.9f), Q(0.9f, 1), Q(-1.1f, 0.9f));
            }

        // Poles. The ridge pole hangs in as the cloth on it does.
        float peak = h + 0.1f, frontPole = zf + awning + lean - 0.03f;
        if (!m.Far)
        {
            CampPole(m, wood, new(0, 0, frontPole - lean * 0.3f), new(0, peak, frontPole), 0.036f, 0.028f);
            if (m.Near)
            {
                CampPole(m, wood, new(0, 0, zb + 0.05f), new(0, peak, zb + 0.02f), 0.034f, 0.026f);
                // Low enough that it does not come through where the two slopes meet.
                var ridge = new Vector3[5];
                for (int i = 0; i < 5; i++) ridge[i] = Slope(1, 0.01f + 0.245f * i, 1) with { X = 0 } - Vector3.UnitY * 0.085f;
                CampTube(m, KitMaterial.Timber, wood, ridge, [0.026f], 4);
            }
            if (awning > 0)
                foreach (int s in (ReadOnlySpan<int>)[1, -1])
                {
                    float z = zf + awning - 0.05f;
                    CampPole(m, wood, new(s * (hw + 0.05f), 0, z), new(s * (hw + 0.02f), wall + 0.03f, z), 0.024f, 0.022f);
                    CampPeg(m, wood, s * (hw + 0.5f), z + 0.55f, s, 0.8f, new(s * (hw + 0.02f), wall - 0.02f, z), 0.02f);
                }
        }
        // Ropes and pegs, splayed so that nobody trips over them on his way out.
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            CampPeg(m, wood, s * 0.75f, zf + awning + (awning > 0 ? 0.95f : 1.05f), s * 0.6f, 1, new(0, h + 0.02f, frontPole), 0.04f);
            if (wall > 0)
            {
                for (int i = 0; i < 2; i++) { float z = float.Lerp(zb + 0.2f, zf, i); CampPeg(m, wood, s * (hw + 0.55f), z, s, 0, new(s * (hw + 0.05f), wall - 0.03f, z), 0.02f); }
                continue;
            }
            if (m.Near) for (int i = 0; i < 4; i++) { float a = (i + 0.02f) / 3.04f; Vector3 q = Slope(s, a, 0); CampPeg(m, wood, q.X + s * 0.05f, q.Z, s, 0); }
        }
        CampPeg(m, wood, 0.1f, Math.Max(-2.75f, zb - back - 0.85f), 0, -1, new(0, h, zb), 0.03f);

        Bedding(m, rng, form, hw * 0.78f, zb + 0.35f, zf - 0.25f, dye);
    }

    private static void BellTent(Mason m, Rng rng, uint linen, uint wood, uint dye)
    {
        float r = Draw(rng, 1.36f, 1.44f), h = Draw(rng, 2.7f, 2.9f), skirt = 0.32f, door = 0.55f;
        int gores = m.Pick(10, 8, 6), up = m.Pick(4, 2, 1), across = m.Pick(2, 1, 1);
        uint inside = Times(linen, 0.85f);
        // Out at each seam, where a rope pulls, and in between.
        Vector3 Skin(float gore, float t)
        {
            float k = t <= 0 ? 1.03f : 1 - t, y = t <= 0 ? 0 : skirt + (h - skirt) * t, pull = m.Near ? 0.05f * MathF.Pow(MathF.Sin(gore * MathF.PI), 2) : 0;
            var (s, c) = MathF.SinCos(MathF.Tau * (gore - 0.5f) / gores);
            float radius = r * (k - 0.055f * 4 * t * (1 - t)) - pull * k;
            return new Vector3(s * radius, y, c * radius);
        }
        for (int g = 0; g < gores; g++)
        {
            uint cloth = Times(linen, g % 2 == 0 ? 1 : 0.95f);
            bool way = g == 0 && !m.Far;
            float from = way ? door : 0;
            var roof = new Vector3[across + 1, up + 1];
            var wall = new Vector3[across + 1, 2];
            for (int i = 0; i <= across; i++)
            {
                float x = g + i / (float)across;
                for (int j = 0; j <= up; j++) roof[i, j] = j == 0 && !way ? Skin(x, 0) with { Y = skirt } : Skin(x, from + (1 - from) * j / up);
                wall[i, 0] = Skin(x, 0);
                wall[i, 1] = roof[i, 0];
            }
            if (m.Far) { m.Sheet(KitMaterial.Canvas, cloth, roof); if (g > 0) m.Sheet(KitMaterial.Canvas, cloth, wall); else m.Sheet(KitMaterial.Canvas, Rgb(0.20f, 0.17f, 0.14f), wall); continue; }
            CampCloth(m, KitMaterial.Canvas, cloth, inside, roof);
            if (!way) CampCloth(m, KitMaterial.Canvas, Times(cloth, 0.97f), inside, wall);
        }
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                // The slit up the front gore, and its two halves folded outwards.
                int n = up + 2;
                var hinge = new Vector3[n];
                var free = new Vector3[n];
                for (int j = 0; j < n; j++)
                {
                    float t = j <= 1 ? 0 : door * (j - 1) / up;
                    hinge[j] = Skin(s > 0 ? 1 : 0, t) with { Y = j == 1 ? skirt : Skin(0, t).Y };
                    free[j] = hinge[j] with { X = 0 };
                }
                CampFlap(m, KitMaterial.Canvas, linen, inside, hinge, free, s > 0 ? 2.5f : 2.0f, 1.0f, 0.95f, 0.03f);
            }
        // A collar of dyed cloth where it hangs from the pole, and a streamer.
        if (m.Far) m.Lathe(KitMaterial.Cloth, dye, 0, 0, gores, [new(0.13f, h - 0.20f), new(0.01f, h + 0.08f)]);
        else m.Lathe(KitMaterial.Cloth, dye, 0, 0, gores, [new(0.085f, h - 0.21f), new(0.13f, h - 0.20f), new(0.05f, h + 0.05f), new(0.01f, h + 0.06f)], true, -0.5f);
        CampPole(m, wood, new(0, 0, 0), new(0, h + 0.42f, 0), 0.045f, 0.026f);
        if (!m.Far)
            CampArms(m, KitMaterial.Cloth, Arms.Plain, dye, dye, (u, v) => new(0.02f + u * 0.62f, h + 0.40f - 0.17f * (1 - v) * (1 - 0.85f * u) - 0.07f * u - 0.05f * u * u, 0.05f * MathF.Sin(u * 5.5f)), m.Pick(5, 2, 1), 1);
        if (m.Near) for (int g = 0; g < gores; g++) { var (s, c) = MathF.SinCos(MathF.Tau * (g + 0.5f) / gores); CampPeg(m, wood, s * (r + 0.42f), c * (r + 0.42f), s, c, new(s * r, skirt, c * r), 0); }
        Bedding(m, rng, 1, r * 0.72f, -r * 0.66f, r * 0.5f, dye);
    }

    /// <summary>What lies inside: straw, a blanket roll, a blanket, a pack. From afar the door is only dark.</summary>
    private static void Bedding(Mason m, Rng rng, int form, float hw, float z0, float z1, uint dye)
    {
        float mid = (z0 + z1) / 2;
        uint wool = Rgb(0.62f, 0.55f, 0.46f);
        int side = Chance(rng, 0.5f) ? 1 : -1;
        if (m.Far) return;
        CampHeap(m, KitMaterial.Straw, Rgb(1, 0.95f, 0.82f), 0, mid, hw, (z1 - z0) / 2 + 0.2f, 0.10f, 0.16f, 0, m.Pick(9, 5, 4));
        if (!m.Near) return;
        // Trodden out through the door.
        CampHeap(m, KitMaterial.Straw, Rgb(0.92f, 0.84f, 0.68f), -side * 0.15f, z1 + 0.35f, 0.42f, 0.45f, 0.035f, 0.35f, 0, 5);
        CampSack(m, KitMaterial.Cloth, Times(dye, 0.85f), new(-side * hw * 0.45f, 0.07f, mid - 0.1f), (z1 - z0) * 0.62f, 0.62f, 0.14f, 0.06f * side, 0.6f, 0.8f, 0, White, 6);
        CampSack(m, KitMaterial.Cloth, wool, new(-side * hw * 0.45f, 0.10f, mid + (z1 - z0) * 0.27f), 0.62f, 0.24f, 0.22f, QuarterTurn, 1, 0.85f, 2);
        if (form is 0 or 3) CampChest(m, Rgb(0.80f, 0.62f, 0.46f), side * hw * 0.5f, 0.03f, mid - 0.2f, 0.62f, 0.36f, 0.38f, -side * QuarterTurn + 0.1f);
        else CampFullSack(m, Sacking(rng), side * hw * 0.5f, 0.05f, mid, 0.18f, 0.46f, false, White);
    }

    // ---- The commander's pavilion --------------------------------------------------------------------

    /// <summary>
    /// The pavilion of whoever leads, on 7 x 7 m: round, oval on two poles, or square on four corner posts.
    /// </summary>
    private static void CommandTent(Mason m, Rng rng, int form)
    {
        var (dye, metal) = Livery(form);
        // White cloth striped, or the lord's colour under a roof of the other.
        uint linen = Rgb(0.93f, 0.91f, 0.85f);
        bool square = form == 3, oval = form == 2;
        float r = form switch { 0 => 2.45f, 1 => 2.3f, 2 => 1.9f, 3 => 2.25f, _ => 2.4f } * Draw(rng, 0.98f, 1.03f);
        float eave = Draw(rng, 1.98f, 2.12f), peak = eave + form switch { 0 => 2.5f, 1 => 2.9f, 2 => 2.0f, 3 => 2.5f, _ => 2.3f } * Draw(rng, 0.96f, 1.05f);
        float hub = oval ? 1.05f : 0;
        uint wood = Rgb(0.90f, 0.74f, 0.56f);

        // The plan, against the clock seen from above, beginning so that the middle of side 0 is the front.
        var ring = new List<(Vector2 Out, Vector2 Hub)>();
        if (square)
        {
            int side = m.Pick(4, 4, 1);
            foreach (var (ax, az, bx, bz) in ((int, int, int, int)[])[(-1, 1, 1, 1), (1, 1, 1, -1), (1, -1, -1, -1), (-1, -1, -1, 1)])
                for (int i = 0; i < side; i++) ring.Add((Vector2.Lerp(new(ax, az), new(bx, bz), i / (float)side) * r, default));
        }
        else if (oval)
        {
            // Two half circles, and straight between them front and back.
            int half = m.Pick(8, 5, 3), flat = m.Pick(3, 1, 1);
            for (int e = 1; e >= -1; e -= 2)
            {
                for (int i = 0; i < flat; i++) ring.Add((new(float.Lerp(-e * hub, e * hub, i / (float)flat), e * r), new(float.Lerp(-e * hub, e * hub, i / (float)flat), 0)));
                for (int i = 0; i < half; i++) { var (s, c) = MathF.SinCos(MathF.PI * i / half); ring.Add((new(e * (hub + s * r), e * c * r), new(e * hub, 0))); }
            }
        }
        else
        {
            int sides = m.Pick(16, 12, 8);
            for (int i = 0; i < sides; i++) { var (s, c) = MathF.SinCos(MathF.Tau * (i - 0.5f) / sides); ring.Add((new Vector2(s, c) * r, default)); }
        }
        int n = ring.Count;
        (Vector2 Out, Vector2 Hub) Ring(int i) => ring[(i % n + n) % n];
        Vector3 At(int i, float k, float y) { var (o, c) = Ring(i); Vector2 p = Vector2.Lerp(c, o, k); return new(p.X, y, p.Y); }

        // How the colours are laid out, gore by gore. Neighbours have to differ all the way round.
        bool striped = form is 0 or 2;
        uint Gore(int i) => striped ? i % 2 == 0 ? dye : linen : form switch { 1 => i % 2 == 0 ? linen : Times(linen, 0.95f), 3 => dye, _ => i % 2 == 0 ? Rgb(0.95f, 0.89f, 0.77f) : Rgb(0.88f, 0.82f, 0.70f) };
        uint Side(int i) => form switch { 0 or 2 => i % 2 == 0 ? dye : linen, 1 => linen, 3 => linen, _ => Rgb(0.94f, 0.90f, 0.81f) };
        uint trim = form switch { 0 => linen, 1 => dye, 2 => dye, 3 => metal, _ => dye }, dagA = form switch { 0 => dye, 1 => dye, 2 => linen, 3 => dye, _ => dye }, dagB = form switch { 0 => metal, 1 => metal, 2 => dye, 3 => metal, _ => metal };

        // The roof swoops: nearly level at the eave, steep at the pole.
        int rows = m.Pick(5, 3, 2);
        float reach = (r + 0.13f) / r, swoop = square ? 1.55f : 1.42f;
        Vector3 Roof(int i, float t)
        {
            float k = float.Lerp(reach, 0.045f, t);
            return At(i, k, eave + (peak - eave) * MathF.Pow(t, swoop) * (1 - 0.02f) + 0.02f * t);
        }
        // Rows closer together where it bends most.
        float Row(int j) => MathF.Pow(j / (float)rows, 0.9f);
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3[2, rows + 1];
            for (int j = 0; j <= rows; j++) { p[0, j] = Roof(i, Row(j)); p[1, j] = Roof(i + 1, Row(j)); }
            if (m.Far) CampSheet(m, KitMaterial.Cloth, Gore(i), p);
            else CampCloth(m, KitMaterial.Cloth, Gore(i), Times(Mix(Gore(i), linen, 0.3f), 0.8f), p);
        }
        // Over the hole at the top, where the cloth is laced to the pole.
        foreach (float x in oval ? (ReadOnlySpan<float>)[-hub, hub] : [0]) Finial(x, 0, peak - 0.06f, m.Far ? 0.1f : 0.13f);
        if (oval)
        {
            // From pole to pole the two slopes meet over a ridge.
            float k = 0.045f * r + 0.02f;
            m.Box(KitMaterial.Cloth, trim, new(-hub, peak - 0.05f, -k), new(hub, peak + 0.03f, k), Sides.None);
        }

        // Which sides stand open.
        int doors = square ? 2 : oval ? m.Pick(3, 1, 1) : 1, first = square ? 1 : 0;
        bool Open(int i) => i >= first && i < first + doors;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = At(i, 1.02f, 0), b = At(i + 1, 1.02f, 0), c = At(i + 1, 1, eave + 0.03f), d = At(i, 1, eave + 0.03f);
            if (m.Far) { m.Quad(KitMaterial.Cloth, Open(i) && !square ? Rgb(0.16f, 0.13f, 0.12f) : Side(i), a, b, c, d); continue; }
            if (Open(i)) continue;
            uint skin = Side(i), lining = Times(skin, 0.8f);
            if (m.Middle) { m.Both(KitMaterial.Cloth, skin, a, b, c, d); continue; }
            // A painted border at the foot, and a fold down the middle of each width.
            Vector3 af = Vector3.Lerp(a, d, 0.12f), bf = Vector3.Lerp(b, c, 0.12f);
            Vector3 inward = Vector3.Normalize(new Vector3(-(a.X + b.X), 0, -(a.Z + b.Z))) * 0.05f;
            var p = new Vector3[3, 3];
            for (int j = 0; j < 3; j++)
            {
                float t = j / 2f;
                p[0, j] = Vector3.Lerp(af, d, t);
                p[2, j] = Vector3.Lerp(bf, c, t);
                p[1, j] = (p[0, j] + p[2, j]) / 2 + inward * (1 - 0.7f * t);
            }
            CampCloth(m, KitMaterial.Cloth, skin, lining, p);
            m.Both(KitMaterial.Cloth, striped ? (i % 2 == 0 ? linen : dye) : trim, a, (a + b) / 2 + inward, p[1, 0], af);
            m.Both(KitMaterial.Cloth, striped ? (i % 2 == 0 ? linen : dye) : trim, (a + b) / 2 + inward, b, bf, p[1, 0]);
        }

        // The valance, cut into tongues.
        for (int i = 0; i < n; i++)
        {
            Vector3 a = Roof(i, 0), b = Roof(i + 1, 0), drop = -Vector3.UnitY;
            if (!m.Near)
            {
                float deep = m.Far ? 0.34f : 0.3f;
                uint tint = m.Far || form == 1 ? dagA : i % 2 == 0 ? dagA : dagB;
                if (m.Far) m.Quad(KitMaterial.Cloth, tint, a + drop * deep, b + drop * deep, b, a);
                else m.Both(KitMaterial.Cloth, tint, a + drop * deep, b + drop * deep, b, a);
                continue;
            }
            int tongues = Math.Max(1, (int)MathF.Round(Vector3.Distance(a, b) / 0.42f));
            for (int k = 0; k < tongues; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / (float)tongues), q = Vector3.Lerp(a, b, (k + 1f) / tongues), mid = (p + q) / 2;
                uint tint = (i * tongues + k) % 2 == 0 ? dagA : dagB;
                Vector3[] cut = form is 1 or 4
                    ? [p + drop * 0.22f, Vector3.Lerp(p, q, 0.25f) + drop * 0.32f, Vector3.Lerp(p, q, 0.75f) + drop * 0.32f, q + drop * 0.22f, q, p]
                    : [p + drop * 0.17f, mid + drop * 0.36f, q + drop * 0.17f, q, p];
                m.Poly(KitMaterial.Cloth, tint, cut);
                m.Poly(KitMaterial.Cloth, Times(tint, 0.8f), cut.Reverse().ToArray());
            }
            // Braid over the seam along the eave.
            m.Both(KitMaterial.Cloth, metal, a + drop * 0.07f + Lift(i), b + drop * 0.07f + Lift(i), b + Lift(i) * 1.2f, a + Lift(i) * 1.2f);
        }
        Vector3 Lift(int i) { Vector3 o = Roof(i, 0) + Roof(i + 1, 0); return Vector3.Normalize(o with { Y = 0 }) * 0.012f; }
        // Tapes sewn over the seams of a plain roof, their edges in the cloth.
        if (m.Near && !striped)
            for (int i = 0; i < n; i++)
            {
                if (square && i % 4 != 0 && form == 3 && i % 2 != 0) continue;
                var p = new Vector3[3, rows + 1];
                for (int j = 0; j <= rows; j++)
                {
                    float t = Math.Min(0.96f, Row(j));
                    Vector3 c = Roof(i, t), e = Vector3.Normalize(Roof(i + 1, t) - c), w = Vector3.Normalize(Roof(i - 1, t) - c);
                    float half = 0.06f * (1 - 0.6f * t);
                    p[0, j] = c + w * half - Vector3.UnitY * 0.006f;
                    p[1, j] = c + Vector3.UnitY * 0.02f + (c with { Y = 0 }) * 0.004f;
                    p[2, j] = c + e * half - Vector3.UnitY * 0.006f;
                }
                m.Sheet(KitMaterial.Cloth, trim, p);
            }

        // Curtains, and an awning before the door on two gilded spears.
        // Its measures come from the plan, not from the ring, which has fewer corners the farther off it is.
        Vector3 left = At(first, 1, 0), right = At(first + doors, 1, 0);
        float porch = (square || oval ? r : 0.98f * r) + 1.35f, pw = square ? r / 2 + 0.25f : oval ? hub + 0.25f : 0.78f, head = eave + (square ? 0.25f : 0.12f);
        if (m.Far && square) m.Quad(KitMaterial.Cloth, Rgb(0.16f, 0.13f, 0.12f), new(-r / 2, 0, 1.04f * r), new(r / 2, 0, 1.04f * r), new(r / 2, eave, 1.02f * r), new(-r / 2, eave, 1.02f * r));
        if (!m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 h0 = s > 0 ? right : left;
                float[] ys = m.Near ? [0, 0.5f, 1.0f, 1.5f, eave] : [0, 1.0f, eave];
                var hinge = ys.Select(y => h0 with { Y = y }).ToArray();
                // Tied back at the height of a hand: narrowest there.
                var free = ys.Select(y => Vector3.Lerp(h0 with { Y = y }, new(0, y, h0.Z), y > eave - 0.1f ? 1 : 0.34f + 0.4f * MathF.Abs(y - 1.0f))).ToArray();
                CampFlap(m, KitMaterial.Cloth, striped ? linen : dye, striped ? Times(dye, 0.9f) : Times(metal, 0.9f), hinge, free, 0.5f, 0.0f, 1, 0.045f);
            }
            // The awning hangs in between its poles and the eave.
            int cols = m.Pick(4, 1, 1), deep = m.Pick(3, 1, 1);
            float zi = left.Z - 0.05f;
            for (int i = 0; i < cols; i++)
            {
                var p = new Vector3[2, deep + 1];
                for (int e = 0; e < 2; e++) for (int j = 0; j <= deep; j++)
                {
                    float t = j / (float)deep, x = float.Lerp(-pw, pw, (i + e) / (float)cols);
                    p[e, j] = new(x, float.Lerp(head, eave + 0.24f, t) - 0.10f * 4 * t * (1 - t) - 0.04f * (1 - MathF.Pow(x / pw, 2)) * (1 - t), float.Lerp(porch, zi, t));
                }
                uint cloth = striped || form == 4 ? i % 2 == 0 ? dye : linen : dye;
                CampCloth(m, KitMaterial.Cloth, cloth, Times(cloth, 0.8f), p);
                if (m.Near)
                {
                    Vector3 a = p[0, 0], b = p[1, 0], low = -Vector3.UnitY * 0.1f, tip = (a + b) / 2 - Vector3.UnitY * 0.24f;
                    uint tint = i % 2 == 0 ? metal : dye;
                    m.Poly(KitMaterial.Cloth, tint, [a + low, tip, b + low, b, a]);
                    m.Poly(KitMaterial.Cloth, Times(tint, 0.8f), [a, b, b + low, tip, a + low]);
                }
            }
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                CampPole(m, wood, new(s * pw, 0, porch), new(s * pw, head + 0.12f, porch), 0.03f, 0.026f);
                if (m.Near) CampBlade(m, Gilt, new(s * pw, head + 0.1f, porch), new(s * pw, head + 0.38f, porch), Vector3.UnitX, 0.09f, 0.04f);
                CampPeg(m, wood, s * (pw + 0.55f), porch + 0.75f, s * 0.7f, 0.8f, new(s * pw, head, porch), 0.03f);
            }
        }

        // Ropes from the eave: one at every second seam, but none across the door.
        int every = square ? m.Pick(2, 1, 1) : 2;
        for (int i = 0; i < n; i += every)
        {
            Vector3 a = Roof(i, 0);
            Vector2 way = Vector2.Normalize(Ring(i).Out - (oval ? Ring(i).Hub : default));
            if (a.Z > 0.6f * r && MathF.Abs(a.X) < pw + 0.4f && !square) continue;
            if (square && MathF.Abs(a.X) < r * 0.9f && a.Z > 0) continue;
            float far = square ? MathF.Abs(way.X * way.Y) > 0.3f ? 0.75f : 0.95f : 0.95f;
            Vector2 foot = new Vector2(a.X, a.Z) + way * far;
            foot = Vector2.Clamp(foot, new(-4.3f), new(4.3f));
            CampPeg(m, wood, foot.X, foot.Y, way.X, way.Y, a - Vector3.UnitY * 0.03f, 0.03f);
        }
        if (square)
            // Corner posts with a gilded knob and a small streamer each.
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                {
                    Vector3 foot = new(sx * r * 1.05f, 0, sz * r * 1.05f);
                    CampPole(m, wood, foot, foot with { Y = eave + 0.75f }, 0.045f, 0.034f, m.Pick(6, 3, 3));
                    if (m.Far) continue;
                    Streamer(foot with { Y = eave + 0.72f }, 0.75f, 0.24f, sx * sz > 0 ? metal : dye, m.Pick(4, 1, 1));
                    if (m.Near) m.Lathe(KitMaterial.Plaster, Gilt, foot.X, foot.Z, 6, [new(0.02f, eave + 0.73f), new(0.06f, eave + 0.79f), new(0.01f, eave + 0.87f)]);
                }

        m.Anchor("door", new(0, 0, porch), Vector3.UnitZ);
        if (m.Near) Quarters();

        void Streamer(Vector3 hoist, float length, float height, uint tint, int pieces) =>
            CampArms(m, KitMaterial.Cloth, Arms.Plain, tint, tint, (u, v) => hoist + new Vector3(0.02f + u * length, -(1 - v) * height * (1 - 0.85f * u) - 0.06f * u - 0.10f * u * u, 0.07f * MathF.Sin(u * 6)), pieces, 1);

        // Pole, collar, gilded ball, pennon.
        void Finial(float x, float z, float y, float thick)
        {
            int sides = m.Pick(10, 6, 4);
            float tall = oval ? 0.75f : 1.15f;
            m.Lathe(KitMaterial.Cloth, trim, x, z, sides, [new(thick + 0.09f, y - 0.16f), new(0.05f, y + 0.12f), new(0.01f, y + 0.13f)]);
            if (!m.Far) CampPole(m, wood, new(x, m.Near ? 0.02f : y - 0.3f, z), new(x, y + tall, z), 0.055f, 0.03f);
            else CampTube(m, KitMaterial.Timber, wood, [new(x, y, z), new(x, y + tall, z)], [0.05f, 0.04f], 3, Cut.Open);
            if (!m.Far) m.Lathe(KitMaterial.Plaster, Gilt, x, z, m.Pick(8, 5, 3), m.Near
                ? [new(0.03f, y + 0.18f), new(0.085f, y + 0.25f), new(0.085f, y + 0.32f), new(0.035f, y + 0.39f)] : [new(0.03f, y + 0.18f), new(0.085f, y + 0.28f), new(0.02f, y + 0.39f)]);
            uint fly = oval && x < 0 ? metal : dye;
            if (oval && m.Far) return;
            Vector3 hoist = new(x, y + tall - 0.03f, z);
            if (oval) { Streamer(hoist, 0.8f, 0.26f, fly, m.Pick(5, 2, 1)); return; }
            // Swallow-tailed, in both colours.
            CampArms(m, KitMaterial.Cloth, Arms.Barry, dye, metal, (u, v) =>
            {
                float half = 0.24f * (1 - 0.35f * u) , fork = MathF.Abs(2 * v - 1);
                return hoist + new Vector3(0.02f + u * (1.05f + 0.35f * (fork - 1)), -0.24f + (2 * v - 1) * half - 0.16f * u * u, 0.10f * MathF.Sin(u * 6.2f) * u);
            }, m.Pick(6, 2, 1), m.Pick(6, 2, 2));
        }

        // Carpet, table with a map, a folding chair, a chest: seen through the door by whoever comes near.
        void Quarters()
        {
            m.Quad(KitMaterial.Cloth, Over(dye, Rgb(0.85f, 0.8f, 0.8f)), new(-1.2f, 0.012f, 1.5f), new(1.2f, 0.012f, 1.5f), new(1.2f, 0.012f, -1.3f), new(-1.2f, 0.012f, -1.3f));
            m.Quad(KitMaterial.Cloth, Over(metal, Rgb(0.85f, 0.8f, 0.75f)), new(-0.95f, 0.02f, 1.25f), new(0.95f, 0.02f, 1.25f), new(0.95f, 0.02f, -1.05f), new(-0.95f, 0.02f, -1.05f));
            const float tz = -0.55f;
            uint oak = Rgb(0.80f, 0.62f, 0.46f);
            m.Box(KitMaterial.Planks, oak, new(-0.75f, 0.72f, tz - 0.4f), new(0.75f, 0.77f, tz + 0.4f), Sides.None, Vector3.UnitX);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                m.Beam(KitMaterial.Timber, oak, new(s * 0.55f, 0, tz - 0.3f), new(s * 0.55f, 0.72f, tz + 0.3f), 0.05f, 0.07f, false);
                m.Beam(KitMaterial.Timber, oak, new(s * 0.555f, 0, tz + 0.3f), new(s * 0.555f, 0.72f, tz - 0.3f), 0.05f, 0.07f, false);
            }
            m.Quad(KitMaterial.Plaster, Rgb(1, 0.92f, 0.72f), new(-0.42f, 0.775f, tz + 0.28f), new(0.36f, 0.775f, tz + 0.30f), new(0.38f, 0.775f, tz - 0.24f), new(-0.40f, 0.775f, tz - 0.27f));
            m.Lathe(KitMaterial.Plaster, Gilt, 0.58f, tz + 0.1f, 6, [new(0.06f, 0.77f), new(0.02f, 0.81f), new(0.018f, 0.98f), new(0.01f, 0.99f)]);
            CampChest(m, Rgb(0.75f, 0.55f, 0.42f), -1.35f, 0, -0.9f, 0.9f, 0.55f, 0.5f, 0.9f);
        }
    }

    // ---- A beggar's shelter --------------------------------------------------------------------------

    /// <summary>
    /// What somebody without a house has put together from sticks, rags and thrown-away wood. It stands by
    /// itself, open to the front, with straw to lie on.
    /// </summary>
    private static void LeanTo(Mason m, Rng rng, int form)
    {
        uint wood = Times(Rgb(0.80f, 0.74f, 0.68f), Draw(rng, 0.88f, 1));
        uint[] rags = [Rgb(0.82f, 0.68f, 0.52f), Rgb(0.66f, 0.63f, 0.59f), Rgb(0.78f, 0.47f, 0.34f), Rgb(0.56f, 0.64f, 0.68f), Rgb(0.94f, 0.86f, 0.70f), Rgb(0.64f, 0.66f, 0.45f)];
        int dyed = rng.NextInt(6);
        uint Rag(int k) => rags[(k + dyed) % 6];
        float hw = 1.25f;
        switch (form)
        {
            case 0:
            {
                // A pole between two forked sticks; a blanket over it, down to the ground behind.
                float h = 1.45f, zr = 0.35f;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    CampPole(m, wood, new(s * (hw - 0.02f), 0, zr + 0.28f), new(s * (hw - 0.08f), h + 0.12f, zr - 0.05f), 0.034f, 0.024f);
                    if (m.Near) CampPole(m, wood, new(s * (hw + 0.05f), 0, zr - 0.3f), new(s * (hw - 0.1f), h + 0.14f, zr + 0.05f), 0.03f, 0.022f);
                }
                if (!m.Far) CampLog(m, wood, new(-hw - 0.15f, h, zr), new(hw + 0.18f, h + 0.05f, zr), 0.034f, 0.026f, m.Pick(6, 3, 3), wood);
                Drape(6, 5, (u, t) => new((u * 2 - 1) * (hw + 0.02f - 0.08f * t), Hang(h + 0.05f * u + 0.035f, t, 0.13f) - (t is > 0 and < 1 ? 0.05f * Fold(u) : 0), zr - t * 1.35f), Rag);
                // A shorter piece hangs over the front.
                if (!m.Far) Drape(5, 1, (u, t) => new((1 - u * 2) * (hw - 0.25f) - 0.1f, h + 0.05f - t * (0.32f + 0.14f * Fold(u * 1.7f)), zr + 0.02f + 0.07f * t), k => Rag(k + 2));
                Bed(-0.1f, -0.25f, 1.0f, 0.55f);
                CampCrate(m, Rgb(0.80f, 0.74f, 0.66f), hw - 0.35f, 0, 0.75f, 0.5f, 0.36f, 0.4f, 0.3f, false);
                break;
            }
            case 1:
            {
                // Branches leaned side by side against a bar, with bits of cloth and bark over them.
                float h = 1.6f, zr = 0.55f;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(s * hw, 0, zr), new(s * (hw - 0.05f), h + 0.1f, zr), 0.04f, 0.03f);
                if (!m.Far) CampLog(m, wood, new(-hw - 0.12f, h - 0.02f, zr), new(hw + 0.12f, h - 0.02f, zr), 0.036f, 0.03f, m.Pick(6, 3, 3), wood);
                int sticks = m.Pick(11, 5, 0);
                for (int i = 0; i < sticks; i++)
                {
                    float x = (i / (sticks - 1f) * 2 - 1) * (hw - 0.06f), off = m.Near ? (float)m.Trim.Range(-0.12, 0.12) : 0;
                    CampPole(m, Times(wood, 0.8f + 0.2f * (i % 3) / 2), new(x + off, 0, -0.98f), new(x, h + 0.16f + off, zr + 0.13f), 0.032f, 0.018f, m.Pick(4, 3, 3));
                }
                Vector3 On(float x, float t) => new(x, 0.03f + (h + 0.06f) * t, float.Lerp(-1.03f, zr + 0.02f, t) - 0.02f);
                if (m.Far) { m.Both(KitMaterial.Canvas, Rag(0), On(hw, 0), On(-hw, 0), On(-hw, 1), On(hw, 1)); }
                else
                    foreach (var (x0, x1, t0, t1, k) in ((float, float, float, float, int)[])[(-1.22f, -0.1f, 0.35f, 1.0f, 0), (-0.25f, 1.2f, 0.42f, 0.98f, 4), (-1.15f, 0.35f, 0.0f, 0.5f, 3), (0.2f, 1.24f, 0.02f, 0.55f, 2), (0.45f, 0.95f, 0.5f, 0.75f, 5)])
                    {
                        float over = 0.012f * k;
                        Drape(3, 3, (u, t) => On(float.Lerp(x1, x0, u) + 0.03f * Fold(u + t), float.Lerp(t1, t0, t)) + new Vector3(0, over + 0.02f * Fold(u * 2.3f + k), -over - 0.02f * Fold(u * 2.3f + k)), _ => Rag(k), 1);
                    }
                Bed(-0.1f, -0.15f, 1.02f, 0.6f);
                if (!m.Far) CampPot(m, KitMaterial.Plaster, Rgb(0.72f, 0.50f, 0.38f), new(0.95f, 0, 0.95f), 0.13f, 0.2f, Rgb(0.2f, 0.17f, 0.13f), true);
                CampSack(m, KitMaterial.Canvas, Sacking(rng), new(-0.95f, 0, 0.8f), 0.62f, 0.34f, 0.26f, 0.7f);
                break;
            }
            case 2:
            {
                // Bent rods stuck into the ground at both ends, and whatever there was thrown over them.
                float h = 1.25f, z0 = -0.95f, z1 = 0.7f;
                int hoops = m.Pick(4, 2, 0);
                Vector3 Arch(float a, float z, float grow) { var (s, c) = MathF.SinCos(MathF.PI * a); return new(c * (hw * 0.95f + grow), s * (h + grow) * (0.94f + 0.06f * MathF.Cos(z * 2)), z); }
                for (int k = 0; k < hoops; k++)
                {
                    float z = float.Lerp(z0 + 0.05f, z1 + 0.12f, k / (hoops - 1f));
                    int parts = m.Pick(8, 4, 1);
                    var path = new Vector3[parts + 1];
                    for (int j = 0; j <= parts; j++) path[j] = Arch(j / (float)parts, z, -0.02f);
                    CampTube(m, KitMaterial.Timber, wood, path, [0.02f], m.Pick(4, 3, 3), Cut.Open);
                }
                int bays = m.Pick(4, 2, 1), around = m.Pick(8, 4, 3);
                for (int b = 0; b < bays; b++)
                {
                    // Each hide overlaps the next like a shingle, and its edge is ragged.
                    float za = float.Lerp(z1, z0, b / (float)bays) + (b > 0 ? 0.08f : 0), zb2 = float.Lerp(z1, z0, (b + 1f) / bays);
                    var p = new Vector3[around + 1, 2];
                    for (int i = 0; i <= around; i++)
                        for (int j = 0; j < 2; j++) p[i, j] = Arch(i / (float)around, (j == 0 ? za : zb2) + (m.Near && j == 0 && i > 0 && i < around ? 0.05f * Fold(i + b) : 0), 0.015f + 0.016f * ((b + j) % 2) + (m.Near ? 0.012f * Fold(i * 1.3f + b) : 0)) with { };
                    for (int i = 0; i <= around; i += around) for (int j = 0; j < 2; j++) p[i, j].Y = 0;
                    CampCloth(m, b % 2 == 0 ? KitMaterial.Hide : KitMaterial.Canvas, b % 2 == 0 ? Rgb(0.95f, 0.88f, 0.80f) : Rag(b), Times(Rag(b), 0.6f), Reverse(p));
                }
                // The back is stuffed shut with a blanket.
                var end = new Vector3[around + 1];
                for (int i = 0; i <= around; i++) end[i] = Arch(1 - i / (float)around, z0 + 0.02f, 0) with { Y = i == 0 || i == around ? 0 : Arch(1 - i / (float)around, z0, 0).Y };
                m.Poly(KitMaterial.Canvas, Rag(3), end.Reverse().ToArray());
                m.Poly(KitMaterial.Canvas, Times(Rag(3), 0.6f), end);
                Bed(0, -0.1f, 0.95f, 0.7f);
                if (!m.Far)
                {
                    CampBasket(m, Rgb(0.8f, 0.7f, 0.56f), 1.0f, 0, 0.98f, 0.2f, 0.26f, KitMaterial.Cloth, Rag(2));
                    CampPole(m, wood, new(-hw + 0.02f, 0, 0.98f), new(-hw + 0.3f, 1.5f, 0.6f), 0.017f, 0.014f, 4);
                }
                break;
            }
            case 3:
            {
                // Two crates, some boards and an old sailcloth.
                float h = 1.18f;
                uint board = Rgb(0.84f, 0.80f, 0.74f);
                CampCrate(m, board, -hw + 0.32f, 0, -0.45f, 0.6f, 0.62f, 0.9f, 0.05f);
                CampCrate(m, Times(board, 0.9f), -hw + 0.34f, 0.62f, -0.5f, 0.52f, 0.5f, 0.66f, -0.12f);
                CampPole(m, wood, new(hw - 0.05f, 0, 0.42f), new(hw - 0.1f, h + 0.22f, 0.38f), 0.034f, 0.028f);
                if (!m.Far) CampPole(m, wood, new(hw - 0.05f, 0, -0.85f), new(hw - 0.1f, h - 0.1f, -0.82f), 0.034f, 0.028f);
                if (!m.Far) CampPole(m, wood, new(-0.45f, 0, 0.5f), new(-0.5f, h + 0.25f, 0.42f), 0.03f, 0.026f);
                // Boards at the back, no two of a length.
                int planks = m.Pick(6, 2, 0);
                for (int i = 0; i < planks; i++)
                {
                    float w = 1.75f / planks, x = -0.42f + (i + 0.5f) * w, tall = h - 0.12f - 0.14f * Fold(i * 2.1f);
                    using (m.Within(Matrix4x4.CreateRotationX(-0.10f) * Matrix4x4.CreateTranslation(x, 0, -0.9f)))
                        m.Box(KitMaterial.Planks, Times(board, 0.8f + 0.07f * (i % 4)), new(-w * 0.46f, 0, -0.015f), new(w * 0.46f, tall, 0.015f));
                }
                Drape(6, 4, (u, t) =>
                {
                    float x = float.Lerp(hw + 0.1f, -hw - 0.02f, u), roof = h + 0.2f - 0.02f * Fold(u * 3);
                    if (t == 0) return new(x, roof - 0.16f - 0.10f * Fold(u * 2 + 1), 0.62f);
                    float s = (t - 0.25f) / 0.75f;
                    return new(x, roof - 0.18f * s - 0.09f * 4 * s * (1 - s) * MathF.Sin(u * MathF.PI), 0.52f - 1.55f * s);
                }, k => k == 0 ? Rag(4) : Rag(k), 1);
                Bed(0.25f, -0.2f, 0.85f, 0.52f);
                if (m.Near) CampFullSack(m, Rag(5), -hw + 0.35f, 0, 0.45f, 0.17f, 0.42f, false, White);
                break;
            }
            default:
            {
                // A tilt over one bent pole: a narrow burrow against the wind, a handful of things before it.
                float h = 1.3f;
                Vector3 mouth = new(0.55f, h, 0.72f), tail = new(-0.75f, 0.16f, -0.95f);
                if (!m.Far)
                {
                    CampPole(m, wood, new(0.05f, 0, 1.0f), mouth + new Vector3(0.03f, 0.13f, -0.02f), 0.032f, 0.024f);
                    CampPole(m, wood, new(1.2f, 0, 0.55f), mouth + new Vector3(-0.04f, 0.15f, 0.0f), 0.032f, 0.024f);
                    CampTube(m, KitMaterial.Timber, wood, [tail, Vector3.Lerp(tail, mouth, 0.5f) + new Vector3(0, 0.05f, 0), mouth + new Vector3(0.1f, 0.06f, 0.12f)], [0.03f, 0.028f, 0.02f], m.Pick(5, 3, 3));
                }
                foreach (int s in (ReadOnlySpan<int>)[1, -1])
                {
                    Vector3 near = s > 0 ? new(1.3f, 0, 0.42f) : new(-0.2f, 0, 1.02f), far = s > 0 ? new(-0.45f, 0, -1.05f) : new(-1.2f, 0, -0.6f);
                    int along = m.Pick(4, 2, 1), up = m.Pick(3, 1, 1);
                    for (int b = 0; b < (m.Far ? 1 : 2); b++)
                    {
                        var p = new Vector3[along + 1, up + 1];
                        for (int i = 0; i <= along; i++)
                            for (int j = 0; j <= up; j++)
                            {
                                float a = m.Far ? i / (float)along : b * 0.46f + i / (float)along * 0.54f, t = j / (float)up;
                                Vector3 q = Vector3.Lerp(Vector3.Lerp(near, far, a), Vector3.Lerp(mouth, tail, a) + new Vector3(0, 0.04f + 0.012f * b, 0), t);
                                if (m.Near) q.Y += (j == 0 ? 0 : -0.10f * 4 * t * (1 - t)) + (j is > 0 && j < up ? 0.05f * Fold(i * 1.7f + b + s) : 0);
                                p[i, j] = q + new Vector3(0, j == 0 ? 0 : 0.014f * b, 0);
                            }
                        uint cloth = Rag(b * 2 + (s > 0 ? 0 : 1));
                        CampCloth(m, KitMaterial.Canvas, cloth, Times(cloth, 0.62f), s > 0 ? p : Reverse(p));
                    }
                }
                Bed(0.05f, 0.05f, 0.55f, 0.75f);
                CampCrate(m, Rgb(0.80f, 0.74f, 0.66f), 1.05f, 0, -0.65f, 0.5f, 0.42f, 0.46f, 0.5f, false);
                if (!m.Far)
                {
                    CampPot(m, KitMaterial.Planks, Rgb(0.72f, 0.60f, 0.48f), new(-0.75f, 0, 0.82f), 0.15f, 0.24f, Rgb(0.10f, 0.13f, 0.14f), false);
                    if (m.Near) for (int i = 0; i < 4; i++) CampStone(m, Rgb(0.62f, 0.60f, 0.56f), i < 2 ? -1.25f + 0.3f * i : 0.9f + 0.28f * (i - 2), i < 2 ? -0.45f - 0.3f * i : 0.02f - 0.24f * (i - 2), 0.10f);
                }
                break;
            }
        }

        static float Fold(float x) => MathF.Sin(x * 5.1f + 0.7f) * 0.6f + MathF.Sin(x * 11.3f) * 0.4f;
        // From the ridge down to the ground, hanging in between.
        static float Hang(float top, float t, float sag) => t >= 1 ? 0 : top * (1 - t) - sag * 4 * t * (1 - t);
        static Vector3[,] Reverse(Vector3[,] p)
        {
            int nu = p.GetLength(0), nv = p.GetLength(1);
            var q = new Vector3[nu, nv];
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) q[i, j] = p[nu - 1 - i, j];
            return q;
        }

        // Cloth from (0,0) at the upper right seen from behind to (1,1) at the lower left, sewn from strips.
        void Drape(int across, int down, Func<float, float, Vector3> at, Func<int, uint> tint, int strips = 2)
        {
            across = m.Pick(across, Math.Min(across, 2), 1);
            down = m.Pick(down, Math.Min(down, 2), 1);
            strips = m.Far ? 1 : strips;
            for (int k = 0; k < strips; k++)
            {
                int n = Math.Max(1, across / strips);
                var p = new Vector3[n + 1, down + 1];
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= down; j++)
                        // The grid runs from the ground up, to the right seen from outside, which is behind.
                        p[i, j] = at((k + i / (float)n) / strips, 1 - j / (float)down);
                CampCloth(m, KitMaterial.Canvas, tint(k), Times(tint(k), 0.78f), p);
            }
        }

        void Bed(float x, float z, float rx, float rz)
        {
            if (m.Far) return;
            CampHeap(m, KitMaterial.Straw, Rgb(0.86f, 0.78f, 0.62f), x, z, rx, rz, 0.13f, 0.18f);
            if (m.Near) CampSack(m, KitMaterial.Canvas, Rag(3), new(x + 0.05f, 0.08f, z), rx * 1.4f, rz * 1.0f, 0.12f, QuarterTurn + 0.08f, 0.6f, 0.75f, 0, White, 6);
        }
    }
}
