using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The heights around the camera, read back from the graphics card without waiting for them.
///
/// The eye stands on the very ground that is drawn, which only the card knows. To ask it for one height and wait
/// for the answer means to wait for everything it still has to do, every frame. So this asks for a patch that is
/// wide enough to last until the answer comes, a frame or three later, and looks the height up in that.
/// </summary>
internal sealed class GroundEcho : IDisposable
{
    /// <summary>Texels per side. Of the finest level that is 48 m: a runner needs three seconds to get out of it.</summary>
    private const int Side = 96;

    private sealed class Letter
    {
        public uint Buffer;
        public IntPtr Fence;
        public Patch About;
    }

    /// <summary>What was asked for: a level, where its middle was, and which of its texels.</summary>
    private readonly record struct Patch(int Level, double MiddleE, double MiddleN, int X, int Y);

    private readonly GL _gl;
    private readonly Letter[] _letters = { new(), new(), new() };
    private readonly float[] _heights = new float[Side * Side];
    private Patch? _known;
    private int _next;

    public unsafe GroundEcho(GL gl)
    {
        _gl = gl;
        foreach (Letter l in _letters)
        {
            l.Buffer = gl.GenBuffer();
            gl.BindBuffer(BufferTargetARB.PixelPackBuffer, l.Buffer);
            gl.BufferData(BufferTargetARB.PixelPackBuffer, (nuint)(Side * Side * sizeof(float)), null, BufferUsageARB.StreamRead);
        }
        gl.BindBuffer(BufferTargetARB.PixelPackBuffer, 0);
    }

    /// <summary>What it knows is no longer so.</summary>
    public void Forget()
    {
        _known = null;
        foreach (Letter l in _letters) Drop(l);
    }

    /// <summary>The anchor of the pyramid has moved this far, and with it what everything is measured from.</summary>
    public void Shift(double east, double north)
    {
        Patch Moved(Patch p) => p with { MiddleE = p.MiddleE - east, MiddleN = p.MiddleN - north };
        if (_known is { } known) _known = Moved(known);
        foreach (Letter l in _letters) l.About = Moved(l.About);
    }

    private void Drop(Letter l)
    {
        if (l.Fence != IntPtr.Zero) _gl.DeleteSync(l.Fence);
        l.Fence = IntPtr.Zero;
    }

    /// <summary>
    /// Takes in what has come back, and asks for the texels around (<paramref name="u"/>, <paramref name="v"/>) of the
    /// level that is bound for reading.
    /// </summary>
    public unsafe void Ask(int level, double middleE, double middleN, double u, double v)
    {
        for (int i = 0; i < _letters.Length; i++)
        {
            Letter l = _letters[(_next + i) % _letters.Length];
            if (l.Fence == IntPtr.Zero) continue;
            // Without hurrying the card along: what it has not been sent yet it is better sent in one piece.
            if (_gl.ClientWaitSync(l.Fence, 0u, 0) is not (GLEnum.AlreadySignaled or GLEnum.ConditionSatisfied)) break;
            _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, l.Buffer);
            fixed (float* to = _heights) _gl.GetBufferSubData(BufferTargetARB.PixelPackBuffer, 0, (nuint)(Side * Side * sizeof(float)), to);
            _known = l.About;
            Drop(l);
        }

        Letter free = _letters[_next];
        if (free.Fence == IntPtr.Zero)
        {
            int x = Math.Clamp((int)Math.Round(u) - Side / 2, 0, HeightPyramid.Res - Side), y = Math.Clamp((int)Math.Round(v) - Side / 2, 0, HeightPyramid.Res - Side);
            _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, free.Buffer);
            _gl.ReadPixels(x, y, Side, Side, PixelFormat.Red, PixelType.Float, null);
            free.Fence = _gl.FenceSync(SyncCondition.SyncGpuCommandsComplete, SyncBehaviorFlags.None);
            free.About = new Patch(level, middleE, middleN, x, y);
            _next = (_next + 1) % _letters.Length;
        }
        _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, 0);
    }

    /// <summary>
    /// The height at an offset from the anchor of the pyramid, as the shaders read it, or null when that is not known here.
    /// Just after going up or down it is still that of another level, which is close enough for a few frames.
    /// </summary>
    public float? At(double east, double north)
    {
        if (_known is not { } p) return null;
        double ext = HeightPyramid.ExtentOf(p.Level);
        double u = ((east - p.MiddleE) / (2 * ext) + 0.5) * HeightPyramid.Res - 0.5 - p.X, v = ((north - p.MiddleN) / (2 * ext) + 0.5) * HeightPyramid.Res - 0.5 - p.Y;
        int x = (int)Math.Floor(u), y = (int)Math.Floor(v);
        if (x < 0 || y < 0 || x >= Side - 1 || y >= Side - 1) return null;
        double a = u - x, b = v - y;
        double H(int i, int j) => _heights[(y + j) * Side + x + i];
        return (float)((H(0, 0) * (1 - a) + H(1, 0) * a) * (1 - b) + (H(0, 1) * (1 - a) + H(1, 1) * a) * b);
    }

    public void Dispose()
    {
        foreach (Letter l in _letters)
        {
            Drop(l);
            _gl.DeleteBuffer(l.Buffer);
        }
    }
}
