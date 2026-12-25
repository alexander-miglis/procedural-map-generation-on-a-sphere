using System.ComponentModel;
using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// Skia rendering on the graphics card. A WGL context is created directly on this control's device
/// context, Silk.NET binds the GL entry points, and Skia's Ganesh GL backend draws into the
/// window's default framebuffer.
///
/// This matters most at high resolution: the cost of a frame is dominated by rasterising and
/// antialiasing several million pixels, which is exactly what a GPU is for. Construction is
/// allowed to fail (remote sessions, no driver, software-only GL) -- callers fall back to
/// <see cref="SkiaCanvas"/>.
/// </summary>
public sealed class GpuSkiaCanvas : SkiaCanvasBase
{
    private const uint GL_RGBA8 = 0x8058;
    private const int CS_OWNDC = 0x0020;

    private IntPtr _deviceContext;
    private IntPtr _glContext;
    private GL? _gl;
    private GRContext? _grContext;
    private GRGlInterface? _glInterface;
    private string _renderer = "unknown";
    private int _stencilBits;
    private int _sampleCount;

    public override string Backend => $"GPU ({_renderer})";
    public override bool IsGpuAccelerated => _grContext != null;

    /// <summary>The GL bindings for this context, for renderers that bypass Skia entirely.</summary>
    public GL? RawGl => _gl;

    /// <summary>
    /// When set, gets first claim on every frame: return true to present a frame drawn with raw GL
    /// calls (no Skia involved), false to fall through to the normal Skia path. This is how the
    /// terrain renderer escapes SkSL's program-size budget. What does draw calls <see cref="TakeOver"/> first.
    /// </summary>
    // Wired up in code at runtime, never from a designer; the attributes keep the WinForms
    // serialization analyser (WFO1000, an error since .NET 10) off settable control properties.
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<GL, int, int, bool>? RawFrame { get; set; }

    /// <summary>When set, the next raw frame is saved to this PNG path before being presented.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? CaptureNextFrameTo { get; set; }

    /// <summary>Skia's GL state cache is stale after raw GL calls; reset before the next Skia frame.</summary>
    private bool _skiaStateDirty;

    /// <summary>
    /// CS_OWNDC gives the window a permanent device context, so the HDC the GL context was made
    /// current against stays valid for the control's lifetime.
    /// </summary>
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= CS_OWNDC;
            return cp;
        }
    }

    /// <summary>
    /// Starts over with a new context. A context knows only the shaders that had been compiled when it was
    /// made; what another has had compiled since, it would have compiled again. Everything that was made
    /// with the old one is gone.
    /// </summary>
    public bool Renew()
    {
        ReleaseGpu();
        return TryInitialize();
    }

    /// <summary>Attempts to bring up a GPU context. Returns false if the machine cannot provide one.</summary>
    public bool TryInitialize()
    {
        if (_grContext != null) return true;
        if (!IsHandleCreated) return false;

        try
        {
            _deviceContext = GetDC(Handle);
            if (_deviceContext == IntPtr.Zero) return false;

            var descriptor = new PixelFormatDescriptor
            {
                nSize = (ushort)Marshal.SizeOf<PixelFormatDescriptor>(),
                nVersion = 1,
                dwFlags = PFD_DRAW_TO_WINDOW | PFD_SUPPORT_OPENGL | PFD_DOUBLEBUFFER,
                iPixelType = PFD_TYPE_RGBA,
                cColorBits = 32,
                cDepthBits = 0,
                cStencilBits = 8, // Skia needs a stencil buffer for clipping and path fills
                iLayerType = PFD_MAIN_PLANE
            };

            int format = ChoosePixelFormat(_deviceContext, ref descriptor);
            if (format == 0 || !SetPixelFormat(_deviceContext, format, ref descriptor)) return Fail();

            // ChoosePixelFormat picks the closest match, not necessarily what was asked for, and
            // Skia needs the real stencil depth of the framebuffer it is handed.
            var chosen = default(PixelFormatDescriptor);
            chosen.nSize = (ushort)Marshal.SizeOf<PixelFormatDescriptor>();
            chosen.nVersion = 1;
            _stencilBits = DescribePixelFormat(_deviceContext, format, chosen.nSize, ref chosen) != 0
                ? chosen.cStencilBits
                : descriptor.cStencilBits;
            _sampleCount = 0; // no multisample format requested; Skia antialiases analytically

            _glContext = wglCreateContext(_deviceContext);
            if (_glContext == IntPtr.Zero) return Fail();
            if (!wglMakeCurrent(_deviceContext, _glContext)) return Fail();

            _gl = GL.GetApi(new LamdaNativeContext(ResolveGlFunction));
            _renderer = _gl.GetStringS(StringName.Renderer) ?? "unknown";

            // Pictures in a row are paced by Draw. The driver's own way of waiting for the screen costs a window
            // every second picture, however quickly they are made.
            IntPtr swapInterval = ResolveGlFunction("wglSwapIntervalEXT");
            if (swapInterval != IntPtr.Zero)
                Marshal.GetDelegateForFunctionPointer<WglSwapInterval>(swapInterval)(0);

            _glInterface = GRGlInterface.Create(name => ResolveGlFunction(name));
            _grContext = _glInterface != null
                ? GRContext.CreateGl(_glInterface)
                : GRContext.CreateGl();

            if (_grContext == null) return Fail();

            // A software renderer buys nothing over our own raster path and is often slower.
            if (_renderer.Contains("GDI", StringComparison.OrdinalIgnoreCase) ||
                _renderer.Contains("software", StringComparison.OrdinalIgnoreCase))
                return Fail();

            return true;
        }
        catch (Exception)
        {
            return Fail();
        }
    }

    private bool Fail()
    {
        ReleaseGpu();
        return false;
    }

    private static IntPtr ResolveGlFunction(string name)
    {
        IntPtr address = wglGetProcAddress(name);
        if (address != IntPtr.Zero) return address;

        // Core 1.1 entry points live in opengl32 itself and are not returned by wglGetProcAddress.
        IntPtr module = GetModuleHandle("opengl32.dll");
        return module == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(module, name);
    }

    private readonly ScreenBeat _beat = new();
    private IntPtr _drawn, _drawnBefore;
    private long _shown;

    /// <summary>
    /// Draws one of a row of pictures, and returns when the screen goes on to the next: once for every time that it
    /// is refreshed, and no more often than that.
    /// </summary>
    public void DrawPaced()
    {
        Invalidate();
        Update();
        if (!_beat.Wait(Handle) && DwmFlush() != 0)
        {
            // Nobody to follow, as over a remote connection.
            double left = 15 - System.Diagnostics.Stopwatch.GetElapsedTime(_shown).TotalMilliseconds;
            if (left > 0) Thread.Sleep((int)left + 1);
        }
        _shown = System.Diagnostics.Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Waits until the graphics card has at most one picture to do besides the one that is about to be made. Left to
    /// itself the driver takes on three, and then the mouse is that far ahead of what one sees.
    /// </summary>
    private void KeepUp()
    {
        if (_drawnBefore == IntPtr.Zero) return;
        _gl!.ClientWaitSync(_drawnBefore, SyncObjectMask.Bit, 200_000_000);
        _gl.DeleteSync(_drawnBefore);
        _drawnBefore = IntPtr.Zero;
    }

    private void Present()
    {
        SwapBuffers(_deviceContext);
        if (_drawnBefore != IntPtr.Zero) _gl!.DeleteSync(_drawnBefore);
        _drawnBefore = _drawn;
        _drawn = _gl!.FenceSync(SyncCondition.SyncGpuCommandsComplete, SyncBehaviorFlags.None);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int width = Width, height = Height;
        if (width <= 0 || height <= 0) return;

        if (_grContext == null || _gl == null)
        {
            e.Graphics.Clear(Color.FromArgb(18, 20, 26));
            return;
        }

        wglMakeCurrent(_deviceContext, _glContext);
        KeepUp();
        _gl.Viewport(0, 0, (uint)width, (uint)height);

        if (RawFrame != null && RawFrame(_gl, width, height))
        {
            if (CaptureNextFrameTo is { } path)
            {
                CaptureNextFrameTo = null;
                SaveFramebuffer(path, width, height);
            }
            Present();
            _skiaStateDirty = true;
            return;
        }

        if (_skiaStateDirty)
        {
            _grContext.ResetContext();
            _skiaStateDirty = false;
        }

        // fboId 0 is the window's own framebuffer.
        var glInfo = new GRGlFramebufferInfo(0, GL_RGBA8);
        using var target = new GRBackendRenderTarget(width, height, _sampleCount, _stencilBits, glInfo);
        using var surface = SKSurface.Create(_grContext, target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);

        if (surface is null)
        {
            e.Graphics.Clear(Color.FromArgb(18, 20, 26));
            return;
        }

        RaisePaintSurface(surface.Canvas, width, height);

        surface.Canvas.Flush();
        _grContext.Flush();
        Present();
        _skiaDrew = true;
    }

    private bool _skiaDrew;

    /// <summary>
    /// Puts back what Skia has changed, to what it is in a new context, which is what everyone else who draws
    /// here expects: it leaves a sampler on the first texture unit, blending and point sizes on and dithering
    /// off. This matters more than it seems to. The driver makes a program anew when it is first used under
    /// other settings, and after a few words from Skia that took the two largest programs 8 to 18 seconds.
    ///
    /// Only for a frame that is not Skia's: to change all this between two of Skia's own makes the window wait
    /// for whatever the driver is making on another thread.
    /// </summary>
    public void TakeOver()
    {
        if (!_skiaDrew || _gl is not { } gl) return;
        for (uint unit = 0; unit < SkiaUnits; unit++) gl.BindSampler(unit, 0);
        gl.Enable(EnableCap.Dither);
        gl.Disable(EnableCap.Blend);
        gl.Disable(EnableCap.ProgramPointSize);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
        gl.UseProgram(0);
        _skiaDrew = false;
        _skiaStateDirty = true; // Skia remembers what it had set, and has to be told.
    }

    /// <summary>More texture units than Skia ever uses.</summary>
    private const uint SkiaUnits = 32;

    private unsafe void SaveFramebuffer(string path, int width, int height)
    {
        if (_gl is null) return;
        var pixels = new byte[width * height * 4];
        fixed (byte* p = pixels)
            _gl.ReadPixels(0, 0, (uint)width, (uint)height, GLEnum.Rgba, GLEnum.UnsignedByte, p);

        // GL reads bottom-up; flip into a top-down bitmap.
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        byte* dst0 = (byte*)bitmap.GetPixels();
        for (int y = 0; y < height; y++)
            pixels.AsSpan((height - 1 - y) * width * 4, width * 4)
                  .CopyTo(new Span<byte>(dst0 + y * width * 4, width * 4));

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        data.SaveTo(stream);
    }

    private void ReleaseGpu()
    {
        _grContext?.Dispose();
        _grContext = null;
        _glInterface?.Dispose();
        _glInterface = null;
        _drawn = _drawnBefore = IntPtr.Zero; // They go with the context.
        _gl?.Dispose();
        _gl = null;

        if (_glContext != IntPtr.Zero)
        {
            wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
            wglDeleteContext(_glContext);
            _glContext = IntPtr.Zero;
        }

        if (_deviceContext != IntPtr.Zero)
        {
            // With CS_OWNDC the DC belongs to the window, but releasing is harmless and correct
            // for the non-OWNDC case.
            ReleaseDC(Handle, _deviceContext);
            _deviceContext = IntPtr.Zero;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ReleaseGpu();
            _beat.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---------------------------------------------------------------- interop

    private const uint PFD_DOUBLEBUFFER = 0x00000001;
    private const uint PFD_DRAW_TO_WINDOW = 0x00000004;
    private const uint PFD_SUPPORT_OPENGL = 0x00000020;
    private const byte PFD_TYPE_RGBA = 0;
    private const byte PFD_MAIN_PLANE = 0;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate bool WglSwapInterval(int interval);

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormatDescriptor
    {
        public ushort nSize;
        public ushort nVersion;
        public uint dwFlags;
        public byte iPixelType;
        public byte cColorBits;
        public byte cRedBits, cRedShift;
        public byte cGreenBits, cGreenShift;
        public byte cBlueBits, cBlueShift;
        public byte cAlphaBits, cAlphaShift;
        public byte cAccumBits;
        public byte cAccumRedBits, cAccumGreenBits, cAccumBlueBits, cAccumAlphaBits;
        public byte cDepthBits;
        public byte cStencilBits;
        public byte cAuxBuffers;
        public byte iLayerType;
        public byte bReserved;
        public uint dwLayerMask;
        public uint dwVisibleMask;
        public uint dwDamageMask;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("dwmapi.dll")] private static extern int DwmFlush();

    [DllImport("gdi32.dll")] private static extern int ChoosePixelFormat(IntPtr hdc, ref PixelFormatDescriptor pfd);
    [DllImport("gdi32.dll")] private static extern bool SetPixelFormat(IntPtr hdc, int format, ref PixelFormatDescriptor pfd);
    [DllImport("gdi32.dll")] private static extern bool SwapBuffers(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern int DescribePixelFormat(IntPtr hdc, int format, uint bytes, ref PixelFormatDescriptor pfd);

    [DllImport("opengl32.dll")] private static extern IntPtr wglCreateContext(IntPtr hdc);
    [DllImport("opengl32.dll")] private static extern bool wglMakeCurrent(IntPtr hdc, IntPtr hglrc);
    [DllImport("opengl32.dll")] private static extern bool wglDeleteContext(IntPtr hglrc);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr wglGetProcAddress(string name);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr GetProcAddress(IntPtr module, string name);
}
