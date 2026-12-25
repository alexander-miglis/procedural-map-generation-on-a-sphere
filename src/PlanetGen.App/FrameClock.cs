using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// What each pass of a frame costs the graphics card. Off by default: reading the result back waits
/// for the card, which a probe can afford and a game cannot.
/// </summary>
public sealed class FrameClock : IDisposable
{
    private const int Most = 24;
    private readonly GL _gl;
    private readonly uint[] _marks = new uint[Most];
    private readonly string[] _names = new string[Most];
    private readonly Dictionary<string, (double Sum, int Count)> _spent = new();
    private int _next;

    public bool On { get; set; }

    public FrameClock(GL gl)
    {
        _gl = gl;
        gl.GenQueries(Most, _marks.AsSpan());
    }

    /// <summary>Everything from here to the next mark counts as <paramref name="pass"/>.</summary>
    public void Mark(string pass)
    {
        if (!On || _next >= Most) return;
        _names[_next] = pass;
        _gl.QueryCounter(_marks[_next++], QueryCounterTarget.Timestamp);
    }

    public void EndFrame()
    {
        if (!On || _next == 0) return;
        Mark("");
        ulong before = 0;
        for (int i = 0; i < _next; i++)
        {
            _gl.GetQueryObject(_marks[i], QueryObjectParameterName.Result, out ulong at);
            if (i > 0)
            {
                var (sum, count) = _spent.GetValueOrDefault(_names[i - 1]);
                _spent[_names[i - 1]] = (sum + (at - before) / 1e6, count + 1);
            }
            before = at;
        }
        _next = 0;
    }

    /// <summary>Forgets what it has seen, such as the frames in which everything was still being made.</summary>
    public void Reset() => _spent.Clear();

    public override string ToString() => string.Join(", ", _spent.Select(s => $"{s.Key} {s.Value.Sum / s.Value.Count:0.0}"));

    public void Dispose() => _gl.DeleteQueries(Most, _marks.AsSpan());
}
