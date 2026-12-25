using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What can be in somebody's hands.</summary>
internal enum Thing : byte
{
    None,
    // Held by the middle or the handle.
    Hammer, Mallet, Baton, Knife, Cudgel, Sword, Tankard, Bowl, Jug, Pail, Basket, Book, Bow, Lute, DrumStick, Shield, Purse, Distaff, WoodenSword,
    // On the shoulder when they walk.
    Hoe, Scythe, Fork, Shovel, Peel, FishingRod, Broom,
    // Stood on the ground beside them; these have their origin at the lower end.
    Staff, Crook, Stick, Crutch, Spear, Banner,
    // What children have. Some of it goes along on the ground, or lies there.
    HoopStick, Switch, HobbyHorse, Hornbook, Doll, Hoop, Knuckles, Faggot
}

/// <summary>What somebody wears and has about them.</summary>
internal sealed record Dress
{
    public enum Hats : byte
    {
        None, Coif, Straw, Felt, Kettle, Nasal, SkullCap, Bascinet, GreatHelm, Cap, Chaperon, Knitted, Hood, DarkHood, Kerchief, Wimple, Veil, Circlet,
        Hennin, Feathered, Baker, Tonsure, Biretta, Scholar
    }
    public enum Hairs : byte { Short, Bald, Long, Wild, Braids, Bun }
    public enum Beards : byte { None, Short, Full, Long }
    public enum Capes : byte { None, Shoulders, Short, Long }
    public enum Aprons : byte { None, Waist, Bib }
    public enum Fights : byte { Fists, Sword, SwordAndShield, Spear, Thrust, Knife }

    public Role Role;
    public int Look;
    public bool Woman;
    /// <summary>How old a child is; 0 for everybody else.</summary>
    public int Years;
    public float Height = 1.7f, HeadSize = 1, Belly, Broad = 1, Stoop;

    public uint Skin, Hair;
    public Hairs Cut;
    public Beards Beard;
    public Hats Hat;
    public uint HatTint, HatTrim;

    /// <summary>Height of the lower edge above the soles, and the room the skirt has there.</summary>
    public float Hem = 0.56f, Flare = 0.105f;
    public uint Cloth, Cloth2, Trim;
    public KitMaterial Fabric = KitMaterial.Cloth;
    /// <summary>Two halves in two colours; and a band of <see cref="Trim"/> so wide along the hem.</summary>
    public bool Parted, Quilted, Ragged;
    public float Band;
    /// <summary>What shows under the hem of the coat: a kirtle, a cassock, a coat of mail.</summary>
    public float UnderHem = 9;
    public uint Under;
    public KitMaterial UnderFabric = KitMaterial.Cloth;

    public uint Sleeve, Hose, Shoe, Belt;
    public KitMaterial SleeveFabric = KitMaterial.Cloth;
    /// <summary>How far down the arm the sleeve goes, 1 at the wrist; and whether it hangs open there.</summary>
    public float SleeveTo = 1;
    public bool Wide, Barefoot, BareLegs, Boots, Stole;

    public Aprons Apron;
    public uint ApronTint;
    public KitMaterial ApronFabric = KitMaterial.Canvas;
    public Capes Cape;
    public uint CapeTint, CapeTrim;

    public Thing Right, Left;
    public bool Scabbard, Quiver, Satchel, PurseAtBelt, Drum, LuteOnBack, ShieldOnBack, Creel, Coil;
    /// <summary>A sack on the shoulder, or a basket on the head.</summary>
    public bool Sack, HeadBasket;
    public Fights Fight;
    public uint Realm1, Realm2;

    public bool Gown => MathF.Min(Hem, UnderHem) < 0.3f;
    public bool Armed => Role >= Role.Guard;

    // ---- the dyer's shop ----

    private static uint C(float r, float g, float b) => Tint.Rgb(r, g, b);

    private static readonly uint[] Skins =
        [C(0.87f, 0.67f, 0.54f), C(0.80f, 0.59f, 0.45f), C(0.92f, 0.73f, 0.61f), C(0.76f, 0.55f, 0.41f), C(0.86f, 0.65f, 0.52f), C(0.66f, 0.47f, 0.34f)];
    private static readonly uint[] HairTints =
        [C(0.24f, 0.16f, 0.10f), C(0.42f, 0.28f, 0.15f), C(0.12f, 0.10f, 0.09f), C(0.66f, 0.50f, 0.28f), C(0.47f, 0.21f, 0.10f), C(0.33f, 0.23f, 0.15f)];
    /// <summary>What people spin and dye at home.</summary>
    private static readonly uint[] Homespun =
        [C(0.55f, 0.43f, 0.29f), C(0.36f, 0.43f, 0.51f), C(0.45f, 0.47f, 0.27f), C(0.58f, 0.30f, 0.20f), C(0.63f, 0.55f, 0.43f), C(0.42f, 0.33f, 0.27f),
         C(0.66f, 0.53f, 0.27f), C(0.45f, 0.42f, 0.39f)];
    /// <summary>What is bought by the yard.</summary>
    private static readonly uint[] Fine =
        [C(0.56f, 0.10f, 0.11f), C(0.13f, 0.23f, 0.46f), C(0.13f, 0.33f, 0.21f), C(0.40f, 0.13f, 0.33f), C(0.74f, 0.50f, 0.12f), C(0.19f, 0.17f, 0.18f)];
    private static readonly uint Linen = C(0.90f, 0.86f, 0.77f), Leather = C(0.33f, 0.21f, 0.13f), DarkLeather = C(0.20f, 0.13f, 0.09f),
        Fur = C(0.62f, 0.48f, 0.34f), Ermine = C(0.93f, 0.90f, 0.84f), Gold = C(0.92f, 0.70f, 0.25f), Mail = C(0.62f, 0.63f, 0.66f),
        Black = C(0.13f, 0.12f, 0.13f);

    /// <summary>Metres on the ground to a round of two steps. It cannot depend on the look: whoever moves them does not know it.</summary>
    public static float Stride(Role role, bool woman, Doing doing, int age = 0)
    {
        float size = role == Role.Child ? (float)Stature.Height(YearsOf(age)) / 1.7f : 1;
        // All that go round in a ring, and all on hobby horses, have the same step to them.
        if (doing == Doing.Ring) return size * 1.25f;
        if (doing == Doing.Gallop) return size * 1.7f;
        if (doing is Doing.Run or Doing.Hoop) return size * (role is Role.Elder ? 1.7f : woman || role is Role.Priest or Role.Monk or Role.Noble or Role.Merchant ? 2.0f : 2.4f);
        if (doing == Doing.March) return size * 1.5f;
        float walk = role switch
        {
            Role.Elder => 0.8f,
            Role.Beggar => 0.95f,
            Role.Noble or Role.Monk or Role.Priest => 1.15f,
            Role.Merchant or Role.Innkeeper => 1.25f,
            >= Role.Guard => 1.45f,
            _ => woman ? 1.2f : 1.35f
        };
        return size * (doing is Doing.Carry or Doing.Fetch or Doing.Gather ? walk * 0.88f : walk);
    }

    /// <summary>Of a child whose age nobody has said, eight.</summary>
    private static int YearsOf(int age) => age <= 0 ? 8 : Math.Clamp(age, 5, 13);

    /// <param name="age">Of a child, years; it makes no difference to anybody else.</param>
    public static Dress Of(Role role, bool woman, int look, RealmColours realm, int age = 0)
    {
        look = ((look % Townsfolk.Looks) + Townsfolk.Looks) % Townsfolk.Looks;
        var rng = new MoverRng(look, 0x3A0 + (int)role * 2 + (woman ? 1 : 0));
        int turn = (int)role * 5 + (woman ? 3 : 0);
        // One of a list, a different one for each look as long as the list lasts.
        uint Of(uint[] list, int step = 1, int from = 0) => list[(turn + from + look * step) % list.Length];

        uint cloth = Of(Homespun), second = Of(Homespun, 3, 2);
        bool even = look % 2 == 0;
        var d = new Dress
        {
            Role = role, Look = look, Woman = woman,
            Height = woman ? rng.Range(1.56f, 1.70f) : rng.Range(1.65f, 1.81f),
            Broad = woman ? rng.Range(0.95f, 1.05f) : rng.Range(0.95f, 1.08f), Belly = rng.Range(0, 0.02f),
            Skin = Of(Skins, 1, 1), Hair = Of(HairTints, 1, 2), Cut = woman ? Hairs.Bun : look % 3 == 1 ? Hairs.Long : Hairs.Short,
            Beard = woman ? Beards.None : (look % 4) switch { 0 => Beards.Full, 1 => Beards.None, 2 => Beards.Short, _ => Beards.None },
            Cloth = cloth, Cloth2 = cloth, Sleeve = cloth, Trim = Tint.Scale(cloth, 0.78f), Hose = Tint.Scale(second, 0.75f),
            Shoe = Leather, Belt = DarkLeather, HatTint = second, HatTrim = second, CapeTint = second, CapeTrim = Tint.Scale(second, 0.8f),
            Realm1 = realm.Field, Realm2 = realm.Charge
        };
        uint strong = realm.Strong, pale = strong == realm.Field ? realm.Charge : realm.Field;

        if (woman && role < Role.Guard)
        {
            // A kirtle to the ground, and something on the head: only girls and the poor go without.
            d = d with
            {
                Hem = 0.07f, Flare = 0.185f, Hat = (look % 3) switch { 0 => Hats.Kerchief, 1 => Hats.Wimple, _ => Hats.Kerchief },
                HatTint = look % 3 == 2 ? Tint.Mix(second, Linen, 0.45f) : Linen
            };
        }

        switch (role)
        {
            case Role.Labourer:
                d = d with
                {
                    Sleeve = look % 3 == 0 ? Linen : cloth, SleeveTo = 0.55f,
                    Right = woman ? (even ? Thing.Pail : Thing.None) : even ? Thing.Shovel : Thing.None
                };
                return woman ? d with { Apron = Aprons.Waist, ApronTint = Tint.Scale(Linen, 0.8f) }
                    : d with { Hat = (look % 3) switch { 0 => Hats.Coif, 1 => Hats.None, _ => Hats.Straw }, HatTint = Linen, Broad = d.Broad * 1.04f, Hem = 0.60f };
            case Role.Farmer:
                if (woman) return d with { Hat = look % 3 == 0 ? Hats.Straw : d.Hat, Left = even ? Thing.Basket : Thing.None, Right = even ? Thing.None : Thing.Hoe, SleeveTo = 0.6f, Apron = look % 3 == 1 ? Aprons.None : Aprons.Waist, ApronTint = Tint.Scale(Linen, 0.88f) };
                return d with { Hat = look % 3 == 2 ? Hats.Hood : Hats.Straw, Right = (look % 3) switch { 0 => Thing.Hoe, 1 => Thing.Scythe, _ => Thing.Fork }, SleeveTo = even ? 0.6f : 1, Sleeve = even ? Linen : cloth, Fight = Fights.Thrust };
            case Role.Craftsman:
                d = d with { Apron = Aprons.Bib, ApronTint = look % 3 == 1 ? C(0.62f, 0.47f, 0.32f) : Tint.Scale(Linen, 0.82f), ApronFabric = look % 3 == 1 ? KitMaterial.Hide : KitMaterial.Canvas, Right = woman ? (even ? Thing.Distaff : Thing.Basket) : even ? Thing.Mallet : Thing.None, SleeveTo = 0.7f };
                return woman ? d : d with { Hat = (look % 3) switch { 0 => Hats.Cap, 1 => Hats.None, _ => Hats.Coif }, HatTint = look % 3 == 2 ? Linen : second };
            case Role.Smith:
                d = d with { Broad = d.Broad * (woman ? 1.05f : 1.13f), Cloth = Tint.Scale(cloth, 0.62f), Cloth2 = Tint.Scale(cloth, 0.62f), Sleeve = Tint.Scale(Linen, 0.62f), SleeveTo = 0.42f, Apron = Aprons.Bib, ApronTint = C(0.36f, 0.22f, 0.13f), ApronFabric = KitMaterial.Hide, Right = Thing.Hammer, Hose = C(0.24f, 0.21f, 0.19f), Shoe = DarkLeather, Boots = true };
                return woman ? d with { Hat = Hats.Kerchief, HatTint = C(0.45f, 0.40f, 0.34f) }
                    : d with { Hat = (look % 3) switch { 0 => Hats.SkullCap, 1 => Hats.None, _ => Hats.Coif }, HatTint = look % 3 == 0 ? Leather : C(0.50f, 0.45f, 0.38f), Cut = look % 3 == 1 ? Hairs.Bald : Hairs.Short, Beard = look % 3 == 2 ? Beards.Short : Beards.Full };
            case Role.Baker:
                d = d with { Cloth = Tint.Scale(Linen, 0.97f), Cloth2 = Linen, Sleeve = Tint.Scale(Linen, 0.97f), Trim = Tint.Scale(Linen, 0.85f), SleeveTo = 0.6f, Apron = Aprons.Bib, ApronTint = Tint.White, Belly = rng.Range(0.02f, 0.06f), Hose = C(0.55f, 0.50f, 0.43f), Belt = Tint.Scale(Linen, 0.75f) };
                return woman ? d with { Cloth = Tint.Mix(cloth, Linen, 0.35f), Cloth2 = cloth, Hat = Hats.Kerchief, HatTint = Tint.White, Left = Thing.Basket }
                    : d with { Hat = Hats.Baker, HatTint = Tint.White, Right = even ? Thing.Peel : Thing.None, Left = even ? Thing.None : Thing.Basket, Beard = look == 2 ? Beards.Short : Beards.None };
            case Role.Merchant:
            {
                uint fine = Of(Fine, 1, 1), other = Of(Fine, 1, 3);
                d = d with { Cloth = fine, Cloth2 = fine, Sleeve = fine, Trim = Fur, Band = 0.09f, Belt = Leather, PurseAtBelt = true, Cape = Capes.Shoulders, CapeTint = Fur, CapeTrim = Tint.Scale(Fur, 0.85f), Shoe = DarkLeather, Wide = true, Height = d.Height };
                return woman ? d with { Hat = even ? Hats.Veil : Hats.Wimple, HatTint = Linen, HatTrim = Gold, Hem = 0.06f, Left = Thing.None }
                    : d with { Hem = 0.26f, Flare = 0.14f, Belly = rng.Range(0.03f, 0.085f), Hat = even ? Hats.Chaperon : Hats.Cap, HatTint = other, HatTrim = Gold, Beard = look % 3 == 0 ? Beards.Full : look % 3 == 1 ? Beards.Short : Beards.None, Right = look % 3 == 2 ? Thing.Purse : Thing.None };
            }
            case Role.Noble:
            {
                uint fine = Of(Fine, 1, 0), other = Of(Fine, 1, 2);
                d = d with { Cloth = fine, Cloth2 = fine, Sleeve = other, Trim = Gold, Band = 0.05f, Belt = Gold, Wide = true, Cape = Capes.Long, CapeTint = other, CapeTrim = Ermine, HatTrim = Gold, Height = d.Height + 0.03f, Shoe = DarkLeather, Belly = 0, Fight = Fights.Sword, Skin = Of(Skins, 2) };
                return woman ? d with { Hem = 0.03f, Flare = 0.235f, Hat = (look % 3) switch { 0 => Hats.Circlet, 1 => Hats.Hennin, _ => Hats.Veil }, HatTint = look % 3 == 1 ? other : Ermine, Cut = look % 3 == 0 ? Hairs.Braids : Hairs.Bun, Cape = look % 3 == 1 ? Capes.None : Capes.Long }
                    : d with { Hem = look % 3 == 2 ? 0.50f : 0.10f, Flare = look % 3 == 2 ? 0.125f : 0.18f, Hat = (look % 3) switch { 0 => Hats.Circlet, 1 => Hats.Chaperon, _ => Hats.Feathered }, HatTint = other, Cut = Hairs.Long, Scabbard = look % 3 == 2, Beard = look % 2 == 0 ? Beards.Short : Beards.None };
            }
            case Role.Priest:
                // A white surplice over a black cassock, and a stole in the colour of the season.
                return d with { Hem = 0.40f, Flare = 0.15f, Cloth = C(0.93f, 0.91f, 0.86f), Cloth2 = C(0.93f, 0.91f, 0.86f), Sleeve = C(0.93f, 0.91f, 0.86f), Trim = C(0.85f, 0.82f, 0.75f), Wide = true, Under = Black, UnderHem = 0.05f, Stole = true, HatTrim = Fine[look % 5], Belt = 0, Hat = woman ? Hats.Wimple : even ? Hats.Biretta : Hats.Tonsure, HatTint = woman ? Black : Black, Beard = look == 3 ? Beards.Full : Beards.None, Cut = Hairs.Short, Left = Thing.Book, Shoe = Black };
            case Role.Monk:
            {
                uint habit = (look % 3) switch { 0 => C(0.34f, 0.24f, 0.16f), 1 => C(0.17f, 0.16f, 0.17f), _ => C(0.80f, 0.76f, 0.68f) };
                return d with { Hem = 0.07f, Flare = 0.17f, Cloth = habit, Cloth2 = habit, Sleeve = habit, Trim = habit, Wide = true, Belt = C(0.80f, 0.72f, 0.55f), Cape = Capes.Shoulders, CapeTint = Tint.Scale(habit, 0.86f), CapeTrim = Tint.Scale(habit, 0.75f), Hat = woman ? Hats.Wimple : look == 4 ? Hats.Hood : Hats.Tonsure, HatTint = woman ? Black : Tint.Scale(habit, 0.86f), Beard = look == 3 ? Beards.Full : Beards.None, Cut = Hairs.Short, Right = look == 5 ? Thing.Staff : Thing.None, Barefoot = look % 3 == 0, Height = d.Height };
            }
            case Role.Sailor:
                d = d with { Barefoot = !woman, Coil = look % 3 == 0 };
                return woman ? d : d with { Hem = 0.66f, Hat = look % 3 == 2 ? Hats.Coif : Hats.Knitted, HatTint = look % 3 == 2 ? Linen : even ? C(0.62f, 0.16f, 0.12f) : C(0.18f, 0.28f, 0.43f), Hose = Tint.Scale(Linen, look % 2 == 0 ? 0.88f : 0.65f), Flare = 0.095f, Cloth = even ? C(0.27f, 0.36f, 0.47f) : cloth, Cloth2 = even ? C(0.27f, 0.36f, 0.47f) : cloth, Sleeve = even ? C(0.27f, 0.36f, 0.47f) : Linen, SleeveTo = 0.7f, Fight = Fights.Knife };
            case Role.Fisher:
                if (woman) return d with { Left = Thing.Basket, Apron = Aprons.Waist, ApronTint = C(0.45f, 0.42f, 0.36f), ApronFabric = KitMaterial.Hide, SleeveTo = 0.6f };
                return d with { BareLegs = true, Barefoot = true, Hem = 0.62f, Creel = true, Right = even ? Thing.FishingRod : Thing.None, Hat = look % 3 == 0 ? Hats.Straw : look % 3 == 1 ? Hats.Felt : Hats.Knitted, HatTint = C(0.38f, 0.33f, 0.27f), Cloth = Tint.Mix(cloth, C(0.42f, 0.44f, 0.42f), 0.5f), Cloth2 = Tint.Mix(cloth, C(0.42f, 0.44f, 0.42f), 0.5f), Sleeve = Tint.Scale(Linen, 0.8f), SleeveTo = 0.6f };
            case Role.Shepherd:
            {
                uint wool = Tint.Scale(Linen, 0.84f);
                return d with { Hem = woman ? 0.10f : 0.42f, Flare = woman ? 0.18f : 0.13f, Cloth = wool, Cloth2 = wool, Sleeve = wool, Trim = Tint.Scale(wool, 0.8f), Hat = look % 3 == 0 ? Hats.Straw : look % 3 == 1 ? Hats.Hood : Hats.Felt, HatTint = Tint.Scale(second, 0.8f), Cape = even ? Capes.Short : Capes.None, CapeTint = C(0.80f, 0.76f, 0.68f), CapeTrim = C(0.70f, 0.65f, 0.56f), Right = Thing.Crook, Satchel = true };
            }
            case Role.Student:
            {
                uint gown = look % 3 == 0 ? Black : look % 3 == 1 ? C(0.17f, 0.21f, 0.33f) : C(0.31f, 0.13f, 0.14f);
                return d with { Height = d.Height - 0.02f, Hem = woman ? 0.10f : 0.24f, Flare = 0.14f, Cloth = gown, Cloth2 = gown, Sleeve = gown, Trim = Tint.Scale(gown, 0.8f), Wide = true, Hat = Hats.Scholar, HatTint = Tint.Scale(gown, 1.1f), Beard = Beards.None, Cut = woman ? Hairs.Braids : look % 2 == 0 ? Hairs.Long : Hairs.Short, Cape = Capes.Shoulders, CapeTint = Tint.Scale(gown, 0.85f), CapeTrim = look % 2 == 0 ? Linen : Tint.Scale(gown, 0.7f), Left = Thing.Book, Satchel = !even, Belly = 0 };
            }
            case Role.Servant:
            {
                if (woman)
                {
                    // Half the women of a town keep house, so no two of these may be taken for each other.
                    (uint dyed, Hats hat, uint hatTint, Aprons apron, uint apronTint, bool rolled, Thing right) = look switch
                    {
                        0 => (C(0.55f, 0.25f, 0.18f), Hats.Kerchief, Tint.White, Aprons.Bib, Linen, false, Thing.Basket),
                        1 => (C(0.27f, 0.38f, 0.54f), Hats.Wimple, Linen, Aprons.Waist, Linen, true, Thing.Jug),
                        2 => (C(0.38f, 0.43f, 0.24f), Hats.Kerchief, C(0.66f, 0.34f, 0.24f), Aprons.None, Linen, false, Thing.Basket),
                        3 => (C(0.64f, 0.56f, 0.44f), Hats.Straw, Linen, Aprons.Waist, C(0.36f, 0.42f, 0.48f), true, Thing.Pail),
                        4 => (C(0.66f, 0.51f, 0.24f), Hats.Kerchief, C(0.42f, 0.50f, 0.58f), Aprons.Bib, Tint.Scale(Linen, 0.85f), true, Thing.Basket),
                        _ => (C(0.40f, 0.29f, 0.33f), Hats.Coif, Linen, Aprons.None, Linen, false, Thing.None)
                    };
                    return d with { Cloth = dyed, Cloth2 = dyed, Sleeve = rolled ? Linen : dyed, SleeveTo = rolled ? 0.62f : 1, Trim = Tint.Scale(dyed, 0.78f), Hat = hat, HatTint = hatTint, Apron = apron, ApronTint = apronTint, Right = right };
                }
                uint plain = Tint.Mix(cloth, C(0.45f, 0.47f, 0.50f), 0.30f);
                return d with { Cloth = plain, Cloth2 = plain, Sleeve = look % 3 == 1 ? Linen : plain, SleeveTo = look % 3 == 1 ? 0.6f : 1, Trim = Tint.Scale(plain, 0.78f), Apron = look % 3 == 2 ? Aprons.None : Aprons.Waist, ApronTint = Linen, Hat = (look % 3) switch { 0 => Hats.Coif, 1 => Hats.None, _ => Hats.Cap }, HatTint = look % 3 == 0 ? Tint.White : second, Right = even ? Thing.Pail : Thing.Jug, Left = even ? Thing.Pail : Thing.None, Beard = Beards.None };
            }
            case Role.Innkeeper:
                return d with { Belly = woman ? 0.045f : rng.Range(0.07f, 0.11f), Broad = d.Broad * 1.05f, Apron = Aprons.Waist, ApronTint = Tint.Scale(Linen, 0.95f), Sleeve = Linen, SleeveTo = 0.55f, Right = Thing.Tankard, PurseAtBelt = true, Hat = woman ? Hats.Kerchief : look % 3 == 0 ? Hats.Cap : Hats.None, Cut = woman ? Hairs.Bun : look % 3 == 1 ? Hairs.Bald : Hairs.Short, Skin = Tint.Mix(d.Skin, C(0.90f, 0.45f, 0.36f), 0.22f), Beard = woman ? Beards.None : look % 2 == 0 ? Beards.Full : Beards.Short };
            case Role.Bard:
            {
                uint one = Fine[look % 5], two = Fine[(look + 4) % 5];
                return d with { Cloth = one, Cloth2 = two, Parted = true, Sleeve = two, Hose = one, Trim = Gold, Band = 0.03f, Hem = woman ? 0.10f : 0.62f, Hat = woman ? Hats.Circlet : Hats.Feathered, HatTint = two, HatTrim = woman ? Gold : C(0.92f, 0.88f, 0.75f), Cut = woman ? Hairs.Braids : Hairs.Long, Cape = Capes.Shoulders, CapeTint = one, CapeTrim = Gold, Left = Thing.Lute, Belly = 0, Beard = woman || !even ? Beards.None : Beards.Short };
            }
            case Role.Pilgrim:
                return d with { Hem = woman ? 0.10f : 0.24f, Flare = 0.14f, Cloth = Tint.Scale(cloth, 0.8f), Cloth2 = Tint.Scale(cloth, 0.8f), Sleeve = Tint.Scale(cloth, 0.8f), Hat = Hats.Felt, HatTint = C(0.31f, 0.25f, 0.20f), HatTrim = C(0.90f, 0.86f, 0.78f), Cape = even ? Capes.Long : Capes.Shoulders, CapeTint = C(0.42f, 0.34f, 0.27f), CapeTrim = C(0.34f, 0.27f, 0.21f), Right = Thing.Staff, Satchel = true };
            case Role.Child:
            {
                // Small ones in a shirt down to the shins, for either; the big ones dressed as their parents are.
                int years = YearsOf(age), grown = (years - 5) / 3;
                uint dyed = Tint.Mix(Of(Homespun, 1, grown * 3), Fine[(look + grown * 2) % 5], 0.35f), other = Of(Homespun, 3, 2 + grown);
                bool bare = (look + grown) % 3 == 1 && grown < 2;
                d = d with
                {
                    Years = years, Height = (float)Stature.Height(years), HeadSize = (float)Stature.Head(years), Broad = 0.92f, Belly = grown == 0 ? 0.018f : 0, Beard = Beards.None,
                    Skin = Tint.Mix(d.Skin, C(0.95f, 0.72f, 0.62f), 0.3f), Hair = Of(HairTints, 1, 2 + grown), Cloth = dyed, Cloth2 = dyed, Sleeve = (look + grown) % 3 == 2 ? Linen : dyed, Trim = Tint.Scale(dyed, 0.8f),
                    Hose = Tint.Scale(other, 0.8f), Barefoot = bare, BareLegs = bare
                };
                if (woman)
                    return d with
                    {
                        Hem = grown == 0 ? 0.26f : grown == 1 ? 0.18f : 0.11f, Flare = 0.17f, Cut = Hairs.Braids, // A pale cap on a small head looks like white hair.
                        HatTint = grown == 0 ? Tint.Mix(other, Linen, 0.35f) : (look + grown) % 2 == 0 ? Linen : Tint.Mix(other, Linen, 0.3f), ApronTint = Linen,
                        Hat = grown == 0 ? look % 3 == 1 ? Hats.Coif : Hats.None : (look + grown) % 3 == 1 ? Hats.Kerchief : grown == 2 && look % 3 == 0 ? Hats.Straw : Hats.None,
                        Apron = (look + grown) % 3 == 0 ? grown == 0 ? Aprons.Bib : Aprons.Waist : Aprons.None
                    };
                return d with
                {
                    Hem = grown == 0 ? 0.36f : grown == 1 ? 0.48f : 0.54f, Flare = grown == 0 ? 0.135f : 0.115f, Cut = (look + grown) % 3 == 2 ? Hairs.Wild : Hairs.Short, HatTint = look % 3 == 1 ? Tint.Mix(Tint.Scale(Linen, 0.8f), other, 0.6f) : Tint.Scale(other, 0.9f),
                    Hat = (look % 3) switch { 1 => Hats.Coif, 2 when grown == 2 => Hats.Hood, 0 when grown == 2 => Hats.Cap, 0 when grown == 1 => Hats.Straw, _ => Hats.None }
                };
            }
            case Role.Elder:
            {
                uint grey = Tint.Grey(0.58f + 0.05f * look), dull = Tint.Mix(cloth, C(0.40f, 0.37f, 0.35f), 0.5f);
                d = d with { Height = d.Height - 0.06f, Stoop = 0.24f + 0.03f * (look % 3), Hair = grey, Skin = Tint.Scale(d.Skin, 0.95f), Cloth = dull, Cloth2 = dull, Sleeve = dull, Trim = Tint.Scale(dull, 0.8f), Right = Thing.Stick, Cape = Capes.Shoulders, CapeTint = Tint.Scale(second, 0.75f), CapeTrim = Tint.Scale(second, 0.6f) };
                return woman ? d with { Hat = even ? Hats.Kerchief : Hats.Wimple, HatTint = even ? Tint.Scale(second, 0.8f) : Linen }
                    : d with { Hem = 0.20f, Flare = 0.14f, Beard = even ? Beards.Long : Beards.Full, Hat = (look % 3) switch { 0 => Hats.None, 1 => Hats.Coif, _ => Hats.Hood }, HatTint = look % 3 == 1 ? Linen : Tint.Scale(second, 0.7f), Cut = look % 3 == 0 ? Hairs.Bald : Hairs.Long };
            }
            case Role.Beggar:
            {
                uint rag = (look % 3) switch { 0 => C(0.40f, 0.31f, 0.23f), 1 => C(0.45f, 0.38f, 0.29f), _ => C(0.33f, 0.28f, 0.23f) };
                return d with { Height = d.Height - 0.04f, Belly = 0, Broad = d.Broad * 0.93f, Stoop = 0.34f, Ragged = true, Cloth = rag, Cloth2 = rag, Sleeve = Tint.Scale(rag, 0.85f), SleeveTo = 0.72f, Trim = Tint.Scale(rag, 0.7f), Hem = woman ? 0.20f : 0.42f, Flare = 0.13f, Barefoot = true, BareLegs = true, Belt = C(0.55f, 0.47f, 0.34f), Skin = Tint.Mix(d.Skin, C(0.42f, 0.33f, 0.26f), 0.28f), Hat = look % 3 == 0 ? Hats.Hood : look % 3 == 1 ? Hats.None : woman ? Hats.Kerchief : Hats.None, HatTint = Tint.Scale(rag, 0.75f), Cut = Hairs.Wild, Beard = woman ? Beards.None : Beards.Long, Cape = look % 3 == 0 ? Capes.Shoulders : Capes.None, CapeTint = Tint.Scale(rag, 0.72f), CapeTrim = Tint.Scale(rag, 0.6f), Right = even ? Thing.Crutch : Thing.Stick, Left = even ? Thing.None : Thing.Bowl };
            }
            case Role.Thief:
            {
                uint dark = (look % 3) switch { 0 => C(0.17f, 0.17f, 0.20f), 1 => C(0.22f, 0.18f, 0.15f), _ => C(0.18f, 0.21f, 0.17f) };
                return d with { Hem = 0.60f, Flare = 0.095f, Stoop = 0.13f, Cloth = Tint.Mix(dark, cloth, 0.22f), Cloth2 = Tint.Mix(dark, cloth, 0.22f), Sleeve = Tint.Mix(dark, cloth, 0.22f), Trim = dark, Hose = Tint.Scale(dark, 0.85f), Shoe = DarkLeather, Boots = true, Hat = Hats.DarkHood, HatTint = dark, Cape = Capes.Short, CapeTint = dark, CapeTrim = Tint.Scale(dark, 0.75f), Beard = woman ? Beards.None : Beards.Short, Belly = 0, Right = look % 3 == 1 ? Thing.None : Thing.Knife, Sack = look % 3 == 1, Fight = Fights.Knife };
            }

            // ---- under arms ----
            case Role.Guard:
                return Armour(d) with { Cloth = realm.Field, Cloth2 = realm.Charge, Parted = true, Hem = 0.48f, Hat = Hats.Kettle, HatTint = Tint.White, Right = Thing.Spear, Left = Thing.Shield, Fight = Fights.Spear };
            case Role.Sergeant:
                // The colours are quartered the other way about, and there is a plume to look for.
                return Armour(d) with { Cloth = strong, Cloth2 = strong, Trim = pale, Band = 0.07f, Hem = 0.42f, Hat = Hats.Bascinet, HatTint = Tint.White, HatTrim = pale, Right = Thing.Baton, Scabbard = true, Cape = Capes.Shoulders, CapeTint = pale, CapeTrim = Tint.Scale(pale, 0.8f), Fight = Fights.Sword, Beard = woman ? Beards.None : Beards.Full, Broad = d.Broad * 1.04f };
            case Role.Soldier:
                return Armour(d) with { Cloth = strong, Cloth2 = strong, Trim = Tint.Scale(strong, 0.75f), Hem = 0.62f, Under = Mail, UnderHem = 0.47f, UnderFabric = KitMaterial.Iron, Hat = even ? Hats.Nasal : Hats.Kettle, HatTint = Tint.Grey(0.92f), Left = Thing.Shield, Scabbard = true, Fight = Fights.SwordAndShield };
            case Role.Archer:
            {
                uint jack = even ? C(0.72f, 0.64f, 0.50f) : C(0.50f, 0.42f, 0.32f);
                return Armour(d) with { Cloth = jack, Cloth2 = jack, Sleeve = jack, SleeveFabric = KitMaterial.Cloth, Quilted = true, Trim = strong, Band = 0.05f, Hem = 0.55f, Hose = Tint.Scale(strong, 0.8f), Hat = look % 3 == 0 ? Hats.SkullCap : look % 3 == 1 ? Hats.Hood : Hats.Kettle, HatTint = look % 3 == 1 ? strong : Tint.White, Left = Thing.Bow, Quiver = true, Cape = look % 3 == 1 ? Capes.None : Capes.Shoulders, CapeTint = strong, CapeTrim = Tint.Scale(strong, 0.8f), Fight = Fights.Knife };
            }
            case Role.Captain:
                return Armour(d) with { Cloth = realm.Field, Cloth2 = realm.Charge, Parted = look % 3 == 1, Trim = Gold, Band = 0.05f, Hem = 0.34f, Flare = 0.15f, Hat = even ? Hats.GreatHelm : Hats.Bascinet, HatTint = Tint.White, HatTrim = strong, Cape = Capes.Long, CapeTint = strong, CapeTrim = Gold, Scabbard = true, Belt = Gold, Height = d.Height + 0.04f, Fight = Fights.Sword };
            case Role.StandardBearer:
                return Armour(d) with { Cloth = pale, Cloth2 = pale, Trim = strong, Band = 0.08f, Hem = 0.48f, Hat = even ? Hats.Kettle : Hats.Nasal, HatTint = Tint.White, Cape = Capes.Shoulders, CapeTint = strong, CapeTrim = Tint.Scale(strong, 0.8f), Right = Thing.Banner, Scabbard = true, Fight = Fights.Sword };
            default:
                return Armour(d) with { Cloth = strong, Cloth2 = pale, Parted = true, Hem = 0.56f, Sleeve = pale, SleeveFabric = KitMaterial.Cloth, Hat = Hats.Feathered, HatTint = strong, HatTrim = pale, Drum = true, Right = Thing.DrumStick, Left = Thing.DrumStick, Boots = true };
        }

        static Dress Armour(Dress d) => d with
        {
            Woman = d.Woman, Hem = 0.5f, Flare = 0.115f, Sleeve = Mail, SleeveFabric = KitMaterial.Iron, Hose = C(0.34f, 0.32f, 0.31f), Shoe = DarkLeather, Boots = true, Belt = Leather, Belly = MathF.Min(d.Belly, 0.015f),
            Cut = Hairs.Short, Apron = Aprons.None
        };
    }

    // ---- for what they are doing ----

    /// <summary>What they take up for it, and what they put away.</summary>
    public Dress For(Doing doing)
    {
        // Whoever goes about something with their hands has left the shovel against the wall.
        Dress empty = this with { Right = Thing.None, Left = Thing.None };
        bool stands = Right is Thing.Staff or Thing.Crook or Thing.Stick or Thing.Spear or Thing.Banner or Thing.Crutch;
        switch (doing)
        {
            case Doing.Stand:
                return this;
            case Doing.Walk:
                return Left == Thing.Lute ? empty with { LuteOnBack = true } : this;
            case Doing.March:
                return Left == Thing.Lute ? empty with { LuteOnBack = true } : this;
            case Doing.Guard:
                // Point down between the feet, both hands on the pommel, and the shield on the back.
                return Role is Role.Soldier or Role.Captain ? this with { Right = Thing.Sword, Left = Thing.None, ShieldOnBack = Left == Thing.Shield } : this;
            case Doing.Run:
                return Role == Role.Thief ? this with { Sack = look3(1) || Sack } : Armed ? this : empty with { LuteOnBack = Left == Thing.Lute };
            case Doing.Carry:
                return empty with { Sack = !(Woman && Look % 2 == 0), HeadBasket = Woman && Look % 2 == 0, Hat = Woman && Look % 2 == 0 && Hat is not (Hats.Wimple or Hats.None) ? Hats.Kerchief : Hat is Hats.Straw or Hats.Felt or Hats.Kettle ? Hats.Coif : Hat, ShieldOnBack = false };
            case Doing.Talk:
                return stands && Role != Role.Beggar ? this with { Left = Left is Thing.Book or Thing.Shield ? Left : Thing.None }
                    : empty with { Left = Left is Thing.Book or Thing.Basket or Thing.Bow ? Left : Thing.None, LuteOnBack = Left == Thing.Lute };
            case Doing.Sit:
                return Left == Thing.Lute ? this : empty;
            case Doing.SitGround:
                return Left == Thing.Lute || Armed && !Drum ? this : empty;
            case Doing.Lie:
                return Armed && !Drum ? this : empty with { Drum = false, Satchel = false, Creel = false };
            case Doing.Kneel or Doing.Cower or Doing.Shove or Doing.Cheer:
                return empty with
                {
                    LuteOnBack = Left == Thing.Lute, ShieldOnBack = Left == Thing.Shield,
                    Right = doing == Doing.Cheer && Armed && !Drum && Role != Role.Archer ? Role == Role.Guard ? Thing.Spear : Role == Role.StandardBearer ? Thing.Banner : Thing.Sword : Thing.None
                };
            case Doing.Beg:
                return empty with { Right = Look % 2 == 0 ? Thing.Bowl : Thing.None };
            case Doing.Hammer:
                return (Role == Role.Child ? empty with { Apron = Aprons.Waist, ApronTint = C(0.62f, 0.47f, 0.32f), ApronFabric = KitMaterial.Hide } : empty) with { Right = Role is Role.Craftsman ? Thing.Mallet : Thing.Hammer };
            case Doing.Sweep:
                return empty with { Right = Thing.Broom };
            // ---- what children do
            case Doing.Hoop:
                return empty with { Left = Thing.Hoop, Right = Thing.HoopStick };
            case Doing.Gallop:
                return empty with { Right = Thing.HobbyHorse };
            case Doing.Crouch:
                return empty with { Left = Thing.Knuckles, Right = Thing.Knuckles };
            case Doing.Fence or Doing.Boast:
                return empty with { Right = Thing.WoodenSword };
            case Doing.Doll:
                return empty with { Left = Thing.Doll };
            case Doing.Learn:
                return empty with { Right = Thing.Hornbook };
            case Doing.Sing when !Woman:
                // Those of the choir have a white surplice on, over something dark.
                return empty with { Cloth = C(0.93f, 0.91f, 0.86f), Cloth2 = C(0.93f, 0.91f, 0.86f), Sleeve = C(0.93f, 0.91f, 0.86f), Trim = C(0.85f, 0.82f, 0.75f), Wide = true, Hem = 0.40f, Flare = 0.15f, Under = C(0.36f, 0.09f, 0.09f), UnderHem = 0.08f, Belt = 0, Hat = Hats.None, Apron = Aprons.None };
            case Doing.Herd or Doing.Drive:
                return empty with { Right = Thing.Switch };
            case Doing.Fetch:
                return empty with { Right = Thing.Pail };
            case Doing.Gather:
                return empty with { Right = Thing.Faggot };
            case Doing.Ring or Doing.Kick or Doing.Sing or Doing.Recite:
                return empty;
            case Doing.Drink:
                return empty with { Right = Thing.Tankard, LuteOnBack = Left == Thing.Lute, ShieldOnBack = Left == Thing.Shield };
            case Doing.Shoot:
                return empty with { Left = Thing.Bow, Quiver = true, Satchel = false, Creel = false, Scabbard = false, Drum = false };
            case Doing.Fight or Doing.Fall or Doing.Dead:
                if (doing != Doing.Fight && Role is Role.Guard or Role.StandardBearer && doing != Doing.Fight) return this;
                Dress f = empty with { LuteOnBack = false, Drum = false, Sack = false };
                if (doing != Doing.Fight && Role == Role.Archer) return f with { Left = Thing.Bow };
                return Fight switch
                {
                    Fights.Sword => f with { Right = Thing.Sword, Left = Role == Role.StandardBearer ? Thing.Banner : Thing.None },
                    Fights.SwordAndShield => f with { Right = Thing.Sword, Left = Thing.Shield },
                    Fights.Spear => f with { Right = Thing.Spear, Left = Thing.Shield },
                    Fights.Thrust => f with { Right = Thing.Fork },
                    Fights.Knife => f with { Right = Thing.Knife },
                    _ => f with { Right = Role is Role.Smith ? Thing.Hammer : Look % 3 == 0 ? Thing.Cudgel : Thing.None }
                };
            default:
                return this;
        }

        bool look3(int k) => Look % 3 == k;
    }
}
