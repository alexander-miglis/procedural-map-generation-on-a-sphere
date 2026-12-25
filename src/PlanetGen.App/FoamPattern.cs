using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The tileable pattern all shore foam is cut from.
///
/// Foam is a raft of bubbles that thins by opening holes, so its structure is a net whose strands
/// break as it ages. The shader stores none of that ageing: it thresholds this pattern against how
/// much foam is left, and the holes open by themselves as the threshold moves.
///
/// It is a texture rather than noise in the shader for the sake of the view from standing height,
/// where a pixel covers twenty times as much ground along the line of sight as across it. The
/// anisotropic filter handles that; a procedural pattern has to fade out at the longer of the two,
/// which leaves blurred blobs exactly where the foam should look finest.
///
/// Every channel is equalised, so cutting at 1-c leaves a fraction c of the surface white:
///   R  net of strands around uneven holes
///   G  packed bubbles
///   B  cloud, for lumps and patchiness
///   A  long winding filaments, the lines foam leaves on sand
/// </summary>
internal static class FoamPattern
{
    public const int Size = 1024;

    /// <summary>Metres one tile covers at the coarsest scale the shader samples it at.</summary>
    public const double TileMetres = 22.0;

    public static unsafe uint Upload(GL gl)
    {
        byte[] texels = Bake();
        uint texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texture);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
        fixed (byte* p = texels)
            gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba8, Size, Size, 0,
                          PixelFormat.Rgba, PixelType.UnsignedByte, p);
        gl.GenerateMipmap(TextureTarget.Texture2D);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);

        const GLEnum MaxAnisotropy = (GLEnum)0x84FF, Anisotropy = (GLEnum)0x84FE;
        gl.GetFloat(MaxAnisotropy, out float limit);
        // Left at zero, with an ignorable GL error, on a driver without the extension.
        if (limit > 1f) gl.TexParameter(GLEnum.Texture2D, Anisotropy, Math.Min(limit, 16f));
        while (gl.GetError() != GLEnum.NoError) { }
        return texture;
    }

    /// <summary>Cells of <see cref="UploadSwell"/>'s noise before it repeats, along each side.</summary>
    public const int SwellCells = 16;

    /// <summary>
    /// One octave of smooth gradient noise, for whatever varies slowly along a coast: when each
    /// stretch of it is reached, how big the wave is there. Sixteen texels to a cell is enough for
    /// the filter to draw it as a curve.
    /// </summary>
    public static unsafe uint UploadSwell(GL gl)
    {
        const int Side = SwellCells * 16;
        var texels = new float[Side * Side];
        for (int y = 0; y < Side; y++)
        for (int x = 0; x < Side; x++)
            texels[y * Side + x] = Fbm((x + 0.5f) / Side, (y + 0.5f) / Side, SwellCells, 1, 5);

        uint texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texture);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
        fixed (float* p = texels)
            gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.R16f, Side, Side, 0,
                          PixelFormat.Red, PixelType.Float, p);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        return texture;
    }

    /// <summary>RGBA texels. A pure function of nothing: every machine gets the same foam.</summary>
    private static byte[] Bake()
    {
        var net = new float[Size * Size];
        var bubbles = new float[Size * Size];
        var cloud = new float[Size * Size];
        var strands = new float[Size * Size];

        Parallel.For(0, Size, y =>
        {
            float v = (y + 0.5f) / Size;
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;
                int i = y * Size + x;

                // Walls where the two nearest cell centres are equally far, so the strands meet in
                // threes. Straight walls read as tiles, hence the bend.
                float bu = u + 0.034f * Fbm(u, v, 7, 5, 11), bv = v + 0.034f * Fbm(u, v, 7, 5, 31);
                Cells(bu, bv, 14, 3, 0.45f, out float gap, out float hole);
                net[i] = 0.65f * (1f - Math.Clamp(gap / 0.6f, 0f, 1f)) + 0.35f * Math.Min(hole, 1.2f)
                       + 0.18f * Fbm(u, v, 5, 2, 77);

                Cells(u + 0.004f * Fbm(u, v, 30, 2, 1), v + 0.004f * Fbm(u, v, 30, 2, 2), 40, 9, 0f, out _, out hole);
                bubbles[i] = Math.Min(hole, 1.3f);

                cloud[i] = Fbm(u, v, 5, 6, 51);

                float su = u + 0.05f * Fbm(u, v, 4, 3, 61), sv = v + 0.05f * Fbm(u, v, 4, 3, 67);
                strands[i] = -Math.Abs(Fbm(su, sv, 7, 2, 71));
            }
        });

        var texels = new byte[Size * Size * 4];
        var channels = new[] { net, bubbles, cloud, strands };
        Parallel.For(0, 4, c => Equalise(channels[c], texels, c));
        return texels;
    }

    /// <summary>Replaces each value by the fraction of the texture below it.</summary>
    private static void Equalise(float[] values, byte[] texels, int channel)
    {
        const int Bins = 1 << 14;
        float min = values.Min(), span = Math.Max(values.Max() - min, 1e-9f);
        var count = new int[Bins + 1];
        foreach (float v in values) count[(int)((v - min) / span * (Bins - 1)) + 1]++;
        for (int i = 1; i <= Bins; i++) count[i] += count[i - 1];
        for (int i = 0; i < values.Length; i++)
        {
            int bin = (int)((values[i] - min) / span * (Bins - 1));
            texels[i * 4 + channel] = (byte)(255.0 * count[bin + 1] / values.Length);
        }
    }

    private static uint Hash(int x, int y, int seed)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177u;
        h = (h ^ (h >> 16)) * 2246822519u;
        return h ^ (h >> 15);
    }

    private static int Mod(int a, int n) => (a % n + n) % n;

    /// <summary>
    /// Jittered cells, <paramref name="n"/> to the tile. <paramref name="gap"/> is how much further
    /// the second centre is than the first; <paramref name="hole"/> the distance to the nearest
    /// centre against that cell's own radius, so that some holes are large and some small.
    /// <paramref name="missing"/> is the share of centres left out, whose room the neighbours take:
    /// jitter alone still gives cells all about one size, which from above looks like printed cloth.
    /// </summary>
    private static void Cells(float u, float v, int n, int seed, float missing, out float gap, out float hole)
    {
        float x = u * n, y = v * n;
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float near = 9f, second = 9f;
        hole = 9f;
        for (int j = -2; j <= 2; j++)
        for (int i = -2; i <= 2; i++)
        {
            uint h = Hash(Mod(xi + i, n), Mod(yi + j, n), seed);
            if ((Hash(Mod(xi + i, n), Mod(yi + j, n), seed + 101) & 0xFFFF) < missing * 65536f) continue;
            float dx = xi + i + 0.05f + 0.9f * (h & 0x3FF) / 1023f - x;
            float dy = yi + j + 0.05f + 0.9f * ((h >> 10) & 0x3FF) / 1023f - y;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            hole = Math.Min(hole, d / (0.65f + 0.7f * (h >> 20) / 4095f));
            if (d < near) { second = near; near = d; }
            else if (d < second) second = d;
        }
        gap = second - near;
    }

    private static readonly (float X, float Y)[] Compass =
        Enumerable.Range(0, 256).Select(i => (MathF.Cos(i * MathF.Tau / 256), MathF.Sin(i * MathF.Tau / 256))).ToArray();

    /// <summary>Periodic gradient noise, octaves doubling from <paramref name="n"/> cells to the tile.</summary>
    private static float Fbm(float u, float v, int n, int octaves, int seed)
    {
        float sum = 0f, amp = 1f;
        for (int o = 0; o < octaves; o++, n *= 2, amp *= 0.5f)
        {
            float x = u * n, y = v * n;
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
            float fx = x - xi, fy = y - yi;
            float sx = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), sy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float a = Corner(0, 0), b = Corner(1, 0), c = Corner(0, 1), d = Corner(1, 1);
            sum += amp * (a + (b - a) * sx + (c - a) * sy + (a - b - c + d) * sx * sy);

            float Corner(int i, int j)
            {
                uint h = Hash(Mod(xi + i, n), Mod(yi + j, n), seed + o) & 0xFF;
                return Compass[h].X * (fx - i) + Compass[h].Y * (fy - j);
            }
        }
        return sum;
    }
}
