// Checks the pages without the game. Usage: dotnet run --project test
using AddOnsMenu;
using AddOnsMenuEntry;
var n = 0;
void Check(bool ok, string what) { n++; if (!ok) throw new Exception(what); }
const int Up = 0x1000, Right = 0x2000, Down = 0x4000, Left = 0x8000, Circle = 0x20, Cross = 0x40;
var share = 0; var broken = false;
List<Addon> All() => AddOnsEntry.All.OrderBy(e => e.Key).Select(e => new Addon(e.Key, (string)e.Value[0], (Func<string[]>)e.Value[1], (Action<int, int>)e.Value[2])).ToList();
var one = new AddOnsEntry("A", "First", () => broken ? throw new Exception() : [$"Share\t{share}\tnote", "Fixed\tNo"], (row, d) => { if (row == 0) share = (share + d + 3) % 3; });
var two = new AddOnsEntry("B", "Second", () => [], (_, _) => { });
var p = new Pages(All);
string[] Texts() => p.Draw().Lines.Select(l => l.Text).ToArray();
(int, bool) Press(int b) => p.Press(b, b);
p.Start();
Check(Texts().SequenceEqual([">", "First", "Second"]) && p.Draw().Title == "OPTIONS", "addons");
Check(Press(Down) == (0x11, false) && Press(Circle) == (0x12, false) && Texts().SequenceEqual(["No options."]), "empty");
Check(Press(Circle) == (0, false) && Press(Cross) == (0x13, false) && Texts().SequenceEqual(["First", ">", "Second"]), "back on the same row");
Check(Press(Down) == (0x11, false) && Press(Circle) == (0x12, false) && p.Draw().Title == "FIRST" && Texts().SequenceEqual([">", "Share", "0", "Fixed", "No", "note"]), "options");
Check(Press(Left) == (0x12, false) && share == 2 && Press(Circle) == (0x12, false) && share == 0 && Press(Right) == (0x12, false) && share == 1 && Texts()[2] == "1", "change");
Check(Press(Up) == (0x11, false) && Press(Circle) == (0x14, false) && share == 1, "refused");
broken = true; p.Update(); Check(Texts().SequenceEqual(["No options."]), "another plugin's mistake"); broken = false;
one.Dispose(); p.Update(); Check(Texts().SequenceEqual([">", "Second"]), "turned off meanwhile");
var again = new AddOnsEntry("B", "Second, new", () => [], (_, _) => { }); two.Dispose(); p.Update(); Check(Texts()[1] == "Second, new", "a reload keeps the new one");
Check(Press(Cross) == (0x13, true), "close");
var rnd = new Random(1);
for (var i = 0; i < 40; i++) { var k = i; new AddOnsEntry("X" + i, new string('W', k), () => Enumerable.Range(0, k % 14).Select(j => new string('あ', j * 3) + "\t" + new string('v', j * 4) + (k % 2 == 0 ? "\t" + new string('n', j * 7) : "")).ToArray(), (_, _) => { }); }
p.Start();
for (var i = 0; i < 20000; i++)
{
    var b = 1 << rnd.Next(4, 16);
    if (p.Press(b, b).Close) p.Start();
    var (t, y, rows, l) = p.Draw();
    Check(rows is >= 1 and <= 18 && y >= 56 && l.Count > 0 && l.All(x => x.Y >= y + 24 && x.Y <= y + rows * 16 + 8 && x.X + x.Text.Sum(c => c < 0x250 ? 7 : 14) <= 455), "inside the window");
}
Console.WriteLine($"checks passed: {n}");
namespace AddOnsMenu { internal readonly record struct Line(float X, float Y, uint Color, string Text); }
