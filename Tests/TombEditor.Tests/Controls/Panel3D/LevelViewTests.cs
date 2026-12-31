using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.FlybyTimeline.Sequence;
using TombEditor.Lighting;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;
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

    // The rays go down from under the ceiling over the whole room, some beside it.
    [TestMethod]
    [Timeout(Patience)]
    public void ManyRays_HitWhatEachHitsAlone() => WithView((view, shown) =>
    {
        ViewRay[] rays = [.. from x in Enumerable.Range(0, 24) from z in Enumerable.Range(0, 24) select new ViewRay(view.Room.WorldPos + new Vector3((x * 500) - 300, 900, (z * 500) - 300), new Vector3(0.1f, -3.0f, 0.2f))];
        IReadOnlyList<ToolPoint?> points = shown.FindAll(rays, view.IdOf(view.Room));

        CollectionAssert.AreEqual(rays.Select(ray => shown.Find(ray.Position, ray.Direction, view.IdOf(view.Room))).ToArray(), points.ToArray());
        Assert.IsTrue(points.Any(static point => point is null) && points.Count(static point => point is not null) > 100);
        Assert.AreEqual(0, shown.FindAll([]).Count);
        Assert.ThrowsException<ArgumentException>(() => shown.FindAll([rays[0], new ViewRay(default, default)]));

        Task<IReadOnlyList<ToolPoint?>> elsewhere = Task.Run(() => shown.FindAll(rays, view.IdOf(view.Room)));

        view.WaitUntil(() => elsewhere.IsCompleted, "The search from another thread.");
        CollectionAssert.AreEqual(points.ToArray(), elsewhere.Result.ToArray());
    });

    [TestMethod]
    [Timeout(Patience)]
    public void WithoutALevel_NothingIsFound() => WithView((view, _) =>
    {
        IServiceProvider services = view.Rig.Provider;
        var closed = new LevelView(new NoLevel(), services.GetRequiredService<ICurrent<ISelectionService>>(), services.GetRequiredService<ILevelSelection>(), services.GetRequiredService<LevelIds>(), services.GetRequiredService<ICameraRequests>(),
            services.GetRequiredService<ICurrent<ILevelLighting>>(), services.GetRequiredService<IUserActivity>());
        var down = new ViewRay(view.Room.WorldPos + new Vector3(1536.0f, 700.0f, 1536.0f), -Vector3.UnitY);

        using IDisposable attached = closed.Attach(view.Panel);
        ILevelView shown = closed.For("Test");

        CollectionAssert.AreEqual(new ToolPoint?[] { null, null }, shown.FindAll([down, down]).ToArray());
        Assert.IsNull(shown.Find(down.Position, down.Direction));
        Assert.IsNull(shown.FindAt(new Vector2(0.5f, 0.5f)));
        Assert.IsNull(shown.Camera);
        Assert.IsNull(shown.State);
        Assert.IsFalse(shown.LightAsync([]).Result);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void TheState_HasTheMouseTheAngleTheSizeAndTheContents() => WithView((view, shown) =>
    {
        ViewState state = shown.State!;

        Assert.AreEqual((view.Panel.ClientSize.Width, view.Panel.ClientSize.Height, ViewCameraKind.Orbit), (state.Width, state.Height, state.CameraKind));
        Assert.AreEqual(float.RadiansToDegrees(view.Panel.Camera.FieldOfView), state.FieldOfView, 0.01f);

        view.Panel.CollectVisibleRooms();
        view.Move(3, 2, buttons: 0);

        ToolPoint place = shown.FindAt(shown.State!.Pointer!.Value, ToolTargets.Sectors)!;

        Assert.AreEqual((view.IdOf(view.Room), 3, 2), (place.Room, place.SectorX, place.SectorZ));

        // A press alone does not take the pointer away, unlike the outline of a volume.
        view.Press(3, 2);
        view.Release(3, 2);
        Assert.IsNotNull(shown.State!.Pointer);

        view.Panel.ShowMoveables = view.Panel.ShowHorizon = view.Panel.ShowRoomNames = false;
        ViewContents some = shown.State!.Contents;
        view.Panel.ShowMoveables = view.Panel.ShowHorizon = view.Panel.ShowRoomNames = true;
        Assert.AreEqual(ViewContents.None, some & (ViewContents.Moveables | ViewContents.Sky | ViewContents.RoomNames));
        Assert.AreEqual(some | ViewContents.Moveables | ViewContents.Sky | ViewContents.RoomNames, shown.State!.Contents);

        view.Rig.Provider.GetRequiredService<IViewportService>().SetFlyMode(true);
        Assert.AreEqual((ViewCameraKind.Flight, null), (shown.State!.CameraKind, shown.State.Pointer));
        view.Rig.Provider.GetRequiredService<IViewportService>().SetFlyMode(false);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void ChosenRooms_AreLit_AndTheLevelIsNotChanged() => WithView((view, shown) =>
    {
        Room room = view.Room;
        Room other = GetOther(view);
        string before = view.Save();

        room.InvalidateLighting();
        other.InvalidateLighting();

        Assert.ThrowsException<ArgumentException>(() => shown.LightAsync([view.IdOf(room), new RoomId(-1)]).GetAwaiter().GetResult());
        Assert.IsTrue(room.PendingRelight);

        view.User.IsWindowOpen = true;
        Assert.IsFalse(shown.LightAsync([view.IdOf(room)]).Result);
        Assert.IsTrue(room.PendingRelight);
        view.User.IsWindowOpen = false;

        Assert.IsTrue(shown.LightAsync([view.IdOf(room)], inBestQuality: true).Result);
        Assert.AreEqual((false, true), (room.PendingRelight, other.PendingRelight));
        Assert.AreEqual(before, view.Save());
        Assert.IsFalse(view.Workspace.Document.HasUnsavedChanges);
        Assert.IsFalse(view.Workspace.Undo.UndoPossible);
        Assert.ThrowsException<TaskCanceledException>(() => shown.LightAsync([view.IdOf(other)], cancellationToken: new CancellationToken(true)).GetAwaiter().GetResult());
        Assert.IsTrue(other.PendingRelight);
    });

    // A flip room lies at the place of its room. Without the name of a room, the one that the view shows is searched.
    [TestMethod]
    [Timeout(Patience)]
    public void AFlipRoom_HasItsOwnSets() => WithView((view, shown) =>
    {
        Room room = view.Room;

        view.Workspace.Get<FlipRooms>().Make(room, 1);

        Room flipped = room.AlternateRoom!;
        ViewRay[] down = [new(room.WorldPos + new Vector3(2.5f * 1024, 900, 2.5f * 1024), -Vector3.UnitY)];

        foreach ((Room target, string name) in new[] { (room, "Dry"), (flipped, "Wet") })
        {
            target.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test.waves", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)], [new(0, 1, 2, 3)]) { Name = name });
            target.Rebuild(relight: false);
        }

        view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
        Assert.AreEqual((view.IdOf(room), "Dry"), Look(view.IdOf(room)));
        Assert.AreEqual((view.IdOf(flipped), "Wet"), Look(view.IdOf(flipped)));

        view.Panel.CollectVisibleRooms();
        Assert.AreEqual((view.IdOf(room), "Dry"), Look(null));
        Assert.IsTrue(shown.ShowRoom(view.IdOf(flipped)));
        view.Panel.CollectVisibleRooms();
        Assert.AreEqual((view.IdOf(flipped), "Wet"), Look(null));

        (RoomId, string?) Look(RoomId? place)
            => shown.FindAll(down, place, ToolTargets.AddedFaces)[0] is { } point ? (point.Room, point.Added?.Set) : default;
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AModel_HasTheDirectionOfItsTriangle_AndAnIconHasNone() => WithView((view, shown) =>
    {
        // A square that is tilted, so that turning and stretching the model shows in its direction.
        var square = new WadPolygon { Shape = WadPolygonShape.Quad, Index0 = 0, Index1 = 1, Index2 = 2, Index3 = 3, Texture = new TextureArea { Texture = new WadTexture(ImageC.CreateNew(1, 1)) } };
        var mesh = new WadMesh { VertexPositions = [new(-400, 0, -400), new(400, 300, -400), new(400, 300, 400), new(-400, 0, 400)], Polys = [square] };
        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var model = new StaticInstance { WadObjectId = new WadStaticId(900), Position = new Vector3(5000.0f, 300.0f, 5000.0f), RotationY = 30.0f, Scale = 1.5f };

        wad.Statics.Add(model.WadObjectId, new WadStatic(model.WadObjectId) { Mesh = mesh });
        view.Workspace.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
        view.Panel.ShowStatics = true;
        view.Room.AddObject(view.Workspace.Level, model);

        ToolPoint above = Look(new Vector3(0, 900, 0), -Vector3.UnitY);
        ToolPoint beside = Look(new Vector3(100, 900, 0), -Vector3.UnitY);
        ToolPoint behind = Look(new Vector3(0, 900, 100), -Vector3.UnitY);
        ToolPoint below = Look(new Vector3(0, -900, 0), Vector3.UnitY);
        Vector3 normal = above.Normal!.Value;

        Assert.AreEqual(1.0f, normal.Length(), 0.001f);
        Assert.IsTrue(normal.Y is > 0.8f and < 0.99f);
        Assert.AreEqual(0.0f, Vector3.Dot(normal, beside.Position - above.Position), 0.05f);
        Assert.AreEqual(0.0f, Vector3.Dot(normal, behind.Position - above.Position), 0.05f);
        AssertNear(-normal, below.Normal!.Value, 0.001f);

        ToolPoint Look(Vector3 from, Vector3 direction)
        {
            ToolPoint point = shown.Find(model.WorldPosition + from, direction)!;

            Assert.AreEqual((view.IdOf(model), null, null, null), (point.Object, point.Face, point.Place, point.Texture));

            return point;
        }

        var memo = new MemoInstance { Position = new Vector3(3000.0f, 333.0f, 3000.0f) };

        view.Room.AddObject(view.Workspace.Level, memo);
        shown.SetCamera(new ViewCamera(memo.WorldPosition, 0.0f, 0.0f, 2000.0f));

        ToolPoint icon = shown.FindAt(new Vector2(0.5f, 0.5f))!;

        Assert.AreEqual((view.IdOf(memo), null, null, null), (icon.Object, icon.Normal, icon.Place, icon.Texture));
    });

    // Through an open portal the ray goes on into the next room. A surface on it is a face, and a set can cover that one.
    [TestMethod]
    [Timeout(Patience)]
    public void APortal_IsOnlyInTheWayWhereItIsDrawn() => WithView((view, shown) =>
    {
        Level level = view.Workspace.Level;
        var below = new Room(level, 10, 10, Vector3.One, "Below") { Position = new VectorInt3(60, 0, 60) };
        var above = new Room(level, 10, 10, Vector3.One, "Above") { Position = below.Position + new VectorInt3(0, below.GetHighestCorner(), 0) };
        var portal = new PortalInstance(new RectangleInt2(2, 2, 3, 3), PortalDirection.Ceiling, above);

        level.AssignRoomToFree(below);
        level.AssignRoomToFree(above);
        below.AddObject(level, portal);
        below.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("test.waves", new AddedFaceTarget(SectorFace.Ceiling), [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)], [new(3, 2, 1, 0)]) { CoversFace = true, Name = "Waves" });
        view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
        Rebuild();

        Assert.IsNull(Look(view.IdOf(below)), "The portal is a hole.");
        Assert.AreEqual((view.IdOf(above), LevelFaceKind.Ceiling), (Look(view.IdOf(above))?.Room, Look(view.IdOf(above))!.Face!.Kind));

        portal.Opacity = PortalOpacity.TraversableFaces;
        Rebuild();

        Assert.AreEqual((view.IdOf(below), LevelFace.Ceiling, "Waves"), (Look(view.IdOf(below))?.Room, Look(view.IdOf(below))?.Face, Look(view.IdOf(below))?.Added?.Set));

        ToolPoint? Look(RoomId room)
            => shown.Find(below.WorldPos + new Vector3(2.5f * 1024, 500, 2.5f * 1024), Vector3.UnitY, room);

        void Rebuild()
            => level.ExistingRooms.ToList().ForEach(static room => room.Rebuild(relight: false));
    });

    private sealed class NoLevel : ILevelSessionHost
    {
        public LevelSession? Current => null;

        public LevelSession Open(Level level)
            => throw new NotSupportedException();
    }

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
