namespace PlanetGen.App;

/// <summary>
/// What somebody does all day, an hour and a few words a line, with a mark where they are now. It keeps up with the
/// clock by itself, until somebody scrolls: then it stays where it is for a while.
/// </summary>
internal sealed class DayList : ListBox
{
    private const int HourWidth = 46;
    private readonly List<(string Hour, string What)> _lines = new();
    private int _at = -1;
    private DateTime _scrolled;

    public DayList()
    {
        DrawMode = DrawMode.OwnerDrawVariable;
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
        TabStop = false;
        BackColor = Color.FromArgb(30, 33, 42);
        ForeColor = Color.FromArgb(206, 212, 224);
        DoubleBuffered = true;
    }

    /// <summary>Shows a day. Only what has changed is drawn anew.</summary>
    public void Tell(IReadOnlyList<(string Hour, string What)> lines, int at)
    {
        if (!_lines.SequenceEqual(lines))
        {
            _lines.Clear();
            _lines.AddRange(lines);
            Fill();
            (_at, _scrolled) = (-1, default);
        }
        if (at == _at) return;
        int before = _at;
        _at = at;
        if ((DateTime.UtcNow - _scrolled).TotalSeconds > 20) TopIndex = Math.Max(0, at - 2);
        foreach (int i in new[] { before, at })
            if (i >= 0 && i < Items.Count) Invalidate(GetItemRectangle(i));
    }

    /// <summary>How high it is with nothing to scroll.</summary>
    public int Whole => Enumerable.Range(0, Items.Count).Sum(GetItemHeight) + 2;

    private void Fill()
    {
        BeginUpdate();
        Items.Clear();
        foreach (var line in _lines) Items.Add(line.What);
        EndUpdate();
    }

    private int _wide;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // How many rows the words take is asked when a line comes in, and that may be before there is a width.
        if (Width == _wide) return;
        _wide = Width;
        int top = TopIndex;
        Fill();
        if (Items.Count > 0) TopIndex = Math.Clamp(top, 0, Items.Count - 1);
    }

    private const TextFormatFlags Wrapped = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left;

    protected override void OnMeasureItem(MeasureItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _lines.Count) return;
        int width = ClientSize.Width - HourWidth - 24;
        e.ItemHeight = Math.Min(250, TextRenderer.MeasureText(e.Graphics, _lines[e.Index].What, Font, new Size(width, 400), Wrapped).Height + 5);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _lines.Count) return;
        bool now = e.Index == _at;
        using (var back = new SolidBrush(now ? Color.FromArgb(66, 62, 48) : BackColor)) e.Graphics.FillRectangle(back, e.Bounds);
        Color ink = now ? Color.FromArgb(250, 238, 206) : e.Index < _at ? Color.FromArgb(140, 146, 160) : ForeColor;
        var (hour, what) = _lines[e.Index];
        TextRenderer.DrawText(e.Graphics, hour, Font, new Point(e.Bounds.X + 6, e.Bounds.Y + 2), ink, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(e.Graphics, what, Font, new Rectangle(e.Bounds.X + HourWidth, e.Bounds.Y + 2, ClientSize.Width - HourWidth - 6, e.Bounds.Height), ink, Wrapped);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        _scrolled = DateTime.UtcNow;
        base.OnMouseWheel(e);
    }

    protected override void WndProc(ref Message m)
    {
        const int vscroll = 0x115;
        if (m.Msg == vscroll) _scrolled = DateTime.UtcNow;
        base.WndProc(ref m);
    }
}
