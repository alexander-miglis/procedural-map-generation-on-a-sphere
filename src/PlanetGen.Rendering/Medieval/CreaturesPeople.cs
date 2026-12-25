// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// People, 1.7 m tall give or take. Only what reads from a few metres off is modelled: the stance, the
/// cut of the clothes and what is on the head and in the hand, which is how one tells a monk from a
/// spearman long before a face can be made out.
/// </summary>
internal static class People
{
    internal enum Hat { None, Straw, Hood, Wimple, Kettle, Cap, Knitted, Broad, Tonsure }
    internal enum Held { Nothing, Staff, Spear, Crook, Goad, Basket, Bundle }

    /// <summary>What somebody is wearing and carrying.</summary>
    internal sealed record Look
    {
        public float Height = 1.7f;
        /// <summary>Height of the garment's lower edge above the soles of a 1.7 m figure.</summary>
        public float Hem = 0.56f;
        public float Belly;
        public float Stride = 1.35f;
        public bool Woman, Beard, Shield, Mantle, Barefoot, Furred;
        public uint Skin, Hair, Cloth, Cloth2, Sleeve, Hose, Shoe, HatTint, Belt, Trim, MantleTint;
        public bool TwoTone;
        public KitMaterial SleeveMaterial = KitMaterial.Cloth;
        public Hat Hat;
        public Held Held;
    }

    private const float OnGround = 5 / 8f;
    private const float Thigh = 0.43f, Shin = 0.42f, UpperArm = 0.28f, Forearm = 0.25f;

    private static readonly uint[] Skins =
    {
        Tint.Rgb(0.87f, 0.66f, 0.52f), Tint.Rgb(0.80f, 0.58f, 0.43f), Tint.Rgb(0.70f, 0.49f, 0.35f),
        Tint.Rgb(0.52f, 0.35f, 0.24f), Tint.Rgb(0.90f, 0.71f, 0.58f)
    };
    private static readonly uint[] Hairs =
    {
        Tint.Rgb(0.23f, 0.15f, 0.10f), Tint.Rgb(0.38f, 0.25f, 0.14f), Tint.Rgb(0.60f, 0.45f, 0.24f),
        Tint.Rgb(0.45f, 0.20f, 0.09f), Tint.Rgb(0.52f, 0.50f, 0.47f), Tint.Rgb(0.11f, 0.09f, 0.09f)
    };
    /// <summary>What working people wore: undyed wool, and the cheap dyes that faded quickly.</summary>
    private static readonly uint[] Homespun =
    {
        Tint.Rgb(0.55f, 0.44f, 0.31f), Tint.Rgb(0.62f, 0.54f, 0.42f), Tint.Rgb(0.46f, 0.42f, 0.38f),
        Tint.Rgb(0.55f, 0.29f, 0.19f), Tint.Rgb(0.35f, 0.42f, 0.50f), Tint.Rgb(0.42f, 0.45f, 0.27f),
        Tint.Rgb(0.65f, 0.52f, 0.26f), Tint.Rgb(0.38f, 0.27f, 0.20f)
    };
    private static readonly uint[] Fine =
    {
        Tint.Rgb(0.52f, 0.10f, 0.12f), Tint.Rgb(0.14f, 0.22f, 0.42f), Tint.Rgb(0.15f, 0.31f, 0.21f),
        Tint.Rgb(0.38f, 0.14f, 0.32f), Tint.Rgb(0.20f, 0.17f, 0.17f)
    };
    private static readonly uint Linen = Tint.Rgb(0.88f, 0.84f, 0.74f);
    private static readonly uint Leather = Tint.Rgb(0.30f, 0.20f, 0.13f);

    /// <summary>
    /// Metres per cycle of two steps. A long gown shortens the step, and it must not depend on the
    /// seed, or the traffic could not know it.
    /// </summary>
    public static float Stride(PersonType type) => type switch
    {
        PersonType.PeasantWoman => 1.2f,
        PersonType.Monk => 1.15f,
        PersonType.Merchant => 1.25f,
        PersonType.Guard => 1.45f,
        _ => 1.35f
    };

    public static Look LookOf(PersonType type, int seed, RealmColours realm)
    {
        var rng = new MoverRng(seed, 0x9E0 + (int)type);
        uint cloth = rng.Pick<uint>(Homespun), second = rng.Pick<uint>(Homespun);
        var look = new Look
        {
            Height = rng.Range(1.63f, 1.78f),
            Stride = Stride(type),
            Skin = rng.Pick<uint>(Skins),
            Hair = rng.Pick<uint>(Hairs),
            Beard = rng.Chance(0.5f),
            Cloth = cloth,
            Cloth2 = cloth,
            Sleeve = cloth,
            Trim = Tint.Scale(cloth, 0.8f),
            Hose = Tint.Scale(second, 0.7f),
            Shoe = Leather,
            Belt = Leather,
            HatTint = second,
            MantleTint = second
        };
        bool toss = rng.Chance(0.5f);
        float draw = rng.Next();
        switch (type)
        {
            case PersonType.PeasantMan:
                return look with
                {
                    Hat = draw < 0.4f ? Hat.Straw : draw < 0.75f ? Hat.Hood : Hat.None,
                    Held = draw < 0.25f ? Held.Bundle : Held.Nothing,
                    Sleeve = toss ? Linen : cloth
                };
            case PersonType.PeasantWoman:
                return look with
                {
                    Woman = true, Beard = false, Height = look.Height * 0.95f,
                    Hem = 0.09f, Hat = Hat.Wimple, HatTint = Linen,
                    Cloth2 = toss ? Tint.Scale(Linen, 0.95f) : cloth, Held = draw < 0.45f ? Held.Basket : Held.Nothing
                };
            case PersonType.Merchant:
                uint fine = rng.Pick<uint>(Fine);
                return look with
                {
                    Hem = 0.30f, Belly = rng.Range(0.02f, 0.07f), Cloth = fine, Cloth2 = fine, Sleeve = fine,
                    Furred = true, Trim = Tint.Rgb(0.78f, 0.72f, 0.62f),
                    Hat = Hat.Cap, HatTint = rng.Pick<uint>(Fine), Beard = toss,
                    Mantle = draw < 0.5f, MantleTint = Tint.Rgb(0.42f, 0.32f, 0.24f)
                };
            case PersonType.Monk:
                uint habit = toss ? Tint.Rgb(0.33f, 0.24f, 0.17f) : draw < 0.5f
                    ? Tint.Rgb(0.19f, 0.18f, 0.19f) : Tint.Rgb(0.82f, 0.78f, 0.70f);
                return look with
                {
                    Hem = 0.08f, Cloth = habit, Cloth2 = habit, Sleeve = habit,
                    Trim = habit, Hat = Hat.Tonsure, Beard = false,
                    Belt = Tint.Rgb(0.80f, 0.72f, 0.55f), Mantle = true, MantleTint = Tint.Scale(habit, 0.88f),
                    Held = draw < 0.6f ? Held.Staff : Held.Nothing
                };
            case PersonType.Guard:
                return look with
                {
                    Hem = 0.50f, Cloth = realm.Field, Cloth2 = realm.Charge,
                    TwoTone = true, Trim = Tint.Scale(realm.Strong, 0.8f),
                    Sleeve = Tint.Grey(0.85f), SleeveMaterial = KitMaterial.Iron, Hose = Tint.Grey(0.35f),
                    Hat = Hat.Kettle, HatTint = Tint.White, Held = Held.Spear, Shield = true
                };
            case PersonType.Sailor:
                return look with
                {
                    Hem = 0.66f, Hat = draw < 0.6f ? Hat.Knitted : Hat.None,
                    HatTint = toss ? Tint.Rgb(0.58f, 0.16f, 0.12f) : Tint.Rgb(0.20f, 0.29f, 0.42f),
                    Hose = Tint.Scale(Linen, 0.8f), Barefoot = true, Shoe = look.Skin
                };
            case PersonType.Pilgrim:
                return look with
                {
                    Hem = 0.28f, Hat = Hat.Broad, HatTint = Tint.Rgb(0.30f, 0.24f, 0.19f),
                    Mantle = true, Held = Held.Staff,
                    Cloth = Tint.Scale(cloth, 0.85f), Cloth2 = Tint.Scale(cloth, 0.85f)
                };
            case PersonType.Shepherd:
                return look with
                {
                    Hem = 0.45f, Cloth = Tint.Scale(Linen, 0.85f), Cloth2 = Tint.Scale(Linen, 0.85f),
                    Sleeve = Tint.Scale(Linen, 0.85f),
                    Trim = Tint.Scale(Linen, 0.7f), Hat = toss ? Hat.Hood : Hat.Straw, Held = Held.Crook
                };
            default:
                return look with { Hat = toss ? Hat.Hood : Hat.Straw, Held = Held.Goad };
        }
    }

    private struct Leg
    {
        public Vector3 Hip, Knee, Ankle;
        public float FootPitch;
    }

    /// <param name="hands">Where the hands have to be, for somebody holding an oar or a tiller.</param>
    public static void Draw(MoverMesh m, Look k, Posture posture, float phase,
                            int lod, (Vector3 Left, Vector3 Right)? hands = null)
    {
        float scale = k.Height / 1.7f;
        // The figure is scaled to its height, the ground it walks on is not.
        float stride = k.Stride;
        bool moving = posture is Posture.Walk or Posture.Push;
        bool seated = posture is Posture.Sit or Posture.Drive or Posture.Ride or Posture.Row;
        float wave = MathF.Cos(MathF.Tau * phase);

        m.Push(Matrix4x4.CreateScale(scale));
        if (lod >= 2)
        {
            Far(m, k, posture, moving ? stride / scale : 0, phase);
            m.Pop();
            return;
        }

        // ---- the skeleton ----
        var hip = new Vector3(0, seated ? 0.10f : 0.895f, 0);
        if (moving) hip.Y -= 0.010f + 0.014f * MathF.Cos(2 * MathF.Tau * phase);
        float lean = posture switch
        {
            Posture.Walk => 0.05f,
            Posture.Push => 0.24f,
            Posture.Drive => 0.10f,
            Posture.Row => -0.10f + 0.42f * wave,
            Posture.Ride => 0.02f,
            _ => 0
        };
        float twist = posture == Posture.Walk ? 0.13f * wave : 0;
        Matrix4x4 torso =
            Matrix4x4.CreateRotationY(twist) * Matrix4x4.CreateRotationX(lean) * Matrix4x4.CreateTranslation(hip);
        Vector3 InTorso(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), torso);

        Leg left = PlaceLeg(1), right = PlaceLeg(-1);

        Leg PlaceLeg(float s)
        {
            if (seated)
            {
                Vector3 h = hip + new Vector3(s * 0.085f, -0.01f, 0);
                (Vector3 knee, Vector3 ankle, float pitch) = posture switch
                {
                    Posture.Ride => (new Vector3(s * 0.335f, -0.20f, 0.30f),
                                     new Vector3(s * 0.345f, -0.62f, 0.16f), 0.12f),
                    Posture.Row => (new Vector3(s * 0.13f, 0.16f, 0.40f), new Vector3(s * 0.12f, -0.12f, 0.72f), 0.55f),
                    _ => (new Vector3(s * 0.11f, 0.10f, 0.42f), new Vector3(s * 0.11f, -0.33f, 0.46f), 0f)
                };
                return new Leg { Hip = h, Knee = knee, Ankle = ankle, FootPitch = pitch };
            }

            float ahead, swing = 0, stance = 0.4f;
            if (moving) (ahead, swing, stance) = Limbs.Step(phase + (s > 0 ? 0 : 0.5f), stride / scale, OnGround);
            else ahead = s * 0.06f;

            // The heel lands first, the sole lies flat, and the last push comes off the toe.
            float tilt = 0;
            if (swing > 0)
            {
                float e = swing * swing * (3 - 2 * swing);
                tilt = -0.62f + 0.92f * e - 0.35f * MathF.Sin(MathF.PI * swing);
            }
            else if (moving)
                tilt = stance < 0.2f ? 0.30f * (1 - stance / 0.2f) : stance > 0.55f
                    ? -0.62f * MathF.Pow((stance - 0.55f) / 0.45f, 1.5f) : 0;

            var print = new Vector3(s * 0.085f, 0.07f * MathF.Sin(MathF.PI * swing), ahead);
            var pivot = new Vector3(0, 0, tilt > 0 ? -0.085f : 0.172f);
            Vector3 ankleAt = print + pivot + Limbs.Pitch(new Vector3(0, 0.085f, -0.02f) - pivot, tilt);
            Vector3 hipAt = hip
                + (moving ? new Vector3(s * 0.085f, 0, 0.10f * ahead) : new Vector3(s * 0.085f, 0.030f, 0));
            return new Leg
            {
                Hip = hipAt,
                Ankle = ankleAt,
                Knee = Limbs.Joint(hipAt, ankleAt, Thigh, Shin, Vector3.UnitZ),
                FootPitch = tilt
            };
        }

        // ---- legs and feet ----
        bool gown = k.Hem < 0.2f;
        int limbSides = lod == 0 ? 5 : 3;
        foreach (Leg leg in (ReadOnlySpan<Leg>)[left, right])
        {
            m.With(KitMaterial.Cloth);
            if (!gown) Hose(leg);
            Foot(m, k, leg, lod);
        }

        void Hose(Leg leg)
        {
            Vector3 calf = Vector3.Lerp(leg.Knee, leg.Ankle, 0.35f) - Limbs.Pitch(new Vector3(0, 0, 0.012f),
                                                                                  leg.FootPitch * 0.3f);
            Vector2 thighSize = new(0.082f, 0.092f), kneeSize = new(0.052f, 0.058f),
            calfSize = new(0.050f, 0.060f), ankleSize = new(0.036f, 0.042f);
            if (seated)
            {
                if (lod == 0)
                    Limbs.Skin(m, [leg.Hip, leg.Knee, calf, leg.Ankle], [thighSize, kneeSize, calfSize, ankleSize],
                               [k.Cloth, k.Cloth, k.Hose, k.Hose], limbSides, spin: MathF.PI / 2);
                else
                    Limbs.Skin(m, [leg.Hip, leg.Knee, leg.Ankle], [thighSize * 1.1f, kneeSize * 1.2f, ankleSize * 1.3f],
                               [k.Cloth, k.Cloth, k.Hose], limbSides, spin: MathF.PI / 2);
                return;
            }
            // What the garment covers is left out: cloth is drawn tighter than a thigh is thick, and the leg would come
            // through.
            float under = hip.Y + k.Hem - 0.895f + (lod == 0 ? 0.07f : 0.03f);
            if (k.Hem > 0.47f)
            {
                // Closed at the top, because a lifted knee looks out from under the hem.
                float t = Math.Clamp((under - leg.Knee.Y) / (leg.Hip.Y - leg.Knee.Y), 0.12f, 1);
                Vector3 start = Vector3.Lerp(leg.Knee, leg.Hip, t);
                Vector2 startSize = Vector2.Lerp(kneeSize, thighSize, t);
                if (lod == 0)
                    Limbs.Skin(m, [start, leg.Knee, calf, leg.Ankle], [startSize, kneeSize, calfSize, ankleSize],
                               [k.Hose, k.Hose, k.Hose, k.Hose], limbSides, true, spin: MathF.PI / 2);
                else
                    Limbs.Skin(m, [start, leg.Knee, leg.Ankle], [startSize * 0.9f, kneeSize * 1.2f, ankleSize * 1.3f],
                               [k.Hose, k.Hose, k.Hose], limbSides, true, spin: MathF.PI / 2);
            }
            else
                Limbs.Skin(m, [LegAt(leg, MathF.Min(under, leg.Knee.Y)), leg.Ankle],
                           [calfSize, ankleSize * (lod == 0 ? 1 : 1.3f)],
                           [k.Hose, k.Hose], limbSides, true, spin: MathF.PI / 2);
        }

        Body(m, k, left, right, hip, torso, seated, lod);
        if (seated && gown)
        {
            m.With(KitMaterial.Cloth, k.Cloth);
            Vector3 Mid(Vector3 a, Vector3 b) => (a + b) / 2;
            Limbs.Skin(m, [hip, Mid(left.Knee, right.Knee), Mid(left.Ankle, right.Ankle) + new Vector3(0, 0.03f, 0)],
                       [new(0.19f, 0.13f), new(0.20f, 0.10f), new(0.22f, 0.13f)],
                       [k.Cloth, k.Cloth, k.Trim], lod == 0 ? 8 : 5, false, true);
        }

        // ---- arms ----
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            Vector3 shoulder = InTorso(s * 0.172f, 0.462f, 0);
            Vector3 elbow, hand;
            float own = phase + (s > 0 ? 0 : 0.5f);
            Vector3? target = posture switch
            {
                Posture.Push => new Vector3(s * 0.24f, 0.88f, 0.50f),
                Posture.Steer when s < 0 => new Vector3(-0.30f, 1.02f, 0.22f),
                Posture.Drive => new Vector3(s * 0.10f, 0.30f, 0.36f),
                Posture.Ride when s < 0 && k.Held == Held.Spear => new Vector3(-0.42f, 0.30f, 0.22f),
                Posture.Ride => new Vector3(s * 0.07f, 0.28f, 0.33f),
                Posture.Sit => new Vector3(s * 0.12f, 0.22f, 0.26f),
                Posture.Row => new Vector3(s * 0.17f, 0.38f, 0.44f + 0.16f * wave),
                _ => null
            };
            if (hands is { } given) target = (s > 0 ? given.Left : given.Right) / scale;
            if (target is null && s < 0)
                target = k.Held switch
                {
                    Held.Staff or Held.Crook => new Vector3(-0.27f, 1.08f, 0.24f + 0.10f * Swing(phase, moving)),
                    Held.Spear => new Vector3(-0.27f, 1.05f, 0.18f),
                    Held.Goad => new Vector3(-0.22f, 1.12f, 0.24f),
                    Held.Bundle => InTorso(-0.15f, 0.47f, 0.17f),
                    _ => null
                };
            if (target is null && s > 0)
                target = k.Shield ? new Vector3(0.27f, 1.05f, 0.25f)
                       : k.Held == Held.Basket ? new Vector3(0.20f, 1.05f, 0.22f) : null;
            if (target is { } t)
            {
                hand = t;
                // An arm folded up to the shoulder keeps its elbow under it; held out sideways it would double up on
                // itself.
                bool folded = Vector3.Distance(shoulder, hand) < 0.24f;
                elbow = Limbs.Joint(shoulder, hand, UpperArm, Forearm,
                                    folded ? new Vector3(s * 0.15f, -1, 0.1f) : new Vector3(s * 0.6f, -0.6f, -0.9f));
                // Three sections cannot follow so tight a bend, so from further off it is a wider one.
                if (folded && lod > 0) elbow = (shoulder + hand) / 2 + new Vector3(s * 0.03f, -0.12f, 0.02f);
            }
            else
            {
                float a = moving ? -0.42f * MathF.Cos(MathF.Tau * own) : 0.02f;
                float b = a + (moving ? 0.38f + 0.16f * MathF.Sin(MathF.Tau * (own - 0.25f)) : 0.22f);
                elbow = shoulder + new Vector3(s * 0.045f, -MathF.Cos(a) * UpperArm, MathF.Sin(a) * UpperArm);
                hand = elbow + new Vector3(-s * 0.01f, -MathF.Cos(b) * Forearm, MathF.Sin(b) * Forearm);
            }

            m.With(k.SleeveMaterial);
            uint cuff = Tint.Scale(k.Sleeve, 0.85f);
            Vector3 wrist = Vector3.Lerp(elbow, hand, 0.88f);
            if (lod == 0)
                Limbs.Skin(m, [InTorso(s * 0.105f, 0.512f, 0), shoulder, elbow, wrist],
                           [new(0.034f, 0.040f), new(0.056f, 0.060f), new(0.046f, 0.048f), new(0.040f, 0.040f)],
                           [k.Sleeve, k.Sleeve, k.Sleeve, cuff], limbSides, true, true);
            else
                Limbs.Skin(m, [InTorso(s * 0.130f, 0.480f, 0), elbow, hand],
                           [new(0.048f, 0.055f), new(0.055f, 0.055f), new(0.045f, 0.045f)],
                           [k.Sleeve, k.Sleeve, k.Skin], limbSides, true, true);
            if (lod == 0)
            {
                m.With(KitMaterial.Plaster);
                Vector3 on = Vector3.Normalize(hand - elbow);
                Limbs.Skin(m, [wrist, hand + on * 0.055f], [new(0.031f, 0.034f), new(0.026f, 0.034f)],
                           [k.Skin, k.Skin], 4, false, true);
            }
            bool lance = posture == Posture.Ride && k.Held == Held.Spear;
            if (s < 0 && (!seated || lance) && posture != Posture.Push && posture != Posture.Steer)
                Carry(m, k, hand, phase, moving, stride / scale, lod);
            if (s > 0 && k.Held == Held.Basket && !seated) Basket(m, hand, lod);
        }

        m.Push(torso);
        Head(m, k, lod);
        if (k.Mantle && lod == 0) Mantle(m, k);
        if (k.Shield && lod == 0) Shield(m, k, posture == Posture.Ride);
        if (k.Held == Held.Bundle && !seated && posture != Posture.Push && lod == 0)
        {
            m.Push(new Vector3(-0.15f, 0.55f, -0.08f), 0.3f);
            m.Sack(new Vector3(0, -0.02f, -0.05f), 0.46f, 0.26f, 0.24f, 0, 0, Tint.Rgb(0.78f, 0.70f, 0.55f));
            m.Pop();
        }
        m.Pop();
        m.Pop();
    }

    /// <summary>The way the hand with the staff moves: with the foot on the other side.</summary>
    private static float Swing(float phase, bool moving) => moving ? MathF.Cos(MathF.Tau * phase) : 0;

    private static void Foot(MoverMesh m, Look k, Leg leg, int lod)
    {
        m.With(k.Barefoot ? KitMaterial.Plaster : KitMaterial.Hide, k.Shoe);
        Vector3 On(float y, float z) => leg.Ankle + Limbs.Pitch(new Vector3(0, y - 0.085f, z + 0.02f), leg.FootPitch);
        Vector3 up = Limbs.Pitch(Vector3.UnitY, leg.FootPitch);
        if (lod == 0)
        {
            Ring At(float z, float half, float height) =>
                new(On(height / 2, z), new Vector3(half, 0, 0) * 1.414f, up * (height / 2 * 1.414f), k.Shoe);
            m.Tube([At(-0.085f, 0.032f, 0.080f), At(0.02f, 0.041f, 0.100f), At(0.175f, 0.027f, 0.036f)],
                   4, spin: MathF.PI / 4);
        }
        else
        {
            // Just the wedge of the shoe: a sole, an instep and a heel.
            Vector3 x = new(0.045f, 0, 0);
            Vector3 heel = On(0, -0.08f), toe = On(0, 0.17f), top = On(0.10f, -0.01f);
            m.Flat([toe - x, toe + x, top + x, top - x]);
            m.Flat([heel + x, heel - x, top - x, top + x]);
            m.Flat([toe + x, toe - x, heel - x, heel + x]);
            m.Flat([toe + x, heel + x, top + x]);
            m.Flat([heel - x, toe - x, top - x]);
        }
    }

    /// <summary>The middle of a leg at a height.</summary>
    private static Vector3 LegAt(Leg leg, float y) => y > leg.Knee.Y
        ? Vector3.Lerp(leg.Knee, leg.Hip, Math.Clamp((y - leg.Knee.Y) / (leg.Hip.Y - leg.Knee.Y), 0, 1))
        : Vector3.Lerp(leg.Ankle, leg.Knee, Math.Clamp((y - leg.Ankle.Y) / (leg.Knee.Y - leg.Ankle.Y), 0, 1));

    /// <summary>
    /// The garment from its hem to the neck, in one skin. Below the hip it goes where the legs push
    /// it.
    /// </summary>
    private static void Body(MoverMesh m, Look k, Leg left, Leg right,
                             Vector3 hip, Matrix4x4 torso, bool seated, int lod)
    {
        int sides = lod == 0 ? 8 : 5;
        float w = k.Woman ? -0.018f : 0;
        var rows = new List<(float Y, float Rx, float Rz, float Z, bool Hangs, uint Shade)>();
        if (!seated)
        {
            float hem = k.Hem - 0.895f;
            float flare = k.Hem < 0.2f ? 0.25f : 0.19f;
            rows.Add((hem, flare, flare * 0.86f, 0, true, k.Trim));
            if (k.Furred && lod == 0)
            {
                // The band is a colour of its own with a sharp upper edge, hence two rows in one place.
                rows.Add((hem + 0.065f, flare * 0.985f, flare * 0.845f, 0, true, k.Trim));
                rows.Add((hem + 0.065f, flare * 0.985f, flare * 0.845f, 0, true, k.Cloth));
            }
            if (k.Hem < 0.4f && lod == 0)
                rows.Add((hem * 0.5f, 0.205f + k.Belly * 0.5f, 0.165f + k.Belly * 0.5f, 0, true, k.Cloth));
        }
        else
            rows.Add((-0.10f, 0.150f, 0.115f, 0, false, k.Cloth));
        rows.Add((0.01f, 0.160f - w * 0.6f + k.Belly * 0.6f, 0.120f + k.Belly * 0.8f, k.Belly * 0.4f, false, k.Cloth));
        if (lod == 0) rows.Add((0.155f, 0.136f + w + k.Belly, 0.102f + w + k.Belly, k.Belly * 0.6f, false, k.Cloth));
        rows.Add((0.35f, 0.166f + w * 0.6f + k.Belly * 0.3f, 0.120f + k.Belly * 0.3f, 0.008f, false, k.Cloth));
        if (lod == 0) rows.Add((0.48f, 0.166f + w * 0.6f, 0.088f, -0.004f, false, k.Cloth));
        // The collar ends inside the neck, so that no gap can be looked into from above.
        rows.Add((0.575f, 0.042f, 0.042f, -0.003f, false, k.Cloth));

        Vector3 Point(int r, int c)
        {
            float a = MathF.Tau * c / sides + (sides == 5 ? MathF.PI / 10 : 0);
            var row = rows[r];
            var p = new Vector3(row.Rx * MathF.Cos(a), row.Y, row.Z + row.Rz * MathF.Sin(a));
            if (!row.Hangs) return Vector3.Transform(p, torso);

            p.Y += hip.Y;
            float zl = LegAt(left, p.Y).Z, zr = LegAt(right, p.Y).Z;
            float sideways = Math.Clamp(MathF.Cos(a) * 0.9f + 0.5f, 0, 1);
            float leg = zr + (zl - zr) * sideways;
            float facing = MathF.Sin(a);
            // Cloth is stretched between the two legs, so even the middle of it is carried most of the way.
            float push = facing > 0 ? MathF.Max(leg, 0.6f * MathF.Max(zl, zr))
                : MathF.Min(leg, 0.6f * MathF.Min(zl, zr));
            if (push * facing > 0) p.Z += push * MathF.Abs(facing) * 0.85f;
            return p;
        }

        uint Shade(int r, int c)
        {
            int k8 = c % sides;
            bool front = sides == 8 ? k8 is 1 or 2 or 3 : k8 == 1;
            uint shade = rows[r].Shade;
            if (!k.TwoTone && k.Cloth2 != k.Cloth && front && r <= (lod == 0 ? 2 : 1)) shade = k.Cloth2;
            return shade;
        }

        m.With(KitMaterial.Cloth);
        Vector2 Uv(int r, int c) => new(rows[r].Y, c * 0.9f / sides);
        if (k.TwoTone && sides == 8)
        {
            // Two halves that meet down the front and the back, so that the realm's colours keep a hard edge.
            m.Sheet(rows.Count, 5, (r, c) => Point(r, c + 6), Uv, (_, _) => k.Cloth);
            m.Sheet(rows.Count, 5, (r, c) => Point(r, c + 2), Uv, (_, _) => k.Cloth2);
        }
        else
            m.Sheet(rows.Count, sides + 1, (r, c) => Point(r, c % sides), Uv, Shade, wrap: true);

        var hemCap = new Vector3[sides];
        for (int c = 0; c < sides; c++) hemCap[c] = Point(0, c);
        m.Flat(hemCap, Tint.Scale(k.Cloth, 0.4f));

        if (lod > 0) return;
        m.Push(torso);
        m.With(k.Hat == Hat.Tonsure ? KitMaterial.Rope : KitMaterial.Hide, k.Belt);
        float bx = 0.150f + w + k.Belly, bz = 0.116f + w + k.Belly, by = k.Belly * 0.6f;
        m.Tube([Ring.Level(0, 0.115f, by, bx + 0.004f, bz + 0.004f, k.Belt), Ring.Level(0, 0.165f, by, bx, bz, k.Belt)],
               8, true, true);
        m.Pop();
    }

    private static void Head(MoverMesh m, Look k, int lod)
    {
        bool hatted = k.Hat is not (Hat.None or Hat.Tonsure);
        ReadOnlySpan<Vector4> full =
        [
            new(0.55f, 0.054f, 0.054f, -0.005f), new(0.605f, 0.052f, 0.064f, 0.010f),
            new(0.665f, 0.072f, 0.087f, 0.014f),
            new(0.74f, 0.076f, 0.093f, 0.006f), new(0.80f, 0.046f, 0.056f, -0.004f)
        ];
        ReadOnlySpan<Vector4> rough = [new(0.55f, 0.055f, 0.055f, 0), new(0.67f, 0.078f, 0.092f, 0.01f),
                                       new(0.80f, 0.052f, 0.062f, 0)];
        Vector4[] rows = (lod == 0 ? full : rough).ToArray();
        int sides = lod == 0 ? 8 : 5;
        int cheek = lod == 0 ? 2 : 1;
        uint cover = k.Hat is Hat.Hood or Hat.Wimple ? k.HatTint : k.Hair;

        Vector3 Point(int r, int c)
        {
            float a = MathF.Tau * (c % sides) / sides + (sides == 5 ? MathF.PI / 10 : 0);
            return new Vector3(rows[r].Y * MathF.Cos(a), rows[r].X, rows[r].W + rows[r].Z * MathF.Sin(a));
        }

        uint Shade(int r, int c)
        {
            float facing = MathF.Sin(MathF.Tau * (c % sides) / sides + (sides == 5 ? MathF.PI / 10 : 0));
            if (r == rows.Length - 1) return k.Hat == Hat.Tonsure ? k.Skin : cover;
            if (r >= cheek && facing < 0.3f) return cover;
            if (k.Woman && facing < 0) return cover;
            if (k.Beard && lod == 0 && r == 1 && facing > -0.1f) return k.Hair;
            return k.Skin;
        }

        m.With(KitMaterial.Plaster);
        m.Sheet(rows.Length, sides + 1, Point, (r, c) => new Vector2(rows[r].X, c * 0.5f / sides), Shade, wrap: true);
        var crown = new Vector3[sides];
        for (int c = 0; c < sides; c++) crown[c] = Point(rows.Length - 1, sides - 1 - c);
        m.Flat(crown, Shade(rows.Length - 1, 0));

        if (lod == 0)
        {
            // A nose is three triangles, and it is what tells which way somebody is looking.
            Vector3 bridge = new(0, 0.705f, 0.092f), tip = new(0, 0.672f, 0.126f),
            l = new(0.015f, 0.664f, 0.094f), r = new(-0.015f, 0.664f, 0.094f);
            m.Flat([bridge, r, tip], k.Skin);
            m.Flat([bridge, tip, l], k.Skin);
            m.Flat([r, l, tip], Tint.Scale(k.Skin, 0.8f));
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                Vector3 inner = new(s * 0.018f, 0.722f, 0.0965f), outer = new(s * 0.042f, 0.720f, 0.0845f),
                low = new(s * 0.030f, 0.708f, 0.0905f);
                m.Flat(s > 0 ? [inner, low, outer] : [outer, low, inner], Tint.Rgb(0.12f, 0.09f, 0.08f));
            }
        }
        Headgear(m, k, lod);
    }

    private static void Headgear(MoverMesh m, Look k, int lod)
    {
        uint t = k.HatTint, under = Tint.Scale(t, 0.55f);
        int sides = lod == 0 ? 8 : 5;
        void Brim(KitMaterial material, float reach, float drop, float crownRadius, float crownTop, float tipRadius)
        {
            m.With(material, t);
            const float y = 0.735f;
            if (lod == 0)
                m.Lathe(new Vector3(0, y, 0), [new(reach, -drop), new(crownRadius * 0.7f, 0.0f)],
                        sides, tint: _ => under, inward: true);
            else
                m.Lathe(new Vector3(0, y, 0), [new(reach, -drop), new(0.02f, 0.0f)],
                        sides, tint: _ => under, inward: true);
            m.Lathe(new Vector3(0, y, 0), [new(reach, -drop), new(crownRadius, 0.02f)], sides);
            m.Lathe(new Vector3(0, y, 0), [new(crownRadius, 0.02f), new(tipRadius, crownTop)], sides, capTop: true);
        }

        switch (k.Hat)
        {
            case Hat.Straw: t = Tint.White; under = Tint.Grey(0.6f); Brim(KitMaterial.Straw,
                0.215f, 0.035f, 0.105f, 0.115f, 0.045f); break;
            case Hat.Broad: Brim(KitMaterial.Cloth, 0.225f, 0.015f, 0.105f, 0.10f, 0.075f); break;
            case Hat.Kettle: Brim(KitMaterial.Iron, 0.165f, 0.045f, 0.108f, 0.10f, 0.05f); break;
            case Hat.Cap:
                m.With(KitMaterial.Cloth, t);
                if (lod == 0)
                    m.Lathe(new Vector3(0, 0.70f, -0.005f), [new(0.090f, 0.02f), new(0.135f, 0.055f),
                                                             new(0.125f, 0.095f), new(0.05f, 0.125f)], 8, true, true);
                else
                    m.Lathe(new Vector3(0, 0.70f, 0), [new(0.115f, 0.02f), new(0.10f, 0.115f)], 5, true, true);
                break;
            case Hat.Knitted:
                m.With(KitMaterial.Cloth, t);
                if (lod == 0)
                    m.Lathe(new Vector3(0, 0.70f, -0.005f), [new(0.100f, 0.015f), new(0.100f, 0.055f),
                                                             new(0.080f, 0.10f), new(0.03f, 0.145f)], 8, true, true);
                break;
            case Hat.Hood when lod == 0: Shell(m, t, 0.86f, 0.56f); break;
            case Hat.Wimple when lod == 0: Shell(m, t, 0.825f, 0.50f); break;
        }
    }

    /// <summary>A hood or a veil: a shell round the back of the head whose front edge turns in to the face.</summary>
    private static void Shell(MoverMesh m, uint tint, float peak, float shoulders)
    {
        m.With(KitMaterial.Cloth, tint);
        ReadOnlySpan<Vector4> rows =
        [
            new(shoulders - 0.07f, 0.190f, 0.135f, -0.01f), new(shoulders + 0.04f, 0.105f, 0.100f, -0.005f),
            new(0.665f, 0.092f, 0.108f, 0.004f), new(0.75f, 0.092f, 0.108f, 0.002f), new(peak, 0.046f, 0.066f, 0.012f)
        ];
        Vector4[] r4 = rows.ToArray();
        const int columns = 8;
        // The opening is centred on the face, which looks along +Z, a quarter turn from where angles start.
        float open = 0.85f;
        Vector3 Point(int r, int c)
        {
            int inner = Math.Clamp(c, 1, columns - 2);
            // Shut under the chin and again over the forehead.
            float width = r == 0 ? 0.05f : r == r4.Length - 1 ? 0.12f : open;
            float a = MathF.PI / 2 + width + (MathF.Tau - 2 * width) * (inner - 1) / (columns - 3);
            float k = c == 0 || c == columns - 1 ? 0.62f : 1;
            return new Vector3(r4[r].Y * k * MathF.Cos(a), r4[r].X, r4[r].W + r4[r].Z * k * MathF.Sin(a));
        }
        uint Shade(int r, int c) => r == 0 || c == 0 || c == columns - 1 ? Tint.Scale(tint, 0.75f) : tint;
        Vector2 Uv(int r, int c) => new(r4[r].X, c * 0.08f);
        // The edge that turns in is a fold, not a bend, so it is shaded on its own.
        m.Sheet(r4.Length, columns - 2, (r, c) => Point(r, c + 1), (r, c) => Uv(r, c + 1), (r, c) => Shade(r, c + 1));
        m.Sheet(r4.Length, 2, Point, Uv, Shade);
        m.Sheet(r4.Length, 2, (r, c) => Point(r, c + columns - 2), (r, c) => Uv(r, c + columns - 2),
                (r, c) => Shade(r, c + columns - 2));
        var top = new Vector3[columns - 2];
        for (int c = 0; c < top.Length; c++) top[c] = Point(r4.Length - 1, columns - 2 - c);
        m.Flat(top, tint);
        // The brow of it, which comes out of the forehead and closes the peak.
        m.Flat([Point(3, 0), Point(3, columns - 1), Point(4, columns - 1), Point(4, 0)], Tint.Scale(tint, 0.75f));
    }

    /// <summary>A short cape, or a monk's hood lying on his shoulders.</summary>
    private static void Mantle(MoverMesh m, Look k)
    {
        m.With(KitMaterial.Cloth, k.MantleTint);
        uint edge = Tint.Scale(k.MantleTint, 0.75f);
        m.Tube([Ring.Level(0, 0.30f, -0.01f, 0.235f + k.Belly * 0.3f, 0.165f + k.Belly * 0.3f, edge),
                Ring.Level(0, 0.47f, -0.01f, 0.215f, 0.125f, k.MantleTint),
                Ring.Level(0, 0.575f, -0.008f, 0.085f, 0.080f, k.MantleTint)], 8, true, true);
    }

    /// <summary>A heater shield on the left arm, party per pale in the realm's colours.</summary>
    private static void Shield(MoverMesh m, Look k, bool riding)
    {
        float y = riding ? 0.26f : 0.17f;
        m.Push(Matrix4x4.CreateRotationY(1.05f) * Matrix4x4.CreateTranslation(0.285f, y, 0.10f));
        m.With(KitMaterial.Planks);
        const float half = 0.20f;
        Vector3 topMid = new(0, 0.24f, 0.05f), midMid = new(0, 0.02f, 0.05f), foot = new(0, -0.30f, 0.01f);
        Vector3 L(float y, float w) => new(w, y, 0);
        m.Material = KitMaterial.Cloth;
        m.Flat([topMid, midMid, L(0.02f, half), L(0.24f, half)], k.Cloth);
        m.Flat([midMid, foot, L(0.02f, half)], k.Cloth);
        m.Flat([topMid, L(0.24f, -half), L(0.02f, -half), midMid], k.Cloth2);
        m.Flat([midMid, L(0.02f, -half), foot], k.Cloth2);
        m.With(KitMaterial.Planks);
        m.Flat([topMid, L(0.24f, half), L(0.24f, -half)]);
        m.Flat([L(0.24f, half), L(0.02f, half), foot, L(0.02f, -half), L(0.24f, -half)]);
        m.Pop();
    }

    private static void Basket(MoverMesh m, Vector3 hand, int lod)
    {
        if (lod > 0) return;
        m.With(KitMaterial.Straw, Tint.Rgb(0.80f, 0.66f, 0.48f));
        Vector3 foot = hand + new Vector3(0.03f, -0.30f, 0.02f);
        m.Lathe(foot, [new(0.10f, 0), new(0.145f, 0.17f)], 7, true, true);
        m.Pole([foot + new Vector3(0, 0.16f, -0.13f), hand + new Vector3(0, -0.005f, 0),
                foot + new Vector3(0, 0.16f, 0.13f)], [0.010f], 3, false);
    }

    private static void Carry(MoverMesh m, Look k, Vector3 hand, float phase, bool moving, float stride, int lod)
    {
        int sides = lod == 0 ? 4 : 3;
        float thick = lod == 0 ? 1 : 1.7f;
        switch (k.Held)
        {
            case Held.Staff:
            case Held.Crook:
                // The staff is planted with the left foot and stands still while that foot does.
                (float ahead, float swing, _) = moving ? Limbs.Step(phase, stride, OnGround) : (0.16f, 0f, 0f);
                var tip = new Vector3(-0.30f, 0.10f * MathF.Sin(MathF.PI * swing), 0.16f + ahead);
                Vector3 up = Vector3.Normalize(hand - tip);
                Vector3 head = hand + up * (k.Held == Held.Crook ? 0.52f : 0.38f);
                m.With(KitMaterial.Timber, Tint.Rgb(0.95f, 0.82f, 0.66f));
                m.Pole(tip, head, 0.016f * thick, 0.019f * thick, sides);
                if (k.Held == Held.Crook && lod == 0)
                {
                    m.Pole([head - up * 0.01f, head + new Vector3(0, 0.10f, 0.03f),
                            head + new Vector3(0, 0.12f, 0.11f), head + new Vector3(0, 0.03f, 0.14f)],
                           [0.017f, 0.015f, 0.013f, 0.011f], 4);
                }
                break;
            case Held.Spear:
                Vector3 butt = hand + new Vector3(0, -0.98f, -0.04f), point = hand + new Vector3(0, 1.10f, 0.045f);
                m.With(KitMaterial.Timber, Tint.Rgb(0.95f, 0.82f, 0.66f));
                m.Pole(butt, point, 0.017f * thick, 0.014f * thick, sides);
                m.With(KitMaterial.Iron, Tint.White);
                Vector3 spike = Vector3.Normalize(point - butt);
                m.Pole([point, point + spike * 0.09f, point + spike * 0.30f],
                       [0.016f * thick, 0.036f * thick, 0.004f * thick], 4, hard: true);
                break;
            case Held.Goad:
                m.With(KitMaterial.Timber, Tint.Rgb(0.95f, 0.82f, 0.66f));
                m.Pole(hand + new Vector3(-0.02f, -0.22f, -0.30f), hand + new Vector3(0.06f, 0.75f, 0.95f),
                       0.014f * thick, 0.008f * thick, sides);
                break;
        }
    }

    /// <summary>Twenty triangles: a coat that opens and closes like a pair of legs, and a head.</summary>
    private static void Far(MoverMesh m, Look k, Posture posture, float stride, float phase)
    {
        bool seated = posture is Posture.Sit or Posture.Drive or Posture.Ride or Posture.Row;
        bool gown = k.Hem < 0.35f;
        float foot = seated ? -0.25f : 0, hip = seated ? 0.10f : 0.895f;
        float spread = 0.10f + (stride > 0 ? stride * 0.26f * MathF.Abs(MathF.Cos(MathF.Tau * phase)) : 0.02f);
        uint legs = gown ? k.Cloth : Tint.Mix(k.Hose, k.Cloth, 0.35f);
        const float spin = MathF.PI / 4;
        m.With(KitMaterial.Cloth);
        m.Tube([Ring.Level(0, foot, 0, seated ? 0.36f : gown ? 0.29f : 0.17f, spread * 1.4f, legs),
                Ring.Level(0, hip + 0.53f, 0, gown ? 0.21f : 0.28f, 0.14f, k.Cloth)], 4, seated, true, spin: spin);
        uint top = k.Hat is Hat.None or Hat.Tonsure ? k.Hair : k.HatTint;
        m.With(KitMaterial.Plaster);
        m.Tube([Ring.Level(0, hip + 0.50f, 0, 0.12f, 0.12f, k.Skin), Ring.Level(0, hip + 0.81f, 0, 0.10f, 0.11f, top)],
               4, false, true, spin: spin);
    }
}
