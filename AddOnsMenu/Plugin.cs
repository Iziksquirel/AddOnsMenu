using AddOnsMenuEntry;
using ChaosGate;
using Hud = HudLook.Look;

namespace AddOnsMenu;

// The AddOns entry of the game's main menu, with the options of every addon that lists itself there (AddOnsEntry.cs).
public sealed class Plugin : IChaosPlugin
{
    private PluginContext _ctx = null!;
    private readonly Menu _menu = new();
    private readonly Pages _pages = new(Addons);
    private bool _tried, _shown;
    private double _redraw;
    private (string Title, float Y, int Rows, List<Line> Lines)? _page;
    private string _status = "Waiting for the game...";

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _ctx.Update += OnUpdate;
    }

    public void Dispose()
    {
        _ctx.Update -= OnUpdate;
        _menu.Dispose();
    }

    private static List<Addon> Addons()
    {
        var r = new List<Addon>();
        foreach (var (name, e) in AddOnsEntry.All.OrderBy(e => e.Value.Length > 0 ? e.Value[0] as string : "", StringComparer.OrdinalIgnoreCase))
            if (e is [string title, Func<string[]> options, Action<int, int> change, ..]) r.Add(new(name, title, options, change));
        return r;
    }

    private void OnUpdate()
    {
        if (!_ctx.Memory.Available) return;
        if (!_tried)
        {
            _tried = true;
            _ctx.Log.Info(_menu.Add(_ctx.Memory));
            _status = _menu.Added ? "On. In the game: main menu > AddOns." : "The AddOns entry could not be added. If the game was just updated, the addon needs an update too.";
            if (!_menu.Added) _ctx.Notify("AddOns Menu", _status, NotifyKind.Error);
        }
        if (!_menu.Added) return;
        _menu.Match(Hud.Shared);

        var presses = _menu.TakePresses();
        var opened = _menu.IsOpen && !_shown;
        _shown = _menu.IsOpen;
        if (!_shown) return;
        if (opened)
        {
            _pages.Start();
            _page = null;
        }
        var now = _ctx.Game.Time;
        var draw = opened || now >= _redraw;
        foreach (var (pressed, repeated) in opened ? [] : presses)
        {
            var (sound, close) = _pages.Press(pressed, repeated);
            if (sound != 0) _menu.Play(sound);
            if (close)
            {
                _menu.Close();
                _shown = false;
                return;
            }
            draw = true;
        }
        if (!draw) return;
        _redraw = now + 0.5;
        _pages.Update();
        var (title, y, rows, lines) = _pages.Draw();
        _menu.Show(title, y, rows, lines);
        _page = (_pages.Heading, y, rows, lines);
    }

    /// <summary>The page in Custom HUD's look, only while Custom HUD draws the main menu. Without it the game draws the page.</summary>
    public void Draw()
    {
        if (!_menu.Added || !Hud.Shared || _menu.Own(_ctx.Game.Time) is not { } own || _page is not { } page) return;
        if (Hud.Begin("addonsmenu-page", own.Wide, own.Scale, _ctx.Game.Time))
            Hud.Page(page.Title, page.Y, page.Rows, page.Lines.Select(l => (l.X, l.Y, l.Color, l.Text)), true);
        Hud.End();
    }

    public void DrawSettings() => Ui.TextWrapped(_status);
}
