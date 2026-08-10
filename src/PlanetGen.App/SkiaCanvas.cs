using System.Drawing.Imaging;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// CPU raster fallback: Skia draws into a BGRA bitmap, which GDI+ can wrap without copying, so
/// presenting is just a pointer hand-off.
///
/// This exists instead of SkiaSharp.Views.WindowsForms because that package only publishes its
/// .NET assets under net8.0-windows10.0.19041; on a plain net8.0-windows target NuGet silently
/// falls back to the net462 build and drags in OpenTK.
/// </summary>
public sealed class SkiaCanvas : SkiaCanvasBase
{
    private SKBitmap? _backing;

    public override string Backend => "CPU raster";
    public override bool IsGpuAccelerated => false;

    protected override void OnPaint(PaintEventArgs e)
    {
        int width = Width, height = Height;
        if (width <= 0 || height <= 0) return;

        if (_backing is null || _backing.Width != width || _backing.Height != height)
        {
            _backing?.Dispose();
            _backing = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        }

        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var surface = SKSurface.Create(info, _backing.GetPixels(), _backing.RowBytes))
        {
            if (surface is null) return;
            RaisePaintSurface(surface.Canvas, width, height);
            surface.Canvas.Flush();
        }

        using var gdi = new Bitmap(width, height, _backing.RowBytes,
                                   PixelFormat.Format32bppPArgb, _backing.GetPixels());
        e.Graphics.DrawImageUnscaled(gdi, 0, 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _backing?.Dispose();
        base.Dispose(disposing);
    }
}
