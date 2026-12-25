using System.Globalization;

namespace PlanetGen.App;

/// <summary>
/// Builds the stack of labelled sliders, checkboxes and drop-downs on the right of the window.
/// Each control reports whether changing it needs a full regeneration or only a redraw.
/// </summary>
public sealed class ControlPanel
{
    public const int RowWidth = 296;

    private static readonly Color PanelBack = Color.FromArgb(28, 30, 38);
    private static readonly Color PanelText = Color.FromArgb(226, 230, 240);
    private static readonly Color MutedText = Color.FromArgb(150, 158, 176);
    private static readonly Color Accent = Color.FromArgb(120, 170, 255);

    private readonly FlowLayoutPanel _flow;
    private readonly List<Action> _refreshers = new();

    public ControlPanel(Control host)
    {
        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = PanelBack,
            Padding = new Padding(8, 8, 8, 8)
        };

        _flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = PanelBack
        };

        scroll.Controls.Add(_flow);
        host.Controls.Add(scroll);
    }

    /// <summary>Re-reads every control's value from its backing option. Call after loading a preset.</summary>
    public void RefreshAll()
    {
        foreach (var refresh in _refreshers) refresh();
    }

    public void Section(string title)
    {
        var label = new Label
        {
            Text = title.ToUpperInvariant(),
            ForeColor = Accent,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            AutoSize = false,
            Width = RowWidth,
            Height = 26,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(2, 12, 2, 2)
        };
        _flow.Controls.Add(label);
    }

    public void Note(string text)
    {
        int lines = text.Count(c => c == '\n') + 1;
        var label = new Label
        {
            Text = text,
            ForeColor = MutedText,
            Font = new Font("Segoe UI", 8f),
            AutoSize = false,
            Width = RowWidth,
            Height = 2 + 15 * lines,
            Margin = new Padding(2, 0, 2, 4)
        };
        _flow.Controls.Add(label);
    }

    /// <summary>A continuous slider. <paramref name="get"/>/<paramref name="set"/> bind it to an option.</summary>
    public void Slider(string label, double min, double max, Func<double> get, Action<double> set,
                       Action onChanged, string format = "0.###", bool logarithmic = false)
    {
        const int steps = 1000;

        double ToSlider(double value)
        {
            if (!logarithmic) return (value - min) / (max - min) * steps;
            double lo = Math.Log(min), hi = Math.Log(max);
            return (Math.Log(Math.Clamp(value, min, max)) - lo) / (hi - lo) * steps;
        }

        double FromSlider(int position)
        {
            if (!logarithmic) return min + (max - min) * position / steps;
            double lo = Math.Log(min), hi = Math.Log(max);
            return Math.Exp(lo + (hi - lo) * position / steps);
        }

        var caption = new Label
        {
            ForeColor = PanelText,
            Font = new Font("Segoe UI", 8.25f),
            AutoSize = false,
            Width = RowWidth,
            Height = 16,
            Margin = new Padding(2, 4, 2, 0)
        };

        var track = new TrackBar
        {
            Minimum = 0,
            Maximum = steps,
            TickStyle = TickStyle.None,
            Width = RowWidth,
            Height = 30,
            Margin = new Padding(0, 0, 0, 0)
        };

        bool updating = false;

        void Sync()
        {
            updating = true;
            double value = get();
            caption.Text = $"{label}   {value.ToString(format, CultureInfo.InvariantCulture)}";
            track.Value = Math.Clamp((int)Math.Round(ToSlider(value)), 0, steps);
            updating = false;
        }

        track.ValueChanged += (_, _) =>
        {
            if (updating) return;
            double value = FromSlider(track.Value);
            set(value);
            caption.Text = $"{label}   {value.ToString(format, CultureInfo.InvariantCulture)}";
            onChanged();
        };

        Sync();
        _refreshers.Add(Sync);
        _flow.Controls.Add(caption);
        _flow.Controls.Add(track);
    }

    /// <summary>An integer slider. Set <paramref name="logarithmic"/> for wide ranges like point counts.</summary>
    public void IntSlider(string label, int min, int max, Func<int> get, Action<int> set,
                          Action onChanged, bool logarithmic = false)
    {
        const int steps = 1000;

        double ToSlider(int value)
        {
            if (!logarithmic) return (double)(value - min) / (max - min) * steps;
            double lo = Math.Log(min), hi = Math.Log(max);
            return (Math.Log(Math.Clamp(value, min, max)) - lo) / (hi - lo) * steps;
        }

        int FromSlider(int position)
        {
            if (!logarithmic) return (int)Math.Round(min + (double)(max - min) * position / steps);
            double lo = Math.Log(min), hi = Math.Log(max);
            return (int)Math.Round(Math.Exp(lo + (hi - lo) * position / steps));
        }

        var caption = new Label
        {
            ForeColor = PanelText,
            Font = new Font("Segoe UI", 8.25f),
            AutoSize = false,
            Width = RowWidth,
            Height = 16,
            Margin = new Padding(2, 4, 2, 0)
        };

        var track = new TrackBar
        {
            Minimum = 0,
            Maximum = steps,
            TickStyle = TickStyle.None,
            Width = RowWidth,
            Height = 30
        };

        bool updating = false;

        void Sync()
        {
            updating = true;
            caption.Text = $"{label}   {get():N0}";
            track.Value = Math.Clamp((int)Math.Round(ToSlider(get())), 0, steps);
            updating = false;
        }

        track.ValueChanged += (_, _) =>
        {
            if (updating) return;
            int value = FromSlider(track.Value);
            set(value);
            caption.Text = $"{label}   {value:N0}";
            onChanged();
        };

        Sync();
        _refreshers.Add(Sync);
        _flow.Controls.Add(caption);
        _flow.Controls.Add(track);
    }

    public void Check(string label, Func<bool> get, Action<bool> set, Action onChanged)
    {
        var box = new CheckBox
        {
            Text = label,
            ForeColor = PanelText,
            Font = new Font("Segoe UI", 8.75f),
            AutoSize = false,
            Width = RowWidth,
            Height = 22,
            Margin = new Padding(2, 1, 2, 1)
        };

        bool updating = false;
        void Sync() { updating = true; box.Checked = get(); updating = false; }

        box.CheckedChanged += (_, _) =>
        {
            if (updating) return;
            set(box.Checked);
            onChanged();
        };

        Sync();
        _refreshers.Add(Sync);
        _flow.Controls.Add(box);
    }

    /// <summary>"OnLand" as people write it: "On land".</summary>
    private static string Words(string name)
        => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1]) ? " " + char.ToLowerInvariant(c) : c.ToString()));

    public void Choice<T>(string label, Func<T> get, Action<T> set, Action onChanged) where T : struct, Enum
    {
        var caption = new Label
        {
            Text = label,
            ForeColor = PanelText,
            Font = new Font("Segoe UI", 8.25f),
            AutoSize = false,
            Width = RowWidth,
            Height = 16,
            Margin = new Padding(2, 6, 2, 0)
        };

        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = RowWidth,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.75f),
            Margin = new Padding(2, 0, 2, 2)
        };
        combo.FormattingEnabled = true;
        combo.Format += (_, e) => e.Value = Words(e.ListItem?.ToString() ?? "");
        foreach (T value in Enum.GetValues<T>()) combo.Items.Add(value);

        bool updating = false;
        void Sync() { updating = true; combo.SelectedItem = get(); updating = false; }

        combo.SelectedIndexChanged += (_, _) =>
        {
            if (updating) return;
            if (combo.SelectedItem is T value) { set(value); onChanged(); }
        };

        Sync();
        _refreshers.Add(Sync);
        _flow.Controls.Add(caption);
        _flow.Controls.Add(combo);
    }

    /// <summary>A drop-down whose contents the caller fills. <paramref name="chosen"/> runs when somebody picks from it.</summary>
    public ComboBox Picker(Action chosen)
    {
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = RowWidth,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.75f),
            MaxDropDownItems = 24,
            Margin = new Padding(2, 2, 2, 2)
        };
        // Committed is by hand only: filling the list does not send anybody anywhere.
        combo.SelectionChangeCommitted += (_, _) => chosen();
        _flow.Controls.Add(combo);
        return combo;
    }

    /// <summary>A list whose contents the caller fills. <paramref name="chosen"/> runs with the number of the line clicked on.</summary>
    public ListBox List(int height, Action<int> chosen)
    {
        var list = new ListBox
        {
            Width = RowWidth,
            Height = height,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(22, 24, 31),
            ForeColor = PanelText,
            Font = new Font("Segoe UI", 8.25f),
            HorizontalScrollbar = true,
            IntegralHeight = false,
            Margin = new Padding(2, 4, 2, 4)
        };
        list.MouseClick += (_, e) => { if (list.IndexFromPoint(e.Location) is >= 0 and var i) chosen(i); };
        _flow.Controls.Add(list);
        return list;
    }

    /// <summary>A row of equally sized buttons.</summary>
    public void Buttons(params (string label, Action action)[] buttons)
    {
        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Width = RowWidth,
            Margin = new Padding(0, 4, 0, 4)
        };

        int width = (RowWidth - 6 * buttons.Length) / buttons.Length;
        foreach ((string label, Action action) in buttons)
        {
            var button = new Button
            {
                Text = label,
                Width = width,
                Height = 27,
                FlatStyle = FlatStyle.Flat,
                ForeColor = PanelText,
                BackColor = Color.FromArgb(52, 56, 70),
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(2, 0, 2, 0)
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(78, 84, 102);
            button.Click += (_, _) => action();
            row.Controls.Add(button);
        }

        _flow.Controls.Add(row);
    }
}
