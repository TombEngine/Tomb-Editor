using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Navigation;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// What the 3D view takes for one move of the pointer: the bytes that the handlers leave behind, without the frame, and how many frames are drawn at once. The pointer moves hundreds of times a
/// second, so a move may take no more than these ceilings.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportCostTests
{
    private const int Moves = 60;
    private const int Rounds = 6;

    private const uint MouseMove = 0x0200;
    private const uint LeftDown = 0x0201;
    private const uint LeftUp = 0x0202;
    private const uint RightDown = 0x0204;
    private const uint RightUp = 0x0205;

    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly FieldInfo s_draw = typeof(RenderingPanel).GetField("_drawCommands", Fields)!;

    [TestMethod]
    [TestCategory("Vulkan")]
    public void AMoveOfThePointerTakesFewBytesAndDrawsNoMoreThanOnce()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(static () =>
        {
            using var rig = SurfaceRig.Create();
            using LevelPanel panel = ViewportRig.CreatePanel(rig);

            panel.InitializeRendering();

            using IDisposable window = ViewportRig.Show(panel);
            using var keys = new PostedKeys();

            keys.Hold();

            var view = new MeasuredView(rig, panel);
            Cost[] costs = [.. view.MeasureAll()];

            foreach (Cost cost in costs)
                Console.WriteLine($"COST {cost.Name}: {cost.Bytes} bytes, {cost.Draws} of {Moves} moves draw at once");

            foreach (Cost cost in costs)
            {
                (long bytes, int draws) = s_ceilings[cost.Name];

                Assert.IsTrue(cost.Bytes <= bytes, $"{cost.Name}: a move takes {cost.Bytes} bytes, and the ceiling is {bytes}.");
                Assert.AreEqual(draws, cost.Draws, $"{cost.Name}: the moves that draw a frame at once.");
            }
        });
    }

    // The drag of a ramp builds the geometry of the room anew, in parallel. How much of it falls to the thread of the view depends on the load of the machine, so the bytes of all threads count there.
    private static readonly Dictionary<string, (long Bytes, int Draws)> s_ceilings = new()
    {
        ["hover over sectors"] = (80, 0),
        ["hover with the grid paint tool"] = (1024, 60),
        ["sector drag"] = (4752, 60),
        ["drag of a ramp"] = (223500, 60),
        ["camera rotation"] = (176, 60),
        ["texture stroke"] = (376, 1),
        ["hover of the object brush"] = (224, 0),
        ["brush stroke"] = (1181, 60),
        ["object drag"] = (8344, 60)
    };

    private sealed record Cost(string Name, long Bytes, int Draws);

    private sealed class MeasuredView
    {
        private readonly Workspace _workspace;
        private readonly LevelPanel _panel;
        private readonly FixtureHandles _handles;

        private int _draws;

        public MeasuredView(SurfaceRig rig, LevelPanel panel)
        {
            (_workspace, _panel, _handles) = (rig.Workspace, panel, rig.Handles);

            var draw = (Action<ICommandList>)s_draw.GetValue(panel)!;

            s_draw.SetValue(panel, new Action<ICommandList>(commands =>
            {
                _draws++;
                draw(commands);
            }));
        }

        public IEnumerable<Cost> MeasureAll()
        {
            _workspace.Settings.SetAsync(ViewportSettings.CursorWarping, false).Wait();
            _workspace.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, Level.SectorSizeUnit * 0.5f).Wait();
            _workspace.Settings.SetAsync(UiStateSettings.ObjectBrushRandomizeRotation, false).Wait();
            _workspace.Settings.SetAsync(UiStateSettings.ObjectBrushRandomizeScale, false).Wait();
            _workspace.Get<RoomNavigation>().SelectRoom(_handles.Hall);
            _workspace.Selection.SelectObject(null);
            _panel.ShowAllRooms = false;
            _panel.ShowPortals = false;
            LookFromAbove();

            Use(EditorMode.Geometry, EditorToolType.Selection);
            yield return Measure("hover over sectors", 0, 0, 0, At(6, 6), At(7, 7));

            Use(EditorMode.FaceEdit, EditorToolType.GridPaint);
            yield return Measure("hover with the grid paint tool", 0, 0, 0, At(6, 6), At(7, 7));

            Use(EditorMode.Geometry, EditorToolType.Selection);
            Send(LeftDown, 1, At(5, 5));
            yield return Measure("sector drag", 0, 0, 1, At(6, 6), At(7, 7));
            Send(LeftUp, 0, At(7, 7));

            Use(EditorMode.Geometry, EditorToolType.Ramp);
            _workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(5, 6), End = new VectorInt2(7, 8), Arrow = ArrowType.EdgeN });
            yield return Measure("drag of a ramp", LeftDown, LeftUp, 1, At(6, 7) - (30 << 16), At(6, 7) - (60 << 16), allThreads: true);

            Use(EditorMode.Geometry, EditorToolType.Selection);
            yield return Measure("camera rotation", RightDown, RightUp, 2, At(4, 4), At(4, 4) + 40);
            LookFromAbove();

            Use(EditorMode.FaceEdit, EditorToolType.Brush);
            _workspace.Picks.SelectTexture(new TextureArea { Texture = _handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16) });
            yield return Measure("texture stroke", LeftDown, LeftUp, 1, At(6, 6), At(7, 7));

            Use(EditorMode.ObjectPlacement, EditorToolType.Pencil);
            _workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(3))]);
            yield return Measure("hover of the object brush", 0, 0, 0, At(6, 6), At(7, 7));
            yield return Measure("brush stroke", LeftDown, LeftUp, 1, At(6, 6), At(7, 7));

            Use(EditorMode.Geometry, EditorToolType.Selection);

            var sink = new SinkInstance { Position = new Vector3(5.5f, 0.5f, 5.5f) * Level.SectorSizeUnit };

            _handles.Hall.AddObject(_workspace.Level, sink);
            _workspace.Selection.SelectObject(sink);
            _panel.Camera = new ArcBallCamera(sink.WorldPosition, 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10.0f, 100000.0f, 1.0f);
            _panel.UpdateDisplayedCamera();

            nint tip = At(sink.WorldPosition + Vector3.UnitX * _workspace.Settings.Get(GizmoSettings.Size) * 1.13f);

            Send(MouseMove, 0, tip);
            yield return Measure("object drag", LeftDown, LeftUp, 1, tip + 40, tip + 60, start: tip,
                check: () => Assert.AreNotEqual(5.5f * Level.SectorSizeUnit, sink.Position.X, "The gizmo moves the object."));
        }

        // The moves of a gesture go back and forth between two points. The first rounds also pay for what the runtime compiles.
        private Cost Measure(string name, uint down, uint up, nint buttons, nint first, nint second, nint start = 0, Action? check = null, bool allThreads = false)
        {
            long smallest = long.MaxValue;

            _panel.AllowRendering = false;

            for (int round = 0; round < Rounds; round++)
            {
                if (down != 0)
                    Send(down, buttons, start == 0 ? first : start);

                // What the first move of a drag records belongs to the press.
                Send(MouseMove, buttons, first);

                long before = AllocatedBytes(allThreads);

                Go(buttons, first, second);
                smallest = Math.Min(smallest, AllocatedBytes(allThreads) - before);

                if (up != 0)
                    Send(up, 0, first);

                Restore();
            }

            _panel.AllowRendering = true;

            if (down != 0)
                Send(down, buttons, start == 0 ? first : start);

            Send(MouseMove, buttons, first);
            _draws = 0;
            Go(buttons, first, second);

            int draws = _draws;

            check?.Invoke();

            if (up != 0)
                Send(up, 0, first);

            Restore();

            return new Cost(name, smallest / Moves, draws);
        }

        private static long AllocatedBytes(bool allThreads)
            => allThreads ? GC.GetTotalAllocatedBytes(precise: true) : GC.GetAllocatedBytesForCurrentThread();

        private void Go(nint buttons, nint first, nint second)
        {
            for (int move = 0; move < Moves; move++)
                Send(MouseMove, buttons, move % 2 == 0 ? second : first);
        }

        private void Restore()
        {
            while (_workspace.Undo.UndoPossible)
                _workspace.Undo.Undo();
        }

        private void Use(EditorMode mode, EditorToolType tool)
        {
            _workspace.Modes.SwitchMode(mode);
            _workspace.Modes.SelectTool(new EditorTool { Tool = tool });
            _workspace.Selection.SelectSectors(SectorSelection.None);
        }

        private void LookFromAbove()
        {
            Room room = _handles.Hall;

            _panel.Camera = new ArcBallCamera(room.WorldPos + room.GetLocalCenter() with { Y = 0.0f }, 1.35f, 0.0f, -1.57f, 1.57f, 16384.0f, 10.0f, 1000000.0f, 1.0f);
            _panel.UpdateDisplayedCamera();
            _panel.CollectVisibleRooms();
        }

        private void Send(uint message, nint buttons, nint position)
            => _ = SendMessage(_panel.Handle, message, buttons, position);

        private nint At(int x, int z)
            => At(_handles.Hall.WorldPos + new Vector3((x + 0.4f) * Level.SectorSizeUnit, 0.0f, (z + 0.4f) * Level.SectorSizeUnit));

        private nint At(Vector3 point)
        {
            var size = _panel.ClientSize;
            Vector4 clip = Vector4.Transform(new Vector4(point, 1.0f), _panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));

            return ((nint)((0.5f - clip.Y / clip.W * 0.5f) * size.Height) << 16) | (nint)((0.5f + clip.X / clip.W * 0.5f) * size.Width);
        }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);
}
