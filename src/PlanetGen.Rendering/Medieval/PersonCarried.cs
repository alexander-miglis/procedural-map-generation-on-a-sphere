using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// What Townsfolk have about them, for people with a skeleton: the same scabbards and quivers, but each as something one
/// bone carries. They are drawn as somebody who stands straight up would have them.
/// </summary>
internal static partial class Folk
{
    /// <summary>Middle of the hips of whoever stands straight, which is what the places below are measured from.</summary>
    public static readonly Vector3 Upright = new Pose().Hip;

    private static Pose Straight()
    {
        var o = new Pose();
        for (int i = 0; i < 2; i++)
        {
            o.Plant(i, 0.09f, 0);
            o.Reach(i, 0.24f, 0.02f, 0.02f);
        }
        return o.Solve();
    }

    /// <summary>Everything on the belt, the back and the head, with the name of the bone it goes with.</summary>
    public static IEnumerable<(string Bone, KitMesh Mesh)> Carried(Dress k)
    {
        Dress none = k with { Scabbard = false, Quiver = false, Satchel = false, PurseAtBelt = false, Drum = false, LuteOnBack = false, ShieldOnBack = false, Creel = false, Coil = false, Sack = false, HeadBasket = false };
        Pose o = Straight();
        Pose.Figure f = Shape(k);
        Garment g = Coat(new MoverMesh("coat"), k, o, f, 0);
        KitMesh Of(Dress d)
        {
            var m = new MoverMesh("carried");
            Worn(m, d, o, f, g, 0);
            return m.Mesh;
        }

        // Whatever hangs on a strap comes with one, laid over the clothes of Townsfolk, which are not those of these people.
        int corners = 0, strap = 0;
        if (k.Satchel || k.Drum || k.Quiver)
        {
            KitMesh alone = Of(none with { Coil = true });
            (corners, strap) = (alone.Vertices.Count, alone.Indices.Count);
        }
        KitMesh Without(KitMesh m, bool strapFirst)
        {
            m.Indices.RemoveRange(strapFirst ? 0 : m.Indices.Count - strap, strap);
            m.Vertices.RemoveRange(strapFirst ? 0 : m.Vertices.Count - corners, corners);
            if (strapFirst) for (int i = 0; i < m.Indices.Count; i++) m.Indices[i] -= (uint)corners;
            return m;
        }

        if (k.Scabbard) yield return ("hips", Of(none with { Scabbard = true }));
        if (k.Satchel) yield return ("hips", Without(Of(none with { Satchel = true }), false));
        if (k.Drum) yield return ("hips", Without(Of(none with { Drum = true }), true));
        if (k.Quiver) yield return ("chest", Without(Of(none with { Quiver = true }), true));
        if (k.LuteOnBack) yield return ("chest", Of(none with { LuteOnBack = true }));
        if (k.ShieldOnBack) yield return ("chest", Of(none with { ShieldOnBack = true }));
        if (k.Creel) yield return ("chest", Of(none with { Creel = true }));
        if (k.Sack) yield return ("chest", Of(none with { Sack = true }));
        if (k.HeadBasket) yield return ("head", Of(none with { HeadBasket = true }));
    }

    /// <summary>What is in a hand, as the hand sees it.</summary>
    public static KitMesh InHand(Dress k, Doing doing, int hand)
    {
        var m = new MoverMesh("held");
        Thing t = hand == 0 ? k.Left : k.Right;
        // A bow is drawn unbent: its string would have to go by the other hand.
        Things.Draw(m, t, k, t == Thing.Bow ? Straight() : Doings.Of(k, doing, 0), hand, 0);
        return m.Mesh;
    }
}
