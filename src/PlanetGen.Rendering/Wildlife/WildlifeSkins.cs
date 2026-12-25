using PlanetGen.Core.Internal;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// Fur, feathers, scales and the like, drawn in code. Each is a square that repeats without a seam: colour,
/// which the model's own tint is multiplied into, and relief. U runs along the hair, the feather, the body.
/// </summary>
public static class WildlifeSkins
{
    public const int Size = 512;

    public const KitMaterial First = KitMaterial.Fur, Last = KitMaterial.Weed;

    /// <summary>Metres that one square covers.</summary>
    public static float Metres(KitMaterial skin) => skin switch
    {
        KitMaterial.Fur => 0.5f,
        KitMaterial.FurZebra => 0.9f,
        KitMaterial.FurTiger => 1.0f,
        KitMaterial.FurRosettes => 0.6f,
        KitMaterial.FurSpots => 0.5f,
        KitMaterial.FurGiraffe => 1.4f,
        KitMaterial.Feather => 0.4f,
        KitMaterial.Scale => 0.16f,
        KitMaterial.Skin => 1.2f,
        KitMaterial.Reptile => 0.5f,
        KitMaterial.Coral => 0.35f,
        _ => 0.5f
    };

    /// <summary>Colour and relief of a skin, RGBA, row by row.</summary>
    public static (byte[] Albedo, byte[] Normal) Draw(KitMaterial skin)
    {
        var height = new float[Size * Size];
        var colour = new (float R, float G, float B)[Size * Size];
        Work.For(Size, y =>
        {
            for (int x = 0; x < Size; x++)
            {
                (colour[y * Size + x], height[y * Size + x]) = At(skin, (x + 0.5f) / Size, (y + 0.5f) / Size);
            }
        });

        var albedo = new byte[Size * Size * 4];
        var normal = new byte[Size * Size * 4];
        float deep = Depth(skin) * Size / Metres(skin) / 2;
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int i = y * Size + x;
            float H(int dx, int dy) => height[((y + dy) & (Size - 1)) * Size + ((x + dx) & (Size - 1))];
            float sx = (H(-1, 0) - H(1, 0)) * deep, sy = (H(0, -1) - H(0, 1)) * deep, l = 1 / MathF.Sqrt(sx * sx + sy * sy + 1);
            (float r, float g, float b) = colour[i];
            albedo[i * 4] = Byte(r);
            albedo[i * 4 + 1] = Byte(g);
            albedo[i * 4 + 2] = Byte(b);
            normal[i * 4] = Byte(sx * l * 0.5f + 0.5f);
            normal[i * 4 + 1] = Byte(-sy * l * 0.5f + 0.5f);
            normal[i * 4 + 2] = Byte(l * 0.5f + 0.5f);
            albedo[i * 4 + 3] = normal[i * 4 + 3] = 255;
        }
        return (albedo, normal);
    }

    private static byte Byte(float v) => (byte)(Math.Clamp(v, 0, 1) * 255 + 0.5f);

    /// <summary>Metres between the lowest and the highest of a skin's relief.</summary>
    private static float Depth(KitMaterial skin) => skin switch
    {
        KitMaterial.Feather => 0.006f,
        KitMaterial.Scale => 0.0016f,
        KitMaterial.Skin => 0.004f,
        KitMaterial.Reptile => 0.012f,
        KitMaterial.Coral => 0.010f,
        KitMaterial.Weed => 0.004f,
        _ => 0.006f
    };

    private static ((float, float, float) Colour, float Height) At(KitMaterial skin, float u, float v)
    {
        static (float, float, float) Grey(float g) => (g, g, g);
        // Hair: noise drawn out along it, and tufts.
        float hair = 0.55f * Noise(u * 10, v * 96, 10, 96, 1) + 0.45f * Noise(u * 22, v * 220, 22, 220, 2);
        float tuft = Noise(u * 7, v * 12, 7, 12, 3);
        float fur = 0.70f + 0.24f * hair + 0.10f * tuft, pile = 0.6f * hair + 0.4f * tuft;

        switch (skin)
        {
            case KitMaterial.Fur:
                return (Grey(fur), pile);

            case KitMaterial.FurZebra:
            {
                // Stripes across the body that wander, fork and thin out.
                float bend = 0.55f * (Noise(u * 4, v * 4, 4, 4, 11) - 0.5f) + 0.20f * (Noise(u * 9, v * 9, 9, 9, 12) - 0.5f);
                float s = MathF.Sin(MathF.Tau * (u * 9 + bend * 2.2f)) + 0.35f * (Noise(u * 6, v * 5, 6, 5, 13) - 0.5f);
                float black = Smooth(-0.10f, 0.14f, s);
                float g = Mix(0.96f, 0.13f, black) * Mix(1, fur, 0.7f);
                return (Grey(g), pile);
            }
            case KitMaterial.FurTiger:
            {
                float bend = 0.8f * (Noise(u * 4, v * 3, 4, 3, 21) - 0.5f) + 0.25f * (Noise(u * 11, v * 8, 11, 8, 22) - 0.5f);
                float s = MathF.Abs(MathF.Sin(MathF.PI * (u * 9 + bend * 1.8f)));
                // Broken into strokes that end in points.
                float stroke = Smooth(0.30f, 0.62f, Noise(u * 9 + 0.5f, v * 5, 9, 5, 23));
                float black = Smooth(0.42f, 0.24f, s + 0.55f * (1 - stroke));
                return (Grey(Mix(1, 0.10f, black) * fur * 1.08f), pile);
            }
            case KitMaterial.FurRosettes:
            {
                var (near, _, cell) = Cells(u * 8, v * 8, 8, 31, 0.75f);
                near += 0.10f * (Noise(u * 30, v * 30, 30, 30, 32) - 0.5f);
                float size = 0.36f + 0.08f * cell, ring = Smooth(size + 0.05f, size, near) * Smooth(size - 0.18f, size - 0.10f, near);
                // Not closed all round.
                ring *= Smooth(0.25f, 0.45f, Noise(u * 26, v * 26, 26, 26, 33));
                float inside = Smooth(size, size - 0.1f, near);
                float g = Mix(Mix(1, 0.80f, inside), 0.12f, ring) * fur * 1.08f;
                return (Grey(g), pile);
            }
            case KitMaterial.FurSpots:
            {
                var (near, _, cell) = Cells(u * 10, v * 10, 10, 41, 0.8f);
                float size = 0.20f + 0.10f * cell, spot = Smooth(size + 0.05f, size - 0.02f, near + 0.08f * (Noise(u * 40, v * 40, 40, 40, 42) - 0.5f));
                return (Grey(Mix(1, 0.14f, spot) * fur * 1.08f), pile);
            }
            case KitMaterial.FurGiraffe:
            {
                var (near, next, cell) = Cells(u * 6, v * 6, 6, 51, 0.8f);
                float gap = next - near + 0.05f * (Noise(u * 24, v * 24, 24, 24, 52) - 0.5f);
                float patch = Smooth(0.07f, 0.13f, gap), k = 0.85f + 0.3f * cell + 0.25f * Smooth(0.5f, 0.1f, near) * -0.5f;
                return ((Mix(1, 0.62f * k, patch) * fur * 1.08f, Mix(0.97f, 0.36f * k, patch) * fur * 1.08f, Mix(0.92f, 0.17f * k, patch) * fur * 1.08f), pile);
            }
            case KitMaterial.Feather:
            {
                // Rows of rounded tips, each row over the root of the next.
                var (edge, across, id) = Tiles(u, v, 8, 10);
                float barbs = Noise((u + across * 0.12f) * 24, (v + MathF.Abs(across) * 0.10f) * 150, 24, 150, 61);
                float shaft = Smooth(0.10f, 0.0f, MathF.Abs(across));
                float g = 0.74f + 0.16f * edge + 0.10f * (id - 0.5f) + 0.12f * (barbs - 0.5f) + 0.05f * shaft;
                return (Grey(g), 0.75f * edge + 0.15f * barbs + 0.1f * shaft);
            }
            case KitMaterial.Scale:
            {
                var (edge, across, id) = Tiles(u, v, 14, 14);
                float g = 0.66f + 0.30f * edge + 0.10f * (id - 0.5f);
                return ((g * (1 + 0.04f * (id - 0.5f)), g, g * (1 - 0.03f * (id - 0.5f))), edge * (1 - 0.35f * across * across));
            }
            case KitMaterial.Skin:
            {
                float broad = Noise(u * 5, v * 5, 5, 5, 71), fine = Noise(u * 60, v * 34, 60, 34, 72);
                float scratch = Smooth(0.86f, 0.95f, Noise(u * 9, v * 70, 9, 70, 73));
                return (Grey(0.86f + 0.12f * broad + 0.05f * (fine - 0.5f) + 0.07f * scratch), 0.7f * broad + 0.3f * fine);
            }
            case KitMaterial.Reptile:
            {
                var (near, next, cell) = Cells(u * 22, v * 22, 22, 81, 0.6f);
                float ridge = Smooth(0.02f, 0.20f, next - near);
                float broad = Noise(u * 4, v * 4, 4, 4, 82);
                return (Grey((0.62f + 0.30f * ridge) * (0.88f + 0.16f * cell) + 0.12f * (broad - 0.5f)), ridge * (0.7f + 0.3f * cell));
            }
            case KitMaterial.Coral:
            {
                // Pores, each with a rim.
                var (near, _, cell) = Cells(u * 26, v * 26, 26, 91, 0.7f);
                float pore = Smooth(0.16f, 0.34f, near), broad = Noise(u * 6, v * 6, 6, 6, 92);
                return (Grey(0.62f + 0.28f * pore + 0.14f * (broad - 0.5f) + 0.05f * cell), pore * 0.7f + 0.3f * broad);
            }
            default:
            {
                // A leaf: a rib along it, veins, blotches.
                float vein = Smooth(0.30f, 0.0f, MathF.Abs(Noise(u * 4, v * 40, 4, 40, 101) - 0.5f) * 2);
                float blotch = Noise(u * 9, v * 9, 9, 9, 102);
                return (Grey(0.80f + 0.12f * blotch - 0.10f * vein + 0.06f * Noise(u * 60, v * 60, 60, 60, 103)), 0.5f * vein + 0.5f * blotch);
            }
        }
    }

    private static float Mix(float a, float b, float t) => a + (b - a) * t;

    private static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static float Hash(int x, int y, int salt)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177;
        h = (h ^ (h >> 16)) * 2246822519;
        return ((h ^ (h >> 13)) & 0xFFFFFF) / 16777216f;
    }

    /// <summary>Value noise 0..1 that repeats after so many cells each way.</summary>
    private static float Noise(float x, float y, int wide, int high, int salt)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        float C(int dx, int dy) => Hash(((ix + dx) % wide + wide) % wide, ((iy + dy) % high + high) % high, salt);
        return Mix(Mix(C(0, 0), C(1, 0), fx), Mix(C(0, 1), C(1, 1), fx), fy);
    }

    /// <summary>Distance to the nearest and the next of a scatter of points, one to a cell, and a number of the nearest one's own.</summary>
    private static (float Near, float Next, float Cell) Cells(float x, float y, int around, int salt, float loose)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float near = 9, next = 9, cell = 0;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int cx = ((ix + dx) % around + around) % around, cy = ((iy + dy) % around + around) % around;
            float px = ix + dx + 0.5f + loose * (Hash(cx, cy, salt) - 0.5f) - x, py = iy + dy + 0.5f + loose * (Hash(cx, cy, salt + 1) - 0.5f) - y;
            float d = MathF.Sqrt(px * px + py * py);
            if (d < near) (next, near, cell) = (near, d, Hash(cx, cy, salt + 2));
            else if (d < next) next = d;
        }
        return (near, next, cell);
    }

    /// <summary>
    /// Roof tiles with round ends, laid from the tail forward: how far up a tile stands here, how far from its
    /// middle line, -1..1, and a number of its own.
    /// </summary>
    private static (float Edge, float Across, float Id) Tiles(float u, float v, int rows, int columns)
    {
        // The one in front lies over the one behind it. Look for the first whose outline holds this point.
        float y = (1 - u) * rows;
        for (int k = 1; k >= -1; k--)
        {
            int row = (int)MathF.Floor(y) - k;
            int wrapped = (row % rows + rows) % rows;
            float x = v * columns + (wrapped & 1) * 0.5f;
            int column = (int)MathF.Floor(x);
            float across = (x - column) * 2 - 1, down = y - row;
            // It reaches 1.6 rows back at its middle and 0.9 at its sides.
            float reach = 0.9f + 0.7f * MathF.Sqrt(MathF.Max(0, 1 - across * across));
            if (down < 0 || down > reach) continue;
            float rim = Smooth(0, 0.22f, reach - down);
            return (rim * (0.45f + 0.55f * down / reach), across, Hash(((column % columns) + columns) % columns, wrapped, 7));
        }
        return (0, 0, 0.5f);
    }
}
