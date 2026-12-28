namespace AddOnsMenu;

/// <summary>An addon on the page: its name, its options as "Label\tValue\tnote", and what changes them.</summary>
internal sealed record Addon(string Name, string Title, Func<string[]> Options, Action<int, int> Change);

/// <summary>What the AddOns window shows: first the addons, then the options of the one that was chosen.</summary>
internal sealed class Pages(Func<List<Addon>> addons)
{
    private const int Up = 0x1000, Right = 0x2000, Down = 0x4000, Left = 0x8000, Triangle = 0x10, Circle = 0x20, Cross = 0x40;
    private const int Rows = 13;
    private const int Label = 28, Value = 26, Note = 55;             // letters of 7 pixels that fit
    private const int Title = 24;                                    // the title bar has only big letters and digits, 16 pixels each
    private const uint White = 0x808080, Yellow = 0x20A0A0, Blue = 0x808050;

    private List<Addon> _addons = new();
    private Addon? _open;
    private string[][] _options = [];
    private int _row, _back, _first;

    /// <summary>The title as it is written; the game's title bar has only big letters.</summary>
    public string Heading => _open?.Title ?? "Options";

    public void Start()
    {
        _open = null;
        _row = _first = 0;
        Update();
    }

    /// <summary>Looks at the addons and their options again; either may have changed.</summary>
    public void Update()
    {
        _addons = addons();
        if (_open != null)
        {
            _open = _addons.Find(a => a.Name == _open.Name);
            if (_open == null) _row = _back;                         // turned off meanwhile
        }
        _options = _open == null ? [] : Read(_open);
        var count = Count;
        _row = Math.Clamp(_row, 0, Math.Max(0, count - 1));
        _first = Math.Clamp(_first, Math.Max(0, _row - Rows + 1), _row);
    }

    private int Count => _open == null ? _addons.Count : _options.Length;

    private static string[][] Read(Addon a)
    {
        try { return a.Options().Select(o => o.Split('\t')).ToArray(); }
        catch { return []; }                                         // another plugin's mistake must not end up here
    }

    /// <summary>A button. Returns the menu sound that goes with it (0 = none) and whether the window closes.</summary>
    public (int Sound, bool Close) Press(int pressed, int repeated)
    {
        if ((pressed & (Cross | Triangle)) != 0)
        {
            if (_open == null) return (0x13, true);
            _open = null;
            _row = _back;
            Update();
            return (0x13, false);
        }
        if (Count == 0) return (0, false);
        if (_open == null && (pressed & Circle) != 0)
        {
            _open = _addons[_row];
            _back = _row;
            _row = 0;
            Update();
            return (0x12, false);
        }
        var change = _open == null ? 0 : (pressed & (Circle | Right)) != 0 ? 1 : (pressed & Left) != 0 ? -1 : 0;
        if (change != 0)
        {
            var before = string.Join('\n', _options.Select(o => string.Join('\t', o)));
            try { _open!.Change(_row, change); }
            catch { }
            Update();
            return (before == string.Join('\n', _options.Select(o => string.Join('\t', o))) ? 0x14 : 0x12, false);
        }
        var step = (repeated & Down) != 0 ? 1 : (repeated & Up) != 0 ? -1 : 0;
        if (step == 0 || Count == 1) return (0, false);
        _row = (_row + step + Count) % Count;
        Update();
        return (0x11, false);
    }

    /// <summary>The page now: its title, the window's upper edge and rows, and the texts.</summary>
    public (string Title, float Y, int Rows, List<Line> Lines) Draw()
    {
        var shown = Math.Clamp(Count, 1, Rows);
        var foot = _open == null ? Count > Rows ? $"{_row + 1} / {Count}" : "" : _row < _options.Length && _options[_row].Length > 2 ? _options[_row][2] : "";
        var room = _open != null && _options.Any(o => o.Length > 2 && o[2] != "") || foot != "";    // the same window on every row
        var rows = (20 * shown + (room ? 32 : 4) - 8 + 15) / 16;         // the last text is 32 or 4 below the first ones
        var y = 200 - rows * 8;
        var r = new List<Line>();
        for (var i = _first; i < Math.Min(Count, _first + Rows); i++)
        {
            var at = y + 24 + 20 * (i - _first);
            var color = i == _row ? Yellow : White;
            if (i == _row) r.Add(new(53, at, Yellow, ">"));
            r.Add(new(67, at, color, Cut(_open == null ? _addons[i].Title : _options[i][0], Label)));
            var value = _open != null ? _options[i].Length > 1 ? _options[i][1] : "" : "";
            if (value != "") r.Add(new(270, at, color, Cut(value, Value)));
        }
        if (Count == 0) r.Add(new(67, y + 24, White, _open == null ? "No plugin lists its options here." : "No options."));
        if (foot != "") r.Add(new(67, y + 24 + 20 * shown + 8, Blue, Cut(foot, Note)));
        return (_open == null ? "OPTIONS" : Cut(_open.Title, Title).ToUpperInvariant(), y, rows, r);
    }

    private static string Cut(string text, int letters)
    {
        var width = 0;
        for (var i = 0; i < text.Length; i++)
            if ((width += text[i] < 0x250 ? 1 : 2) > letters) return text[..i];
        return text;
    }
}
