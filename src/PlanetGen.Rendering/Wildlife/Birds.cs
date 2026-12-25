using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// Birds, reptiles and a butterfly. The birds are one construction, trunk, neck, head, bill, wings, tail and legs, with a
/// table of measurements and colours each; the others have builders of their own.
/// </summary>
internal static partial class Birds
{
    public static KitMesh Pose(Species species, int individual, int lod, Motion motion, float phase)
    {
        phase -= MathF.Floor(phase);
        float stride = Stride(species, motion);
        switch (species)
        {
            case Species.Crocodile or Species.Monitor or Species.Iguana: return Lizard(species, individual, lod, motion, phase, stride);
            case Species.Tortoise: return Tortoise(individual, lod, motion, phase, stride);
            case Species.Viper: return Snake(individual, lod, motion, phase, stride);
            case Species.Butterfly: return Butterfly(individual, lod, motion, phase);
        }

        Form f = Of(species, individual);
        var m = new BirdMesh(species.ToString()) { Grain = f.Grain };
        // The young have the same stride in the world, so for their size it is a longer one.
        Stance p = Posed(species, f, individual, motion, phase, stride / f.Scale);
        var g = new Figure(f, p);
        Matrix4x4 size = Matrix4x4.CreateScale(f.Scale);
        m.Frame = g.Lean * size;
        g.DrawTrunk(m, lod);
        DrawBill(m, g, lod);
        DrawEyes(m, g, lod);
        DrawTail(m, g, lod);
        if (f.Flippers) m.BothSides(() => DrawFlipper(m, g, lod));
        else if (p.Spread)
        {
            var wing = new Spread(g);
            m.BothSides(() => wing.Draw(m, lod));
        }
        else m.BothSides(() => DrawFolded(m, g, lod));
        f.Extra?.Invoke(m, g, lod);
        m.Frame = size;
        DrawLeg(m, g, true, lod);
        DrawLeg(m, g, false, lod);
        return m.Mesh;
    }

    public static bool Can(Species species, Motion motion) => species switch
    {
        Species.Crocodile => motion is Motion.Stand or Motion.Walk or Motion.Lie or Motion.Swim,
        Species.Tortoise or Species.Iguana => motion is Motion.Stand or Motion.Walk or Motion.Feed,
        Species.Monitor => motion is Motion.Stand or Motion.Walk or Motion.Run or Motion.Feed,
        Species.Viper => motion is Motion.Walk or Motion.Lie,
        Species.Butterfly => motion is Motion.Stand or Motion.Fly,
        Species.Penguin => motion is Motion.Stand or Motion.Walk or Motion.Feed or Motion.Swim or Motion.Lie,
        Species.Ostrich => motion is Motion.Stand or Motion.Walk or Motion.Feed or Motion.Run,
        _ => motion switch
        {
            Motion.Stand or Motion.Feed or Motion.Walk or Motion.Fly => true,
            Motion.Glide => Glides(species),
            Motion.Swim => Floats(species),
            Motion.Lie => species == Species.Peafowl,
            _ => false
        }
    };

    private static bool Glides(Species species) => species is not (Species.Puffin or Species.Sparrow or Species.Starling or Species.Grouse or Species.Peafowl or Species.Duck);

    private static bool Floats(Species species) => species is Species.Gull or Species.Puffin or Species.Cormorant or Species.Pelican or Species.Albatross
        or Species.Goose or Species.Swan or Species.Duck;

    public static float Stride(Species species, Motion motion)
    {
        if (motion is Motion.Stand or Motion.Feed or Motion.Lie || !Can(species, motion)) return 0;
        switch (species)
        {
            case Species.Crocodile: return motion == Motion.Swim ? 1.5f : .86f;
            case Species.Monitor: return motion == Motion.Run ? .84f : .46f;
            case Species.Iguana: return .32f;
            case Species.Tortoise: return .24f;
            case Species.Viper: return .34f;
            case Species.Butterfly: return .28f;
        }
        Form f = Of(species, 1);
        return motion switch { Motion.Walk => f.Walk, Motion.Run => f.Run, Motion.Fly => f.Fly, Motion.Glide => f.Glide, _ => f.Swim };
    }

    private static Form Of(Species species, int who) => species switch
    {
        Species.Gull => Gull(who),
        Species.Puffin => Puffin(who),
        Species.Cormorant => Cormorant(who),
        Species.Pelican => Pelican(who),
        Species.Albatross => Albatross(who),
        Species.Penguin => Penguin(who),
        Species.Goose => Goose(who),
        Species.Swan => Swan(who),
        Species.Duck => Duck(who),
        Species.Heron => Heron(who),
        Species.Stork => Stork(who),
        Species.Crane => Crane(who),
        Species.Flamingo => Flamingo(who),
        Species.Ibis => Ibis(who),
        Species.GoldenEagle => GoldenEagle(who),
        Species.SeaEagle => SeaEagle(who),
        Species.Buzzard => Buzzard(who),
        Species.SnowyOwl => SnowyOwl(who),
        Species.Vulture => Vulture(who),
        Species.Raven => Raven(who),
        Species.Rook => Rook(who),
        Species.Pigeon => Pigeon(who),
        Species.Sparrow => Sparrow(who),
        Species.Starling => Starling(who),
        Species.Swallow => Swallow(who),
        Species.Grouse => Grouse(who),
        Species.Ostrich => Ostrich(who),
        Species.Macaw => Macaw(who),
        Species.Toucan => Toucan(who),
        Species.Hornbill => Hornbill(who),
        _ => Peafowl(who)
    };
}
