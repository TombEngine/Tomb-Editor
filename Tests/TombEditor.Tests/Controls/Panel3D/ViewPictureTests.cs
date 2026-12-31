using System.Numerics;
using System.Reflection;
using TestSupport;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.WPF.Controls.Rendering;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// Pictures that extensions have drawn of the level: what they show, and that the view and the level stay as they are.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewPictureTests
{
    [TestMethod]
    [Timeout(Patience)]
    public void APictureThatCannotBe_IsRefused_AndAViewWithoutGraphicsHasNone() => WithTools([], view =>
    {
        view.Panel.ResetCamera(forceNewCamera: true);

        ILevelView shown = view.Rig.Provider.GetForExtension<ILevelView>();
        ViewCamera camera = shown.Camera!;
        var good = new ViewPicture(64, 32);

        foreach (ViewPicture wrong in new[]
        {
            good with { Width = 15 }, good with { Height = 4097 }, good with { Width = -1 }, good with { Mode = LevelModeKind.Map }, good with { Mode = (LevelModeKind)99 },
            good with { Camera = camera with { RotationX = 91.0f } }, good with { Camera = camera with { Target = new Vector3(float.NaN) } }, good with { Rooms = [new RoomId(-1)] },
            good with { FieldOfView = 0.0f }, good with { FieldOfView = 180.0f }, good with { FieldOfView = float.NaN }, good with { PortalDepth = -1 }, good with { Contents = (ViewContents)1024 }
        })
        {
            Assert.ThrowsException<ArgumentException>(() => shown.DrawAsync(wrong).GetAwaiter().GetResult(), wrong.ToString());
        }

        Assert.IsNull(shown.DrawAsync(good).GetAwaiter().GetResult());
        Assert.ThrowsException<TaskCanceledException>(() => shown.DrawAsync(good, new CancellationToken(true)).GetAwaiter().GetResult());
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AViewThatLostItsGraphics_HasNoPicture() => WithGraphics((view, shown) =>
    {
        var order = new ViewPicture(64, 32);

        Assert.IsNotNull(shown.DrawAsync(order).GetAwaiter().GetResult());

        typeof(RenderingPanel).GetMethod("ReportRenderingError", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view.Panel, [new InvalidOperationException("The device is lost.")]);

        Assert.IsNull(shown.DrawAsync(order).GetAwaiter().GetResult());
    });

    [TestMethod]
    [Timeout(Patience)]
    public void APicture_ShowsWhatItIsAskedFor_AndTheViewStaysAsItIs() => WithGraphics((view, shown) =>
    {
        Room room = view.Room;
        Room other = view.Workspace.Level.ExistingRooms.First(candidate => candidate != room && !candidate.IsAlternate);
        Vector3 middle = room.WorldPos + new Vector3(room.NumXSectors * 512.0f, 0.0f, room.NumZSectors * 512.0f);
        var camera = new ViewCamera(middle, 0.0f, -90.0f, 40000.0f);
        var order = new ViewPicture(120, 80) { Camera = camera, Rooms = [view.IdOf(room)], Mode = LevelModeKind.Geometry };

        view.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(room.NumXSectors - 2, room.NumZSectors - 2) });

        ViewCamera before = shown.Camera!;
        SectorSelection selected = view.Workspace.Selection.Sectors;
        EditorMode mode = view.Workspace.Modes.Mode;
        ToolPoint? pointed = shown.FindAt(new Vector2(0.5f, 0.5f));
        string level = view.Save();

        ExtensionPicture clean = Draw(shown, order);
        ExtensionPicture helped = Draw(shown, order with { WithHelpers = true });
        ExtensionPicture empty = Draw(shown, order with { Rooms = [] });
        ExtensionPicture elsewhere = Draw(shown, order with { Rooms = [view.IdOf(other)] });

        Assert.AreEqual((120, 80), (clean.Width, clean.Height));
        Assert.AreNotEqual(At(empty, 60, 40), At(clean, 60, 40), "The floor of the room.");
        Assert.AreNotEqual(At(clean, 60, 40), At(helped, 60, 40), "The selection.");
        Assert.AreEqual(At(empty, 0, 0), At(clean, 0, 0), "The background.");
        Assert.AreNotEqual(clean, elsewhere);
        Assert.AreEqual(clean, Draw(shown, order), "The same order gives the same picture.");

        // The view of the user, in another size than the window has.
        ExtensionPicture present = Draw(shown, new ViewPicture(200, 100));

        Assert.AreEqual((200, 100), (present.Width, present.Height));
        Assert.AreEqual(present, Draw(shown, new ViewPicture(200, 100) { Camera = before }), "The camera of the view gives the picture of the view.");

        Assert.AreEqual(before, shown.Camera);
        Assert.AreEqual(selected, view.Workspace.Selection.Sectors);
        Assert.AreSame(room, view.Workspace.Selection.Room);
        Assert.AreEqual(mode, view.Workspace.Modes.Mode);
        Assert.AreEqual(pointed, shown.FindAt(new Vector2(0.5f, 0.5f)));
        Assert.AreEqual(level, view.Save());
        Assert.IsFalse(view.Workspace.Document.HasUnsavedChanges);
        Assert.IsNull(view.Panel.RenderingError);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void APicture_TakesAnAngleContentsAndTheRoomsBehindPortals() => WithGraphics((view, shown) =>
    {
        Room room = view.Room;
        Level level = view.Workspace.Level;
        Vector3 middle = room.WorldPos + new Vector3(room.NumXSectors * 512.0f, 0.0f, room.NumZSectors * 512.0f);
        var order = new ViewPicture(240, 160) { Camera = new ViewCamera(middle, 0.0f, -90.0f, 40000.0f), Rooms = [view.IdOf(room)], Mode = LevelModeKind.Geometry, Contents = ViewContents.None };
        ViewCamera camera = shown.Camera!;
        ViewState state = shown.State!;

        // The angle of the view changes nothing, for its own camera and for another one, and a smaller one brings the room nearer.
        ExtensionPicture plain = Draw(shown, order);

        Assert.AreEqual(plain, Draw(shown, order with { FieldOfView = state.FieldOfView }));
        Assert.AreNotEqual(plain, Draw(shown, order with { FieldOfView = 20.0f }));
        Assert.AreEqual(Draw(shown, order with { Camera = camera, FieldOfView = 20.0f }), Draw(shown, order with { Camera = null, FieldOfView = 20.0f }));

        // Names, volumes and ghost blocks are there only when they are asked for.
        ExtensionPicture named = Draw(shown, order with { Contents = ViewContents.RoomNames });

        Assert.AreNotEqual(plain, named);
        view.Panel.ShowRoomNames = true;
        Assert.AreEqual(Draw(shown, order with { Contents = state.Contents & ~(ViewContents.RoomNames | ViewContents.Volumes) }), Draw(shown, order with { Contents = null }));

        room.AddObject(level, new GhostBlockInstance { SectorPosition = new VectorInt2(3, 3), Floor = new SectorSurface { XnZp = 1024, XpZp = 1024, XnZn = 1024, XpZn = 1024 } });
        Assert.AreEqual(plain, Draw(shown, order));
        Assert.AreNotEqual(plain, Draw(shown, order with { Contents = ViewContents.GhostBlocks }));

        // The room behind a door in the floor lies deeper and farther out.
        var below = new Room(level, 30, 30, Vector3.One, "Below") { Position = room.Position - new VectorInt3(5, 4096, 5) };

        level.AssignRoomToFree(below);
        below.NormalizeRoomY();
        room.AddObject(level, new PortalInstance(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, below));

        ExtensionPicture alone = Draw(shown, order);

        Assert.AreEqual(alone, Draw(shown, order with { PortalDepth = 0 }));

        ExtensionPicture both = Draw(shown, order with { PortalDepth = 1 });

        Assert.AreNotEqual(alone, both);
        Assert.AreEqual(both, Draw(shown, order with { Rooms = null, PortalDepth = 1 }), "The first selected room.");
        Assert.AreEqual(both, Draw(shown, order with { Rooms = [view.IdOf(room), .. room.Portals.Select(portal => view.IdOf(portal.AdjoiningRoom))] }));
        Assert.AreEqual((camera, state.FieldOfView), (shown.Camera, shown.State!.FieldOfView));
        Assert.IsNull(view.Panel.RenderingError);
    });

    private static ExtensionPicture Draw(ILevelView view, ViewPicture order)
        => view.DrawAsync(order).GetAwaiter().GetResult() ?? throw new AssertFailedException("There is no picture.");

    private static uint At(ExtensionPicture picture, int x, int y)
        => BitConverter.ToUInt32(picture.Pixels.Span.Slice(((y * picture.Width) + x) * 4, 4));

    private static void WithGraphics(Action<TestView, ILevelView> test)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        WithTools([], view =>
        {
            view.Panel.InitializeRendering();
            view.Panel.ResetCamera(forceNewCamera: true);
            test(view, view.Rig.Provider.GetForExtension<ILevelView>());
        });
    }
}
