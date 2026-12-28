using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using ChaosGate;

namespace AddOnsMenu;

/// <summary>One text on a page: where, in which colour (0xBBGGRR), and what.</summary>
internal readonly record struct Line(float X, float Y, uint Color, string Text);

/// <summary>
/// Everything that touches the game: the "AddOns" entry of the main menu with its page (dev/addons_menu.asm). It is only put in when
/// all the game code that it relies on looks exactly as in client 0.1.825a. Only what this screen shows is changed. Nothing is sent.
/// </summary>
internal sealed unsafe class Menu : IDisposable
{
    private const string ListSig = "55 41 57 41 56 41 55 41 54 56 57 53 48 81 EC 88 00 00 00 48 8D AC 24 80 00 00 00 48 C7 45 00 FE FF FF FF 44 89 C3 48 89 D7 48 89 CE";
    private const long List = 0x1406AF8F0;           // where that is in 0.1.825a; the other addresses below are too
    private const string NotesKey = "ChaosGate.AddOnsMenu.Notes5";

    // The notes, as in dev/addons_menu.asm
    private const int Open = 0, Sound = 4, Presses = 8, Queue = 0x10, Page = 0x50, Like = 0x58, Drawn = 0x5C, Scale = 0x60, Wide = 0x64, NotesSize = 0x70;
    private const int BufferSize = 0x4000, Buffers = 4;

    // The table at the end of the block: 0 = the notes, else a game address
    private static readonly long[] MenuTable =
    [
        0, 0x1406A4450, 0x140C0EBC0, 0x141522958, 0x141522960, 0x1414B4F50, 0x140703D60, 0x1407EC800, 0x1407E9FA0, 0x14074EE70, 0x1406127F0, 0x1407F4C70,
        0x1406AFBE0, 0x1406A476F, 0x1406A4774, 0x1406D2786, 0x1406AFEC2, 0x1406AFF22, 0x1406A5B98, 0x1406E75F5,
    ];

    // Which part goes where, in the order they are put in. The menu's new entry comes last.
    private static readonly (int Part, long At)[] MenuPlaces = [(4, 0x1406A5B91), (5, 0x1406E75F0), (1, 0x1406A4769), (2, 0x1406D27F8), (3, 0x1406AFEBB), (0, 0x1406AFBD8)];

    private readonly List<CodePatch> _patches = new();
    private byte* _notes, _pages, _frame;
    private int _drawn;
    private double _drawnAt = -1;
    private int _page, _presses;

    public bool Added => _patches.Count == MenuPlaces.Length;

    /// <summary>Puts it in; returns what happened, for the log.</summary>
    public string Add(GameMemory mem)
    {
        var list = mem.Resolve("addonsmenu.list", ListSig);
        if (list == 0) return "not found";

        // The notes outlive the plugin, as the block does, since the game may still be in it when the plugin is turned off.
        if (!nint.TryParse(Environment.GetEnvironmentVariable(NotesKey), out var notes) || notes == 0)
        {
            notes = (nint)NativeMemory.AllocZeroed(NotesSize + BufferSize * Buffers);
            Environment.SetEnvironmentVariable(NotesKey, notes.ToString());
        }
        _notes = (byte*)notes;
        _pages = _notes + NotesSize;
        Close();
        Set(Sound, 0);
        _presses = Get(Presses);
        _drawn = Get(Drawn);
        Set(Like, 0);

        return Put(mem, list);
    }

    private string Put(GameMemory mem, nint list)
    {
        foreach (var (at, want) in Code.MenuExpected)
        {
            var now = new byte[want.Length];
            if (mem.ReadBytes((nint)(list + at), now) != now.Length || !now.AsSpan().SequenceEqual(want)) return $"different at {at:X}";
        }
        nint Real(long address) => (nint)(list + (address - List));
        _frame = (byte*)Real(0x1406DD090);

        var blocks = (byte[])Code.Menu.Clone();
        int Offset(int i) => BinaryPrimitives.ReadInt32LittleEndian(blocks.AsSpan(i * 4));
        for (var i = 0; i < MenuTable.Length; i++)
            BinaryPrimitives.WriteInt64LittleEndian(blocks.AsSpan(Offset(MenuPlaces.Length) + i * 8), MenuTable[i] == 0 ? (nint)_notes : Real(MenuTable[i]));
        var cave = mem.WriteCodeCave("addons-menu", blocks.Length, _ => blocks);
        if (cave == 0) return "no room for the code";

        foreach (var (part, where) in MenuPlaces)
        {
            var at = Real(where);
            var old = new byte[5];
            if (mem.ReadBytes(at, old) != 5) { Remove(); return "not readable"; }
            var skip = old[0] == 0xE8 ? 1 : 0;                       // a call stays one, and its first byte is not touched
            var jump = new byte[5];
            jump[0] = 0xE9;
            BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), checked((int)(cave + Offset(part) - (at + 5))));
            var patch = mem.PatchCode(at + skip, old.AsSpan(skip), jump.AsSpan(skip));
            if (patch == null) { Remove(); return $"not changed at {where:X}"; }
            _patches.Add(patch);
        }
        return "added";
    }

    private void Remove()
    {
        for (var i = _patches.Count - 1; i >= 0; i--) _patches[i].Dispose();
        _patches.Clear();
    }

    private int Get(int note) => Volatile.Read(ref *(int*)(_notes + note));
    private void Set(int note, int value) => Volatile.Write(ref *(int*)(_notes + note), value);
    private void SetPage(byte* value) => Volatile.Write(ref *(nint*)(_notes + Page), (nint)value);

    /// <summary>
    /// Looks who draws the menu that the page opens from: Custom HUD turns the game's call for the menu's frame (E8) into a jump (EB).
    /// Only asked while the page is closed, since Custom HUD gives the menu back when nothing of it shows.
    /// </summary>
    public void Match(bool shared)
    {
        if (!shared) Set(Like, 0);
        else if (!IsOpen) Set(Like, *_frame == 0xEB ? 1 : 0);
    }

    /// <summary>The plugin should draw the page now: the menu scale and if the screen is wide.</summary>
    public (float Scale, bool Wide)? Own(double now)
    {
        var drawn = Get(Drawn);
        if (drawn != _drawn) (_drawn, _drawnAt) = (drawn, now);
        if (Get(Like) == 0 || !IsOpen || _drawnAt < 0 || now - _drawnAt > 0.1) return null;
        return (BitConverter.Int32BitsToSingle(Get(Scale)), Get(Wide) != 0);
    }

    public bool IsOpen => Get(Open) != 0;

    public void Close()
    {
        Set(Open, 0);
        SetPage(null);
    }

    /// <summary>A sound of the game's menus: 0x11 move, 0x12 confirm, 0x13 cancel, 0x14 refused.</summary>
    public void Play(int sound) => Set(Sound, sound);

    /// <summary>The buttons pressed since the last call, newly and with repeats.</summary>
    public List<(int Pressed, int Repeated)> TakePresses()
    {
        var r = new List<(int, int)>();
        var count = Get(Presses);
        if (count - _presses > 16) _presses = count - 16;
        for (; _presses != count; _presses++)
        {
            var v = Get(Queue + (_presses & 15) * 4);
            r.Add((v & 0xFFFF, v >> 16 & 0xFFFF));
        }
        return r;
    }

    /// <summary>Shows a page: its title, the window's upper edge and number of rows, and the texts.</summary>
    public void Show(string title, float y, int rows, List<Line> lines)
    {
        var page = _pages + _page * BufferSize;                      // the game may still be drawing the one before
        _page = (_page + 1) % Buffers;
        var item = page + 0x30;
        var text = item + lines.Count * 24;
        var end = page + BufferSize;
        int Put(string s)
        {
            var size = Encoding.UTF8.GetByteCount(s);
            if (text + size > end) return 0;
            Encoding.UTF8.GetBytes(s, new Span<byte>(text, size));
            text += size;
            return size;
        }
        *(nint*)(page + 0x10) = (nint)text;
        *(int*)(page + 0x18) = Put(title);
        var count = 0;
        foreach (var l in lines)
        {
            var at = text;
            var size = Put(l.Text);
            if (size == 0) continue;
            *(float*)item = l.X;
            *(float*)(item + 4) = l.Y;
            *(uint*)(item + 8) = l.Color;
            *(int*)(item + 12) = size;
            *(nint*)(item + 16) = (nint)at;
            item += 24;
            count++;
        }
        *(int*)page = count;
        *(float*)(page + 4) = y;
        *(int*)(page + 8) = rows;
        SetPage(page);
    }

    public void Dispose()
    {
        Remove();
        if (_notes != null) Close();
    }
}
