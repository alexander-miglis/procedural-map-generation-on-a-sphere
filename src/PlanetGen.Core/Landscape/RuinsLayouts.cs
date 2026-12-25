using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>What sort of place a ruin was.</summary>
public enum RuinPlan : byte
{
    // Desert
    TempleCity, PyramidField, DesertTemple, SteppedTomb, RockTombs, Colossi, LoneObelisk, LoneSphinx,
    // Jungle
    JungleCity, JungleTemple, JunglePyramid, StoneHeads, Stelae, LostGate,
    // Castle
    GreatCastle, Castle, Tower, Abbey, Chapel,
    // Antique
    AntiqueCity, HillTemple, Theatre, Aqueduct, Columns,
    // North
    Henge, StoneRing, Barrows, Dolmens, ShipSetting, RuneStones
}

/// <summary>
/// The compositions. Each puts a few things that belong together on the board, along the line somebody
/// would walk who comes in by the gate, and then what has fallen from them.
/// </summary>
internal static class RuinLayouts
{
    private const double Left = -Math.PI / 2, Right = Math.PI / 2, Back = Math.PI;

    /// <summary>
    /// How far round the middle no trees have come back, metres. There is always somebody with a few goats.
    /// In the jungle there is not, and only the great places keep off the trees by their paving.
    /// </summary>
    public static double OpenWithin(RuinPlan plan, double extent) => plan switch
    {
        RuinPlan.JungleTemple or RuinPlan.LostGate or RuinPlan.StoneHeads => 0,
        RuinPlan.Stelae => 9,
        RuinPlan.JunglePyramid => 36,
        RuinPlan.JungleCity => 96,
        RuinPlan.Aqueduct => 0,
        RuinPlan.Abbey => 80,
        RuinPlan.AntiqueCity => 150,
        // One comes upon the small ones from close by.
        RuinPlan.Dolmens or RuinPlan.RuneStones => 14,
        RuinPlan.Castle or RuinPlan.GreatCastle => extent + 12,
        _ => Math.Max(20, extent * 0.96)
    };

    /// <returns>False if the ground there will not take it.</returns>
    public static bool Lay(RuinPlan plan, RuinDraft d) => plan switch
    {
        RuinPlan.TempleCity => TempleCity(d),
        RuinPlan.PyramidField => PyramidField(d),
        RuinPlan.DesertTemple => DesertTemple(d),
        RuinPlan.SteppedTomb => SteppedTomb(d),
        RuinPlan.RockTombs => RockTombs(d),
        RuinPlan.Colossi => Colossi(d),
        RuinPlan.LoneObelisk => LoneObelisk(d),
        RuinPlan.LoneSphinx => LoneSphinx(d),
        RuinPlan.JungleCity => JungleCity(d),
        RuinPlan.JungleTemple => JungleTemple(d),
        RuinPlan.JunglePyramid => JunglePyramid(d),
        RuinPlan.StoneHeads => StoneHeads(d),
        RuinPlan.Stelae => Stelae(d),
        RuinPlan.LostGate => LostGate(d),
        RuinPlan.GreatCastle => Castle(d, 96, 46),
        RuinPlan.Castle => Castle(d, 52, 24),
        RuinPlan.Tower => Tower(d),
        RuinPlan.Abbey => Abbey(d),
        RuinPlan.Chapel => Chapel(d),
        RuinPlan.AntiqueCity => AntiqueCity(d),
        RuinPlan.HillTemple => HillTemple(d),
        RuinPlan.Theatre => Theatre(d),
        RuinPlan.Aqueduct => Aqueduct(d),
        RuinPlan.Columns => Columns(d),
        RuinPlan.Henge => Henge(d),
        RuinPlan.StoneRing => StoneRing(d),
        RuinPlan.Barrows => Barrows(d),
        RuinPlan.Dolmens => Dolmens(d),
        RuinPlan.ShipSetting => ShipSetting(d),
        _ => RuneStones(d)
    };

    // ---------------------------------------------------------------- in the desert

    /// <summary>Sphinxes along the way in, the pylon, a court, the hall of columns, and the king's pyramid behind it all.</summary>
    private static bool TempleCity(RuinDraft d)
    {
        double aside = d.Luck(1) < 0.5 ? -1 : 1, off = 20 * d.Luck(2) * aside;
        if (!d.Put(Structure.Pyramid, off, -118, 0, true) || !d.Put(Structure.ColumnHall, 0, -12, 0, true) || !d.Put(Structure.Pylon, 0, 58, 0, true)) return false;
        d.Put(Structure.StepPyramid, -92 * aside, -62, 0);
        if (d.Luck(3) < 0.6) d.Put(Structure.StepPyramid, -84 * aside, -124, 0);
        d.Enter(0, 190);
        d.Walk((0, 190), (0, 56), (0, 14), (0, -36), (off * 0.6, -62));
        d.Walk((0, -36), (-34 * aside, -40), (-64 * aside, -44));
        d.Cover(Cover.Flagstones, -15, 12, 15, 52);
        d.Cover(Cover.Flagstones, -3.5, 70, 3.5, 176);
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            for (int i = 0; i < 5; i++)
                if (d.Luck(10 + i * 2 + side) < 0.85) d.Put(Structure.Sphinx, side * 20.5, 98 + i * 17.5, -side * Right);
            d.Put(Structure.Colossus, side * 9.5, 70.5);
            d.Put(d.Luck(20 + side) < 0.6 ? Structure.BrokenObelisk : Structure.Rubble, side * 18, 71);
            for (int i = 0; i < 3; i++) if (d.Luck(30 + i * 2 + side) < 0.75) d.Put(Structure.Colossus, side * 21, 18 + i * 13, -side * Right);
        }
        d.Strew(Structure.FallenColumn, 7, 8, 40, 1, 0, 30);
        d.Strew(Structure.Rubble, 9, 12, 60, 2, 0, 20);
        d.Strew(Structure.Rubble, 5, 66, 80, 3, off, -118);
        return true;
    }

    private static bool PyramidField(RuinDraft d)
    {
        double side = d.Luck(1) < 0.5 ? -1 : 1;
        if (!d.Put(Structure.Pyramid, 0, 0, 0, true)) return false;
        d.Put(Structure.StepPyramid, side * 84, -30, 0);
        if (d.Luck(2) < 0.6) d.Put(Structure.StepPyramid, side * 86, 26, 0);
        if (d.Luck(3) < 0.35) d.Put(Structure.Pyramid, -side * 112, -52, 0);
        d.Put(Structure.ColumnHall, 0, 70, 0);
        d.Enter(0, 124);
        d.Walk((0, 124), (0, 52));
        d.Walk((0, 92), (side * 36, 84), (side * 58, 58), (side * 58, 0));
        d.Put(Structure.Sphinx, -side * 26, 82, 0);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) d.Put(d.Luck(6 + s) < 0.5 ? Structure.Colossus : Structure.BrokenObelisk, s * 7, 96);
        d.Strew(Structure.Rubble, 9, 58, 84, 1);
        d.Strew(Structure.FallenColumn, 4, 8, 28, 2, 0, 76);
        return true;
    }

    private static bool DesertTemple(RuinDraft d)
    {
        if (!d.Put(Structure.ColumnHall, 0, -14, 0, true) || !d.Put(Structure.Pylon, 0, 30, 0, true)) return false;
        d.Enter(0, 82);
        d.Walk((0, 82), (0, -30));
        d.Cover(Cover.Flagstones, -13, 4, 13, 24);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            d.Put(d.Luck(6 + s) < 0.6 ? Structure.Colossus : Structure.Rubble, s * 9, 41);
            d.Put(Structure.BrokenObelisk, s * 17, 43);
            if (d.Luck(9 + s) < 0.6) d.Put(Structure.Sphinx, s * 20, 64, -s * Right);
        }
        d.Strew(Structure.FallenColumn, 5, 10, 34, 1);
        d.Strew(Structure.Rubble, 6, 20, 48, 2);
        return true;
    }

    private static bool SteppedTomb(RuinDraft d)
    {
        if (!d.Put(Structure.StepPyramid, 0, -6, 0, true)) return false;
        double side = d.Luck(1) < 0.5 ? -1 : 1;
        d.Enter(0, 46);
        d.Walk((0, 46), (0, 16.5));
        if (d.Luck(2) < 0.5) d.Put(Structure.StepPyramid, side * 58, -18, 0);
        d.Put(Structure.BrokenObelisk, side * 8, 27);
        d.Put(Structure.Colossus, -side * 7, 24);
        d.Strew(Structure.Rubble, 6, 30, 46, 1);
        return true;
    }

    /// <summary>Doorways in a hillside, on a ledge that looks out over the valley.</summary>
    private static bool RockTombs(RuinDraft d)
    {
        int found = 0;
        for (int i = 0; i < 5; i++)
        {
            double x = (i - 2) * 20 + 5 * (d.Luck(i) - 0.5);
            // Along the contour, not along the ruler.
            double level = d.Height(0, 0), y = 0;
            for (int k = 0; k < 6; k++) y = Math.Clamp(y + (d.Height(x, y) - level) * 1.6, -26, 26);
            // There has to be hillside behind it to have cut it from.
            for (int k = 0; k < 5 && d.Height(x, y - 11, 3) - d.Height(x, y + 5, 3) < 3; k++) y += 6;
            if (d.Height(x, y - 11, 3) - d.Height(x, y + 5, 3) < 3) continue;
            if ((i == 2 || d.Luck(10 + i) < 0.75) && d.Put(Structure.RockTomb, x, y)) found++;
        }
        if (found < 2) return false;
        // Along the foot of the doorways, wherever they have come to be.
        double front = d.Farthest(Structure.RockTomb) + 5;
        d.Enter(0, front + 26);
        d.Walk((0, front + 26), (0, front));
        d.Walk((-38, front), (0, front), (38, front));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) d.Put(d.Luck(20 + s) < 0.6 ? Structure.Colossus : Structure.Stela, s * 6.5, front + 6);
        d.Strew(Structure.Rubble, 5, 14, 44, 1);
        return true;
    }

    private static bool Colossi(RuinDraft d)
    {
        if (!d.Put(Structure.Colossus, -8, 0, 0, true)) return false;
        d.Put(Structure.Colossus, 8, 0);
        if (d.Luck(1) < 0.4) d.Put(Structure.Colossus, 24, -1);
        d.Enter(0, 26);
        d.Walk((0, 26), (0, 7));
        d.Strew(Structure.Rubble, 3, 9, 24, 1);
        d.Strew(Structure.FallenColumn, 2, 9, 24, 2);
        return true;
    }

    private static bool LoneObelisk(RuinDraft d)
    {
        if (!d.Put(Structure.BrokenObelisk, 0, 0, 0, true)) return false;
        d.Enter(0, 18);
        d.Walk((0, 18), (0, 4));
        if (d.Luck(1) < 0.5) d.Put(Structure.Stela, 6, 2);
        d.Strew(Structure.FallenColumn, 1, 5, 12, 1);
        d.Strew(Structure.Rubble, 2, 6, 16, 2);
        return true;
    }

    private static bool LoneSphinx(RuinDraft d)
    {
        if (!d.Put(Structure.Sphinx, 0, -4, 0, true)) return false;
        d.Enter(0, 36);
        d.Walk((0, 36), (0, 13));
        d.Put(Structure.Stela, 3.4, 12.5);
        d.Strew(Structure.Rubble, 3, 14, 26, 1);
        return true;
    }

    // ---------------------------------------------------------------- in the jungle

    /// <summary>A causeway between guardians, a gate, four long galleries round a court, and the pyramid in the middle of it.</summary>
    private static bool JungleCity(RuinDraft d)
    {
        if (!d.Put(Structure.TemplePyramid, 0, -12, 0, true) || !d.Put(Structure.MossGate, 0, 60, 0, true)) return false;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            for (int i = 0; i < 2; i++) d.Put(Structure.TempleGallery, s * (19 + 27 * i), 60, 0);
            for (int i = 0; i < 4; i++) if (d.Luck(10 + i * 2 + s) < 0.85) d.Put(Structure.TempleGallery, s * 62, 40 - i * 29, s * Right);
            d.Put(Structure.TempleTower, s * 38, -52, 0);
            if (d.Luck(20 + s) < 0.7) d.Put(Structure.TempleTower, s * 40, 30, 0);
        }
        for (int i = -1; i <= 1; i++) d.Put(Structure.TempleGallery, i * 28, -74, Back);
        d.Enter(0, 176);
        d.Walk((0, 176), (0, 8.5));
        d.Walk((0, 14), (28, 10), (28, -30), (0, -42), (-28, -30), (-28, 10), (0, 14));
        d.Cover(Cover.Flagstones, -4, 64, 4, 160);
        d.Cover(Cover.Flagstones, -13, 8, 13, 50);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            for (int i = 0; i < 6; i++) if (d.Luck(40 + i * 2 + s) < 0.85) d.Put(Structure.GuardianStatue, s * 7, 72 + i * 16, -s * Right);
            for (int i = 0; i < 3; i++) d.Put(Structure.Stela, s * (5 + 4 * i), 13, 0);
        }
        d.Strew(Structure.Rubble, 12, 24, 84, 1);
        return true;
    }

    private static bool JungleTemple(RuinDraft d)
    {
        if (!d.Put(Structure.TempleTower, 0, -16, 0, true)) return false;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            d.Put(Structure.TempleGallery, s * 24, -4, s * Right);
            d.Put(Structure.TempleGallery, s * 19, 26, 0);
        }
        d.Put(Structure.MossGate, 0, 26, 0);
        d.Enter(0, 72);
        d.Walk((0, 72), (0, -4));
        d.Cover(Cover.Flagstones, -10, -4, 10, 21);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            for (int i = 0; i < 2; i++) d.Put(d.Luck(9 + i * 2 + s) < 0.7 ? Structure.GuardianStatue : Structure.Stela, s * 5.5, 36 + 13 * i, 0);
        d.Strew(Structure.Rubble, 6, 16, 48, 1);
        return true;
    }

    private static bool JunglePyramid(RuinDraft d)
    {
        if (!d.Put(Structure.TemplePyramid, 0, -12, 0, true)) return false;
        d.Enter(0, 46);
        d.Walk((0, 46), (0, 8));
        d.Cover(Cover.Flagstones, -12, 7, 12, 30);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            for (int i = 0; i < 3; i++) if (d.Luck(9 + i * 2 + s) < 0.75) d.Put(Structure.Stela, s * (4 + 4.5 * i), 19, 0);
            d.Put(Structure.GuardianStatue, s * 6, 10.5, 0);
            if (d.Luck(20 + s) < 0.35) d.Put(Structure.TempleGallery, s * 38, 0, -s * Right);
        }
        d.Strew(Structure.Rubble, 5, 27, 44, 1);
        return true;
    }

    /// <summary>A row of them on a shore or a hillside, looking all one way.</summary>
    private static bool StoneHeads(RuinDraft d)
    {
        int many = 3 + (int)(5 * d.Luck(1)), up = 0;
        for (int i = 0; i < many; i++)
        {
            double x = (i - (many - 1) / 2.0) * 9.5 + 3 * (d.Luck(10 + i) - 0.5), y = 5 * (d.Luck(20 + i) - 0.5) - 4;
            if (d.Put(Structure.StoneHead, x, y, 0.25 * (d.Luck(30 + i) - 0.5))) up++;
        }
        if (up < 2) return false;
        d.Enter(0, 24);
        d.Walk((0, 24), (0, 6));
        d.Walk((-4.8 * many + 6, 5), (0, 6), (4.8 * many - 6, 5));
        d.Strew(Structure.Rubble, 2, 10, 24, 1);
        return true;
    }

    private static bool Stelae(RuinDraft d)
    {
        if (!d.Put(Structure.Stela, 0, 0, 0, true)) return false;
        d.Enter(0, 16);
        d.Walk((0, 16), (0, 2.5));
        for (int i = 0; i < (int)(4 * d.Luck(1)); i++) d.Put(Structure.Stela, (i % 2 == 0 ? 1 : -1) * (3.5 + 3 * (i / 2)), -0.6 * i, 0);
        if (d.Luck(2) < 0.4) d.Put(Structure.StoneHead, -6, 6, Right);
        d.Strew(Structure.Rubble, 1 + (int)(2 * d.Luck(3)), 7, 14, 1);
        return true;
    }

    private static bool LostGate(RuinDraft d)
    {
        if (!d.Put(Structure.MossGate, 0, 0, 0, true)) return false;
        d.Enter(0, 30);
        d.Walk((0, 30), (0, -16));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            d.Put(Structure.GuardianStatue, s * 6.5, 7, 0);
            if (d.Luck(5 + s) < 0.5) d.Put(Structure.TempleGallery, s * 20, 0, 0);
        }
        d.Put(Structure.StoneHead, 1.5 * (d.Luck(1) - 0.5), -19, 0);
        d.Strew(Structure.Rubble, 3, 8, 24, 1);
        return true;
    }

    // ---------------------------------------------------------------- where castles stand

    /// <summary>
    /// A wall round the top of a hill, as far out as the top goes; the gate where the ground outside
    /// falls away least; the keep on the highest ground and the chapel in what is left.
    /// </summary>
    private static bool Castle(RuinDraft d, double farthest, double least)
    {
        const int Around = 16;
        double top = d.Height(0, 0);
        double Fall(double angle, double r) => top - d.Height(r * Math.Sin(angle), r * Math.Cos(angle), 10);
        int gate = 0;
        double gentlest = double.MaxValue;
        for (int k = 0; k < Around; k++)
        {
            double a = k * 2 * Math.PI / Around, fall = Math.Max(Fall(a, farthest * 0.8 + 24), 0.6 * Fall(a, farthest + 70));
            if (fall < gentlest && d.Dry((farthest + 40) * Math.Sin(a), (farthest + 40) * Math.Cos(a))) (gentlest, gate) = (fall, k);
        }
        if (gentlest == double.MaxValue) return false;
        d.Face(d.Facing + gate * 2 * Math.PI / Around);

        var edge = new double[Around];
        double stretch = d.Luck(2) * 6.28, bulge = d.Luck(3) * 6.28;
        for (int k = 0; k < Around; k++)
        {
            // On a top wide enough for any wall it still is no circle: such walls grew a piece at a time.
            double a = k * 2 * Math.PI / Around, r = least * 0.7, enough = farthest * (0.80 + 0.13 * Math.Cos(2 * a + stretch) + 0.09 * Math.Cos(3 * a + bulge));
            while (r < enough && Fall(k * 2 * Math.PI / Around, r + 6) < 3 + 0.05 * farthest) r += 6;
            edge[k] = r;
        }
        var wall = new double[Around];
        for (int k = 0; k < Around; k++)
            wall[k] = Math.Min(edge[k] + 4, (edge[(k + Around - 1) % Around] + 2 * edge[k] + edge[(k + 1) % Around]) / 4);
        if (wall.Average() < least) return false;
        double Out(double a)
        {
            double u = a / (2 * Math.PI) * Around;
            int k = (int)Math.Floor(u);
            double t = u - k;
            t = t * t * (3 - 2 * t);
            return wall[((k % Around) + Around) % Around] * (1 - t) + wall[(((k + 1) % Around) + Around) % Around] * t;
        }

        double front = Out(0);
        if (!d.Put(Structure.RuinedGate, 0, front, 0, true)) return false;
        bool large = wall.Average() > 34;
        double back = -Out(Math.PI);
        if (d.PutAt(large ? Structure.RuinedKeep : Structure.RuinedTower,
                    [(0, back * 0.42, 0), (0, back * 0.2, 0), (9, back * 0.3, 0), (-9, back * 0.3, 0), (0, 0, 0)], true) is not { } keep) return false;
        double side = d.Luck(1) < 0.5 ? -1 : 1, wide = Math.Min(Out(Right), Out(Left));
        (double X, double Y)? chapel = large ? d.PutAt(Structure.RuinedChapel, [(side * wide * 0.6, 4, -side * Right), (-side * wide * 0.6, 4, side * Right), (side * wide * 0.55, -14, -side * Right)]) : null;
        d.Enter(0, front + 26);
        d.Walk((0, front + 26), (0, front - 12), (keep.X * 0.7, keep.Y + 7), keep);
        if (chapel is { } door) d.Walk((0, front - 12), (door.X * 0.6, door.Y + 6), door);

        // Round the edge from one side of the gate to the other, a length of wall at a time.
        double at = Math.Asin(Math.Min(0.9, 8.4 / front)), end = 2 * Math.PI - at;
        int n = 0, gone = 0;
        while (at < end && n < 90)
        {
            bool tower = n % 5 == 2;
            double step = 9.7, next = at + step / Out(at);
            for (int k = 0; k < 4; k++)
            {
                double dx = Out(next) * Math.Sin(next) - Out(at) * Math.Sin(at), dy = Out(next) * Math.Cos(next) - Out(at) * Math.Cos(at);
                next = at + (next - at) * step / Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            }
            if (next > end + 0.02) break;
            double x0 = Out(at) * Math.Sin(at), y0 = Out(at) * Math.Cos(at), x1 = Out(next) * Math.Sin(next), y1 = Out(next) * Math.Cos(next);
            double x = (x0 + x1) / 2, y = (y0 + y1) / 2, turn = Math.Atan2(x1 - x0, y1 - y0) - Right;
            if (tower && d.Luck(100 + n) < 0.8) { d.Put(Structure.RuinedTower, x, y, turn, gap: 0.05); gone = 0; }
            else if (gone < 3 && d.Luck(200 + n) < 0.3)
            {
                gone++;
                if (d.Luck(300 + n) < 0.5) d.Put(Structure.Rubble, x, y, turn);
            }
            else if (d.Put(Structure.BrokenWall, x, y, turn, gap: 0.05)) gone = 0;
            at = next;
            n++;
        }
        d.Strew(Structure.Rubble, large ? 7 : 3, 4, wall.Average() - 6, 1);
        return true;
    }

    private static bool Tower(RuinDraft d)
    {
        if (!d.Put(Structure.RuinedTower, 0, 0, 0, true)) return false;
        d.Enter(0, 30);
        d.Walk((0, 30), (0, 6));
        for (int i = 0; i < 7; i++)
            if (d.Luck(10 + i) < 0.6)
            {
                double a = 0.8 + i * (2 * Math.PI - 1.6) / 6;
                d.Put(Structure.BrokenWall, 15 * Math.Sin(a), 15 * Math.Cos(a), a);
            }
        d.Strew(Structure.Rubble, 3, 8, 22, 1);
        return true;
    }

    /// <summary>The church, what is left of the cloister beside it, and the wall that kept the world out.</summary>
    private static bool Abbey(RuinDraft d)
    {
        if (!d.Put(Structure.RuinedAbbey, 0, 0, 0, true)) return false;
        double side = d.Luck(1) < 0.5 ? -1 : 1;
        d.Put(Structure.RuinedGate, side * 6, 66, 0);
        d.Enter(side * 6, 94);
        d.Walk((side * 6, 94), (side * 6, 56), (0, 25));
        d.Walk((side * 6, 56), (side * 27, 30), (side * 27, 14));
        for (int i = 0; i < 4; i++)
        {
            if (d.Luck(10 + i) < 0.8) d.Put(Structure.BrokenWall, side * 44, 15 - i * 10.2, side * Right);
            if (i < 3 && d.Luck(20 + i) < 0.8) d.Put(Structure.BrokenWall, side * (17 + i * 10.2), -22, Back);
        }
        d.Put(Structure.RuinedChapel, -side * 34, -10, side * Right);
        for (int i = 0; i < 30; i++)
        {
            double a = i * 2 * Math.PI / 30, r = 66 + 4 * Math.Cos(3 * a + d.Seed % 7);
            if (d.Luck(40 + i) < 0.55) d.Put(Structure.BrokenWall, r * Math.Sin(a), r * Math.Cos(a), a);
        }
        d.Cover(Cover.Flagstones, Math.Min(side * 14, side * 40), -18, Math.Max(side * 14, side * 40), 10);
        d.Strew(Structure.Rubble, 6, 14, 48, 1);
        d.Strew(Structure.FallenColumn, 3, 14, 40, 2);
        return true;
    }

    private static bool Chapel(RuinDraft d)
    {
        if (!d.Put(Structure.RuinedChapel, 0, 0, 0, true)) return false;
        d.Enter(0, 30);
        d.Walk((0, 30), (0, 8.5));
        for (int i = 0; i < 12; i++)
        {
            double a = (i + 0.5) * 2 * Math.PI / 12;
            if (d.Luck(10 + i) < 0.5) d.Put(Structure.BrokenWall, 19 * Math.Sin(a), 19 * Math.Cos(a), a);
        }
        d.Strew(Structure.Rubble, 2, 8, 16, 1);
        return true;
    }

    // ---------------------------------------------------------------- round warm seas

    /// <summary>A street between the walls of houses, the forum with its colonnades, a temple at the head of it and the theatre to one side.</summary>
    private static bool AntiqueCity(RuinDraft d)
    {
        double side = d.Luck(1) < 0.5 ? -1 : 1;
        if (!d.Put(Structure.ColumnTemple, 0, -62, 0, true)) return false;
        d.Put(Structure.Amphitheatre, side * 82, -30, -side * Right);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            for (int i = 0; i < 3; i++) if (d.Luck(10 + i * 2 + s) < 0.85) d.Put(Structure.Colonnade, s * 22, -30 + i * 25, -s * Right);
        d.Enter(0, 172);
        d.Walk((0, 172), (0, -43));
        d.Walk((0, 40), (side * 30, 38), (side * 44, 10), (side * 50, -30));
        d.Cover(Cover.Flagstones, -19, -42, 19, 36);
        d.Cover(Cover.Flagstones, -3, 36, 3, 150);
        // Houses, of which the stumps of the walls stand.
        for (int row = 0; row < 5; row++)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                for (int far = 0; far < 2; far++)
                {
                    double x = s * (13 + far * 23), y = 58 + row * 22;
                    int k = 100 + row * 16 + far * 8 + (s + 1) * 2;
                    if (d.Luck(k) < 0.75) d.Put(Structure.BrokenWall, x - s * 5, y, -s * Right);
                    if (d.Luck(k + 1) < 0.65) d.Put(Structure.BrokenWall, x + s * 1.2, y - 6.8, 0);
                    if (d.Luck(k + 2) < 0.5) d.Put(Structure.BrokenWall, x + s * 8, y, s * Right);
                }
        for (int i = 0; i < 5; i++) if (d.Luck(300 + i) < 0.75) d.Put(Structure.AqueductSpan, -side * 62, -70 + i * 24.2, Right, gap: 0.05);
        d.Strew(Structure.FallenColumn, 10, 6, 44, 1, 0, -10);
        d.Strew(Structure.Rubble, 9, 14, 90, 2, 0, 40);
        return true;
    }

    private static bool HillTemple(RuinDraft d)
    {
        if (!d.Put(Structure.ColumnTemple, 0, -4, 0, true)) return false;
        double side = d.Luck(1) < 0.5 ? -1 : 1;
        d.Enter(0, 50);
        d.Walk((0, 50), (0, 14));
        d.Put(Structure.Colonnade, side * 22, -2, -side * Right);
        if (d.Luck(2) < 0.5) d.Put(Structure.Colonnade, side * 9 + side * 6, 32, Back);
        d.Strew(Structure.FallenColumn, 6, 13, 36, 1);
        d.Strew(Structure.Rubble, 4, 13, 38, 2);
        return true;
    }

    private static bool Theatre(RuinDraft d)
    {
        if (!d.Put(Structure.Amphitheatre, 0, 0, 0, true)) return false;
        d.Enter(0, 62);
        d.Walk((0, 62), (0, 28));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (d.Luck(3 + s) < 0.7) d.Put(Structure.Colonnade, s * 20, 40, 0);
        d.Strew(Structure.FallenColumn, 4, 30, 54, 1);
        d.Strew(Structure.Rubble, 5, 36, 58, 2);
        return true;
    }

    /// <summary>Still in line, and at one height, wherever a pier has not gone.</summary>
    private static bool Aqueduct(RuinDraft d)
    {
        int up = 0;
        var level = new double[11];
        for (int i = 0; i < 11; i++) level[i] = d.Height((i - 5) * 24.2, 0);
        double line = level.Order().ElementAt(6);
        for (int i = 0; i < 11; i++)
            if (d.Luck(10 + i) < 0.78 && d.Put(Structure.AqueductSpan, (i - 5) * 24.2, 0, 0, gap: 0.05, set: line)) up++;
            else d.Put(Structure.Rubble, (i - 5) * 24.2 + 4, 1.5, d.Luck(30 + i) * 6);
        if (up < 4) return false;
        d.Enter(12.1, 40);
        d.Walk((12.1, 40), (12.1, 7));
        d.Walk((-100, 9), (12.1, 7), (100, 9));
        d.Strew(Structure.Rubble, 6, 8, 60, 1);
        return true;
    }

    private static bool Columns(RuinDraft d)
    {
        if (!d.Put(Structure.Colonnade, 0, 0, 0, true)) return false;
        d.Enter(0, 24);
        d.Walk((0, 24), (0, 4));
        if (d.Luck(1) < 0.4) d.Put(Structure.Colonnade, 16, -14, Right);
        d.Strew(Structure.FallenColumn, 4, 5, 20, 1);
        d.Strew(Structure.Rubble, 2, 8, 22, 2);
        return true;
    }

    // ---------------------------------------------------------------- in the north

    /// <summary>The ring, an avenue of standing stones up to it, and the dead of a few centuries round about.</summary>
    private static bool Henge(RuinDraft d)
    {
        if (!d.Put(Structure.StoneCircle, 0, 0, 0, true)) return false;
        d.Enter(0, 168);
        d.Walk((0, 168), (0, 0));
        for (int i = 0; i < 9; i++)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                if (d.Luck(10 + i * 2 + s) < 0.85) d.Put(Structure.RuneStone, s * (5 + 0.02 * i), 22 + i * 15, -s * Right);
        int mounds = 0;
        for (int i = 0; i < 9; i++)
        {
            double a = 0.75 + i * (2 * Math.PI - 1.5) / 8 + 0.2 * (d.Luck(40 + i) - 0.5), r = 62 + 70 * d.Luck(50 + i);
            if (d.Luck(60 + i) < 0.8 && d.Put(Structure.Barrow, r * Math.Sin(a), r * Math.Cos(a), Math.PI + a, gap: 6)) mounds++;
        }
        d.Put(Structure.Dolmen, 34, 40, Left);
        if (mounds > 0) d.Walk((0, -4), (0, -44));
        d.Strew(Structure.Rubble, 2, 20, 60, 1);
        return true;
    }

    private static bool StoneRing(RuinDraft d)
    {
        if (!d.Put(Structure.StoneCircle, 0, 0, 0, true)) return false;
        d.Enter(0, 42);
        d.Walk((0, 42), (0, 0));
        d.Put(Structure.RuneStone, 3.5, 27, -0.4);
        for (int i = 0; i < 3; i++)
            if (d.Luck(5 + i) < 0.5)
            {
                double a = 1.4 + 1.7 * i + 0.8 * d.Luck(8 + i), r = 40 + 25 * d.Luck(11 + i);
                d.Put(d.Luck(15 + i) < 0.7 ? Structure.Barrow : Structure.Dolmen, r * Math.Sin(a), r * Math.Cos(a), a + Math.PI);
            }
        return true;
    }

    private static bool Barrows(RuinDraft d)
    {
        int many = 3 + (int)(4 * d.Luck(1)), up = 0;
        for (int i = 0; i < many; i++)
            if (d.Put(Structure.Barrow, (i - (many - 1) / 2.0) * 28 + 6 * (d.Luck(10 + i) - 0.5), 14 * (d.Luck(20 + i) - 0.5) - 6, 0.3 * (d.Luck(30 + i) - 0.5))) up++;
        if (up < 2) return false;
        d.Enter(0, 44);
        d.Walk((0, 44), (0, 16));
        d.Walk((-14.0 * many + 20, 15), (0, 16), (14.0 * many - 20, 15));
        d.Put(Structure.RuneStone, 4, 21);
        if (d.Luck(2) < 0.4) d.Put(Structure.Dolmen, -20, 32, 0.4);
        return true;
    }

    private static bool Dolmens(RuinDraft d)
    {
        if (!d.Put(Structure.Dolmen, 0, 0, 0, true)) return false;
        d.Enter(0, 20);
        d.Walk((0, 20), (0, 4.5));
        if (d.Luck(1) < 0.4) d.Put(Structure.Dolmen, 13, -5, 0.5);
        if (d.Luck(2) < 0.4) d.Put(Structure.RuneStone, -5, 6, 0.3);
        return true;
    }

    /// <summary>Ships of standing stones, their prows toward the water.</summary>
    private static bool ShipSetting(RuinDraft d)
    {
        if (!d.Put(Structure.StoneShip, 0, 0, 0, true)) return false;
        double side = d.Luck(1) < 0.5 ? -1 : 1;
        if (d.Luck(2) < 0.7) d.Put(Structure.StoneShip, side * 17, -5, 0.1 * side);
        if (d.Luck(3) < 0.4) d.Put(Structure.StoneShip, side * 34, -8, 0.16 * side);
        d.Enter(-side * 14, 40);
        d.Walk((-side * 14, 40), (-side * 9, 18), (0, 19.5), (side * 9, 18));
        d.Put(Structure.RuneStone, -side * 5, 23, 0);
        if (d.Luck(4) < 0.5) d.Put(Structure.Barrow, -side * 32, -14, 0);
        return true;
    }

    private static bool RuneStones(RuinDraft d)
    {
        if (!d.Put(Structure.RuneStone, 0, 0, 0, true)) return false;
        d.Enter(0, 15);
        d.Walk((0, 15), (0, 2.2));
        if (d.Luck(1) < 0.4) d.Put(Structure.RuneStone, 4, -0.5, -0.2);
        if (d.Luck(2) < 0.2) d.Put(Structure.Barrow, 0, -14, 0);
        return true;
    }
}
