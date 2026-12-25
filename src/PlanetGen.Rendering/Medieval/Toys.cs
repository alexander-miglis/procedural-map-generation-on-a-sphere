using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What stands or lies about where children are, and is in nobody's hands.</summary>
public static class Toys
{
    /// <summary>Leather, stuffed with hair, 0.18 m across. Its middle is at y = 0, so that it can turn about it.</summary>
    public static KitMesh Ball(int lod)
    {
        const float R = 0.09f;
        var m = new MoverMesh("ball");
        m.With(KitMaterial.Hide, Tint.Rgb(0.62f, 0.38f, 0.22f));
        int rows = lod == 0 ? 6 : lod == 1 ? 4 : 2;
        var side = new Vector2[rows + 1];
        for (int i = 0; i <= rows; i++)
        {
            float a = MathF.PI * i / rows;
            side[i] = new Vector2(MathF.Max(0.002f, MathF.Sin(a) * R), R - MathF.Cos(a) * R);
        }
        m.Lathe(new Vector3(0, -R, 0), side, lod == 0 ? 10 : lod == 1 ? 6 : 4, true, true);
        m.Mesh.Footprint = new Vector2(R, R);
        return m.Mesh;
    }

    /// <summary>A plank on trestles, 0.30 m high: what a class sits on in the open. It lies along X.</summary>
    public static KitMesh Form(float metres, int lod)
    {
        var m = new MoverMesh("form");
        float half = metres / 2;
        m.With(KitMaterial.Planks, Tint.Rgb(0.80f, 0.66f, 0.50f));
        m.Box(new Vector3(-half, 0.262f, -0.12f), new Vector3(half, 0.300f, 0.12f));
        m.With(KitMaterial.Timber, Tint.Rgb(0.66f, 0.52f, 0.38f));
        foreach (float s in (ReadOnlySpan<float>)[-1f, 1f])
        {
            float x = s * (half - 0.16f);
            if (lod == 2) { m.Box(new Vector3(x - 0.02f, -0.15f, -0.09f), new Vector3(x + 0.02f, 0.262f, 0.09f)); continue; }
            // Splayed legs that go down past the ground, which is seldom level.
            foreach (float t in (ReadOnlySpan<float>)[-1f, 1f])
                m.Pole(new Vector3(x + s * 0.05f, -0.15f, t * 0.15f), new Vector3(x, 0.27f, t * 0.07f), 0.022f, 0.022f, lod == 0 ? 5 : 3);
        }
        m.Mesh.Footprint = new Vector2(half, 0.15f);
        return m.Mesh;
    }
}
