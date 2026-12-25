using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Legs, toes and webs.</summary>
internal static partial class Birds
{
    /// <summary>Where a leg comes out of the body, in the body's own frame.</summary>
    private static Vector3 Hip(Form f) => new(f.Leg.Spread * .85f, -f.Leg.Below * f.Deep, f.Leg.Along * f.Body);

    /// <summary>How high the joint over the toes is when the foot is flat on the ground.</summary>
    private static float Sole(LegForm l) => l.Thin * 1.25f;

    private static void DrawLeg(BirdMesh m, Figure g, bool left, int lod)
    {
        LegForm l = g.F.Leg;
        Footing foot = left ? g.P.Left : g.P.Right;
        Vector3 hip = Hip(g.F);
        if (!left) hip.X = -hip.X;
        if (g.P.Tucked) hip.Y += .12f * g.F.Deep;
        hip = Vector3.Transform(g.InBody(hip), g.Lean);
        // The ankle is the joint that shows, and it bends backwards.
        Vector3 ankle = Limbs.Joint(hip, foot.At, l.Tibia, l.Tarsus, foot.Toes < -120 ? new Vector3(0, -1, -.2f) : -Vector3.UnitZ);
        if (g.P.Tucked) ankle = Vector3.Lerp(hip, foot.At, .45f) - g.BodyWay(new Vector3(0, .05f * g.F.Deep, 0));
        float thigh = l.Thigh * (g.P.Tucked ? .7f : 1);
        Vector3 On(float h) => h < 1 ? Vector3.Lerp(hip, ankle, h) : Vector3.Lerp(ankle, foot.At, h - 1);

        bool small = g.F.Body < .13f;
        int sides = lod == 0 ? small ? 4 : 6 : 3;
        if (lod == 2)
        {
            if (l.Tarsus + l.Tibia < .12f) return;
            m.Skin = KitMaterial.Skin;
            m.Rod([hip + (hip - foot.At) * .22f, hip, foot.At - new Vector3(0, foot.Toes < 0 ? 0 : Sole(l), 0)], [0, l.Thigh * .7f, l.Thin * 1.6f], 3, i => i <= 1 ? l.Feathers : l.Ink, true);
            return;
        }

        m.Skin = g.F.Plumage;
        // It begins well inside the body.
        float down = l.Feathered, up = -MathF.Min(.9f, 1.5f * thigh / l.Tibia);
        uint soft = l.Feathers;
        if (down > 1 && lod == 0)
            m.Rod([On(up), On(up * .35f), On(.18f), On(.62f), On(1), On(Mix(1, down, .55f)), On(down), On(2)],
                  [0, thigh * .74f, thigh, thigh * .78f, thigh * .54f, thigh * .42f, thigh * .34f, 0], sides, _ => soft, true, true, 1.28f);
        else if (down > 1) m.Rod([On(up), On(0), On(.8f), On(down)], [0, thigh, thigh * .7f, thigh * .35f], sides, _ => soft, true);
        else if (lod == 0)
            m.Rod([On(up), On(up * .3f), On(down * .22f), On(down * .62f), On(down), On(down * .98f)], [0, thigh * .72f, thigh * .86f, thigh * .50f, l.Thin * 1.12f, 0], sides, _ => soft, true, true, 1.45f);
        else m.Rod([On(up), On(0), On(down)], [0, thigh, l.Thin * 1.2f], sides, _ => soft, true);

        m.Skin = KitMaterial.Skin;
        uint ink = l.Ink, dark = Tint.Scale(ink, .82f);
        if (down <= 1)
        {
            // A long leg can be folded so far that the joint has to be closed on both sides.
            if (lod == 0 && l.Tarsus > .12f)
            {
                m.Rod([On(down * .94f), On(1), On(1) + Vector3.Normalize(ankle - hip) * l.Thin], [l.Thin, l.Thin * 1.42f, 0], 5, i => i > 0 ? dark : ink, sharpEnd: true);
                m.Rod([On(1) - Vector3.Normalize(foot.At - ankle) * l.Thin, On(1), On(1.10f), On(2), On(2.02f)], [0, l.Thin * 1.42f, l.Thin * .95f, l.Thin * 1.2f, 0], 5, i => i <= 1 ? dark : ink, true, true);
            }
            else if (lod == 0) m.Rod([On(down * .94f), On(1), On(1.16f), On(2), On(2.02f)], [l.Thin, l.Thin * 1.42f, l.Thin * .95f, l.Thin * 1.2f, 0], small ? 3 : 5, i => i == 1 ? dark : ink, sharpEnd: true);
            else m.Rod([On(down), On(1), On(2)], [l.Thin, l.Thin * 1.3f, l.Thin], 3, _ => ink);
        }
        else if (down < 2) m.Rod([On(down * .96f), On(2), On(2.02f)], [l.Thin, l.Thin * 1.2f, 0], small ? 3 : 5, _ => ink, sharpEnd: true);

        // Toes, in the plane of the ground and then turned with the foot.
        float sole = Sole(l);
        Vector3 Turned(float way, float along, float high)
        {
            float shut = foot.Toes < -20 ? Mix(1, .35f, Smooth(-20, -70, foot.Toes)) : 1, a = Rad(MathF.Abs(way) > 90 ? foot.Toes < -120 ? way - 180 : way : way * shut);
            Vector3 v = new(MathF.Sin(a) * along, high - sole, MathF.Cos(a) * along);
            return foot.At + Limbs.Pitch(v, Rad(foot.Toes));
        }
        float turn = left ? 6 : -6;
        float[] ways = l.TwoToes ? [-10, 24] : [-27, 0, 27];
        if (l.TwoToes && !left) ways = [10, -24];
        for (int i = 0; i < ways.Length; i++)
        {
            float way = ways[i] + turn, length = l.Toe * (l.TwoToes ? i == 0 ? 1 : .62f : i == 1 ? 1 : .84f), thin = l.Thin * (l.TwoToes && i == 0 ? 1.7f : 1);
            Toe(way, length, thin);
        }
        if (!l.TwoToes && l.Hind > 0 && lod == 0) Toe(180 + turn, l.Toe * l.Hind, l.Thin);

        void Toe(float way, float length, float thin)
        {
            if (lod == 1) m.Rod([Turned(way, 0, sole), Turned(way, length, thin * .4f)], [thin * 1.1f, thin], 3, _ => ink, sharpEnd: true);
            else if (small) m.Rod([Turned(way, 0, sole), Turned(way, length * (1 - l.Claw), thin * .8f), Turned(way, length, thin * .1f)], [thin * 1.1f, thin * .8f, 0], 3, i => i >= 2 ? l.Nail : ink, sharpEnd: true);
            else
                m.Rod([Turned(way, -thin * .7f, sole), Turned(way, -thin * .7f, sole), Turned(way, length * (1 - l.Claw) * .97f, thin * .84f), Turned(way, length * (1 - l.Claw), thin * .74f), Turned(way, length, thin * .1f)],
                      [0, thin * 1.1f, thin * .84f, thin * .56f, 0], 4, i => i >= 3 ? l.Nail : ink, true, true);
        }

        if (l.Web)
            for (int i = 0; i < 2; i++)
            {
                float a = ways[i] + turn, b = ways[i + 1] + turn, la = l.Toe * (i == 0 ? .84f : 1) * (1 - l.Claw), lb = l.Toe * (i == 0 ? 1 : .84f) * (1 - l.Claw);
                Vector3 p0 = Turned(a, 0, l.Thin * .8f), p1 = Turned(b, lb, l.Thin * .5f), p2 = Turned(a, la, l.Thin * .5f), p3 = Turned((a + b) / 2, (la + lb) / 2 * .86f, l.Thin * .5f);
                Vector3 n = Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0)) * (l.Thin * .01f);
                uint web = Tint.Scale(ink, .92f);
                // Hollow in front, so it has to be cut from the middle of the front to the root.
                m.Patch(2, 2, [p2 + n, p0 + n, p3 + n, p1 + n], (r, c) => new Vector2(r, c) * l.Toe, (_, _) => web);
                m.Patch(2, 2, [p1 - n, p0 - n, p3 - n, p2 - n], (r, c) => new Vector2(c, r) * l.Toe, (_, _) => web);
            }
    }
}
