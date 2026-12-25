using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>Those who live where a whole quarter comes: for bread, beer, a bath, a loan of corn, a horse.</summary>
public sealed partial class TownLife
{
    /// <summary>Whether those under a roof are a family, with whoever serves them, and not only under one roof.</summary>
    private static bool IsFamily(Structure what) => what.IsHouse() || what is Structure.Bakery or Structure.Brewery or Structure.Workshop;
    private bool IsFamily(int building) => IsFamily(_buildings[building].What);

    /// <summary>How many live in one, about. They are some of the people of the place and not more of them.</summary>
    private static int Staff(Structure what) => what switch
    {
        Structure.Workshop => 5, Structure.Bakery => 7, Structure.Brewery or Structure.Bathhouse => 6, Structure.Granary => 2, Structure.Almshouse => 10, Structure.Stables => 4, _ => 0
    };

    private string CraftOf(int building) => Crafts[(int)(H(building, 40) * Crafts.Length)];

    private void Staff(int b, Spot door)
    {
        switch (_buildings[b].What)
        {
            case Structure.Workshop:
                string craft = CraftOf(b);
                KeepShop(b, door, Role.Craftsman, craft, "keeps house", craft + "'s apprentice", H(b, 200) < 0.7 ? 1 : 0);
                break;
            case Structure.Bakery:
                KeepShop(b, door, Role.Baker, "baker", "baker's wife", "baker's boy", 2 + (int)(2 * H(b, 200)));
                break;
            case Structure.Brewery:
                KeepShop(b, door, Role.Craftsman, "brewer", "keeps house", "brewer's man", 2);
                break;
            case Structure.Bathhouse:
                Live(b, door, 6, (k, r) => k == 0 ? (Role.Craftsman, false, 34 + (int)(24 * r), Living.Bench, "bath keeper") : (Role.Servant, true, 17 + (int)(26 * r), Living.Bench, "bath maid"));
                break;
            case Structure.Granary:
                Live(b, door, 2, (k, r) => k == 0 ? (Role.Merchant, false, 38 + (int)(20 * r), Living.Bench, "keeper of the granary") : (Role.Labourer, false, 18 + (int)(24 * r), Living.Bench, "granary man"));
                break;
            case Structure.Almshouse:
                Live(b, door, 10, (k, r) => k == 0 ? (Role.Craftsman, r < 0.5, 38 + (int)(20 * r), Living.Bench, "warden of the almshouse") : (Role.Elder, H(b, 201, k) < 0.55, 64 + (int)(22 * r), Living.Rest, "has a bed at the almshouse"));
                break;
            case Structure.Stables:
                Live(b, door, 4, (k, r) => k == 0 ? (Role.Labourer, false, 30 + (int)(26 * r), Living.Bench, "ostler") : (Role.Servant, false, (k == 1 ? 14 : 17) + (int)(10 * r), Living.Bench, "groom"));
                break;
        }
    }

    /// <summary>A master with wife and children, and the lads who eat at their table and sleep over the shop.</summary>
    private void KeepShop(int b, Spot door, Role role, string trade, string wife, string lad, int lads)
    {
        Household home = At(b, door);
        int parents = 26 + (int)(24 * H(b, 23)), children = (int)(3.6 * H(b, 26));
        Add(role, false, parents + 2, Living.Bench, trade);
        Citizen her = Add(wife == "keeps house" ? Role.Servant : role, true, parents, wife == "keeps house" ? Living.House : Living.Bench, wife);
        // Behind the counter, which is let down into the street.
        if (her.Living == Living.Bench) her.Work = By(b, 0.35, Footprint.Of(_buildings[b].What).Depth / 2 + 0.55, 0.15, Called(_buildings[b].What));
        for (int k = 0; k < children; k++) Add(Role.Child, H(b, 29, k) < 0.5, 1 + (int)(Math.Min(parents - 18, 13) * H(b, 27, k)), Living.Play, "child");
        for (int k = 0; k < lads; k++) Add(role, false, 14 + (int)(5 * H(b, 28, k)), Living.Bench, lad).Kept = true;

        Citizen Add(Role role, bool woman, int age, Living living, string trade)
        {
            Citizen c = Enrol(_homes.Count - 1, role, woman, age, door, door, living);
            c.Trade = trade;
            if (age >= Grown) c.Front = home.Members.Count == 0 ? home.Front : FrontOf(b, home.Members.Count);
            if (living == Living.Bench) c.Work = c.Front!;
            home.Members.Add(c.Index);
            return c;
        }
    }

    /// <summary>A place on the step of a building for the k-th of those who live or work there, where nothing stands in the way.</summary>
    private Spot FrontOf(int b, int k)
    {
        Structure what = _buildings[b].What;
        double front = Footprint.Of(what, _buildings[b].Length).Depth / 2;
        Spot? first = null;
        foreach (var (side, on) in ((double, double)[])[(1, 0), (-1, 0.6), (1, 1.8)])
        {
            Spot at = By(b, side * (1.6 + k % 3 * 0.95) - (side < 0 ? 0.9 : 0), front + 1.1 + on + 0.9 * (k / 3), (H(b, 29, k) - 0.5) * 1.6, Called(what));
            if (_clear!.At(at.X, at.Y) > 0.3) return at;
            first ??= at;
        }
        return first!;
    }
}
