using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The vertex grid every clipmap level is drawn from: one square lattice in normalised [-1,1]
/// coordinates, plus two index sets over it -- the whole square, and the same square with its
/// middle quarter removed.
///
/// Only one level (the finest one still worth drawing) is a solid square. Every coarser level is a
/// hollow ring, because the square it would cover in the middle is already covered, at four times
/// the vertex density, by the level below it. That is what makes the budget flat: each level costs
/// the same ~100k triangles no matter how much ground it spans, so sixteen of them reach from
/// half-metre detail underfoot to several thousand kilometres without the count growing with range.
///
/// The two index sets share one vertex buffer, so the mesh is ~1.5 MB of static geometry uploaded
/// once and then drawn per level with nothing changing but uniforms.
/// </summary>
public sealed class ClipmapMesh : IDisposable
{
    /// <summary>
    /// Cells per side, per level. Half <see cref="HeightPyramid.Res"/>, so a vertex sits on every
    /// second texel. Raising it sharpens the geometry linearly and costs triangles quadratically:
    /// at 256 a triangle edge spans roughly 2.5 to 5 display pixels across the ring it is drawn
    /// for, which is where the silhouette stops reading as facets.
    /// </summary>
    public const int Grid = 256;

    private const int Side = Grid + 1;

    /// <summary>
    /// Grid steps over which the inner-boundary displacement fades out. The innermost vertex ring is
    /// pushed onto the finer level's actual border (see the shader's uInnerDelta); spreading that
    /// push over several rows keeps the displacement well under one cell so no cell can invert.
    /// </summary>
    private const int InnerBlend = 4;

    private readonly GL _gl;
    private readonly uint _vao, _vbo, _iboFull, _iboRing;

    public uint FullIndexCount { get; }
    public uint RingIndexCount { get; }

    public ClipmapMesh(GL gl)
    {
        _gl = gl;

        var vertices = new float[Side * Side * 3];
        int v = 0;
        for (int iy = 0; iy < Side; iy++)
        {
            for (int ix = 0; ix < Side; ix++)
            {
                vertices[v++] = (ix - Grid / 2) / (float)(Grid / 2);
                vertices[v++] = (iy - Grid / 2) / (float)(Grid / 2);
                vertices[v++] = InnerWeight(ix, iy);
            }
        }

        var full = new List<uint>(Grid * Grid * 6);
        var ring = new List<uint>(Grid * Grid * 6);
        int lo = Grid / 4, hi = 3 * Grid / 4;    // the hole spans vertex indices [lo, hi]
        var quad = new uint[6];
        for (int iy = 0; iy < Grid; iy++)
        {
            for (int ix = 0; ix < Grid; ix++)
            {
                uint a = (uint)(iy * Side + ix);
                uint b = a + 1;
                uint c = a + Side;
                uint d = c + 1;

                // Alternate the diagonal so the triangulation carries no preferred direction; a
                // uniform diagonal prints a visible grain across smooth slopes.
                if (((ix + iy) & 1) == 0)
                {
                    quad[0] = a; quad[1] = b; quad[2] = d;
                    quad[3] = a; quad[4] = d; quad[5] = c;
                }
                else
                {
                    quad[0] = a; quad[1] = b; quad[2] = c;
                    quad[3] = b; quad[4] = d; quad[5] = c;
                }

                full.AddRange(quad);
                bool insideHole = ix >= lo && ix + 1 <= hi && iy >= lo && iy + 1 <= hi;
                if (!insideHole) ring.AddRange(quad);
            }
        }

        FullIndexCount = (uint)full.Count;
        RingIndexCount = (uint)ring.Count;

        _vao = gl.GenVertexArray();
        gl.BindVertexArray(_vao);

        _vbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        unsafe
        {
            fixed (float* p = vertices)
                gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)),
                              p, BufferUsageARB.StaticDraw);

            gl.EnableVertexAttribArray(0);
            gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);
            gl.EnableVertexAttribArray(1);
            gl.VertexAttribPointer(1, 1, VertexAttribPointerType.Float, false, 3 * sizeof(float),
                                   (void*)(2 * sizeof(float)));

            _iboFull = Upload(gl, full);
            _iboRing = Upload(gl, ring);
        }

        gl.BindVertexArray(0);
    }

    private static unsafe uint Upload(GL gl, List<uint> indices)
    {
        uint ibo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, ibo);
        var array = indices.ToArray();
        fixed (uint* p = array)
            gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(array.Length * sizeof(uint)),
                          p, BufferUsageARB.StaticDraw);
        return ibo;
    }

    /// <summary>
    /// How strongly a vertex follows the inner-boundary displacement: 1 on the ring's inner edge,
    /// tapering to 0 a few rows out, and 0 everywhere inside the hole (those vertices exist in the
    /// buffer but only the solid-square index set uses them, where the displacement is zero).
    /// </summary>
    private static float InnerWeight(int ix, int iy)
    {
        int u = Math.Max(Math.Abs(ix - Grid / 2), Math.Abs(iy - Grid / 2));
        int inner = Grid / 4;
        if (u < inner) return 0f;
        return Math.Clamp(1f - (u - inner) / (float)InnerBlend, 0f, 1f);
    }

    /// <summary>Draws one level: the solid square when <paramref name="solid"/>, else the ring.</summary>
    public void Draw(bool solid)
    {
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, solid ? _iboFull : _iboRing);
        unsafe
        {
            _gl.DrawElements(PrimitiveType.Triangles, solid ? FullIndexCount : RingIndexCount,
                             DrawElementsType.UnsignedInt, (void*)0);
        }
    }

    public void Dispose()
    {
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_iboFull);
        _gl.DeleteBuffer(_iboRing);
        _gl.DeleteVertexArray(_vao);
    }
}
