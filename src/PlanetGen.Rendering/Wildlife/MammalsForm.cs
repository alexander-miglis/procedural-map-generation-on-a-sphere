using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// The measurements a mammal is built from. All lengths are shares of the height at the withers, standing square with the
/// feet at y = 0 and the nose towards +Z, so that a kind can be told from its cousins by a few numbers.
/// </summary>
internal static partial class Mammals
{
    /// <summary>An upright cut through the trunk.</summary>
    /// <param name="Ridge">Shape of the upper half: more than 1 is a ridge, less is flat.</param>
    private readonly record struct Slab(float Z, float Top, float Bottom, float Half, float Ridge = 1, float Keel = 1);

    /// <summary>A cut through the neck or the tail: its middle, and how far it reaches up, down and to the side.</summary>
    private readonly record struct Rod(float Z, float Y, float Up, float Down, float Half);

    /// <summary>
    /// A cut through the head, in lengths of the head: how far from the poll to the nose, how far the brow is
    /// above the line between them and the jaw below it.
    /// </summary>
    private readonly record struct Cut(float A, float Top, float Bottom, float Half, float Crown = 1, float Jaw = 1);

    /// <summary>A cut through a leg: where on its bones, and how far it reaches to the front, to the back and to the side.</summary>
    private readonly record struct Shank(float At, float Fore, float Aft, float Half);

    /// <summary>
    /// A leg from the side, (z, y): shoulder or hip, elbow or stifle, knee or hock, fetlock or knuckles, tip of the toes.
    /// </summary>
    private sealed record Leg(Vector2 Root, Vector2 Upper, Vector2 Middle, Vector2 Lower, Vector2 Tip, float Inner, float Outer,
                              Shank[] Cuts)
    {
        /// <summary>Thicker or thinner than the table of cuts: the muscles, and from the knee down.</summary>
        public float Muscle = 1, Bone = 1;
    }

    private enum Foot : byte { Cloven, Hoof, Paw, Pad, Pillar, Hand }

    private sealed record Form
    {
        /// <summary>Height at the withers of a grown male, in metres, and after building that of this one.</summary>
        public required float Size;
        public required Slab[] Trunk;
        public required Rod[] Neck;
        public required Cut[] Head;
        public Rod[] Tail = [];
        public required Leg Fore, Hind;

        /// <summary>Length of the head, how far below level it points, and what the lips lie below its axis.</summary>
        public required float HeadLong, HeadDown;
        public float Chin = 0.02f;
        public Bump[] Face = [], Body = [];

        public Foot Foot = Foot.Cloven;
        /// <summary>Length, width and height of a hoof, or of a toe.</summary>
        public Vector3 Toe = new(0.060f, 0.052f, 0.045f);
        public bool Dewclaws;
        /// <summary>Length of the claws that show, and the nails of a pillar foot.</summary>
        public float Claws;
        public int Nails = 4;
        /// <summary>Repeats of the skin for each metre, on the head for itself if it is given.</summary>
        public float Hair = 1, HeadHair;
        public float Shag, NeckShag;
        public KitMaterial Skin = KitMaterial.Fur, NeckSkin = KitMaterial.Fur, HeadSkin = KitMaterial.Fur, LegSkin = KitMaterial.Fur,
                           TailSkin = KitMaterial.Fur;
        /// <summary>Below this place on the bones a leg wears plain fur.</summary>
        public float PlainBelow = 9;
        public float Join = 0.065f, NeckJoin = 0.16f;
        public float TailEnd = 0.8f, NoseEnd = 0.45f;
        public float[] TrunkRings = [], TrunkSeams = [], HeadSeams = [], HeadRings = [], NeckSeams = [], NeckRings = [], TailRings = [];

        // ---- how it moves ----
        public Pace Pace = Pace.Gallop;
        /// <summary>Metres in a cycle, for every one of the kind.</summary>
        public float Walk = 1, Run = 2.5f, Swim;
        /// <summary>Heavy ones keep three feet down; airy ones hardly touch the ground.</summary>
        public bool Heavy, Airy, Hops, Paws, Browses, Tears;
        public float Flex = 0.05f, Follow = 0.75f, WalkLift = 0.07f, RunLift = 0.20f, ToeOff = 1;
        public float WalkBow, RunBow, RunHead, SwimBow = 0.1f, SwimHead = 0.2f, LieBow, FeedHead = 0.6f, FeedMost = 2.5f, Curious = 1;
        /// <summary>1: the neck bends evenly; less: most of the bend is at its root.</summary>
        public float Root = 0.5f;
        /// <summary>Fewer triangles, for one that is not much bigger than a cat.</summary>
        public bool Small;
        public float EarsBack = -0.7f, EarFlap, TailRun = 0.5f, TailWalk = 0.1f, TailSwing = 1, TailLie = 0.5f;
        /// <summary>Height of the water line on the standing animal.</summary>
        public float Float;
        public float LieDrop = 0.55f, LieOut = 0.05f, LieThick = 0.035f;
        public Motion[] Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie];

        public Coat Coat = new();
        /// <summary>Horns, eyes, ears, manes.</summary>
        public Action<Builder> Dress = _ => { };
    }

    /// <summary>
    /// The colours of a coat. What is left at 0 follows from the others: a pale belly and a dark back come by themselves.
    /// </summary>
    private sealed record Coat
    {
        public uint Side = Tint.Rgb(0.5f, 0.4f, 0.3f);
        public uint Back, Belly, Neck, Throat, Crown, Cheek, Muzzle, Nose, Chin, Upper, Lower, Inner, Rump, Tail, TailTip, Ear, EarIn, Foot, Iris, Lid;
        /// <summary>From here on up the leg (2 is the knee) it has the colour of the lower leg.</summary>
        public float Sock = 1.6f;
        /// <summary>How far round the end of the muzzle the bare nose goes, from the top.</summary>
        public float Pad = 2.0f;
        /// <summary>Whatever does not fit the scheme: given the place and the colour so far.</summary>
        public Func<Spot, uint, uint>? More;

        public Coat Filled()
        {
            uint Or(uint a, uint b) => a != 0 ? a : b;
            uint back = Or(Back, Tint.Scale(Side, 0.82f)), belly = Or(Belly, Tint.Mix(Side, Tint.Rgb(0.88f, 0.84f, 0.76f), 0.5f));
            uint neck = Or(Neck, Side), crown = Or(Crown, Tint.Mix(neck, back, 0.5f)), cheek = Or(Cheek, neck), upper = Or(Upper, Side);
            uint muzzle = Or(Muzzle, cheek), lower = Or(Lower, Tint.Scale(upper, 0.85f)), tail = Or(Tail, back);
            return this with
            {
                Back = back, Belly = belly, Neck = neck, Throat = Or(Throat, Tint.Mix(neck, belly, 0.5f)), Crown = crown, Cheek = cheek, Muzzle = muzzle,
                Nose = Or(Nose, Tint.Rgb(0.10f, 0.09f, 0.09f)), Chin = Or(Chin, Tint.Mix(muzzle, belly, 0.5f)), Upper = upper, Lower = lower,
                Inner = Or(Inner, Tint.Mix(upper, belly, 0.6f)), Rump = Or(Rump, Side), Tail = tail, TailTip = Or(TailTip, tail),
                Ear = Or(Ear, crown), EarIn = Or(EarIn, Tint.Mix(cheek, Tint.Rgb(0.80f, 0.66f, 0.58f), 0.6f)),
                Foot = Or(Foot, Tint.Rgb(0.13f, 0.115f, 0.105f)), Iris = Or(Iris, Tint.Rgb(0.16f, 0.09f, 0.05f)), Lid = Or(Lid, Tint.Rgb(0.10f, 0.08f, 0.07f))
            };
        }

        /// <summary>The colour of a place on the hide.</summary>
        public uint At(Spot p)
        {
            uint c = p.Kind switch
            {
                Kind.Trunk => Tint.Mix(Tint.Mix(Down(Back, Side, Belly, p.Phi, 0.35f, 1.0f, 1.9f, 2.5f), Rump, Ease((0.10f - p.S) / 0.08f)), Throat, Ease((p.S - 0.90f) / 0.08f) * Ease((p.Phi - 0.5f + 1.3f * Ease((p.S - 0.95f) / 0.05f)) / 0.8f)),
                Kind.Neck => Down(Tint.Mix(Back, Neck, 0.6f), Neck, Throat, p.Phi, 0.2f, 0.8f, 1.9f, 2.6f),
                Kind.Head => p.S > 0.985f && p.Phi < Pad ? Nose : p.S > 1.02f ? Chin
                    : Tint.Mix(Down(Crown, Cheek, Chin, p.Phi, 0.5f, 1.2f, 2.1f, 2.7f), Muzzle, Ease((p.S - 0.62f) / 0.25f) * (p.Phi < 2.3f ? 1 : 0.4f)),
                Kind.Tail => Tint.Mix(Down(Tail, Tail, Belly, p.Phi, 0, 1, 2.2f, 2.8f), TailTip, Ease((p.S - 0.6f) / 0.3f)),
                Kind.Fore or Kind.Hind => Tint.Mix(Tint.Mix(Upper, Inner, Ease(-p.Out * 1.6f - 0.2f)), Lower, Ease((p.At - Sock) / 0.5f + 0.5f)),
                Kind.Ear => p.Phi > 1.75f ? EarIn : Ear,
                _ => Side
            };
            return More?.Invoke(p, c) ?? c;
        }

        private static uint Down(uint top, uint side, uint low, float phi, float a, float b, float c, float d) =>
            phi < (b + c) / 2 ? Tint.Mix(top, side, Ease((phi - a) / (b - a))) : Tint.Mix(side, low, Ease((phi - c) / (d - c)));
    }

    // ---- building it ----

    private sealed partial class Builder
    {
        public readonly Species Species;
        public readonly int Who, Lod;
        public readonly Form Form;
        public readonly Rig Rig = new();
        public readonly Part Trunk, Neck, Head;
        public readonly Part? Tail;
        /// <summary>Left hind, right hind, left fore, right fore.</summary>
        public readonly Part[] Legs = new Part[4];
        /// <summary>Everything that is laid as a grid of its own, with its rings and sides.</summary>
        private readonly List<(Part Part, float[] Rings, int Sides)> _laid = [];
        public readonly Coat Coat;
        /// <summary>Metres to one height at the withers.</summary>
        public float Size => Form.Size;
        /// <summary>Of the head: its length in metres, the way it points, and what is up for it.</summary>
        public readonly float Long;
        /// <summary>How big the skull is beside that of a grown one: eyes, ears and nostrils are given in the metres of the grown.</summary>
        public readonly float Little = 1;
        public readonly Vector3 Poll, Ahead, Up;

        private static float Across(Form f) => f.Head.Max(c => c.Half) * f.HeadLong * f.Size;

        public Builder(Species species, int who, int lod, Form f)
        {
            (Species, Who, Lod, Form) = (species, who, lod, f);
            Coat = f.Coat.Filled();
            float h = f.Size;
            if (who == 3) Little = Across(f) / Across(FormOf(species, 1));
            Paint paint = (in Spot s) => Coat.At(s);

            // ---- trunk ----
            float rump = f.Trunk[0].Z, hip = f.Hind.Root.X, withers = f.Fore.Root.X, breast = f.Trunk[^1].Z;
            Vector3 Spine(float z)
            {
                int i = 0;
                while (i + 2 < f.Trunk.Length && f.Trunk[i + 1].Z < z) i++;
                float t = Math.Clamp((z - f.Trunk[i].Z) / (f.Trunk[i + 1].Z - f.Trunk[i].Z), 0, 1);
                float top = float.Lerp(f.Trunk[i].Top, f.Trunk[i + 1].Top, t), low = float.Lerp(f.Trunk[i].Bottom, f.Trunk[i + 1].Bottom, t);
                return new Vector3(0, top - 0.3f * (top - low), z) * h;
            }
            Rig.Rest[(int)Row.Spine] = [Spine(rump), Spine(hip), Spine(float.Lerp(hip, withers, 0.36f)), Spine(float.Lerp(hip, withers, 0.68f)), Spine(withers), Spine(breast)];
            Trunk = new Part
            {
                Kind = Kind.Trunk, Bones = (int)Row.Spine, Axis = Vector3.UnitZ, Start = 0.35f, End = 0.35f, Skin = f.Skin, Hair = f.Hair, Shag = f.Shag,
                // Round the breast a pattern would be drawn together to a star.
                Then = f.Skin is > KitMaterial.Fur and < KitMaterial.FurGiraffe ? (f.Trunk.Length - 1.8f, KitMaterial.Fur) : null,
                Rings = f.TrunkRings, Seams = f.TrunkSeams, Bumps = f.Body, Paint = paint,
                Keys = [.. f.Trunk.Select(s =>
                {
                    float middle = s.Bottom + 0.5f * (s.Top - s.Bottom);
                    return new Key(new Vector3(0, middle, s.Z) * h, (s.Top - middle) * h, (middle - s.Bottom) * h, s.Half * h, Rig.OnSpine(s.Z * h), s.Ridge, s.Keel);
                })]
            };

            // ---- neck and head ----
            Rig.Rest[(int)Row.Neck] = [.. f.Neck.Select(r => new Vector3(0, r.Y, r.Z) * h)];
            Neck = new Part
            {
                Kind = Kind.Neck, Bones = (int)Row.Neck, Start = 0.3f, End = 0.2f, Caps = 1, Skin = f.NeckSkin, Hair = f.Hair, Shag = f.NeckShag, Paint = paint, Seams = f.NeckSeams, Rings = f.NeckRings,
                Keys = NeckKeys(f, h)
            };
            Long = f.HeadLong * h;
            Poll = Rig.Rest[(int)Row.Neck]![^1];
            Ahead = new Vector3(0, -MathF.Sin(f.HeadDown), MathF.Cos(f.HeadDown));
            Up = Vector3.Cross(Ahead, Vector3.UnitX);
            Rig.Rest[(int)Row.Head] = [Poll, Poll + Ahead * Long];
            Head = new Part
            {
                Kind = Kind.Head, Bones = (int)Row.Head, Axis = Ahead, Start = 0.3f, End = f.NoseEnd, Skin = f.HeadSkin, Hair = f.HeadHair > 0 ? f.HeadHair : f.Hair * 1.3f, Bumps = f.Face, Paint = paint,
                Seams = f.HeadSeams, Rings = f.HeadRings,
                Keys = [.. f.Head.Select(c => new Key(Poll + (Ahead * c.A + Up * (c.Top + c.Bottom) / 2) * Long, (c.Top - c.Bottom) / 2 * Long,
                                                      (c.Top - c.Bottom) / 2 * Long, c.Half * Long, Math.Clamp(c.A, 0, 1), c.Crown, c.Jaw))]
            };

            // ---- tail ----
            if (f.Tail.Length > 1)
            {
                Rig.Rest[(int)Row.Tail] = [.. f.Tail.Select(r => new Vector3(0, r.Y, r.Z) * h)];
                Tail = new Part
                {
                    Kind = Kind.Tail, Bones = (int)Row.Tail, Start = 0.5f, End = f.TailEnd, Skin = f.TailSkin, Hair = f.Hair, Shag = f.NeckShag * 0.7f, Paint = paint, Caps = 1,
                    // It runs backward, and its back is still its upper side.
                    Aside = -Vector3.UnitX, Rings = f.TailRings,
                    Keys = TailKeys(f, h)
                };
            }

            // ---- legs ----
            for (int i = 0; i < 4; i++)
            {
                bool hind = i < 2;
                Leg g = hind ? f.Hind : f.Fore;
                float side = (i & 1) == 0 ? 1 : -1;
                Vector3[] j = [At(g.Root, g.Inner), At(g.Upper, (g.Inner + 2 * g.Outer) / 3), At(g.Middle, g.Outer), At(g.Lower, g.Outer), At(g.Tip, g.Outer)];
                Vector3 At(Vector2 p, float x) => new Vector3(side * x, p.Y, p.X) * h;
                Rig.Rest[(int)Row.HindLeft + i] = j;
                Legs[i] = new Part
                {
                    Kind = hind ? Kind.Hind : Kind.Fore, Bones = (int)Row.HindLeft + i, Start = 0.6f, Caps = f.Foot is Foot.Cloven or Foot.Hoof ? 1 : 2,
                    End = f.Foot switch { Foot.Cloven or Foot.Hoof => 0.1f, Foot.Pillar => 0.02f, _ => 0.55f },
                    Skin = f.LegSkin, Hair = f.Hair, Paint = paint,
                    Then = f.PlainBelow < 5 ? (0, KitMaterial.Fur) : null,
                    Keys = [.. g.Cuts.Select(c =>
                    {
                        int b = Math.Min((int)c.At, 3);
                        float k = h * float.Lerp(g.Muscle, g.Bone, Ease((c.At - 0.8f) / 0.9f));
                        return new Key(Vector3.Lerp(j[b], j[b + 1], c.At - b), c.Fore * k, c.Aft * k, c.Half * k, c.At);
                    })]
                };
                if (f.PlainBelow < 5) Legs[i].Then = (Place(Legs[i], f.PlainBelow), KitMaterial.Fur);
            }

            // ---- which runs into which ----
            foreach (Part p in Parts()) p.Ready();
            Join(Trunk, Neck, f.NeckJoin * h);
            Join(Neck, Head, f.NeckJoin * 0.3f * h);
            if (Tail is not null) Join(Trunk, Tail, f.Join * 0.5f * h);
            foreach (Part leg in Legs)
            {
                Join(Trunk, leg, f.Join * h);
                if (leg.Kind == Kind.Fore) Join(Neck, leg, f.Join * h);
            }
        }

        /// <summary>The neck goes on into the skull, and is no thicker there than the back of it.</summary>
        private static Key[] NeckKeys(Form f, float h)
        {
            Cut back = f.Head[0], skull = f.Head[1];
            Rod top = f.Neck[^1];
            float l = f.HeadLong, up = MathF.Min(top.Up, (back.Top + skull.Top) * 0.46f * l), down = MathF.Min(top.Down, -(back.Bottom + skull.Bottom) * 0.48f * l);
            float half = MathF.Min(top.Half, (back.Half + skull.Half) * 0.47f * l);
            Rod low = f.Neck[0], next = f.Neck[1];
            // And it grows out of the trunk from a narrow root, so that nothing of its end stands out at the withers.
            var keys = new List<Key> { new(new Vector3(0, low.Y - 0.5f * (next.Y - low.Y), low.Z - 0.5f * (next.Z - low.Z)) * h, low.Up * 0.62f * h, low.Down * 0.62f * h, low.Half * 0.6f * h, 0) };
            for (int i = 0; i + 1 < f.Neck.Length; i++) keys.Add(new Key(new Vector3(0, f.Neck[i].Y, f.Neck[i].Z) * h, f.Neck[i].Up * h, f.Neck[i].Down * h, f.Neck[i].Half * h, i));
            var poll = new Vector3(0, top.Y, top.Z);
            keys.Add(new Key(poll * h, up * h, down * h, half * h, f.Neck.Length - 1));
            Vector3 into = Vector3.Normalize(Vector3.Normalize(poll - new Vector3(0, f.Neck[^2].Y, f.Neck[^2].Z)) * 0.6f + new Vector3(0, -MathF.Sin(f.HeadDown), MathF.Cos(f.HeadDown)));
            keys.Add(new Key((poll + into * 0.20f * l) * h, up * 0.5f * h, down * 0.55f * h, half * 0.6f * h, f.Neck.Length - 1));
            return [.. keys];
        }

        /// <summary>The tail begins thin, inside the rump.</summary>
        private static Key[] TailKeys(Form f, float h)
        {
            Rod a = f.Tail[0], b = f.Tail[1];
            var root = new Vector3(0, a.Y - 0.35f * (b.Y - a.Y) - a.Up * 0.6f, a.Z - 0.55f * (b.Z - a.Z) + a.Up);
            return [new Key(root * h, a.Up * 0.5f * h, a.Down * 0.5f * h, a.Half * 0.5f * h, 0), .. f.Tail.Select((r, i) => new Key(new Vector3(0, r.Y, r.Z) * h, r.Up * h, r.Down * h, r.Half * h, i))];
        }

        private IEnumerable<Part> Parts()
        {
            yield return Trunk;
            yield return Neck;
            yield return Head;
            if (Tail is not null) yield return Tail;
            foreach (Part leg in Legs) yield return leg;
        }

        public static void Join(Part a, Part b, float reach)
        {
            a.Joins.Add((b, reach));
            b.Joins.Add((a, reach));
        }

        /// <summary>The place along a tube that sits at a place on the bones.</summary>
        public static float Place(Part a, float at)
        {
            for (int i = 0; i + 1 < a.Keys.Length; i++)
                if (at <= a.Keys[i + 1].At) return i + Math.Clamp((at - a.Keys[i].At) / MathF.Max(1e-4f, a.Keys[i + 1].At - a.Keys[i].At), 0, 1);
            return a.Last;
        }

        /// <summary>Adds a tube that is drawn at the end, once everything it may run into is there.</summary>
        public void Add(Part a, float[] rings, int sides)
        {
            a.Ready();
            _laid.Add((a, rings, sides));
        }

        private static float[] Even(Part a, int pieces)
        {
            var s = new float[pieces + 1];
            for (int i = 0; i <= pieces; i++) s[i] = a.Last * i / pieces;
            return s;
        }

        /// <summary>Few rings leave out the narrow ends that are inside the neighbours.</summary>
        private static float[] Middle(Part a, float from, int pieces) => [.. Enumerable.Range(0, pieces + 1).Select(i => float.Lerp(from, a.Last - 1, i / (float)pieces))];

        public Model Build()
        {
            bool small = Form.Small;
            int Pieces(Part a, int middle, float finer = 1.5f) => Lod > 0 ? middle : small ? (int)a.Last : (int)(a.Last * finer);
            var body = new List<(Part Part, float[] Rings, int Sides)>
            {
                (Trunk, Lod == 2 ? [0.06f * Trunk.Last, 0.48f * Trunk.Last, 0.84f * Trunk.Last] : Even(Trunk, Pieces(Trunk, 6)), Lod == 0 ? small ? 11 : 16 : Lod == 1 ? 8 : 5),
                (Neck, Lod == 0 ? Even(Neck, Pieces(Neck, 0)) : Lod == 1 ? [0.5f, .. Middle(Neck, 1.35f, 2)] : Middle(Neck, 0.6f, 2), Lod == 0 ? small ? 9 : 12 : Lod == 1 ? 6 : 4),
                (Head, Lod == 2 ? [0.2f * Head.Last, 0.8f * Head.Last] : Even(Head, Pieces(Head, 5, 1.25f)), Lod == 0 ? small ? 11 : 14 : Lod == 1 ? 7 : 4)
            };
            if (Tail is not null) body.Add((Tail, Lod == 2 ? Form.Tail.Max(r => r.Half) > 1.4f * Form.Tail[0].Half ? [1, 0.7f * Tail.Last] : [1.4f] : Even(Tail, Lod == 0 ? (int)Tail.Last * (small ? 1 : 2) : 3), Lod == 0 ? 7 : Lod == 1 ? 4 : 3));
            foreach (Part leg in Legs)
            {
                float end = leg.Keys[^1].At;
                float[] at = Lod switch { 0 => [.. leg.Keys.Select(k => k.At)], 1 => [0.3f, 1, 2, 3, end], _ => [leg.Kind == Kind.Hind ? 0.7f : 0.5f, 2, Form.Paws ? 3.1f : end] };
                // The fold of a hare's hind leg is too deep for one ring.
                if (Lod == 2 && Form.Hops && leg.Kind == Kind.Hind) at = [0.5f, 1, 2, 3.1f];
                body.Add((leg, [.. at.Select(x => Place(leg, x))], Lod == 0 ? small ? 6 : 7 : Lod == 1 ? 5 : 3));
            }
            if (Lod == 0)
                foreach ((Part part, float[] rings, int sides) in body) _grids[part] = Grid(part, rings, sides);
            Form.Dress(this);
            foreach ((Part part, float[] rings, int sides) in body) Lay(part, rings, sides);
            Feet();
            foreach ((Part part, float[] rings, int sides) in _laid) Lay(part, rings, sides);
            (Corner[] corners, uint[] triangles) = Packed();
            return new Model(corners, triangles, Rig, Form);
        }
    }
}
