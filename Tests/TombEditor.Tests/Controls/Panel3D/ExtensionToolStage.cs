using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Rendering;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>A 3D view with the tools of an extension.</summary>
internal static class ExtensionToolStage
{
    /// <summary>The longest time in milliseconds that a test may take.</summary>
    public const int Patience = 60000;

    /// <summary>Describes a tool.</summary>
    /// <param name="name">Its name and title.</param>
    /// <param name="work">What it does.</param>
    /// <returns>The tool.</returns>
    public static LevelTool Tool(string name, Func<ToolStroke, Task> work)
        => new(name, name, work);

    /// <summary>Runs a test in a view with one tool, which is chosen.</summary>
    /// <param name="work">What the tool does, or <see langword="null"/> when the test says it later (<see cref="TestView.Work"/>).</param>
    /// <param name="test">The test.</param>
    public static void WithTool(Func<ToolStroke, Task>? work, Action<TestView> test)
    {
        TestView? view = null;
        LevelTool tool = Tool("Paint", stroke => (work ?? view!.Work)(stroke));

        WithTools([tool], shown =>
        {
            view = shown;
            view.Choose(tool);
            test(view);
        });
    }

    /// <summary>Runs a test in a view with the tools of one extension, of which none is chosen.</summary>
    /// <param name="tools">The tools.</param>
    /// <param name="test">The test.</param>
    public static void WithTools(LevelTool[] tools, Action<TestView> test)
    {
        var user = new ExtensionHosting.LevelEditRig.BusyUser();
        var messages = new Messages();
        ILevelTools? factory = null;

        ViewportStage.WithView(services => services
            .AddSingleton<IUserActivity>(user)
            .AddSingleton<IExtensionMessages>(messages)
            .AddSingleton(provider => new ExtensionCommands([CreateExtension(factory = provider.GetRequiredService<LevelTools>().For(ExtensionServiceAccess.Describe("Test").Id, "Test"), tools)])), (rig, panel, keys) =>
        {
            rig.Workspace.Document.MarkSaved();
            rig.Workspace.Undo.ClearAll();
            test(new TestView(rig, panel, keys, user, messages.Errors, () => factory!));
        });
    }

    private static RunningExtension CreateExtension(ILevelTools factory, LevelTool[] tools)
        => new(new("Test", "Test", "1.0", "Someone", string.Empty, "Test.dll"), AppContext.BaseDirectory, [.. tools.Select(factory.CreateCommand)], []);

    private sealed class Messages : IExtensionMessages
    {
        public List<string> Errors { get; } = [];

        public void Show(string text, MessageKind kind = MessageKind.Information)
            => Errors.Add(text);
    }

    /// <summary>The view, and what a test does with it.</summary>
    internal sealed class TestView(SurfaceRig rig, LevelPanel panel, PostedKeys keys, ExtensionHosting.LevelEditRig.BusyUser user, List<string> errors, Func<ILevelTools> tools)
    {
        private readonly ToolStrokes _strokes = rig.Provider.GetRequiredService<ToolStrokes>();

        public SurfaceRig Rig => rig;

        public Workspace Workspace => rig.Workspace;

        public LevelPanel Panel => panel;

        public PostedKeys Keys => keys;

        public Room Room => rig.Workspace.Room;

        public ExtensionHosting.LevelEditRig.BusyUser User => user;

        public List<string> Errors => errors;

        public Func<ToolStroke, Task> Work { get; set; } = static _ => Task.CompletedTask;

        public ILevelTools Tools => tools();

        public SectorSelection Highlight => Workspace.Selection.HighlightedSectors;

        public (int Shape, Vector4 Center, Vector4 Color, float Rotation)? Overlay => panel.BuildBrushOverlay();

        public SectorColoringInfo Coloring => rig.Provider.GetRequiredService<ISectorColoring>().Info;

        public ILevelMarks CreateMarks()
            => rig.Provider.GetRequiredService<LevelMarks>().CreateMarks();

        public void Choose(LevelTool tool)
            => Choose(tool.Name);

        public void Choose(string tool)
            => Assert.AreEqual(CommandRunOutcome.Completed, rig.Host.RunAsync(new CommandRunRequest("extension.test." + tool.ToLowerInvariant())).GetAwaiter().GetResult().Outcome);

        public void Press(int x, int z)
            => Send(panel, LeftDown, 1, At(panel, Room, x, z));

        public void Move(int x, int z, nint buttons = 1)
            => Send(panel, MouseMove, buttons, At(panel, Room, x, z));

        public void Release(int x, int z)
            => Send(panel, LeftUp, 0, At(panel, Room, x, z));

        public RoomId IdOf(Room room)
            => rig.Provider.GetRequiredService<LevelIds>().GetId(room);

        public ObjectId IdOf(ObjectInstance instance)
            => rig.Provider.GetRequiredService<LevelIds>().GetId(instance);

        // While another level opens, no room is the selected one for a moment, so a test that does so names the room.
        public Task<LevelEditOutcome> AddMemoAsync(Vector3 place, Room? room = null)
        {
            Room target = room ?? Room;

            return rig.Provider.GetForExtension<ILevelEdits>().ApplyAsync(new LevelEdit("Add", [new AddObject(LevelObjectKind.Memo, IdOf(target), place + target.WorldPos)]));
        }

        public string Save()
        {
            using var stream = new MemoryStream();

            Prj2Writer.SaveToPrj2(stream, Workspace.Level);

            return Convert.ToHexString(stream.ToArray());
        }

        public void WaitForWork()
            => WaitUntil(() => !_strokes.IsWorking, "The end of the work.");

        public void WaitUntil(Func<bool> isDone, string what)
        {
            var watch = Stopwatch.StartNew();

            while (!isDone())
            {
                Assert.IsTrue(watch.ElapsedMilliseconds < Patience / 4, what + " " + string.Join(" ", errors));
                SurfaceRig.Pump();
            }
        }
    }
}
