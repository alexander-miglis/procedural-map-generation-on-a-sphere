// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using D = PlanetGen.Rendering.Medieval.Architecture.IberianDoor;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// The houses that stand wall to wall along an Iberian street, dealt from a pack of cards so that no town draws the same hand.
public static partial class Architecture
{
    /// <summary>What is at street level: a plain door, a horseshoe, a pointed arch, a shop, a shop under an arch, a gate for carts, two doors.</summary>
    internal enum IberianDoor { Plain, Moorish, Pointed, Shop, Arch, Cart, Two, Bench }
    /// <summary>What the first floor shows the street.</summary>
    internal enum IberianUpper { Windows, Balconies, Long, Corridor, Box, Twins, Slits, Shutters }
    /// <summary>What the house ends in. Step is a terrace before a taller back; Mirador a lookout over the roofs.</summary>
    internal enum IberianCrest { Eaves, Gable, Fore, Shed, Hip, Terrace, Merlons, Posts, Arches, Step, Mirador }

    /// <summary>One house of a street, its main features chosen by hand.</summary>
    /// <param name="Clay">Which tiles, see <see cref="IberianCover.Of"/>.</param>
    /// <param name="Back">Behind it: 0 more house, 1 a yard, 2 a yard with a wing in it.</param>
    /// <param name="Stand">What carries its front, where the street runs on under it.</param>
    private readonly record struct IberianCard(int Floors, C Low, C High, R Crest, int Clay, D Door, U Upper, int Back = 0, float Jetty = 0, IberianStand Stand = IberianStand.None);

    private static readonly IberianCard[] IberianTownPack =
    [
        new(2, C.White, C.White, R.Eaves, 0, D.Moorish, U.Balconies, 1),
        new(3, C.Toledo, C.Toledo, R.Posts, 1, D.Plain, U.Long, 2),
        new(3, C.Gold, C.Studs, R.Eaves, 0, D.Shop, U.Windows, 0, 0.42f),
        new(2, C.Ochre, C.Ochre, R.Terrace, 0, D.Plain, U.Box, 1),
        new(4, C.White, C.White, R.Shed, 2, D.Plain, U.Shutters, 2),
        new(3, C.Brick, C.Brick, R.Arches, 0, D.Pointed, U.Twins),
        new(3, C.White, C.White, R.Step, 0, D.Arch, U.Balconies),
        new(2, C.Rubble, C.White, R.Gable, 1, D.Plain, U.Corridor, 1),
        new(3, C.Oxblood, C.Oxblood, R.Eaves, 2, D.Moorish, U.Shutters, 1),
        new(4, C.Gold, C.Gold, R.Hip, 0, D.Pointed, U.Twins, 2),
        new(3, C.Rubble, C.Nogged, R.Fore, 3, D.Two, U.Windows, 0, 0.36f),
        new(2, C.White, C.White, R.Mirador, 0, D.Moorish, U.Box),
        new(3, C.Earth, C.Earth, R.Eaves, 1, D.Plain, U.Slits, 2),
        new(3, C.Rose, C.Rose, R.Terrace, 0, D.Shop, U.Long, 1),
        new(4, C.White, C.White, R.Posts, 0, D.Arch, U.Shutters),
        new(2, C.Toledo, C.White, R.Gable, 2, D.Bench, U.Balconies, 2)
    ];

    private static readonly IberianCard[] IberianTerracePack =
    [
        new(2, C.White, C.White, R.Eaves, 0, D.Bench, U.Windows, 1),
        new(2, C.White, C.White, R.Terrace, 0, D.Plain, U.Shutters, 1),
        new(3, C.Rubble, C.Studs, R.Eaves, 1, D.Plain, U.Windows, 0, 0.38f),
        new(2, C.Adobe, C.Adobe, R.Shed, 2, D.Plain, U.Slits, 2),
        new(2, C.Ochre, C.Ochre, R.Eaves, 0, D.Moorish, U.Shutters, 1),
        new(3, C.White, C.White, R.Posts, 1, D.Shop, U.Windows, 2),
        new(2, C.Rubble, C.Rubble, R.Gable, 3, D.Plain, U.Corridor, 1),
        new(3, C.White, C.White, R.Fore, 0, D.Plain, U.Box, 1),
        new(2, C.Rose, C.Rose, R.Eaves, 2, D.Shop, U.Balconies, 2),
        new(2, C.Toledo, C.Toledo, R.Eaves, 0, D.Two, U.Shutters, 1),
        new(3, C.White, C.White, R.Step, 0, D.Bench, U.Long),
        new(2, C.White, C.Nogged, R.Gable, 1, D.Plain, U.Windows, 1, 0.34f),
        new(1, C.White, C.White, R.Posts, 0, D.Bench, U.Windows, 2),
        new(3, C.Oxblood, C.Oxblood, R.Shed, 0, D.Plain, U.Shutters, 1),
        new(2, C.Brick, C.Brick, R.Terrace, 0, D.Arch, U.Balconies, 1),
        new(3, C.White, C.White, R.Eaves, 2, D.Moorish, U.Corridor, 2)
    ];

    private static readonly IberianCard[] IberianNarrowPack =
    [
        new(3, C.White, C.White, R.Gable, 0, D.Plain, U.Balconies, 1),
        new(4, C.Brick, C.Brick, R.Posts, 1, D.Arch, U.Shutters),
        new(5, C.White, C.White, R.Shed, 0, D.Shop, U.Shutters, 1),
        new(4, C.Rubble, C.Studs, R.Eaves, 0, D.Shop, U.Windows, 0, 0.40f),
        new(3, C.Ochre, C.Ochre, R.Terrace, 0, D.Moorish, U.Box, 1),
        new(4, C.Toledo, C.Toledo, R.Fore, 2, D.Plain, U.Twins, 1),
        new(3, C.White, C.White, R.Arches, 0, D.Arch, U.Long, 2),
        new(5, C.Gold, C.Gold, R.Hip, 1, D.Pointed, U.Twins),
        new(4, C.Oxblood, C.Oxblood, R.Eaves, 2, D.Shop, U.Corridor, 1),
        new(3, C.Gold, C.Nogged, R.Gable, 1, D.Plain, U.Windows, 1, 0.38f),
        new(4, C.White, C.White, R.Mirador, 0, D.Moorish, U.Box),
        new(3, C.Rubble, C.White, R.Eaves, 3, D.Shop, U.Corridor, 2),
        new(5, C.Rose, C.Rose, R.Terrace, 0, D.Plain, U.Balconies, 1),
        new(4, C.White, C.White, R.Step, 0, D.Shop, U.Shutters),
        new(3, C.Earth, C.Earth, R.Shed, 1, D.Pointed, U.Slits, 1),
        new(4, C.White, C.White, R.Gable, 2, D.Moorish, U.Box, 2)
    ];

    private static readonly IberianCard[] IberianWidePack =
    [
        new(2, C.White, C.White, R.Eaves, 0, D.Cart, U.Balconies, 1),
        new(3, C.Toledo, C.Toledo, R.Posts, 0, D.Two, U.Windows, 2),
        new(2, C.Gold, C.Gold, R.Arches, 1, D.Cart, U.Twins, 1),
        new(3, C.Rubble, C.Studs, R.Eaves, 1, D.Two, U.Corridor, 1, 0.36f),
        new(2, C.White, C.White, R.Step, 0, D.Cart, U.Long),
        new(3, C.Ochre, C.Ochre, R.Hip, 0, D.Arch, U.Balconies, 2),
        new(2, C.Brick, C.Brick, R.Terrace, 0, D.Two, U.Twins, 1),
        new(3, C.White, C.White, R.Mirador, 2, D.Moorish, U.Box),
        new(2, C.Rubble, C.White, R.Eaves, 3, D.Cart, U.Corridor, 2),
        new(3, C.White, C.White, R.Fore, 0, D.Shop, U.Shutters, 1),
        new(2, C.Rose, C.Rose, R.Posts, 2, D.Cart, U.Shutters, 1),
        new(3, C.Gold, C.Gold, R.Eaves, 0, D.Pointed, U.Balconies, 2),
        new(2, C.Earth, C.Earth, R.Merlons, 0, D.Cart, U.Twins, 1),
        new(3, C.White, C.White, R.Terrace, 0, D.Arch, U.Box, 2),
        new(2, C.Oxblood, C.Oxblood, R.Eaves, 2, D.Two, U.Long, 1),
        new(2, C.Rubble, C.Nogged, R.Eaves, 0, D.Shop, U.Windows, 2, 0.40f)
    ];

    private static readonly IberianCard[] IberianArcadePack =
    [
        new(3, C.White, C.White, R.Eaves, 0, D.Shop, U.Balconies, 0, 0, IberianStand.Piers),
        new(3, C.Rubble, C.Studs, R.Eaves, 1, D.Shop, U.Windows, 1, 0, IberianStand.Posts),
        new(2, C.Brick, C.Brick, R.Arches, 0, D.Shop, U.Twins, 0, 0, IberianStand.Moorish),
        new(4, C.Gold, C.Ochre, R.Eaves, 2, D.Two, U.Shutters, 0, 0, IberianStand.Columns),
        new(3, C.Gold, C.Gold, R.Hip, 0, D.Arch, U.Twins, 1, 0, IberianStand.Pointed),
        new(2, C.White, C.White, R.Posts, 1, D.Shop, U.Box, 0, 0, IberianStand.Columns),
        new(3, C.Rose, C.Rose, R.Terrace, 0, D.Arch, U.Long, 0, 0, IberianStand.Piers),
        new(3, C.Rubble, C.White, R.Gable, 3, D.Shop, U.Corridor, 1, 0, IberianStand.Posts),
        new(3, C.Oxblood, C.Oxblood, R.Fore, 2, D.Shop, U.Shutters, 0, 0, IberianStand.Moorish),
        new(4, C.White, C.White, R.Mirador, 0, D.Two, U.Box, 0, 0, IberianStand.Pointed),
        new(2, C.Toledo, C.Nogged, R.Eaves, 0, D.Shop, U.Windows, 0, 0, IberianStand.Posts),
        new(3, C.Toledo, C.Toledo, R.Step, 1, D.Arch, U.Twins, 0, 0, IberianStand.Piers)
    ];

    /// <summary>The dry country: earth and lime, flat roofs that catch the rain, small windows, and a room for the evening on top.</summary>
    private static readonly IberianCard[] IberianPlasterPack =
    [
        new(1, C.White, C.White, R.Terrace, 0, D.Moorish, U.Windows, 1),
        new(2, C.White, C.White, R.Step, 0, D.Plain, U.Slits),
        new(2, C.Adobe, C.Adobe, R.Merlons, 0, D.Pointed, U.Slits, 1),
        new(1, C.Earth, C.Earth, R.Mirador, 0, D.Bench, U.Windows, 1),
        new(2, C.White, C.White, R.Shed, 2, D.Plain, U.Box, 1),
        new(3, C.Ochre, C.Ochre, R.Terrace, 0, D.Moorish, U.Box),
        new(1, C.White, C.White, R.Arches, 1, D.Bench, U.Windows, 2),
        new(2, C.Rose, C.Rose, R.Terrace, 0, D.Two, U.Shutters, 1),
        new(2, C.Adobe, C.White, R.Mirador, 0, D.Moorish, U.Twins),
        new(1, C.Adobe, C.Adobe, R.Eaves, 2, D.Plain, U.Windows, 2),
        new(3, C.Earth, C.Earth, R.Step, 2, D.Pointed, U.Twins),
        new(2, C.White, C.White, R.Terrace, 0, D.Shop, U.Long, 2),
        new(1, C.Ochre, C.Ochre, R.Merlons, 0, D.Moorish, U.Windows, 1),
        new(2, C.White, C.White, R.Posts, 3, D.Bench, U.Slits, 1),
        new(2, C.Oxblood, C.Oxblood, R.Step, 0, D.Moorish, U.Shutters),
        new(3, C.White, C.White, R.Mirador, 1, D.Plain, U.Box)
    ];

    private static uint IberianPaint(Rng rng) => Choose(rng,
        [Rgb(0.34f, 0.52f, 0.72f), Rgb(0.36f, 0.56f, 0.44f), Rgb(0.66f, 0.32f, 0.24f), Rgb(0.82f, 0.62f, 0.42f), Rgb(0.60f, 0.46f, 0.36f), Rgb(0.44f, 0.62f, 0.66f), Rgb(0.78f, 0.52f, 0.28f)]);

    /// <summary>
    /// A house of a row: party walls at its sides, a front with everything the card says, a roof that is
    /// seldom that of its neighbour, and often a yard behind.
    /// </summary>
    /// <param name="far">Triangles the far model may use: what the walls and roofs leave goes into windows.</param>
    private static KitMesh IberianRowHouse(string name, int seed, int lod, float w, float d, IberianCard[] pack, int far)
    {
        var rng = new Rng(seed * 7 + 11);
        var m = new Mason(name, seed, lod);
        IberianCard card = pack[(seed & 0x7fffffff) % pack.Length];
        float side = Chance(rng, 0.5f) ? 1 : -1;
        IberianSkin low = IberianCoated(card.Low, rng), high = card.High == card.Low ? low : IberianCoated(card.High, rng);
        IberianCover cover = IberianCover.Of(card.Clay, rng);
        uint oak = Oak(rng), paint = IberianPaint(rng), dye = Dye(rng);
        var trade = (IberianTrade)(1 + rng.NextInt(9));
        bool iron = Chance(rng, 0.35f), wide = w > 7, thin = w < 5, porch = card.Stand != IberianStand.None;
        int bays = w > 9 ? 4 : wide ? 3 : thin ? 1 : 2, awning = rng.NextInt(3), smoke = rng.NextInt(3), extra = rng.NextInt(6);
        bool shop = card.Door is D.Shop or D.Arch;
        float ground = Draw(rng, porch ? 3.4f : shop || card.Door == D.Cart ? 3.2f : 2.9f, porch ? 3.8f : 3.5f), each = Draw(rng, 2.55f, 2.9f);
        float hw = w / 2, z1 = d / 2 - (card.Jetty > 0 ? 0.34f : Draw(rng, 0.03f, 0.22f)), z0 = -d / 2 + 0.1f;
        float depth = card.Back == 0 ? z1 - z0 : Math.Min(z1 - z0 - 2.6f, Draw(rng, 6.0f, 7.4f)), zb = z1 - depth;

        // ---- How high it goes, and what it ends in.
        int floors = card.Floors;
        var levels = new float[floors];
        for (int k = 1; k < floors; k++) levels[k] = ground + each * (k - 1);
        float attic = floors == 1 ? ground : ground + each * (floors - 1);
        bool loft = card.Crest is R.Posts or R.Arches, step = card.Crest == R.Step, roomy = card.Crest is R.Terrace or R.Merlons or R.Mirador;
        float slope = Draw(rng, 0.33f, 0.44f);
        IberianCap top = card.Crest switch { R.Gable => IberianCap.Gable, R.Fore => IberianCap.Fore, R.Shed => IberianCap.Shed, R.Hip => IberianCap.Hip, R.Terrace or R.Mirador => IberianCap.Flat, R.Merlons => IberianCap.Merlons, _ => IberianCap.Eaves };
        float eaves = attic + (loft ? 2.1f : roomy ? 1.15f : Draw(rng, 0.25f, 0.6f)), split = floors > 1 && !porch && (card.High != card.Low || card.Jetty > 0) ? ground - 0.05f : 0;
        float span = step ? depth * 0.56f : depth, reach = top == IberianCap.Gable ? hw : top == IberianCap.Hip ? Math.Min(hw, span / 2) : top is IberianCap.Fore or IberianCap.Shed ? span : span / 2;
        var body = new IberianBody(-hw, hw, zb, z1, eaves)
        {
            Top = top, Rise = reach * (top is IberianCap.Fore or IberianCap.Shed ? slope * 0.72f : top == IberianCap.Gable ? slope + 0.12f : slope), Off = top == IberianCap.Eaves && !step ? Draw(rng, -0.15f, 0.3f) : 0,
            Split = split, Jetty = card.Jetty, Below = low, Above = high, Cover = cover, Oak = oak, Floors = [.. levels.Skip(1), attic + (loft ? 0.02f : 0)], Party = Sides.Left | Sides.Right,
            Sill = loft ? attic + 0.85f : 0, Sag = Chance(rng, 0.4f) && top != IberianCap.Fore ? Draw(rng, 0.06f, 0.16f) : 0, Skirt = porch ? 0 : Draw(rng, 0.7f, 1.1f), Foot = porch ? ground : 0, Paving = Chance(rng, 0.5f) ? KitMaterial.Plaster : KitMaterial.Brick, PavingTint = Rgb(0.94f, 0.88f, 0.80f)
        };
        float zm = z1 - depth * 0.44f;
        IberianBody? ahead = null;
        if (step)
        {
            // The front stops a storey earlier and carries the terrace of the back.
            float deck = levels[^1];
            ahead = body with { Z0 = zm, Top = IberianCap.Flat, High = deck + 1.0f, Parapet = 1.0f, Hidden = Sides.Back, Floors = levels.Skip(1).Take(floors - 2).ToArray() };
            body = body with { Z1 = zm, Jetty = 0, Split = 0, Top = seed % 2 == 0 ? IberianCap.Shed : IberianCap.Eaves, Rise = seed % 2 == 0 ? span * 0.27f : span / 2 * slope };
        }
        IberianBody street = ahead ?? body;
        // Under a porch the shops stand back and the rooms above keep to the street.
        var recess = new IberianRecess(card.Stand, -hw, hw, 2.9f, card.Stand is IberianStand.Posts or IberianStand.Columns ? 3 : seed % 2 == 0 ? 3 : 2);
        var under = new IberianBody(-hw, hw, zb, z1, ground) { Top = IberianCap.None, Above = low, Below = low, Cover = cover, Oak = oak, Party = Sides.Left | Sides.Right, Skirt = 0.9f };

        // ---- The front.
        int used = (roomy ? 32 : 26) + (thin ? 5 : 0) + (thin && roomy ? 2 : 0) + (split > 0 ? 2 : 0) + (card.Jetty > 0 ? 6 : 0) + (loft ? 5 : 0) + (step ? 14 : 0) + (card.Crest == R.Mirador ? 8 : 0) + (card.Door == D.Moorish ? 7 : card.Door is D.Shop or D.Arch ? 2 : 0) + (card.Upper == U.Box ? 4 : 0) + card.Back switch { 0 => 0, 1 => 8, _ => 14 } + (porch ? 14 : 0);
        var front = new IberianFront(m, street, oak, paint, Math.Clamp((far - used) / 2, 0, 12));
        float bay = w / bays;
        float At(int i) => -hw + bay * (i + 0.5f);
        IberianFront shops = porch ? new(m, under with { Z1 = z1 - recess.Deep }, oak, paint, 0) : front;
        IberianDoors(m, shops, card.Door, w, side, ground, trade, dye, awning, high.Wall == KitMaterial.Brick ? Rgb(1, 0.93f, 0.80f) : extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f));
        int shown = step ? floors - 1 : floors;
        for (int k = 1; k < shown; k++)
        {
            float y = levels[k], room = (k + 1 < levels.Length ? levels[k + 1] : attic) - y;
            U sort = k == 1 ? card.Upper : card.Upper switch { U.Twins => U.Slits, U.Corridor when k == 2 && floors > 3 => U.Corridor, U.Shutters => U.Shutters, U.Balconies when k == 2 && floors > 3 => U.Balconies, _ => k % 2 == 0 && extra > 2 ? U.Shutters : U.Windows };
            IberianStorey(front, sort, k, y, room, w, bays, side, paint, oak, iron, cover.Clay, extra, high.Studs != 0, sort != U.Corridor || k > 1 || floors < 4);
        }
        IberianSolanaOver(m, front, body, loft, card.Crest == R.Arches, attic, eaves, oak, wide, thin);
        if (!loft && !step && !roomy && eaves + (top is IberianCap.Fore ? body.Rise : top == IberianCap.Gable ? body.Rise * 0.7f : 0) - attic > 1.1f)
        {
            // Vents under the roof.
            float y = attic + 0.35f;
            if (top == IberianCap.Gable) front.Slit(0, y, thin ? 0.55f : 0.7f, 0.75f, extra % 2 == 0 ? Head.Round : Head.Flat);
            else for (int i = 0; i < bays; i++) front.Slit(At(i), y, 0.6f, 0.5f);
        }

        List<Opening> Holes(int s)
        {
            if (s == 0) return front.Holes;
            // The storey with the porch in it is drawn by itself.
            if (porch) return Beside(s).Where(o => o.Y >= ground).ToList();
            return Beside(s);
        }
        List<Opening> Beside(int s)
        {
            var holes = new List<Opening>();
            if (s == 2)
                for (int k = 0; k < floors; k++)
                {
                    if (k == 0) holes.Add(low.Door(-side * hw * 0.4f, 0.95f, 2.0f, Head.Flat, paint) with { Frame = 0.12f });
                    if (k > 0 || !thin) holes.Add((k == 0 ? low : high).Glass(side * hw * 0.42f, levels[k] + 1.0f, 0.7f, 0.95f));
                    if (k > 0 && !thin) holes.Add(high.Glass(-side * hw * 0.42f, levels[k] + 0.95f, 0.7f, 1.0f));
                    if (k > 0 && wide) holes.Add(high.Glass(0, levels[k] + 0.95f, 0.7f, 1.0f));
                }
            // Above the neighbours there may be a light in the wall.
            else if (eaves > 8.2f && s == (side > 0 ? 1 : 3)) holes.Add(high.Glass(0.6f, eaves - 1.9f, 0.55f, 0.8f));
            return holes;
        }
        if (porch) IberianUnder(m, under, recess, oak, s => s == 4 ? shops.Holes : s == 0 ? [] : Beside(s).Where(o => o.Y < ground).ToList());
        if (ahead is { } fore)
        {
            IberianRaise(m, fore, s => s == 0 ? front.Holes : []);
            float y = levels[^1];
            IberianRaise(m, body, s => s == 0 ? [high.Door(side * hw * 0.45f, 0.95f, 2.0f, Head.Flat, paint) with { Y = y + 0.02f, Frame = 0.12f }, high.Glass(-side * hw * 0.42f, y + 0.9f, 0.8f, 1.0f)] : Holes(s));
            IberianOnTerrace(m, -hw + 0.3f, hw - 0.3f, zm + 0.2f, z1 - 0.3f, y, side, extra, oak, dye);
        }
        else IberianRaise(m, body, Holes);
        front.Trim();
        if (porch) shops.Trim();
        if (shop || card.Door == D.Cart && wide) IberianSign(m, front.Plane(ground + 0.01f), -side * hw * 0.12f, ground - 0.02f, trade, dye);
        IberianAge(m, front, body, street, extra, w, side, ground, paint);

        // ---- Over the roof.
        uint lime = high.Wall == KitMaterial.Plaster && high.Studs == 0 ? high.Tint : Rgb(1, 0.96f, 0.88f);
        float zc = (body.Z0 + body.Face) / 2, back = body.Z0 + 0.75f;
        if (top is IberianCap.Flat or IberianCap.Merlons && !step)
        {
            bool lookout = card.Crest == R.Mirador;
            IberianSmoke(m, smoke, side * (hw - 0.6f), back, m.Far ? body.High : body.Deck, body.High + 1.1f, lime, cover.Clay);
            float a = Math.Min(2.1f, w * 0.36f), x0 = side > 0 ? -hw + 0.28f : hw - 0.28f - a, aw = thin ? w - 1.35f : Math.Min(3.4f, w * 0.46f), ax = side > 0 ? -hw + 0.27f : hw - 0.27f - aw;
            if (lookout) IberianLookout(m, ax, ax + aw, body.Z0 + 0.02f, body.Z0 + Math.Max(3.2f, a * 1.4f), m.Far ? body.High : body.Deck, body.Deck + 2.75f, high, cover, oak, extra % 2 == 0);
            else IberianStairHead(m, x0, x0 + a, body.Z0 + 0.02f, body.Z0 + 2.7f, body.High, body.Deck, high, cover, paint);
            IberianOnTerrace(m, -hw + 0.35f, hw - 0.35f, body.Z0 + 3.4f, body.Face - 0.4f, body.Deck, side, extra, oak, dye);
        }
        else
        {
            float at = top == IberianCap.Gable ? zc - 0.8f : top == IberianCap.Shed ? body.Z0 + 0.6f : top == IberianCap.Fore ? body.Face - 1.0f : zc - body.Deep * 0.12f;
            float cx = top == IberianCap.Gable ? -side * hw * 0.42f : top == IberianCap.Hip ? -side * hw * 0.3f : -side * (hw - 0.6f);
            IberianSmoke(m, smoke, cx, at, body.High + body.Rise * 0.35f, body.High + body.Rise + 0.85f, lime, cover.Clay);
        }

        // ---- Behind the house.
        if (card.Back > 0) IberianBehind(m, hw, z0, zb, card.Back, side, ground, roomy ? body.Deck : body.High, low, cover, oak, paint, extra);
        m.Mesh.Footprint = new(hw, d / 2);
        return m.Mesh;
    }

    /// <summary>What stands at street level.</summary>
    /// <param name="side">The side the door is on.</param>
    private static void IberianDoors(Mason m, IberianFront front, D door, float w, float side, float ground, IberianTrade trade, uint dye, int awning, uint field)
    {
        float hw = w / 2;
        bool wide = w > 8, thin = w < 5;
        float dx = side * (hw - (thin ? 0.85f : 1.15f)), dw = thin ? 0.95f : 1.1f, wx = -side * hw * (thin ? 0.36f : 0.42f), sill = 1.15f;
        // In a wide front there are two more windows between the door and the far end.
        void Lights(float from, float to, int count, bool bars)
        {
            for (int i = 0; i < count; i++) front.Window(from + (to - from) * (i + 0.5f) / count, sill, thin ? 0.7f : 0.9f, thin ? 0.95f : 1.15f, false, bars);
        }
        switch (door)
        {
            case D.Moorish:
                front.Moorish(dx - side * 0.08f, dw + 0.05f, 2.3f, field);
                Lights(-side * hw, dx - side * 1.1f, wide ? 3 : 1, true);
                break;
            case D.Pointed:
                front.Door(dx, dw + 0.05f, 2.45f, Head.Pointed);
                if (wide) { Lights(-side * hw * 0.2f, dx - side * 1, 1, true); front.Door(-side * hw * 0.6f, 1.9f, 2.6f, Head.Pointed); }
                else front.Slit(wx, 1.5f, 0.45f, 0.9f, Head.Round);
                break;
            case D.Shop or D.Arch:
                front.Door(dx, dw, 2.1f, door == D.Arch ? Head.Round : Head.Flat);
                float room = 2 * hw - 0.3f - (dw + 0.7f), sw = Math.Min(room - 0.5f, wide ? 2.3f : 2.6f), sx = -side * (hw - 0.45f - sw / 2);
                front.Shop(sx, sw, trade, dye, awning, door == D.Arch);
                if (wide)
                {
                    // The second shop of the house, let to somebody else.
                    front.Shop(sx + side * (sw + 0.9f), sw - 0.2f, (IberianTrade)(1 + ((int)trade + 3) % 9), Rgb(0.90f, 0.72f, 0.28f), (awning + 1) % 3, door == D.Arch);
                }
                break;
            case D.Cart:
                float gx = wide ? -side * hw * 0.12f : wx * 0.8f;
                front.Door(gx, wide ? 2.5f : 2.0f, 2.75f, Head.Round);
                front.Door(dx, 0.95f, 2.05f, Head.Flat);
                if (wide) { front.Window(-side * hw * 0.72f, 1.25f, 0.8f, 1.0f, false, true); }
                break;
            case D.Two:
                front.Door(dx, dw, 2.1f, Head.Flat);
                front.Door(-side * (hw - 1.15f), dw, 2.2f, Head.Round);
                if (wide) Lights(-hw * 0.4f, hw * 0.4f, 2, true); else front.Slit(0, 1.5f, 0.45f, 0.7f);
                break;
            default:
                front.Door(dx, dw, 2.15f, door == D.Bench ? Head.Flat : Head.Round);
                Lights(-side * hw, dx - side * 0.8f, wide ? 3 : 1, true);
                if (door == D.Bench)
                    front.Later(() =>
                    {
                        if (m.Far) return;
                        Facade f = front.Plane(0);
                        IberianSkin skin = front.Skin(0);
                        m.Slab(f, skin.Wall, Times(skin.Tint, 0.96f), wx - 0.75f, wx + 0.75f, 0, 0.45f, 0.4f);
                        IberianPlant(m, f.At(wx - 0.5f, 0).X, f.Origin.Z + 0.2f, 0.45f, 0.13f, dye);
                    });
                break;
        }
    }

    /// <summary>The front of one upper floor.</summary>
    /// <param name="last">No other gallery follows above this one.</param>
    private static void IberianStorey(IberianFront front, U sort, int k, float y, float room, float w, int bays, float side, uint paint, uint oak, bool iron, uint clay, int extra, bool studs, bool last)
    {
        float hw = w / 2, bay = w / bays, h = Math.Min(2.0f, room - 0.5f), light = Math.Min(1.15f, room - 1.25f);
        // Nobody measured where the windows of a long front should be, and what stood in the way of one was left out.
        float At(int i) => -hw + bay * (i + 0.5f) + (bays > 2 && !studs ? 0.32f * MathF.Sin((i + 1) * 2.4f + extra * 1.9f + k * (extra % 2)) : 0);
        bool Blind(int i) => bays > 2 && !studs && (i * 2 + k + extra) % 5 == 0;
        switch (sort)
        {
            case U.Balconies:
                for (int i = 0; i < bays; i++)
                    if (bays > 1 && (i + extra) % 3 == 2) front.Window(At(i), y + 0.9f, 0.85f, light);
                    else front.Balcony(At(i), y, h, iron);
                break;
            case U.Long:
                for (int i = 0; i < bays; i++) front.Add(front.Skin(y).Glass(At(i), y + 0.04f, 0.95f, h));
                front.Corridor(-hw + 0.25f, hw - 0.25f, y, y + room - 0.1f, iron, false, 0.72f);
                break;
            case U.Corridor:
                for (int i = 0; i < bays; i++)
                    if (i % 2 == 0) front.Add(front.Skin(y).Glass(At(i), y + 0.04f, 0.9f, h)); else front.Window(At(i), y + 0.9f, 0.8f, light);
                front.Corridor(-hw + 0.02f, hw - 0.02f, y, y + room - (last ? 0.28f : 0.1f), false, last);
                break;
            case U.Box:
                float bx = bays == 1 ? 0 : -side * bay * 0.5f * (bays - 1);
                front.Box(bx, y, bays == 1 ? w * 0.5f : 1.7f, Math.Min(2.0f, room - 0.45f), Mix(oak, paint, extra % 2 == 0 ? 0.65f : 0.1f));
                for (int i = 0; i < bays; i++)
                    if (bays > 1 && MathF.Abs(At(i) - bx) > 1.2f) { if (bays > 2 && MathF.Abs(At(i) + bx) < 0.3f) front.Box(At(i), y, 1.7f, Math.Min(2.0f, room - 0.45f), Mix(oak, paint, extra % 2 == 0 ? 0.65f : 0.1f)); else front.Window(At(i), y + 0.9f, 0.85f, light, extra % 3 == 0); }
                break;
            case U.Twins:
                for (int i = 0; i < bays; i++) if (Blind(i)) front.Slit(At(i), y + 1.1f, 0.4f, 0.8f, Head.Round); else front.Twin(At(i), y + 0.85f, bays == 1 ? 1.5f : 1.3f, Math.Min(1.45f, room - 1.1f), extra % 3 == 0 ? IberianHead.Round : IberianHead.Horseshoe);
                break;
            case U.Slits:
                for (int i = 0; i < bays; i++) if (bays == 1 || (i + k + extra) % 3 != 0) front.Slit(At(i) + (i % 2 == 0 ? 0.15f : -0.1f), y + 1.0f, 0.55f, 0.8f, (extra + i) % 2 == 0 ? Head.Round : Head.Flat);
                break;
            case U.Shutters:
                for (int i = 0; i < bays; i++) if (!Blind(i)) front.Window(At(i), y + 0.85f, bays == 1 ? 0.95f : 0.8f, light, true);
                break;
            default:
                for (int i = 0; i < bays; i++) if (Blind(i)) front.Slit(At(i), y + 1.3f, 0.45f, 0.6f); else front.Window(At(i) + (studs || bays > 2 ? 0 : (i % 2 == 0 ? 0.12f : -0.08f) * (extra - 2.5f) * 0.4f), y + 0.9f, 0.8f, light);
                break;
        }
    }

    /// <summary>The open gallery under the eaves, where a house has one.</summary>
    private static void IberianSolanaOver(Mason m, IberianFront front, IberianBody body, bool loft, bool arches, float attic, float eaves, uint oak, bool wide, bool thin)
    {
        if (!loft) return;
        IberianSkin skin = body.Above;
        front.Later(() => IberianSolana(m, new Facade(new(body.Middle, 0, body.Face), Vector3.UnitX), body.Wide / 2, attic, eaves - attic, 1.6f, arches ? wide ? body.Wide > 9 ? 7 : 5 : thin ? 3 : 5 : wide ? 4 : thin ? 2 : 3, arches, skin.Wall, skin.Tint, oak, new IberianOrder(IberianHead.Round, skin.Wall, skin.Tint, skin.Frame, skin.Frame)));
    }
}
