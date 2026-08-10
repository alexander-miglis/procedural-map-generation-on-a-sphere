using System.Text.Json;
using System.Text.Json.Serialization;
using PlanetGen.Core.Generation;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>A saved planet: generation settings plus the view they were tuned for.</summary>
public sealed class Preset
{
    public PlanetOptions Planet { get; set; } = new();
    public RenderOptions Render { get; set; } = new();

    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new SKColorConverter());
        return options;
    }

    public static void Save(string path, PlanetOptions planet, RenderOptions render)
        => File.WriteAllText(path, JsonSerializer.Serialize(
            new Preset { Planet = planet, Render = render }, JsonOptions));

    public static Preset Load(string path)
        => JsonSerializer.Deserialize<Preset>(File.ReadAllText(path), JsonOptions)
           ?? throw new InvalidDataException($"'{path}' is not a valid preset.");
}

internal sealed class SKColorConverter : JsonConverter<SKColor>
{
    public override SKColor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string s = (reader.GetString() ?? "#000000").TrimStart('#');
        if (s.Equals("none", StringComparison.OrdinalIgnoreCase)) return SKColors.Transparent;
        uint v = Convert.ToUInt32(s, 16);
        return s.Length == 8
            ? new SKColor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v)
            : new SKColor((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public override void Write(Utf8JsonWriter writer, SKColor value, JsonSerializerOptions options)
        => writer.WriteStringValue($"#{value.Red:X2}{value.Green:X2}{value.Blue:X2}{value.Alpha:X2}");
}
