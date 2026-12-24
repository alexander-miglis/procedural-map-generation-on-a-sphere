// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// The buildings of the medieval kit: houses, churches, town walls, harbours, mills and bridges, made
/// by rule instead of loaded from files, so that no two streets have to look alike.
///
/// Every generator is a pure function of its arguments. The same seed gives the same building at every
/// level of detail and on every machine, and different seeds differ in plan, materials and colour, not
/// only in size.
///
/// Shared conventions:
/// <list type="bullet">
/// <item>Metres. Y is up, the front (door, street side, or outside of a fortification) faces +z.
///   Anything with a length (walls, quays, fences) runs along x and is centred on the origin; jetties
///   and bridges run along z.</item>
/// <item>The ground is at y = 0. For what stands in water (quay, jetty, lock, bridge) y = 0 is the
///   water, and the piles and walls go on down to the depth asked for.</item>
/// <item><c>lod</c> is <see cref="Near"/>, <see cref="Middle"/> or <see cref="Far"/>. Anchors are the
///   same at all three, so lights and smoke do not jump when the model changes.</item>
/// <item>Faces are single-sided. Draw with back faces culled: rows of houses and wall segments meet in
///   the same plane, looking opposite ways.</item>
/// <item>Uv is (metres to the right, metres up) on a wall and (…, metres up the slope) on a roof, and
///   never mirrored. See tools/prep-medieval.py for what that asks of the shader.</item>
/// </list>
/// </summary>
public static partial class Architecture
{
    /// <summary>Every window, beam and hinge: for walking past. About 1500 triangles for a house.</summary>
    public const int Near = 0;
    /// <summary>Openings painted on, main timbers only: across the square. About 300 for a house.</summary>
    public const int Middle = 1;
    /// <summary>Walls and roofs: the town from a hill. About 40 for a house.</summary>
    public const int Far = 2;

    /// <summary>Floor to floor in every ordinary house.</summary>
    public const float Storey = 2.6f;
    /// <summary>Height of a door leaf.</summary>
    public const float Door = 2.0f;

    /// <summary>
    /// One generator under a name, for whoever wants to walk over all of them. Near, Middle and Far are
    /// the most triangles it may use at each level of detail.
    /// </summary>
    public readonly record struct Entry(string Name, string Group, Func<int, int, KitMesh> Make, int Near, int Middle, int Far);

    /// <summary>
    /// Digs the walls of a model into the ground: everything that stands on y = 0 is carried on down
    /// to <paramref name="depth"/> in its own material. A house on a slope needs it, or daylight shows
    /// under its lower side. Changes the mesh it is given and returns it.
    /// </summary>
    public static KitMesh WithFooting(KitMesh mesh, float depth)
    {
        int triangles = mesh.Indices.Count;
        for (int t = 0; t < triangles; t += 3)
            for (int k = 0; k < 3; k++)
            {
                uint ia = mesh.Indices[t + k], ib = mesh.Indices[t + (k + 1) % 3], ic = mesh.Indices[t + (k + 2) % 3];
                KitVertex a = mesh.Vertices[(int)ia], b = mesh.Vertices[(int)ib], c = mesh.Vertices[(int)ic];
                if (MathF.Abs(a.Position.Y) > 1e-3f || MathF.Abs(b.Position.Y) > 1e-3f || c.Position.Y < 0.01f) continue;
                Vector3 level = b.Position - a.Position, normal = Vector3.Cross(level, c.Position - a.Position);
                // Floors and the undersides of eaves do not stand on anything.
                if (MathF.Abs(Vector3.Normalize(normal).Y) > 0.7f) continue;

                // How the texture moves per metre downwards, read off the triangle itself.
                float s = Vector3.Dot(c.Position - a.Position, level) / level.LengthSquared();
                Vector2 foot = Vector2.Lerp(a.Uv, b.Uv, s), down = (foot - c.Uv) / c.Position.Y * depth;
                Vector3 drop = -Vector3.UnitY * depth;
                uint first = (uint)mesh.Vertices.Count;
                Vector3 na = Upright(a.Normal), nb = Upright(b.Normal);
                mesh.Vertices.Add(b with { Normal = nb });
                mesh.Vertices.Add(a with { Normal = na });
                mesh.Vertices.Add(a with { Position = a.Position + drop, Uv = a.Uv + down, Normal = na });
                mesh.Vertices.Add(b with { Position = b.Position + drop, Uv = b.Uv + down, Normal = nb });
                foreach (uint i in (ReadOnlySpan<uint>)[0, 1, 2, 0, 2, 3]) mesh.Indices.Add(first + i);
            }
        return mesh;

        static Vector3 Upright(Vector3 n) => Vector3.Normalize(new Vector3(n.X, 0, n.Z));
    }

    // ---- What a town is painted with --------------------------------------------------------------

    private static uint Choose(Rng rng, ReadOnlySpan<uint> from) => from[rng.NextInt(from.Length)];
    private static float Draw(Rng rng, float min, float max) => (float)rng.Range(min, max);
    private static bool Chance(Rng rng, float p) => rng.NextDouble() < p;

    /// <summary>Limewash, plain or tinted with what the ground gave: ochre, iron red, ash.</summary>
    private static uint Limewash(Rng rng) => Times(Choose(rng,
    [
        Rgb(1.00f, 0.99f, 0.96f), Rgb(1.00f, 0.99f, 0.96f), Rgb(1.00f, 0.95f, 0.84f), Rgb(0.98f, 0.93f, 0.80f),
        Rgb(0.98f, 0.85f, 0.60f), Rgb(0.97f, 0.79f, 0.68f), Rgb(0.88f, 0.88f, 0.86f), Rgb(0.90f, 0.70f, 0.52f), Rgb(0.84f, 0.88f, 0.76f)
    ]), Draw(rng, 0.94f, 1));

    /// <summary>Oak: tarred nearly black, oiled brown, or silvered by the weather.</summary>
    private static uint Oak(Rng rng) => Times(Choose(rng,
    [
        Rgb(0.50f, 0.42f, 0.37f), Rgb(0.56f, 0.46f, 0.40f), Rgb(0.78f, 0.64f, 0.52f), Rgb(0.66f, 0.52f, 0.42f), Rgb(0.92f, 0.90f, 0.88f), Rgb(0.80f, 0.44f, 0.33f)
    ]), Draw(rng, 0.92f, 1));

    /// <summary>Doors and shutters, where a household could afford a pot of paint.</summary>
    private static uint Paint(Rng rng) => Choose(rng,
    [
        White, White, Rgb(0.85f, 0.74f, 0.62f), Rgb(0.52f, 0.72f, 0.50f), Rgb(0.50f, 0.62f, 0.80f),
        Rgb(0.90f, 0.38f, 0.28f), Rgb(0.95f, 0.76f, 0.42f), Rgb(0.42f, 0.55f, 0.56f)
    ]);

    /// <summary>What the quarry of the place gives.</summary>
    private static uint Stone(Rng rng) => Times(Choose(rng,
    [
        White, White, Rgb(1.00f, 0.94f, 0.82f), Rgb(0.90f, 0.91f, 0.94f), Rgb(1.00f, 0.90f, 0.78f), Rgb(0.86f, 0.84f, 0.80f)
    ]), Draw(rng, 0.92f, 1));

    private static uint Tiles(Rng rng) => Times(Choose(rng,
    [
        White, Rgb(0.94f, 0.88f, 0.84f), Rgb(1.00f, 0.92f, 0.80f), Rgb(0.86f, 0.74f, 0.70f), Rgb(0.80f, 0.80f, 0.74f)
    ]), Draw(rng, 0.88f, 1));

    private static uint Reed(Rng rng) => Times(Choose(rng,
    [
        White, Rgb(1.00f, 0.95f, 0.84f), Rgb(0.84f, 0.82f, 0.80f), Rgb(0.80f, 0.82f, 0.70f)
    ]), Draw(rng, 0.86f, 1));

    /// <summary>Dyes that hold in sun and rain: madder, woad, weld, and undyed wool.</summary>
    private static uint Dye(Rng rng) => Choose(rng,
    [
        Rgb(0.78f, 0.22f, 0.18f), Rgb(0.26f, 0.36f, 0.62f), Rgb(0.90f, 0.72f, 0.28f), Rgb(0.36f, 0.52f, 0.30f), Rgb(0.95f, 0.92f, 0.84f), Rgb(0.60f, 0.30f, 0.20f)
    ]);

    private static readonly uint Wrought = Rgb(0.80f, 0.78f, 0.76f);
}
