using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Map2D;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>
/// What the 2D map takes for one move of the pointer: the bytes of the handlers and the bytes of the picture, and how often the map is drawn. The pointer moves hundreds of times a second, so a move
/// may take no more than these ceilings. After each layout WPF tells every element that listens to it, also those in the main windows that the tests before never closed. The program has one main
/// window, so what that takes is measured on its own and is not counted for the map.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class MapCostTests
{
    private const int Moves = 60;
    private const int Rounds = 6;

    private static readonly Dictionary<string, (long Handlers, long Picture, int Pictures)> s_ceilings = new()
    {
        ["hover"] = (5920, 225000, 60),
        ["pan"] = (5950, 225000, 60),
        ["zoom"] = (5950, 225000, 60),
        ["drag of a room"] = (62550, 225000, 60),
        ["drag of an area"] = (6150, 225000, 60),
        ["drag of a room in the depth bar"] = (37900, 225000, 60)
    };

    [TestMethod]
    public void AMoveOfThePointerTakesFewBytesAndDrawsTheMapOnce() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        var room = new Room(workspace.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };
        var other = new Room(workspace.Level, 6, 6, Vector3.One) { Position = new VectorInt3(30, 0, 30) };

        Array.Clear(workspace.Level.Rooms);
        (workspace.Level.Rooms[0], workspace.Level.Rooms[1]) = (room, other);
        workspace.Get<RoomNavigation>().SelectRoom(room);
        workspace.Modes.SwitchMode(EditorMode.Map2D);

        long layout = MeasureLayout();

        using CountingMap map = workspace.Attached(new CountingMap());

        workspace.Document.AnnounceGameVersionChange();

        using var shown = new ShownView(map, width: 500.0, height: 440.0);

        map.ViewScale = 6.0f;
        map.ViewPosition = new Vector2(45.0f, 45.0f);

        var measured = new MeasuredMap(map, workspace, layout);
        Point free = map.ToVisualCoord(new Vector2(36.5f, 50.5f));
        Point onRoom = map.ToVisualCoord(new Vector2(46.5f, 47.5f));

        // The probe shows the room in the depth bar, where it stands at height 0 there.
        var inBar = new Point(map.ActualWidth - 20.0, map.ActualHeight / 2.0 - 10.0);

        var bar = (DepthBar)typeof(Panel2DMap).GetField("_depthBar", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map)!;

        (bar.MinDepth, bar.MaxDepth) = (-100.0f, 100.0f);
        bar.DepthProbes.Add(new DepthBar.DepthProbe(bar) { Position = new Vector2(51.5f, 45.5f) });

        Cost[] costs =
        [
            measured.Measure("hover", null, free, onRoom),
            measured.Measure("pan", true, free, free + new System.Windows.Vector(24.0, 12.0), changes: () => map.ViewPosition),
            measured.Measure("zoom", true, free, free + new System.Windows.Vector(0.0, 12.0), control: true, changes: () => map.ViewScale),
            measured.Measure("drag of a room", false, onRoom, onRoom + new System.Windows.Vector(12.0, 0.0), changes: () => room.Position),
            measured.Measure("drag of an area", false, free, onRoom),
            measured.Measure("drag of a room in the depth bar", false, inBar, inBar - new System.Windows.Vector(0.0, 30.0), changes: () => room.Position)
        ];

        Console.WriteLine($"COST layout: {layout} bytes");

        foreach (Cost cost in costs)
            Console.WriteLine($"COST {cost.Name}: {cost.Handlers} bytes, picture {cost.Picture} bytes, {cost.Pictures} pictures of {Moves} moves");

        foreach (Cost cost in costs)
        {
            (long handlers, long picture, int pictures) = s_ceilings[cost.Name];

            Assert.IsTrue(cost.Handlers <= handlers, $"{cost.Name}: a move takes {cost.Handlers} bytes, and the ceiling is {handlers}.");
            Assert.IsTrue(cost.Picture <= picture, $"{cost.Name}: a picture takes {cost.Picture} bytes, and the ceiling is {picture}.");
            Assert.AreEqual(pictures, cost.Pictures, $"{cost.Name}: how often the map is drawn.");
        }
    });

    // The bytes of a layout in which only an empty element is drawn again.
    private static long MeasureLayout()
    {
        var element = new Border();
        using var shown = new ShownView(element, width: 100.0, height: 100.0);
        long least = long.MaxValue;

        for (int round = 0; round < Rounds * Moves; round++)
        {
            element.InvalidateVisual();

            long begin = GC.GetAllocatedBytesForCurrentThread();

            element.UpdateLayout();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - begin);
        }

        return least;
    }

    private sealed record Cost(string Name, long Handlers, long Picture, int Pictures);

    private sealed class CountingMap : Panel2DMap
    {
        public int Pictures { get; private set; }

        protected override void OnRender(DrawingContext dc)
        {
            Pictures++;
            base.OnRender(dc);
        }
    }

    private sealed class MeasuredMap(CountingMap map, Workspace workspace, long layout)
    {
        // The moves of a gesture go back and forth between two points. The first rounds also pay for what the runtime compiles.
        public Cost Measure(string name, bool? right, Point first, Point second, bool control = false, Func<object>? changes = null)
        {
            // The least of all rounds for each move, so that what happens now and then beside the move, such as a list that grows, is not counted.
            long[] handlers = [.. Enumerable.Repeat(long.MaxValue, Moves)];
            long[] picture = [.. handlers];
            int pictures = 0;
            (Vector2 place, float scale) = (map.ViewPosition, map.ViewScale);

            GetCursorPos(out ScreenPoint previous);

            try
            {
                for (int round = 0; round < Rounds; round++)
                {
                    // Two presses at the same place would be a double click.
                    var away = new System.Windows.Vector(0.0, round % 2 == 0 ? 7.0 : -7.0);

                    (first, second) = (first + away, second + away);
                    HoldControl(control);

                    if (right is { } pressed)
                        WindowMouse.Press(map, first, pressed);

                    // Each round has a few moves more before it than the last one. The memory is cleaned up at regular distances, and the move after that takes more: it must not be the same one in all rounds.
                    for (int extra = 0; extra <= round; extra++)
                    {
                        WindowMouse.Move(map, second);
                        WindowMouse.Move(map, first);
                        map.UpdateLayout();
                    }

                    int before = map.Pictures;
                    object? start = changes?.Invoke();

                    for (int move = 0; move < Moves; move++)
                    {
                        long begin = GC.GetAllocatedBytesForCurrentThread();

                        WindowMouse.Move(map, move % 2 == 0 ? second : first);

                        long middle = GC.GetAllocatedBytesForCurrentThread();

                        map.UpdateLayout();
                        picture[move] = Math.Min(picture[move], GC.GetAllocatedBytesForCurrentThread() - middle);
                        handlers[move] = Math.Min(handlers[move], middle - begin);

                        if (move == 0 && changes is not null)
                            Assert.AreNotEqual(start, changes(), name + ": the move does something.");
                    }

                    pictures = map.Pictures - before;

                    // The right button opens a menu when it is released where it was pressed.
                    if (right is { } released)
                    {
                        WindowMouse.Move(map, second);
                        WindowMouse.Release(map, second, released);
                    }

                    HoldControl(false);

                    while (workspace.Undo.UndoPossible)
                        workspace.Undo.Undo();

                    (map.ViewPosition, map.ViewScale) = (place, scale);
                    map.UpdateLayout();
                }
            }
            finally
            {
                HoldControl(false);
                SetCursorPos(previous.X, previous.Y);
            }

            return new Cost(name, handlers.Sum() / Moves, picture.Sum() / Moves - layout, pictures);
        }

        private static void HoldControl(bool isDown)
        {
            byte[] state = new byte[256];

            GetKeyboardState(state);
            state[0x11] = state[0xA2] = isDown ? (byte)0x80 : (byte)0;
            SetKeyboardState(state);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out ScreenPoint point);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] state);

    [DllImport("user32.dll")]
    private static extern bool SetKeyboardState(byte[] state);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        public int X;
        public int Y;
    }
}
