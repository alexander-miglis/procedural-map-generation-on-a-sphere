using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// Opens picture files, from any number of threads at once.
/// </summary>
/// <remarks>
/// Not by handing SkiaSharp the path. It then wraps the file in a stream, which the WebP decoder frees while
/// SkiaSharp still believes it to be there. A stream opened by another thread in that moment can get the same
/// address, and SkiaSharp frees that one in place of the first: memory in use is given away, and the program
/// falls over some time later, somewhere else. From memory there is no stream to lose, and it is as fast.
/// </remarks>
internal static class PictureFile
{
    /// <summary>The file ready to be decoded, or null if it is not a picture.</summary>
    public static SKCodec? Open(string path)
    {
        using SKData data = SKData.CreateCopy(File.ReadAllBytes(path));
        return SKCodec.Create(data);
    }

    /// <summary>The picture in whatever layout suits the file, or null if it is not a picture.</summary>
    public static SKBitmap? Decode(string path)
    {
        using SKCodec? codec = Open(path);
        return codec is null ? null : SKBitmap.Decode(codec);
    }
}
