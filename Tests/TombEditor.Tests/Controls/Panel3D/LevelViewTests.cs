using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Features.FlybyTimeline.Sequence;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The 3D view as extensions use it: the camera that they read and move, the places that they show, and what they find at a point and on a ray.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelViewTests
{
    [TestMethod]
    [Timeout(Patience)]
    public void TheCamera_IsReadAsAFlybyCameraWouldHaveIt_AndComesBackExactly() => WithView((view, shown) =>
    {
        var random = new Random(3);

        for (int i = 0; i < 40; i++)
        {
            view.Panel.Camera = new ArcBallCamera(new Vector3(random.Next(9000), random.Next(2000), random.Next(9000)), (random.NextSingle() * 3.0f) - 1.5f, random.NextSingle() * 6.2f, -1.57f, 1.57f, random.Next(200, 20000), 100.0f, 1000000.0f, 1.0f);

            Vector3 position = view.Panel.Camera.GetPosition();
            Vector3 target = view.Panel.Camera.Target;
            Matrix4x4 picture = view.Panel.Camera.GetViewProjectionMatrix(100, 100);
            var flyby = new FlybyCameraInstance();
            ViewCamera camera = shown.Camera!;

            FlybySequenceHelper.ApplyEditorCameraRotation(view.Panel.Camera, flyby);
            Assert.AreEqual(0.0f, MathF.IEEERemainder(flyby.RotationY - camera.RotationY, 360.0f), 0.05f);
            Assert.AreEqual(flyby.RotationX, camera.RotationX, 0.05f);
            AssertNear(position, camera.Position, 1.0f);
            AssertNear(target, camera.Target, 0.1f);
            Assert.AreEqual(view.IdOf(view.Room), camera.Room);

            Assert.IsTrue(shown.SetCamera(new ViewCamera(default, 10.0f, 10.0f, 5000.0f)));
            AssertNear(default, view.Panel.Camera.Target, 0.0f);
            Assert.IsTrue(shown.SetCamera(camera));
            AssertNear(position, view.Panel.Camera.GetPosition(), 1.0f);
            Assert.AreEqual(picture.M43, view.Panel.Camera.GetViewProjectionMatrix(100, 100).M43, 1.0f);
        }
    });

    [TestMethod]
    [Timeout(Patience)]
    public void ACameraWithAnotherRoom_SelectsIt_AndOneThatCannotBeIsRefusedWhole() => WithView((view, shown) =>
    {
        Room first = view.Room;
        Room other = GetOther(view);
        ViewCamera camera = shown.Camera!;

        Assert.IsTrue(shown.SetCamera(camera with { Room = null, Distance = 1.0f }));
        Assert.AreEqual(100.0f, shown.Camera!.Distance, 0.1f);
        Assert.AreSame(first, view.Workspace.Selection.Room);
        Assert.IsTrue(shown.SetCamera(camera with { Room = view.IdOf(other) }));
        Assert.AreSame(other, view.Workspace.Selection.Room);

        ViewCamera before = shown.Camera!;

        foreach (ViewCamera wrong in new[] { camera with { Target = new Vector3(float.NaN) }, camera with { RotationX = 91.0f }, camera with { RotationX = float.NaN }, camera with { Distance = float.PositiveInfinity }, camera with { Room = new RoomId(-1) } })
            Assert.ThrowsException<ArgumentException>(() => shown.SetCamera(wrong));

        Assert.AreEqual(before, shown.Camera);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void Places_AreSelectedAndLookedAt_AnObjectAtItsOwnHeight() => WithView((view, shown) =>
    {
        Room first = view.Room;
        Room other = GetOther(view);
        var memo = new MemoInstance { Position = new Vector3(1500.0f, 333.0f, 2500.0f) };

        other.AddObject(view.Workspace.Level, memo);
        view.Workspace.Settings.SetAsync(TombEditor.Settings.ViewportSettings.AnimateCameraOnRelocation, false).GetAwaiter().GetResult();
        view.Workspace.Settings.SetAsync(TombEditor.Settings.ViewportSettings.AnimateCameraOnReset, false).GetAwaiter().GetResult();

        ViewCamera before = shown.Camera!;

        Assert.IsTrue(shown.ShowObject(view.IdOf(memo)));
        Assert.AreSame(memo, view.Workspace.Selection.Object);
        Assert.AreSame(other, view.Workspace.Selection.Room);
        AssertNear(other.WorldPos + memo.Position, shown.Camera!.Target, 0.1f);
        Assert.AreEqual(before.RotationX, shown.Camera.RotationX, 0.01f);
        Assert.AreEqual(before.Distance, shown.Camera.Distance, 0.1f);

        Assert.IsTrue(shown.ShowSectors(view.IdOf(first), new SectorArea(1, 2, 2, 1)));
        Assert.AreSame(first, view.Workspace.Selection.Room);
        Assert.AreEqual(new RectangleInt2(1, 2, 2, 2), view.Workspace.Selection.Sectors.Bounds);
        AssertNear(first.WorldPos + new Vector3(2048.0f, first.GetLocalCenter().Y, 2560.0f), shown.Camera.Target, 0.1f);

        Assert.IsTrue(shown.ShowRoom(view.IdOf(other)));
        Assert.AreSame(other, view.Workspace.Selection.Room);
        AssertNear(other.WorldPos + other.GetLocalCenter(), shown.Camera.Target, 0.1f);

        ViewCamera last = shown.Camera;

        Assert.ThrowsException<ArgumentException>(() => shown.ShowRoom(new RoomId(-1)));
        Assert.ThrowsException<ArgumentException>(() => shown.ShowObject(new ObjectId(-1)));
        Assert.ThrowsException<ArgumentException>(() => shown.ShowSectors(view.IdOf(first), new SectorArea(0, 0, 500, 1)));
        Assert.AreEqual(last, shown.Camera);
        Assert.AreSame(other, view.Workspace.Selection.Room);
        Assert.IsFalse(view.Workspace.Document.HasUnsavedChanges, "Nothing of the level changes.");
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AViewThatGlidesToARoom_StopsForTheNextPlace() => WithView((view, shown) =>
    {
        var memo = new MemoInstance { Position = new Vector3(1500.0f, 333.0f, 2500.0f) };

        view.Room.AddObject(view.Workspace.Level, memo);
        view.Workspace.Settings.SetAsync(TombEditor.Settings.ViewportSettings.AnimateCameraOnRelocation, false).GetAwaiter().GetResult();
        view.Workspace.Settings.SetAsync(TombEditor.Settings.ViewportSettings.AnimateCameraOnReset, true).GetAwaiter().GetResult();

        Assert.IsTrue(shown.ShowRoom(view.IdOf(view.Room)));
        Assert.IsTrue(shown.ShowObject(view.IdOf(memo)));
        AssertStays(memo.WorldPosition);

        Assert.IsTrue(shown.ShowRoom(view.IdOf(view.Room)));
        view.Panel.MoveCameraToSector(new VectorInt2(2, 3));
        AssertStays(view.Room.WorldPos + new Vector3(2560.0f, view.Room.GetLocalCenter().Y, 3584.0f));

        void AssertStays(Vector3 place)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();

            while (watch.Elapsed < TimeSpan.FromSeconds(1.5))
            {
                SurfaceRig.Pump();
                AssertNear(place, shown.Camera!.Target, 0.1f);
            }
        }
    });

    [TestMethod]
    [Timeout(Patience)]
    public void WhileTheUserWatchesAPreview_TheViewIsTheirs() => WithView((view, shown) =>
    {
        view.Panel.ToggleCameraPreview(true);

        ViewCamera before = shown.Camera!;

        Assert.IsFalse(shown.SetCamera(before with { RotationY = before.RotationY + 20.0f }));
        Assert.IsFalse(shown.ShowRoom(view.IdOf(GetOther(view))));
        Assert.AreEqual(before, shown.Camera);
        view.Panel.ToggleCameraPreview(false);
        Assert.IsTrue(shown.SetCamera(before));
    });

    [TestMethod]
    [Timeout(Patience)]
    public void ARayDown_HitsTheFloor_AndAnObjectInItsWay() => WithView((view, shown) =>
    {
        Room room = view.Room;
        Vector3 place = room.WorldPos + new Vector3(1536.0f, 700.0f, 2560.0f);

        // Away from everything, so the answer does not depend on where the view looks.
        shown.SetCamera(new ViewCamera(new Vector3(900000.0f), 0.0f, 0.0f, 100.0f));

        ToolPoint floor = shown.Find(place, new Vector3(0.0f, -1e-30f, 0.0f))!;

        Assert.AreEqual((view.IdOf(room), 1, 2, (ObjectId?)null), (floor.Room, floor.SectorX, floor.SectorZ, floor.Object));
        Assert.AreEqual(LevelFaceKind.Floor, floor.Face!.Kind);
        Assert.AreEqual(place.X, floor.Position.X, 0.5f);
        AssertNear(floor.Position - room.WorldPos, floor.PositionInRoom, 0.1f);

        var memo = new MemoInstance { Position = floor.PositionInRoom + new Vector3(0.0f, 300.0f, 0.0f) };

        room.AddObject(view.Workspace.Level, memo);

        // The markers of objects turn to the camera, so one is hit from the side that the view looks from.
        shown.SetCamera(new ViewCamera(memo.WorldPosition, 0.0f, 0.0f, 2000.0f));
        Assert.AreEqual(view.IdOf(memo), shown.Find(shown.Camera!.Position, shown.Camera.Direction * 50.0f)?.Object);
        Assert.AreEqual(view.IdOf(memo), shown.FindAt(new Vector2(0.5f, 0.5f))?.Object);
        Assert.IsNull(shown.FindAt(new Vector2(1.5f, 0.5f)));
        Assert.IsNull(shown.FindAt(new Vector2(float.NaN, 0.5f)));

        Room other = GetOther(view);
        Vector3 inOther = other.WorldPos + new Vector3(1536.0f, 700.0f, 1536.0f);

        Assert.AreEqual(view.IdOf(other), shown.Find(inOther, -Vector3.UnitY, view.IdOf(other))?.Room);
        Assert.IsNull(shown.Find(place, -Vector3.UnitY, view.IdOf(other)));
        Assert.ThrowsException<ArgumentException>(() => shown.Find(place, Vector3.Zero));
        Assert.ThrowsException<ArgumentException>(() => shown.Find(new Vector3(float.NaN), Vector3.UnitY));
        Assert.ThrowsException<ArgumentException>(() => shown.Find(place, Vector3.UnitY, new RoomId(-1)));
    });

    private static Room GetOther(TestView view)
        => view.Workspace.Level.ExistingRooms.First(room => room != view.Room && !room.IsAlternate);

    private static void AssertNear(Vector3 expected, Vector3 actual, float inaccuracy)
        => Assert.IsTrue(Vector3.Distance(expected, actual) <= inaccuracy, $"{expected} and not {actual}.");

    private static void WithView(Action<TestView, ILevelView> test)
        => WithTools([], view =>
        {
            view.Panel.ResetCamera(forceNewCamera: true);
            test(view, view.Rig.Provider.GetForExtension<ILevelView>());
        });
}
