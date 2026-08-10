using SkiaSharp;

namespace PlanetGen.App;

public sealed class SkiaPaintEventArgs : EventArgs
{
    public SkiaPaintEventArgs(SKCanvas canvas, int width, int height)
    {
        Canvas = canvas;
        Width = width;
        Height = height;
    }

    public SKCanvas Canvas { get; }
    public int Width { get; }
    public int Height { get; }
}

/// <summary>
/// A WinForms control that hands out a Skia canvas to draw on. Two implementations exist -- a CPU
/// raster one that always works, and a GPU one -- so the form can pick whichever is available
/// without caring which it got.
/// </summary>
public abstract class SkiaCanvasBase : Control
{
    public event EventHandler<SkiaPaintEventArgs>? PaintSurface;

    /// <summary>Short human-readable description of the backend, for the status bar.</summary>
    public abstract string Backend { get; }

    /// <summary>True when frames are rasterised by the graphics card.</summary>
    public abstract bool IsGpuAccelerated { get; }

    protected SkiaCanvasBase()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.UserPaint, true);
        SetStyle(ControlStyles.OptimizedDoubleBuffer, false); // we present a fully composed frame
        ResizeRedraw = true;
    }

    protected void RaisePaintSurface(SKCanvas canvas, int width, int height)
        => PaintSurface?.Invoke(this, new SkiaPaintEventArgs(canvas, width, height));

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Every pixel is written by OnPaint; erasing first would only cause flicker.
    }
}
