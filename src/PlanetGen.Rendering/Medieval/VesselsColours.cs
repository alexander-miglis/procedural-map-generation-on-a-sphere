namespace PlanetGen.Rendering.Medieval;

/// <summary>How a realm's two colours are laid out on a sail, a tabard or a wagon cover.</summary>
public enum SailPattern : byte { Plain, Stripes, Halves, Quarters, Cross, Saltire, Roundel, Lozenge, Chevron }

/// <summary>The two colours a realm goes by and how it wears them. Colours are 0xAABBGGRR.</summary>
public readonly record struct RealmColours(uint Field, uint Charge, SailPattern Pattern)
{
    // Dyes and pigments that were to be had: madder, woad, weld, verdigris, oak gall, undyed linen.
    private static readonly uint[] Dyes =
    {
        Tint.Rgb(0.66f, 0.13f, 0.11f), Tint.Rgb(0.15f, 0.25f, 0.50f), Tint.Rgb(0.80f, 0.60f, 0.16f),
        Tint.Rgb(0.16f, 0.36f, 0.22f), Tint.Rgb(0.15f, 0.14f, 0.16f), Tint.Rgb(0.46f, 0.16f, 0.34f),
        Tint.Rgb(0.24f, 0.45f, 0.52f), Tint.Rgb(0.74f, 0.34f, 0.12f)
    };

    private static readonly uint[] Pales = { Tint.Rgb(0.94f, 0.90f, 0.80f), Tint.Rgb(0.90f, 0.74f, 0.34f) };

    /// <summary>A plausible realm: one strong dye against linen or gold, so that it reads from afar.</summary>
    public static RealmColours FromSeed(int seed)
    {
        var rng = new MoverRng(seed, 0x5EA1);
        int dye = rng.Int(Dyes.Length);
        // Gold on yellow or orange cannot be told apart at any distance.
        uint strong = Dyes[dye], pale = Pales[dye is 2 or 7 ? 0 : rng.Int(Pales.Length)];
        SailPattern pattern = (SailPattern)(1 + rng.Int(8));
        return rng.Chance(0.5f) ? new RealmColours(strong, pale, pattern) : new RealmColours(pale, strong, pattern);
    }

    /// <summary>The darker, dyed one of the two.</summary>
    internal uint Strong => Tint.R(Field) + Tint.G(Field) + Tint.B(Field) < Tint.R(Charge)
        + Tint.G(Charge) + Tint.B(Charge) ? Field : Charge;
    internal uint Pale => Strong == Field ? Charge : Field;
}
