using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// What each pass of a frame costs the graphics card. The card writes down the time as it gets to a mark, and that is
/// read a few frames later, when it is there. Only a probe wants to know about the very frame it has just drawn, and
/// can afford to wait for it.
/// </summary>
public sealed class FrameClock : IDisposable
{
    private const int Most = 28, Frames = 5;

    /// <summary>For what the processor does in between. The card may be done by then, and its waiting is not work.</summary>
    public const string Aside = "";

    private readonly GL _gl;
    private readonly uint[] _marks = new uint[Most * Frames];
    private readonly string[] _names = new string[Most * Frames];
    private readonly int[] _count = new int[Frames];
    private readonly Dictionary<string, (double Sum, int Count, double Most)> _spent = new();
    private int _frame, _read;

    /// <summary>Waits for the outcome at the end of every frame.</summary>
    public bool Waits { get; set; }

    /// <summary>Milliseconds the card has worked on the last frame that is known, and how many of those there have been.</summary>
    public double Last { get; private set; }
    public long Known { get; private set; }

    /// <summary>Called at every mark, for whoever wants to know what the processor does in between.</summary>
    public Action<string>? Passing { get; set; }

    public FrameClock(GL gl)
    {
        _gl = gl;
        gl.GenQueries((uint)_marks.Length, _marks.AsSpan());
    }

    /// <summary>Everything from here to the next mark counts as <paramref name="pass"/>.</summary>
    public void Mark(string pass)
    {
        Passing?.Invoke(pass);
        int slot = _frame % Frames;
        // The oldest has not been read yet: then this frame goes without.
        if (_frame - _read >= Frames || _count[slot] >= Most) return;
        int i = slot * Most + _count[slot]++;
        _names[i] = pass;
        _gl.QueryCounter(_marks[i], QueryCounterTarget.Timestamp);
    }

    /// <summary>The processor turns to something else; the card has nothing to do with it.</summary>
    public void Turn(string to) => Passing?.Invoke(to);

    public void EndFrame()
    {
        Mark(Aside);
        if (_frame - _read < Frames) _frame++;
        while (_read < _frame && Read(_read % Frames)) _read++;
        _count[_frame % Frames] = _frame - _read < Frames ? 0 : _count[_frame % Frames];
    }

    private bool Read(int slot)
    {
        int count = _count[slot], first = slot * Most;
        if (count == 0) return true;
        if (!Waits)
        {
            _gl.GetQueryObject(_marks[first + count - 1], QueryObjectParameterName.ResultAvailable, out int there);
            if (there == 0) return false;
        }
        ulong before = 0;
        double all = 0;
        for (int i = 0; i < count; i++)
        {
            _gl.GetQueryObject(_marks[first + i], QueryObjectParameterName.Result, out ulong at);
            if (i > 0 && _names[first + i - 1] is var name && name != Aside)
            {
                double ms = (at - before) / 1e6;
                var (sum, times, most) = _spent.GetValueOrDefault(name);
                _spent[name] = (sum + ms, times + 1, Math.Max(most, ms));
                all += ms;
            }
            before = at;
        }
        (Last, Known) = (all, Known + 1);
        return true;
    }

    /// <summary>Forgets what it has seen, such as the frames in which everything was still being made.</summary>
    public void Reset() => _spent.Clear();

    /// <summary>Of each pass the mean, and the most it took in any frame, milliseconds.</summary>
    public override string ToString() => string.Join(", ", _spent.Select(s => $"{s.Key} {s.Value.Sum / s.Value.Count:0.0} ({s.Value.Most:0.0})"));

    public void Dispose() => _gl.DeleteQueries((uint)_marks.Length, _marks.AsSpan());
}
