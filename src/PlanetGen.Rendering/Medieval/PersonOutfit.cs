using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// From what Townsfolk wear to what these can wear, and a body, a face and hair to go with it. The clothes are those of
/// the <see cref="Dress"/>, so that nobody changes when they are drawn the other way; the face is their own.
/// </summary>
internal sealed class PersonOutfit
{
    private const uint Straw = 0xFF9CD2F0, Black = 0xFF16181A;
    private static readonly uint[] EyeTints =
        [Tint.Rgb(0.40f, 0.25f, 0.14f), Tint.Rgb(0.46f, 0.35f, 0.18f), Tint.Rgb(0.50f, 0.55f, 0.57f), Tint.Rgb(0.36f, 0.50f, 0.64f), Tint.Rgb(0.40f, 0.48f, 0.34f), Tint.Rgb(0.30f, 0.19f, 0.11f)];

    private readonly PersonAssets _a;
    private readonly PersonStitcher _s;
    private readonly PersonRig _rig;
    private readonly Dress _k;
    private readonly Doing _doing;
    private readonly long _who;
    private readonly int _age, _body;
    private readonly string _sex;
    /// <summary>How high the root of the neck is, metres of somebody 1.7 m tall: what is worn at a neck goes by it.</summary>
    private readonly float _throat;

    private double Chance(int what) => Geo.Hash(_who, what, 0x9E0);
    /// <summary>-1 to 1, mostly about the middle.</summary>
    private float Bent(int what) => (float)(Chance(what) + Chance(what + 500) - 1);

    public static int BodyOf(PersonAssets a, Dress k, in Figure who, int age)
    {
        double chance = Geo.Hash(who.Who, 1, 0x9E0);
        string name;
        if (who.Role == Role.Child || age < 13) name = k.Woman ? "girl" : "boy";
        else if (who.Role == Role.Elder || age > 64) name = k.Woman ? "oldwoman" : "oldman";
        else if (k.Woman) name = k.Belly > 0.03f || age > 38 && chance < 0.4 ? "matron" : who.Role is Role.Beggar or Role.Student || chance > 0.65 ? "slim" : "woman";
        else if (k.Belly > 0.045f) name = "stout";
        else if (who.Role is Role.Smith or Role.Sergeant || k.Broad > 1.09f) name = "strong";
        else if (who.Role is Role.Beggar or Role.Thief or Role.Student or Role.Bard) name = "lean";
        else name = chance < 0.36 ? "man" : chance < 0.62 ? "lean" : chance < 0.9 || age < 34 ? "strong" : "stout";
        return Math.Max(0, Array.IndexOf(a.Bodies, name));
    }

    public PersonOutfit(PersonStitcher s, PersonAssets a, PersonRig rig, int body, Dress k, in Figure who, int age)
    {
        (_s, _a, _rig, _body, _k, _doing, _who, _age) = (s, a, rig, body, k, who.Doing, who.Who, age);
        // Clothes come cut for men and for women, whoever they were cut on.
        _throat = rig.Throat(body);
        _sex = a.Parts.TryGetValue("tunic.w", out PersonAssets.Part? w) && w.At[body] != null ? ".w" : ".m";
    }

    private byte Picture(string name) => _a.Pictures.GetValueOrDefault(name, (byte)255);

    private void Put(string part, PersonStuff stuff, uint tint, byte flags = 0, float grow = 0)
    {
        if (_a.Parts.TryGetValue(part, out PersonAssets.Part? p)) Over(p, (int piece, ref Vector3 _) => new PersonStitcher.Of(stuff, piece == PersonPiece.Turned && p.Rows.Length == 0 ? (byte)255 : Picture("small:" + part), _s.Tint(tint), flags), grow);
    }

    /// <summary>Puts something on over everything there is so far.</summary>
    private void Over(PersonAssets.Part p, PersonStitcher.Cut cut, float grow = 0, float reach = 0.045f)
    {
        int first = _s.Count;
        _s.Add(p, cut, grow);
        bool shoulders = p.Name is "hood" or "wimple" or "veil" or "mailhood";
        // Other hats sit on what is there and cover no more of it than one could look in under.
        if (p.On.Length > 0 && !shoulders && p.Name is not ("coif" or "kerchief")) return;
        _s.Tuck(first, p.On.Length > 0, shoulders, shoulders || p.Rows.Length > 0 ? 0.035f : 0.008f, reach, ears: p.Name != "kerchief");
    }

    public void PutOn()
    {
        // ---- what covers what ----
        bool mail = _k.SleeveFabric == KitMaterial.Iron, helm = _k.Hat == Dress.Hats.GreatHelm;
        bool covered = mail || _k.Hat is Dress.Hats.Coif or Dress.Hats.Hood or Dress.Hats.DarkHood or Dress.Hats.Kerchief or Dress.Hats.Wimple
            or Dress.Hats.Veil or Dress.Hats.Bascinet || helm;
        bool brimmed = !covered && _k.Hat is not (Dress.Hats.None or Dress.Hats.Tonsure or Dress.Hats.Circlet or Dress.Hats.Hennin);

        PutHead(covered, brimmed, helm);
        uint skin = SkinTint(out byte skinLayer);
        void Bare(string part) => _s.Add(_a.Parts[part], new PersonStitcher.Of(PersonStuff.Skin, skinLayer, _s.Tint(skin)));
        Bare("hands");
        if (_k.SleeveTo < 0.97f && !mail)
        {
            var arm = new PersonStitcher.Of(PersonStuff.Skin, skinLayer, _s.Tint(skin));
            _s.Add(_a.Parts["arms"], (int _, ref Vector3 at) => _rig.DownArm(_body, at).Way < _k.SleeveTo - 0.12f ? null : arm);
        }
        if (_k.BareLegs) Bare("legs");
        if (_k.Barefoot) Bare("feet");

        // ---- from the skin outward ----
        // Hose no higher than one sees up a skirt: a knee that is lifted does not come through it then.
        float seen = MathF.Min(_k.Hem, _k.UnderHem) + 0.2f;
        if (!_k.BareLegs) Over(_a.Parts["hose"], (int piece, ref Vector3 at) => at.Y > seen ? null : new PersonStitcher.Of(PersonStuff.Wool, piece == PersonPiece.Turned ? (byte)255 : Picture("small:hose"), _s.Tint(_k.Hose)));
        if (!_k.Barefoot) Put(_k.Boots ? "boots" : "shoes", PersonStuff.Leather, _k.Shoe);
        bool gown = _k.Wide, over = mail;
        string coat = _k.Quilted ? "jack" : over ? "surcoat" : (gown ? "robe" : "tunic") + _sex;
        if (over)
        {
            // Of the mail only what is seen: the sleeves, and what comes out under the coat.
            float to = _k.UnderHem < 9 ? _k.UnderHem : _k.Hem - 0.05f;
            byte iron = _s.Tint(0xFFFFFF), folds = Picture("small:mail");
            PersonAssets.Part m = _a.Parts["mail"];
            Over(m, (int piece, ref Vector3 _) => piece is >= PersonPiece.Sleeve and <= PersonPiece.Turned || piece >= PersonPiece.Skirt && Shows(m, piece, to) && !Shows(m, piece, _k.Hem + 0.13f)
                ? new PersonStitcher.Of(PersonStuff.Mail, folds, iron) : null);
        }
        else if (_k.UnderHem < _k.Hem) Coat("tunic" + _sex, _k.UnderHem, _k.Under, _k.Under, _k.Under, PersonStuff.Wool, 0, 0, 0, null, _throat - 0.14f, _k.Hem + 0.13f);
        PersonStuff cloth = _k.Quilted ? PersonStuff.Quilt : _k.Role == Role.Noble ? PersonStuff.Silk : Pale(_k.Cloth) ? PersonStuff.Linen : PersonStuff.Wool;
        PersonStuff sleeve = _k.Quilted ? PersonStuff.Quilt : _k.Role == Role.Noble ? PersonStuff.Silk : Pale(_k.Sleeve) ? PersonStuff.Linen : PersonStuff.Wool;
        bool shirt = !over && !gown && !_k.Quilted && _k.Sleeve != _k.Cloth && _a.Parts.ContainsKey("kirtle" + _sex);
        if (shirt)
        {
            // Sleeves of another colour are those of a shirt, and what is worn over it has none.
            Coat(coat, 9, _k.Sleeve, _k.Sleeve, _k.Sleeve, sleeve, 0, _k.SleeveTo, _k.Sleeve, null, _throat - (_sex == ".w" ? 0.20f : 0.14f));
            coat = "kirtle" + _sex;
        }
        Coat(coat, _k.Hem, _k.Cloth, _k.Parted ? _k.Cloth2 : _k.Cloth, _k.Sleeve, cloth, _k.Band, over || shirt ? 0 : _k.SleeveTo, _k.Trim, sleeve);

        if (_k.Apron != Dress.Aprons.None && _a.Parts.TryGetValue("apron" + _sex, out PersonAssets.Part? apron))
        {
            bool bib = _k.Apron == Dress.Aprons.Bib;
            PersonStuff of = _k.ApronFabric == KitMaterial.Hide ? PersonStuff.Leather : PersonStuff.Linen;
            byte tint = _s.Tint(_k.ApronTint), folds = Picture("small:apron" + _sex);
            Over(apron, (int piece, ref Vector3 _) => piece == 0 || piece == 2 || bib ? new PersonStitcher.Of(of, piece < 2 ? folds : (byte)255, tint) : null, 0, 0.14f);
        }
        else if (_k.Belt != 0)
        {
            // Monks tie a rope, whose colour gives it away; gold belts are gold in the buckle and the end.
            bool rope = _k.Role is Role.Monk or Role.Beggar, gold = _k.Role is Role.Noble or Role.Captain;
            string belt = rope ? "cord" + _sex : over ? "swordbelt" : _k.Quilted ? "jackbelt" : (gown ? "robebelt" : "belt") + _sex;
            byte leather = _s.Tint(gold ? Tint.Rgb(0.30f, 0.12f, 0.09f) : _k.Belt), brass = _s.Tint(gold ? Tint.Rgb(1, 0.78f, 0.36f) : Tint.Rgb(0.80f, 0.68f, 0.42f)), linen = _s.Tint(_k.Belt);
            if (_a.Parts.TryGetValue(belt, out PersonAssets.Part? b))
                Over(b, (int piece, ref Vector3 _) => rope ? new PersonStitcher.Of(PersonStuff.Straw, 255, linen) : piece == 2 ? new PersonStitcher.Of(PersonStuff.Brass, 255, brass) : new PersonStitcher.Of(PersonStuff.Leather, 255, leather));
        }
        if (_k.PurseAtBelt) Put("purse" + _sex, PersonStuff.Leather, Tint.Rgb(0.42f, 0.25f, 0.14f));
        if (_k.Stole) Put("stole" + _sex, PersonStuff.Silk, _k.HatTrim);
        if (_k.Satchel || _k.Drum || _k.Quiver) Put("strap" + _sex, PersonStuff.Leather, Tint.Rgb(0.33f, 0.21f, 0.13f));
        else if (_k.Coil) Put("strap" + _sex, PersonStuff.Straw, Tint.Rgb(0.85f, 0.74f, 0.55f), 0, 0.012f);

        // Mail comes up under a cloak; a hood goes over one.
        if (mail) Put("mailhood", PersonStuff.Mail, 0xFFFFFFFF);
        PutCape();
        PutHat();
        // A bag hangs outside of what is worn over the shoulders.
        var bag = new Vector3(0, 0, -0.05f);
        foreach ((string bone, KitMesh mesh) in Folk.Carried(_k)) _s.Add(mesh, _a.Bone[bone], _rig.Origin(_body) - Folk.Upright + (_k.Cape != Dress.Capes.None && _k.Satchel && bone == "hips" ? bag : default));
        for (int i = 0; i < 2; i++)
            if ((i == 0 ? _k.Left : _k.Right) != Thing.None) _s.Add(Folk.InHand(_k, _doing, i), _rig.Held(i), default);
    }

    private static bool Pale(uint tint) => Tint.R(tint) * 0.3f + Tint.G(tint) * 0.59f + Tint.B(tint) * 0.11f > 0.72f;

    /// <summary>Whether any of a row of a skirt is above the hem.</summary>
    private static bool Shows(PersonAssets.Part p, int piece, float hem)
    {
        int row = (piece - PersonPiece.Skirt) / 2;
        return (row > 0 ? p.Rows[row - 1] : p.Rows[row] + 0.07f) > hem + 0.008f;
    }

    /// <param name="from">For what is worn under something else: of the body only what is higher than this is wanted.</param>
    /// <param name="to">And of the skirt what is lower than this.</param>
    private void Coat(string name, float hem, uint right, uint left, uint sleeve, PersonStuff stuff, float band, float sleeveTo, uint trim, PersonStuff? sleeveStuff = null, float from = 0, float to = 9)
    {
        if (!_a.Parts.TryGetValue(name, out PersonAssets.Part? p)) return;
        byte folds = Picture("small:" + name), r = _s.Tint(right), l = _s.Tint(left), arm = _s.Tint(sleeve), edge = _s.Tint(trim), worn = (byte)(_k.Ragged ? 1 : 0);
        PersonStuff edged = _k.Role == Role.Merchant ? PersonStuff.Fur : Pale(trim) ? PersonStuff.Linen : stuff;
        PersonStitcher.Of Edge() => new(edged, folds, edge, worn);
        Over(p, (int piece, ref Vector3 at) =>
        {
            if (piece >= PersonPiece.Skirt)
            {
                if (!Shows(p, piece, hem) || Shows(p, piece, to)) return null;
                // Cut where it ends and not where a row does.
                at.Y = MathF.Max(at.Y, hem);
                bool last = band > 0 && (piece + 2 - PersonPiece.Skirt) / 2 is var next && (next >= p.Rows.Length || !Shows(p, piece + 2, hem + 0.02f));
                return last ? Edge() : new(stuff, folds, (piece & 1) == 1 ? l : r, worn);
            }
            if (piece < PersonPiece.Sleeve && at.Y < from) return null;
            // What is turned in is a point in the picture of folds.
            if (piece == PersonPiece.Turned)
            {
                bool cuff = MathF.Abs(at.X) > 0.3f;
                if (cuff && sleeveTo < 0.97f || !cuff && from > 0) return null;
                return band > 0 ? new(edged, 255, edge, worn) : new(cuff ? sleeveStuff ?? stuff : stuff, 255, cuff ? arm : at.X > 0 ? l : r, worn);
            }
            if (piece >= PersonPiece.Sleeve && sleeveTo <= 0) return new(stuff, folds, at.X > 0 ? l : r, worn);
            if (piece >= PersonPiece.Sleeve)
            {
                int eighth = piece - PersonPiece.Sleeve;
                if (sleeveTo < 0.97f)
                {
                    if (eighth / 8f > sleeveTo + 0.12f) return null;
                    // Rolled up: what there would be further down lies in a ring about the arm.
                    (float way, Vector3 on, Vector3 along) = _rig.DownArm(_body, at);
                    if (way > sleeveTo)
                    {
                        Vector3 back = Vector3.Normalize(along) * ((way - sleeveTo) * 2 * along.Length()), off = Vector3.Normalize(at - on);
                        float ring = MathF.Min(1, (way - sleeveTo) / 0.10f);
                        at += off * (0.009f * MathF.Sin(MathF.PI * ring)) - back * (ring < 0.5f ? 1 - ring * 0.35f : 0.65f + ring * 0.35f);
                    }
                }
                return band > 0 && _k.Wide && eighth == 7 ? Edge() : new(sleeveStuff ?? stuff, folds, arm, worn);
            }
            return new(stuff, folds, piece == PersonPiece.Left ? l : r, worn);
        });
    }

    private void PutCape()
    {
        if (_k.Cape == Dress.Capes.None) return;
        // A hood comes with a collar of its own.
        if (_k.Cape == Dress.Capes.Shoulders && _k.Hat is Dress.Hats.Hood or Dress.Hats.DarkHood) return;
        string name = (_k.Cape == Dress.Capes.Shoulders ? "mantle" : "cloak") + _sex;
        if (!_a.Parts.TryGetValue(name, out PersonAssets.Part? p)) return;
        // Merchants wear theirs as a collar of fur.
        float hem = _k.Cape == Dress.Capes.Short ? 0.62f : _k.Role == Role.Merchant ? 1.29f : 0;
        PersonStuff of = _k.Role is Role.Merchant || _k.Role == Role.Shepherd ? PersonStuff.Fur : _k.Role == Role.Noble ? PersonStuff.Silk : PersonStuff.Wool,
            trim = _k.Role is Role.Merchant or Role.Noble or Role.Shepherd ? PersonStuff.Fur : of;
        byte folds = Picture("small:" + name), a = _s.Tint(_k.CapeTint), b = _s.Tint(_k.CapeTrim);
        int rows = p.Rows.Length;
        Over(p, (int piece, ref Vector3 at) =>
        {
            if (piece < PersonPiece.Skirt) return new(of, piece == PersonPiece.Turned ? (byte)255 : folds, a);
            if (!Shows(p, piece, hem)) return null;
            at.Y = MathF.Max(at.Y, hem);
            int next = (piece + 2 - PersonPiece.Skirt) / 2;
            return next >= rows || !Shows(p, piece + 2, hem) ? new(trim, folds, b) : new(of, folds, a);
        }, 0, 0.12f);
    }

    private void PutHat()
    {
        uint tint = _k.HatTint, trim = _k.HatTrim, steel = Tint.Mix(tint, 0xFFFFFFFF, 0.5f);
        // A hat whose rows are not all of one colour.
        void Banded(string name, PersonStuff stuff, int from, int to, PersonStuff other, uint colour)
        {
            byte a = _s.Tint(tint), b = _s.Tint(colour);
            Over(_a.Parts[name], (int piece, ref Vector3 _) => piece >= from && piece <= to ? new(other, 255, b) : new(stuff, 255, a));
        }
        switch (_k.Hat)
        {
            case Dress.Hats.Coif: Put("coif", PersonStuff.Linen, tint); break;
            case Dress.Hats.Straw: Put("straw", PersonStuff.Straw, Straw); break;
            case Dress.Hats.Felt: Banded("felt", PersonStuff.Wool, 3, 3, PersonStuff.Leather, Tint.Scale(tint, 0.55f)); break;
            case Dress.Hats.Kettle: Put("kettle", PersonStuff.Steel, steel); break;
            case Dress.Hats.Nasal:
                Put("nasal", PersonStuff.Steel, steel);
                Put("nose", PersonStuff.Steel, steel);
                break;
            case Dress.Hats.SkullCap: Put("skullcap", _k.Armed ? PersonStuff.Steel : PersonStuff.Leather, tint); break;
            case Dress.Hats.Bascinet:
                Put("bascinet", PersonStuff.Steel, steel);
                if (_k.Role == Role.Sergeant) Put("feather", PersonStuff.Fringe, trim, 1);
                break;
            case Dress.Hats.GreatHelm:
                Put("greathelm", PersonStuff.Steel, steel);
                Put("slit", PersonStuff.Leather, Black);
                Put("cross", PersonStuff.Brass, Tint.Rgb(1, 0.80f, 0.42f));
                break;
            case Dress.Hats.Cap: Banded("cap", PersonStuff.Wool, 4, 7, PersonStuff.Wool, Tint.Scale(tint, 0.7f)); break;
            case Dress.Hats.Chaperon: Banded("chaperon", PersonStuff.Wool, 0, 2, PersonStuff.Wool, Tint.Scale(tint, 0.75f)); break;
            case Dress.Hats.Knitted: Put("knitted", PersonStuff.Wool, tint); break;
            case Dress.Hats.Hood or Dress.Hats.DarkHood: Put("hood", PersonStuff.Wool, tint); break;
            case Dress.Hats.Kerchief: Put("kerchief", PersonStuff.Linen, tint); break;
            case Dress.Hats.Wimple:
                // Nuns wear a black veil over the white.
                bool nun = !Pale(tint);
                Put("wimple", PersonStuff.Linen, nun ? Tint.Rgb(0.92f, 0.90f, 0.86f) : tint);
                if (nun) Put("veil", PersonStuff.Wool, tint, 0, 0.004f);
                break;
            case Dress.Hats.Veil:
                Put("veil", PersonStuff.Linen, tint);
                Put("circlet", PersonStuff.Brass, trim, 0, 0.010f);
                break;
            case Dress.Hats.Circlet: Put("circlet", PersonStuff.Brass, trim, 0, 0.010f); break;
            case Dress.Hats.Hennin: Put("hennin", PersonStuff.Silk, tint); break;
            case Dress.Hats.Feathered:
                Put("feathered", PersonStuff.Wool, tint);
                Put("feather", PersonStuff.Fringe, trim, 1);
                break;
            case Dress.Hats.Baker: Put("baker", PersonStuff.Linen, tint); break;
            case Dress.Hats.Biretta: Put("biretta", PersonStuff.Wool, tint); break;
            case Dress.Hats.Scholar: Put("scholar", PersonStuff.Wool, tint); break;
        }
    }

    // ---------------------------------------------------------------- head

    private bool Child => _age < 13 || _k.Role == Role.Child;

    private string SkinName()
    {
        // Children have the smoothest skin there is.
        if (Child) return Chance(2) < 0.5 ? "woman.young" : "woman.young2";
        string sex = _k.Woman ? "woman" : "man";
        double age = _age + 8 * (Chance(3) - 0.5);
        return sex + (_k.Role == Role.Elder || age > 58 ? ".old" : age > 33 ? ".middle" : Chance(2) < 0.5 ? ".young" : ".young2");
    }

    /// <summary>Half of what the picture has to be multiplied by, so that it can also be made lighter.</summary>
    private uint SkinTint(out byte layer)
    {
        string name = SkinName();
        layer = Picture("skins:" + name);
        Vector3 is_ = _a.SkinColours.GetValueOrDefault(name, new Vector3(0.8f, 0.6f, 0.5f)), should = new(Tint.R(_k.Skin), Tint.G(_k.Skin), Tint.B(_k.Skin));
        Vector3 by = Vector3.Lerp(Vector3.One, should / is_, 0.75f) * (1 + 0.05f * Bent(4)) * 0.5f;
        return Tint.Rgb(by.X, by.Y, by.Z);
    }

    private void PutHead(bool covered, bool brimmed, bool helm)
    {
        uint hair = _k.Hair;
        if (_k.Role != Role.Elder && _age > 40) hair = Tint.Mix(hair, Tint.Grey(0.62f), Math.Clamp((_age - 40) / 32f + 0.3f * Bent(5), 0, 0.9f));
        byte hairTint = _s.Tint(hair);
        _s.Face = Face(covered);

        // ---- which hair ----
        bool man = !_k.Woman && !Child;
        string? cut = null;
        float roots = 0.9f;
        if (_k.Hat == Dress.Hats.Tonsure) (cut, roots) = ("ring", 0.35f);
        else if (_k.Cut == Dress.Hairs.Bald) (cut, roots) = ("ring", 0.12f);
        else if (_k.Woman) cut = _k.Cut == Dress.Hairs.Braids || brimmed ? "hair.braid01" : _k.Hat == Dress.Hats.Circlet || Child || Chance(6) < 0.5 ? "hair.maid" : "hair.ponytail01";
        else if (_k.Cut == Dress.Hairs.Long) cut = Chance(6) < 0.45 ? "hair.page" : Chance(6) < 0.85 ? "hair.loose" : "hair.long01";
        else if (_k.Cut == Dress.Hairs.Wild) cut = Chance(6) < 0.5 ? "hair.loose" : "hair.short01";
        else cut = Child ? Chance(6) < 0.5 ? "hair.page" : "hair.crop" : Chance(6) switch { < 0.22 => "hair.short01", < 0.44 => "hair.short02", < 0.56 => "hair.short04", < 0.82 => "hair.crop", _ => "hair.page" };

        float stubble = !man || _age < 17 ? 0 : _k.Beard != Dress.Beards.None ? 0.75f : _k.Role is Role.Noble or Role.Priest or Role.Monk ? 0.10f : 0.08f + 0.5f * (float)Chance(7);
        uint skin = SkinTint(out byte skinLayer);
        var of = new PersonStitcher.Of(PersonStuff.Skin, skinLayer, _s.Tint(skin), hairTint);
        // Of the breast no more than a neckline shows.
        float breast = _throat - (_sex == ".w" ? 0.17f : 0.12f);
        _s.Add(_a.Parts["head"], (int _, ref Vector3 at) => at.Y < breast || MathF.Abs(at.X) > 0.14f ? null : of, roots: new Vector2(covered && !_k.Woman ? 0.3f : roots, stubble));
        if (helm) return;

        _s.Add(_a.Parts["eyes"], new PersonStitcher.Of(PersonStuff.Eye, Picture("small:eye"), _s.Tint(EyeTints[(int)(Chance(8) * EyeTints.Length)])));
        _s.Add(_a.Parts["lashes"], new PersonStitcher.Of(PersonStuff.Fringe, Picture("small:lashes"), _s.Tint(Tint.Mix(hair, Black, 0.75f))));
        string brow = "eyebrow00" + (_k.Woman || Child ? Chance(9) < 0.6 ? 7 : 1 : Chance(9) < 0.5 ? 1 : 4);
        _s.Add(_a.Parts["brow." + brow], new PersonStitcher.Of(PersonStuff.Fringe, Picture("small:" + brow), _s.Tint(Tint.Mix(hair, Black, 0.35f))));

        // Hair that a hat sits on lies flat on the skull from the band upward.
        Func<float, float>? off = brimmed ? high => 1 - 0.96f * Math.Clamp((high - 1.595f) / 0.045f, 0, 1) : null;
        void Hair(string part, byte layer, Func<float, float>? lies = null)
        {
            if (_a.Parts.TryGetValue(part, out PersonAssets.Part? p)) _s.Add(p, (int _, ref Vector3 _) => new PersonStitcher.Of(PersonStuff.Hair, layer, hairTint), off: lies);
        }
        byte drawn = Picture("hair:drawn");
        if (cut != null && !covered) Hair(cut, _a.Pictures.GetValueOrDefault("hair:" + cut[Math.Min(5, cut.Length)..], drawn), off);
        if (!man) return;
        switch (_k.Beard)
        {
            case Dress.Beards.Short: Hair("beard.short", drawn); break;
            case Dress.Beards.Full:
                Hair("beard.full", drawn);
                Hair("moustache", drawn);
                break;
            case Dress.Beards.Long:
                Hair("beard.long", drawn);
                Hair("moustache", drawn);
                break;
            default:
                if (_age > 20 && Chance(10) < 0.12) Hair("moustache", drawn);
                break;
        }
    }

    /// <summary>What faces differ in, and how much: of the whole way the morph goes, for somebody at the edge of the ordinary.</summary>
    private static readonly (string Line, float Far)[] Features =
    [
        ("round", 0.5f), ("square", 0.45f), ("tapered", 0.4f), ("diamond", 0.3f), ("fat", 0.45f), ("wide", 0.4f), ("long", 0.4f), ("cheekbones", 0.7f), ("cheeks", 0.6f), ("hollow", 0.6f),
        ("chinwide", 0.7f), ("chinhigh", 0.55f), ("chinout", 0.6f), ("underbite", 0.35f), ("cleft", 0.4f), ("jaw", 0.6f), ("jowls", 0.3f), ("ears", 0.5f), ("earsout", 0.6f), ("lobes", 0.6f),
        ("browsup", 0.5f), ("browsslant", 0.6f), ("browsout", 0.6f), ("eyes", 0.5f), ("eyesapart", 0.4f), ("eyesinner", 0.5f), ("eyesouter", 0.7f), ("eyesopen", 0.5f), ("eyefold", 0.5f), ("deepset", 0.6f),
        ("forehead", 0.4f), ("bulging", 0.35f), ("temples", 0.5f), ("mouthwide", 0.6f), ("upperlip", 0.7f), ("lowerlip", 0.7f), ("mouthup", 0.35f), ("smile", 0.6f), ("dimples", 0.3f), ("cupid", 0.5f),
        ("noselong", 0.6f), ("nosewide", 0.6f), ("noseout", 0.6f), ("nosehump", 0.9f), ("nosecurve", 0.6f), ("nosetip", 0.7f), ("nosetipwide", 0.7f), ("nosebridge", 0.6f), ("nostrils", 0.6f),
        ("noseflare", 0.5f), ("greek", 0.5f), ("nosebase", 0.5f), ("nosevolume", 0.6f)
    ];

    private Vector3[] Face(bool covered)
    {
        var face = (Vector3[])_a.Faces[_body].Clone();
        float scale = _rig.ScaleOf(_body);
        void Move(string line, float by)
        {
            if (by == 0 || !_a.Morphs.TryGetValue(by < 0 ? line + "-" : line, out var m)) return;
            by = MathF.Abs(by);
            for (int i = 0; i < m.Of.Length; i++)
            {
                // Not where clothes begin, which were cut for the neck as it was.
                float free = Math.Clamp((_a.Faces[_body][m.Of[i]].Y * scale - _throat) / 0.05f, 0, 1);
                face[m.Of[i]] += m.By[i] * (by * free);
            }
        }
        float size = Child ? 0.45f : _k.Woman ? 0.8f : 1;
        for (int i = 0; i < Features.Length; i++) Move(Features[i].Line, Bent(20 + i) * Features[i].Far * size);
        // One thing about everybody is what one remembers of them.
        for (int i = 0; i < 2; i++)
        {
            (string line, float far) = Features[(int)(Chance(15 + i) * Features.Length)];
            Move(line, (Chance(17 + i) < 0.5 ? -1 : 1) * far * 0.8f * size);
        }
        if (!Child)
        {
            float old = Math.Clamp((_age - 34) / 30f, 0, 1) * (_k.Role == Role.Elder || _age > 64 ? 0.4f : 1);
            Move("age", 0.55f * old);
            Move("bags", 0.5f * old * (float)Chance(11));
            Move("laughlines", 0.5f * old * (float)Chance(12));
            Move("double", Math.Clamp(_k.Belly * 7, 0, 0.6f) + 0.25f * old * (float)Chance(13));
            Move("fat", Math.Clamp(_k.Belly * 5, 0, 0.45f));
        }
        if (_k.Role == Role.Beggar) Move("hollow", 0.6f);
        if (covered) Move("pressed", 1);
        return face;
    }
}
