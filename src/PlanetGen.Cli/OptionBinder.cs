using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using SkiaSharp;

namespace PlanetGen.Cli;

/// <summary>
/// Exposes every public settable property of the option objects as a <c>--kebab-case</c> switch,
/// so the CLI never drifts out of sync with the generator. Help text is pulled from the XML
/// documentation emitted alongside the assemblies.
/// </summary>
public sealed class OptionBinder
{
    public sealed record Entry(string Name, PropertyInfo Property, object Target, string Group, string Help);

    private readonly Dictionary<string, Entry> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Entry> _entries = new();

    public IReadOnlyList<Entry> Entries => _entries;

    public void Add(object target, string group)
    {
        var docs = XmlDocs.For(target.GetType().Assembly);
        foreach (var property in target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite || !property.CanRead) continue;
            if (!IsSupported(property.PropertyType)) continue;

            string name = ToKebab(property.Name);
            if (_byName.ContainsKey(name))
                throw new InvalidOperationException($"Duplicate option name '{name}'.");

            string help = docs.Summary($"P:{property.DeclaringType!.FullName}.{property.Name}");
            var entry = new Entry(name, property, target, group, help);
            _byName[name] = entry;
            _entries.Add(entry);
        }
    }

    private static bool IsSupported(Type t)
        => t == typeof(int) || t == typeof(double) || t == typeof(bool)
        || t == typeof(string) || t.IsEnum || t == typeof(SKColor);

    public bool TrySet(string name, string? value, out string error)
    {
        error = "";
        if (!_byName.TryGetValue(name, out var entry))
        {
            error = $"unknown option '--{name}'";
            return false;
        }

        Type t = entry.Property.PropertyType;
        try
        {
            object parsed;
            if (t == typeof(bool))
            {
                // Bare "--show-rivers" means true; "--show-rivers false" turns it off.
                parsed = value is null || value.Length == 0 || bool.Parse(value);
            }
            else if (value is null)
            {
                error = $"option '--{name}' needs a value";
                return false;
            }
            else if (t == typeof(int)) parsed = int.Parse(value, CultureInfo.InvariantCulture);
            else if (t == typeof(double)) parsed = double.Parse(value, CultureInfo.InvariantCulture);
            else if (t == typeof(string)) parsed = value;
            else if (t.IsEnum) parsed = Enum.Parse(t, value, ignoreCase: true);
            else if (t == typeof(SKColor)) parsed = ParseColor(value);
            else { error = $"unsupported option type {t.Name}"; return false; }

            entry.Property.SetValue(entry.Target, parsed);
            return true;
        }
        catch (Exception ex)
        {
            error = $"could not parse '{value}' for --{name}: {ex.Message}";
            return false;
        }
    }

    public bool Knows(string name) => _byName.ContainsKey(name);

    private static SKColor ParseColor(string value)
    {
        string v = value.TrimStart('#');
        if (v.Equals("none", StringComparison.OrdinalIgnoreCase) ||
            v.Equals("transparent", StringComparison.OrdinalIgnoreCase))
            return SKColors.Transparent;

        if (v.Length == 6 && uint.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            return new SKColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        if (v.Length == 8 && uint.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgba))
            return new SKColor((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

        throw new FormatException("expected #RRGGBB, #RRGGBBAA or 'none'");
    }

    public static string ToKebab(string name)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0) sb.Append('-');
                sb.Append(char.ToLowerInvariant(c));
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public string Describe(Entry entry)
    {
        object? value = entry.Property.GetValue(entry.Target);
        string shown = value switch
        {
            SKColor c => c.Alpha == 0 ? "none" : $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}",
            double d => d.ToString("0.####", CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            null => "",
            _ => value.ToString() ?? ""
        };

        Type t = entry.Property.PropertyType;
        string type = t.IsEnum ? string.Join("|", Enum.GetNames(t)) : t.Name.ToLowerInvariant();
        return $"  --{entry.Name,-28} {type,-22} [{shown}]  {entry.Help}";
    }
}

/// <summary>Reads &lt;summary&gt; text out of the XML documentation file next to an assembly.</summary>
internal sealed class XmlDocs
{
    private static readonly Dictionary<Assembly, XmlDocs> Cache = new();
    private readonly Dictionary<string, string> _summaries = new(StringComparer.Ordinal);

    public static XmlDocs For(Assembly assembly)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(assembly, out var cached)) return cached;
            var docs = new XmlDocs(assembly);
            Cache[assembly] = docs;
            return docs;
        }
    }

    private XmlDocs(Assembly assembly)
    {
        try
        {
            string path = Path.ChangeExtension(assembly.Location, ".xml");
            if (!File.Exists(path)) return;
            foreach (var member in XDocument.Load(path).Descendants("member"))
            {
                string? name = member.Attribute("name")?.Value;
                var summary = member.Element("summary");
                if (name is null || summary is null) continue;
                _summaries[name] = string.Join(' ',
                    summary.Value.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                 .Select(l => l.Trim())).Trim();
            }
        }
        catch
        {
            // Help text is a nicety; never let a missing or malformed XML file break the tool.
        }
    }

    public string Summary(string key) => _summaries.TryGetValue(key, out string? s) ? s : "";
}
