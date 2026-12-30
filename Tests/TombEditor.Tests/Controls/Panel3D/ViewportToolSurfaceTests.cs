using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Navigation;
using TombEditor.Settings;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.WPF.Controls.Rendering;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The surface that a tool of an extension finds under the mouse: the faces of the sectors and those that extensions added, as they are drawn.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolSurfaceTests
{
    private const int Cameras = 24;
    private const int Presses = 40;

    private static readonly string s_own = ExtensionServiceAccess.Describe("Test").Id;

    // The reading of the drawn faces does not go through the search of the view, so it can judge it.
    [TestMethod]
    [Timeout(5 * Patience)]
    public void APress_HitsTheFirstFaceThatIsDrawnThere_AndTellsWhatItShows()
    {
        ToolPoint? pressed = null;
        LevelTool[] tools =
        [
            Tool("Surface", Work),
            Tool("Everything", Work) with { Targets = ToolTargets.Sectors | ToolTargets.AddedFaces },
            Tool("Things", Work) with { Targets = ToolTargets.AddedFaces }
        ];

        WithTools(tools, view =>
        {
            var random = new Random(4);
            Room room = view.Room;
            int covering = 0, loose = 0, plain = 0, nothing = 0;

            ViewportToolFaceTests.Shape(room, random);
            AddFaces(room, view.Workspace.Level.Settings.Textures[0]);
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);

            ILookup<(int, int, LevelFace, AddedFaceHit?), DrawnFace> drawn = ReadDrawn(view).Faces.ToLookup(static face => (face.X, face.Z, face.Face, face.Added));

            for (int camera = 0; camera < Cameras; camera++)
            {
                ViewportToolFaceTests.Aim(view, camera, random);

                for (int press = 0; press < Presses; press++)
                {
                    var place = new Vector2(random.Next(view.Panel.ClientSize.Width), random.Next(view.Panel.ClientSize.Height));
                    LevelTool tool = tools[press % tools.Length];
                    Ray ray = view.Panel.GetRay(place.X, place.Y);
                    (float Distance, AddedFaceGroup? Group)? expected = FindNearest(room, ray, tool.Targets.HasFlag(ToolTargets.AddedFaces));

                    // The first thing hides what is behind it, also when the tool does not work on it.
                    if (expected is { } hit && !tool.Targets.HasFlag(hit.Group is { CoversFace: false } ? ToolTargets.AddedFaces : ToolTargets.Sectors))
                        expected = null;

                    pressed = null;
                    view.Choose(tool);
                    Send(view.Panel, LeftDown, 1, ((nint)place.Y << 16) | (nint)place.X);
                    Send(view.Panel, LeftUp, 0, ((nint)place.Y << 16) | (nint)place.X);
                    view.WaitForWork();

                    if (expected is not { } first)
                    {
                        Assert.IsNull(pressed, $"{tool.Name}: {pressed}");
                        nothing++;
                        continue;
                    }

                    Assert.IsNotNull(pressed, $"{tool.Name}: {first}");
                    Assert.AreEqual(first.Distance, Vector3.Distance(ray.Position, pressed.Position), 1.0f, $"{tool.Name}: {pressed}");
                    Assert.AreEqual(first.Group?.Name, pressed.Added?.Set);
                    Assert.IsTrue(drawn[(pressed.SectorX, pressed.SectorZ, pressed.Face!, pressed.Added)].Any(face => Shows(face, pressed)), pressed.ToString());
                    Assert.IsTrue(Vector3.Dot(pressed.Normal!.Value, pressed.Ray.Direction) <= 0.0f, "It looks at the viewer.");
                    Assert.IsTrue(pressed.Place is { Along: >= 0.0f and <= 1024.0f, Up: >= 0.0f and <= 1024.0f });

                    covering += first.Group is { CoversFace: true } ? 1 : 0;
                    loose += first.Group is { CoversFace: false } ? 1 : 0;
                    plain += first.Group is null ? 1 : 0;
                }
            }

            Console.WriteLine($"{covering} covering, {loose} loose, {plain} plain, {nothing} nothing");
            Assert.IsTrue(covering > 50 && loose > 20 && plain > 100 && nothing > 20);
            Assert.AreEqual(0, view.Errors.Count, string.Join(" ", view.Errors));
        });

        Task Work(ToolStroke stroke)
        {
            pressed = stroke.Press;

            return Task.CompletedTask;
        }
    }

    // Over a sector lies a covering hill of the extension itself, and a leaf of another one floats over it.
    [TestMethod]
    [Timeout(Patience)]
    public void ALooseSet_IsOnlyThereForAToolThatAsksForIt()
    {
        List<ToolPoint> points = [];
        LevelTool[] tools =
        [
            Tool("Surface", Work), Tool("Everything", Work) with { Targets = ToolTargets.Sectors | ToolTargets.AddedFaces },
            Tool("Things", Work) with { Targets = ToolTargets.AddedFaces }
        ];

        WithTools(tools, view =>
        {
            Room room = view.Room;
            var hill = new AddedFaceHit("Mine", "Hill", 0) { IsOwn = true };
            var leaf = new AddedFaceHit("Other", "Leaf", 0);

            room.Sectors[6, 3].Looks.AddFaces(CreateFlat(s_own, 100, coversFace: true, name: "Hill", extensionName: "Mine"));
            room.Sectors[6, 3].Looks.AddFaces(CreateFlat("other.leaves", 300, name: "Leaf", extensionName: "Other"));
            room.BuildGeometry();
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);

            Press(view, "Surface", 6, 3);
            Press(view, "Everything", 6, 3);
            Press(view, "Things", 6, 3);
            Press(view, "Things", 7, 4);

            CollectionAssert.AreEqual(new[] { hill, leaf, leaf }, points.Select(static point => point.Added).ToArray());
            CollectionAssert.AreEqual(new[] { 100.0f, 300.0f, 300.0f }, points.Select(static point => MathF.Round(point.PositionInRoom.Y, 2)).ToArray());
            Assert.IsTrue(points.All(static point => point is { SectorX: 6, SectorZ: 3 } && point.Face == LevelFace.Floor && point.Normal == Vector3.UnitY));

            // The geometry mode shows what collides, so nothing else is hit there.
            points.Clear();
            view.Workspace.Modes.SwitchMode(EditorMode.Geometry);
            Press(view, "Everything", 6, 3);

            Assert.AreEqual((0.0f, (AddedFaceHit?)null), (MathF.Round(points.Single().PositionInRoom.Y, 2), points[0].Added));

            // The search of an extension follows the same rules, and tells its own faces by the extension that asks.
            view.Workspace.Modes.SwitchMode(EditorMode.Lighting);

            var above = new ViewRay(room.WorldPos + new Vector3(6.5f * 1024, 900, 3.5f * 1024), -Vector3.UnitY);
            ILevelView shown = view.Rig.Provider.GetForExtension<ILevelView>();
            ILevelView others = view.Rig.Provider.GetForExtension<ILevelView>("Other");

            Assert.AreEqual(hill, shown.Find(above.Position, above.Direction)?.Added);
            Assert.AreEqual(hill with { IsOwn = false }, others.Find(above.Position, above.Direction)?.Added);
            Assert.AreEqual(leaf, shown.Find(above.Position, above.Direction, null, ToolTargets.AddedFaces)?.Added);
            Assert.IsNull(shown.Find(above.Position, above.Direction, null, ToolTargets.Objects), "The floor hides what is below it.");
        });

        Task Work(ToolStroke stroke)
            => AddAsync(stroke, points);

        static void Press(TestView view, string tool, int x, int z)
        {
            view.Choose(tool);
            view.Press(x, z);
            view.Release(x, z);
            view.WaitForWork();
        }
    }

    // A brush lies on the ground as it is drawn. From the side of a step it lies on the floor above, of which only the height is known.
    [TestMethod]
    [Timeout(Patience)]
    public void ABrush_LiesOnTheSetThatCoversTheFloor()
    {
        List<ToolPoint> points = [];

        WithTools([Tool("Brush", stroke => AddAsync(stroke, points)) with { Shape = new FloorBrush(500.0f) }], view =>
        {
            view.Room.Sectors[6, 3].Looks.AddFaces(CreateFlat(s_own, 200, coversFace: true));
            view.Room.BuildGeometry();
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            view.Choose("Brush");
            view.Move(6, 3, buttons: 0);
            Assert.AreEqual(view.Room.WorldPos.Y + 200.0f, view.Overlay!.Value.Center.Y, 0.1f);
            view.Press(6, 3);
            view.Move(7, 4);
            view.Release(7, 4);
            view.WaitForWork();

            Assert.AreEqual(2, points.Count);
            Assert.AreEqual((200.0f, true, LevelFace.Floor, Vector3.UnitY), (MathF.Round(points[0].PositionInRoom.Y, 2), points[0].Added?.IsOwn, points[0].Face, points[0].Normal));
            Assert.AreEqual((0.0f, null, LevelFace.Floor, Vector3.UnitY), (MathF.Round(points[1].PositionInRoom.Y, 2), points[1].Added, points[1].Face, points[1].Normal));
        });
    }

    // The brush goes up a step, and stays before a wall with a raised lower part and before a door to a room with a higher floor. Each is looked at from the side that X and Z tell.
    [TestMethod]
    [Timeout(Patience)]
    [DataRow("Step", -1, 0)]
    [DataRow("Step", 1, 0)]
    [DataRow("Step", 0, -1)]
    [DataRow("Step", 0, 1)]
    [DataRow("Covered step", -1, 0)]
    [DataRow("Covered step", 1, 0)]
    [DataRow("Covered step", 0, -1)]
    [DataRow("Covered step", 0, 1)]
    [DataRow("Wall", -1, 0)]
    [DataRow("Wall", 1, 0)]
    [DataRow("Wall", 0, -1)]
    [DataRow("Wall", 0, 1)]
    [DataRow("Door", -1, 0)]
    [DataRow("Door", 1, 0)]
    [DataRow("Door", 0, -1)]
    [DataRow("Door", 0, 1)]
    public void ABrushOnAnUprightSide_LiesOnTheNextFloorAsItIsDrawn(string kind, int x, int z)
    {
        List<ToolPoint> points = [];

        WithTools([Tool("Brush", stroke => AddAsync(stroke, points)) with { Shape = new FloorBrush(500.0f) }], view =>
        {
            Room room = kind == "Door" ? CreateDoor(view, x, z) : view.Room;
            (int X, int Z) raised = kind == "Door" ? (2 - (2 * x), 2 - (2 * z)) : (6, 3);
            bool isStep = kind is "Step" or "Covered step";
            Sector sector = room.Sectors[raised.X, raised.Z];

            if (kind != "Door")
                sector.Floor.SetHeight(512);

            if (kind == "Wall")
                sector.Type = SectorType.Wall;

            if (kind == "Covered step")
                sector.Looks.AddFaces(CreateFlat(s_own, 200, coversFace: true));

            // A loose set is no ground.
            sector.Looks.AddFaces(CreateFlat(s_own, 300, name: "Leaf"));
            room.BuildGeometry();
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            view.Choose("Brush");

            // Neither the floor above nor a set is in the way.
            Vector3 side = room.WorldPos + new Vector3((raised.X + 0.5f + (x * 0.5f)) * 1024.0f, 256.0f, (raised.Z + 0.5f + (z * 0.5f)) * 1024.0f);

            view.Panel.Camera = new ArcBallCamera(side, 0.0f, MathF.Atan2(x, z), -1.57f, 1.57f, 2000.0f, 1.0f, 1000000.0f, MathC.DegToRad(50.0f));
            view.Panel.UpdateDisplayedCamera();
            view.Panel.CollectVisibleRooms();

            nint middle = ((nint)(view.Panel.ClientSize.Height / 2) << 16) | (nint)(view.Panel.ClientSize.Width / 2);
            float height = kind switch { "Step" => 512.0f, "Covered step" => 712.0f, _ => 0.0f };

            Send(view.Panel, MouseMove, 0, middle);
            Assert.AreEqual(room.WorldPos.Y + height, view.Overlay!.Value.Center.Y, 0.1f);
            Send(view.Panel, LeftDown, 1, middle);
            Send(view.Panel, LeftUp, 0, middle);
            view.WaitForWork();

            ToolPoint point = points.Single();

            Assert.AreEqual((view.IdOf(room), isStep ? raised : (raised.X + x, raised.Z + z), LevelFace.Floor), (point.Room, (point.SectorX, point.SectorZ), point.Face));
            Assert.AreEqual(height, point.PositionInRoom.Y, 0.1f);
            Assert.AreEqual((null, null, null, null), (point.Added, point.Place, point.Normal, point.Texture));

            // The brush of the editor goes the same way, to the floor itself.
            view.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            view.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
            Send(view.Panel, MouseMove, 0, middle);

            Vector4 brush = view.Overlay!.Value.Center;

            Assert.AreEqual(isStep ? 512.0f : 0.0f, brush.Y - room.WorldPos.Y, 0.1f);
            Assert.AreEqual(point.Position.X, brush.X, 0.1f);
            Assert.AreEqual(point.Position.Z, brush.Z, 0.1f);
        });
    }

    // A carpet lies through a door, flat on the floor of the next room. It is hit whichever room the camera is nearer to. A mat of the next room at the same place does not change with the camera either.
    [TestMethod]
    [Timeout(Patience)]
    [DataRow(-1, 0)]
    [DataRow(1, 0)]
    [DataRow(0, -1)]
    [DataRow(0, 1)]
    public void ASetThatLiesOnTheFloorOfAnotherRoom_IsHitFromBoth(int x, int z)
        => WithTools([], view =>
        {
            Room room = CreateDoor(view, x, z, height: 0);
            Room next = room.Portals.Single().AdjoiningRoom;
            ILevelView shown = view.Rig.Provider.GetForExtension<ILevelView>();
            AddedFaceGroup carpet = CreateFlat("other.carpets", 0, name: "Carpet");
            AddedFaceGroup moved = new(carpet.ExtensionId, carpet.Target, [.. carpet.Corners.Select(corner => corner with { OffsetX = (short)(-512 * x), OffsetZ = (short)(-512 * z) })], carpet.Faces) { Name = carpet.Name };
            var random = new Random(5);

            // The half of the sector behind the door that the carpet reaches.
            Vector3 middle = room.WorldPos + new Vector3((2.5f - (1.75f * x)) * 1024.0f, 0.0f, (2.5f - (1.75f * z)) * 1024.0f);
            ViewRay[] rays = [.. Enumerable.Range(0, 200).Select(_ =>
            {
                Vector3 target = middle + new Vector3(random.Next(-200, 200) + 0.3f, 0.0f, random.Next(-200, 200) + 0.7f);
                Vector3 start = target + new Vector3(random.Next(-150, 150), random.Next(300, 900), random.Next(-150, 150));

                return new ViewRay(start, target - start);
            })];

            room.Sectors[2 - x, 2 - z].Looks.AddFaces(moved);
            room.BuildGeometry();
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            view.Panel.ShowAllRooms = true;

            CollectionAssert.AreEqual(new[] { "Carpet" }, Look(room));
            CollectionAssert.AreEqual(new[] { "Carpet" }, Look(next));

            next.Sectors[2 + x, 2 + z].Looks.AddFaces(CreateFlat("other.mats", 0, name: "Mat"));
            next.BuildGeometry();

            string?[] near = Look(room);

            Assert.AreEqual(1, near.Length);
            CollectionAssert.AreEqual(near, Look(next));

            string?[] Look(Room from)
            {
                Vector3 away = (from.WorldPos + from.GetLocalCenter()) - middle;

                Assert.IsTrue(shown.SetCamera(new ViewCamera((from.WorldPos + from.GetLocalCenter()) + (away with { Y = 0.0f }), -80.0f, 0.0f, 9000.0f)));

                return [.. shown.FindAll(rays, null, ToolTargets.Sectors | ToolTargets.AddedFaces).Select(static point => point?.Added?.Set).Distinct()];
            }
        });

    // Two rooms of three sectors with a door between them. The door is on the side against X and Z, and the floor behind it can be higher. The first room is selected.
    private static Room CreateDoor(TestView view, int x, int z, int height = 512)
    {
        Level level = view.Workspace.Level;
        var room = new Room(level, 5, 5, Vector3.One, "Room") { Position = new VectorInt3(60, 0, 60) };
        var next = new Room(level, 5, 5, Vector3.One, "Next") { Position = room.Position - new VectorInt3(3 * x, 0, 3 * z) };
        PortalDirection direction = (x, z) switch { (-1, 0) => PortalDirection.WallPositiveX, (1, 0) => PortalDirection.WallNegativeX, (0, -1) => PortalDirection.WallPositiveZ, _ => PortalDirection.WallNegativeZ };
        var place = new VectorInt2(2 - (2 * x), 2 - (2 * z));

        level.AssignRoomToFree(room);
        level.AssignRoomToFree(next);

        foreach (Sector sector in next.Sectors)
            sector.Floor.SetHeight(height);

        room.AddObject(level, new PortalInstance(new RectangleInt2(place, place), direction, next));
        room.Rebuild(relight: false);
        next.Rebuild(relight: false);
        view.Workspace.Get<RoomNavigation>().SelectRoom(room);

        return room;
    }

    // The view hides added faces with the textures in the object mode, and a hidden room is passed when the option is on.
    [TestMethod]
    [Timeout(Patience)]
    public void ASetThatIsNotDrawn_IsNotHit()
    {
        List<ToolPoint> points = [];

        WithTools([Tool("Everything", stroke => AddAsync(stroke, points)) with { Targets = ToolTargets.Sectors | ToolTargets.AddedFaces }], view =>
        {
            view.Room.Sectors[6, 3].Looks.AddFaces(CreateFlat(s_own, 200, coversFace: true, name: "Hill"));
            view.Room.BuildGeometry();
            view.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);

            SetTextures(true);
            Assert.AreEqual(("Hill", 200.0f), Press());
            SetTextures(false);
            Assert.AreEqual((null, 0.0f), Press());
            SetTextures(true);

            view.Room.Properties.Hidden = true;
            view.Panel.DisablePickingForHiddenRooms = false;
            Assert.AreEqual(("Hill", 200.0f), Press(), "The option is off: a hidden room is drawn and hit as any other.");
            view.Panel.DisablePickingForHiddenRooms = true;
            Assert.IsNull(Press());

            void SetTextures(bool isShown)
                => view.Workspace.Settings.SetAsync(UiStateSettings.ObjectBrushShowTextures, isShown).GetAwaiter().GetResult();

            (string? Set, float Height)? Press()
            {
                points.Clear();
                view.Choose("Everything");
                view.Press(6, 3);
                view.Release(6, 3);
                view.WaitForWork();

                return points.SingleOrDefault() is { } point ? (point.Added?.Set, MathF.Round(point.PositionInRoom.Y, 2)) : null;
            }
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void APoint_TellsTheKeysThatAreHeld()
    {
        List<ToolPoint> points = [];

        WithTool(stroke => AddAsync(stroke, points), view =>
        {
            view.Keys.Hold(shift: true);
            view.Press(2, 2);
            view.Keys.Hold(control: true, alt: true);
            view.Move(3, 2);
            view.Keys.Hold();
            view.Move(4, 2);
            view.Release(4, 2);
            view.WaitForWork();

            CollectionAssert.AreEqual(new[] { HeldKeys.Shift, HeldKeys.Control | HeldKeys.Alt, HeldKeys.None }, points.Select(static point => point.HeldKeys).ToArray());
        });
    }

    // The mouse goes over other sectors, over what the tool made, beside the rooms, and the tool still holds what was pressed.
    [TestMethod]
    [Timeout(Patience)]
    [DataRow(false)]
    [DataRow(true)]
    public void AToolThatKeepsThePress_GetsOnlyTheRay(bool hasPatch)
    {
        List<ToolPoint> points = [];

        WithTools([Tool("Pull", stroke => AddAsync(stroke, points)) with { KeepsPress = true, Shape = hasPatch ? new SectorPatch(2, 2) : null }], view =>
        {
            Room selected = view.Room;
            nint[] places = [At(view.Panel, selected, 3, 2), At(view.Panel, selected, 8, 8), 0, At(view.Panel, selected, 2, 2) + 1];

            view.Choose("Pull");
            view.Press(2, 2);
            view.Keys.Hold(shift: true);

            foreach (nint place in places)
            {
                Send(view.Panel, MouseMove, 1, place);

                // What moves under the mouse is not what was pressed.
                view.Room.Sectors[2, 2].Floor.SetHeight(view.Room.Sectors[2, 2].Floor.Max + 256);
                view.Room.BuildGeometry();
            }

            Assert.AreEqual(hasPatch ? new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(3, 3) } : SectorSelection.None, view.Highlight);
            Send(view.Panel, LeftUp, 0, places[^1]);
            view.Keys.Hold();
            view.WaitForWork();

            Assert.AreSame(selected, view.Room);
            Assert.AreEqual(places.Length + 1, points.Count);
            Assert.AreEqual(hasPatch ? new SectorArea(2, 2, 2, 2) : null, points[0].Area);
            Assert.IsNotNull(points[0].Place);

            for (int i = 0; i < places.Length; i++)
            {
                Ray ray = view.Panel.GetRay((int)(places[i] & 0xFFFF), (int)(places[i] >> 16));

                Assert.AreEqual(points[0] with { Ray = new ViewRay(ray.Position, ray.Direction), HeldKeys = HeldKeys.Shift }, points[i + 1]);
            }

            Vector3 way = points[0].Position - points[0].Ray.Position;

            Assert.AreEqual(1.0f, Vector3.Dot(Vector3.Normalize(way), points[0].Ray.Direction), 0.0001f, "The ray of the press goes through the place.");
        });
    }

    // The place of the press can be another one than that of the last move, for example after the view was zoomed.
    [TestMethod]
    [Timeout(Patience)]
    public void APress_DrawsTheBrushOfAToolThatKeepsIt()
        => WithTools([Tool("Pull", static stroke => AddAsync(stroke, [])) with { KeepsPress = true, Shape = new FloorBrush(500.0f) }], view =>
        {
            FieldInfo pending = typeof(RenderingPanel).GetField("_renderPending", BindingFlags.Instance | BindingFlags.NonPublic)!;

            view.Choose("Pull");
            view.Move(2, 2, buttons: 0);
            pending.SetValue(view.Panel, false);
            view.Press(3, 3);
            Assert.AreEqual(true, pending.GetValue(view.Panel));
            pending.SetValue(view.Panel, false);
            view.Move(4, 4);
            Assert.AreEqual(false, pending.GetValue(view.Panel), "The brush stays, so nothing is drawn.");
            view.Release(4, 4);
            view.WaitForWork();
        });

    [TestMethod]
    [Timeout(Patience)]
    [DataRow(false, false, false)]
    [DataRow(true, false, true)]
    [DataRow(true, true, false)]
    public void AMove_DrawsTheViewAgainOnlyWhenAShapeCanMove(bool hasShape, bool keepsPress, bool draws)
        => WithTools([Tool("Pull", static stroke => AddAsync(stroke, [])) with { KeepsPress = keepsPress, Shape = hasShape ? new FloorBrush(500.0f) : null }], view =>
        {
            view.Choose("Pull");

            var press = new ToolPoint { Room = view.IdOf(view.Room), Position = default, PositionInRoom = default, SectorX = 2, SectorZ = 2, Ray = default };
            ExtensionTool tool = view.Workspace.Modes.Tool.ExtensionTool!;
            var gesture = new ExtensionToolGesture(view.Rig.Provider.GetRequiredService<ToolStrokes>(), tool, tool.Shape, press, _ => press, static () => true);

            gesture.Begin();
            Assert.AreEqual(draws, gesture.Move(default));
            gesture.End();
            view.WaitForWork();
        });

    [TestMethod]
    [Timeout(Patience)]
    [DataRow(false)]
    [DataRow(true)]
    public void AToolThatKeepsThePress_StopsWithTheFocusAndWithTheLevel(bool isLevel)
    {
        TestView? shown = null;
        bool isCanceled = false;
        int count = 0;

        LevelTool tool = Tool("Pull", async stroke =>
        {
            try
            {
                await foreach (ToolPoint point in stroke.ReadAllAsync())
                {
                    await shown!.AddMemoAsync(point.PositionInRoom);
                    count++;
                }
            }
            catch (OperationCanceledException)
            {
                isCanceled = true;
                throw;
            }
        }) with { KeepsPress = true, Shape = new SectorPatch(2, 2) };

        WithTools([tool], view =>
        {
            shown = view;
            view.Choose("Pull");

            string before = view.Save();

            view.Press(2, 2);
            view.Move(5, 5);
            view.WaitUntil(() => count == 2, "The changes of the press and of the move.");

            if (isLevel)
            {
                view.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
                before = view.Save();
            }
            else
            {
                Send(view.Panel, KillFocus, 0, 0);
            }

            view.WaitUntil(() => isCanceled, "The tool hears of it.");
            Assert.IsFalse(view.Panel.IsGestureRunning);
            view.Move(6, 6);
            view.Release(6, 6);
            view.WaitForWork();

            Assert.AreEqual(2, count);
            Assert.AreEqual(before, view.Save());
            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
            Assert.AreEqual(0, view.Errors.Count);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void AToolThatKeepsThePress_IsUndoneAndCancelledLikeOthers()
    {
        List<ToolPoint> points = [];
        TestView? shown = null;

        LevelTool tool = Tool("Pull", async stroke =>
        {
            await foreach (ToolPoint point in stroke.ReadAllAsync())
            {
                points.Add(point);
                await shown!.AddMemoAsync(point.PositionInRoom);
            }
        }) with { KeepsPress = true };

        WithTools([tool], view =>
        {
            shown = view;
            view.Choose("Pull");

            string before = view.Save();

            view.Press(2, 2);
            view.Move(5, 5);
            view.WaitUntil(() => view.Room.Objects.Count == 2, "The changes of the press and of the move.");
            view.Workspace.Undo.Undo();
            Assert.AreEqual(2, view.Room.Objects.Count, "Nothing is undone in the middle of the stroke.");
            view.Rig.Host.RunAsync(new CommandRunRequest("CancelAnyAction")).GetAwaiter().GetResult();
            Assert.AreEqual(before, view.Save());
            view.Move(6, 6);
            view.Release(6, 6);
            view.WaitForWork();
            Assert.AreEqual(2, points.Count, "Nothing comes after Escape.");

            view.Press(2, 2);
            Send(view.Panel, MouseMove, 1, 0);
            view.WaitUntil(() => view.Room.Objects.Count == 2, "The changes of the second stroke.");
            Send(view.Panel, LeftUp, 0, 0);
            view.WaitForWork();
            Assert.AreEqual(1, view.Room.Objects.Select(static instance => instance.Position).Distinct().Count(), "Both at the pressed place.");
            view.Workspace.Undo.Undo();
            Assert.AreEqual(before, view.Save());
        });
    }

    private static async Task AddAsync(ToolStroke stroke, List<ToolPoint> points)
    {
        await foreach (ToolPoint point in stroke.ReadAllAsync())
            points.Add(point);
    }

    // A square that lies over the whole floor.
    private static AddedFaceGroup CreateFlat(string extension, short height, bool coversFace = false, string name = "", string extensionName = "")
        => new(extension, new AddedFaceTarget(SectorFace.Floor), [new(0, 0) { OffsetY = height }, new(0, 1024) { OffsetY = height }, new(1024, 1024) { OffsetY = height }, new(1024, 0) { OffsetY = height }], [new(0, 1, 2, 3)])
        {
            CoversFace = coversFace,
            Name = name,
            ExtensionName = extensionName
        };

    private static void AddFaces(Room room, LevelTexture texture)
    {
        var faces = new RandomAddedFaces(4);

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = x % 2; z < room.NumZSectors; z += 2)
                faces.Fill(room.Sectors[x, z], [texture]);
        }

        room.Rebuild(relight: false);
    }

    private static DrawnRoom ReadDrawn(TestView view)
    {
        Task<DrawnRoom?> reading = view.Rig.Provider.GetForExtension<IOpenLevel>().ReadDrawnAsync(view.IdOf(view.Room));

        view.WaitUntil(() => reading.IsCompleted, "The drawn faces.");

        return reading.Result!;
    }

    private static (float Distance, AddedFaceGroup? Group)? FindNearest(Room room, Ray ray, bool withLoose)
    {
        // An added face that lies flat on a face of a sector is in front of it.
        const float flat = 0.1f;

        var local = new Ray(ray.Position - room.WorldPos, ray.Direction);
        RoomFaces drawn = room.Drawn;
        AddedRoomFaces added = room.Added!;
        (float Distance, AddedFaceGroup? Group)? plain = null;
        (float Distance, AddedFaceGroup? Group)? other = null;

        foreach ((RoomFace face, int vertex) in drawn.GetTriangles())
        {
            if (!added.Covers(face.Id))
                Consider(ref plain, drawn.Positions[vertex], drawn.Positions[vertex + 1], drawn.Positions[vertex + 2], null, isDoubleSided: false);
        }

        foreach (AddedRoomTriangle triangle in added.GetTriangles())
        {
            AddedFaceGroup group = triangle.Face.Group;

            if (withLoose || group.CoversFace)
                Consider(ref other, added.Corners[triangle.Corner1].Position, added.Corners[triangle.Corner2].Position, added.Corners[triangle.Corner3].Position, group, added.TextureOf(triangle.Face).DoubleSided);
        }

        return other is { } nearest && nearest.Distance - flat <= (plain?.Distance ?? float.PositiveInfinity) ? other : plain;

        void Consider(ref (float Distance, AddedFaceGroup? Group)? best, Vector3 first, Vector3 second, Vector3 third, AddedFaceGroup? group, bool isDoubleSided)
        {
            bool isFront = Vector3.Dot(Vector3.Cross(second - first, third - first), local.Direction) <= 0.0f;

            if ((isFront || isDoubleSided) && Collision.RayIntersectsTriangle(local, first, second, third, true, out float distance) && distance < (best?.Distance ?? float.PositiveInfinity))
                best = (distance, group);
        }
    }

    // Whether one of the triangles of a drawn face has the place of a point, with the same direction and the same pixel.
    private static bool Shows(DrawnFace face, ToolPoint point)
    {
        if (face.Texture != point.Texture?.Texture)
            return false;

        for (int first = 0; first < face.Corners.Count; first += 3)
        {
            (DrawnCorner a, DrawnCorner b, DrawnCorner c) = (face.Corners[first], face.Corners[first + 1], face.Corners[first + 2]);
            var start = new Ray(point.Ray.Position, point.Ray.Direction);

            if (!Collision.RayIntersectsTriangle(start, a.Position, b.Position, c.Position, true, out _, out Vector3 shares))
                continue;

            var normal = Vector3.Normalize(Vector3.Cross(b.Position - a.Position, c.Position - a.Position));
            Vector2 pixel = (a.Texture * shares.X) + (b.Texture * shares.Y) + (c.Texture * shares.Z);

            if (MathF.Abs(Vector3.Dot(normal, point.Normal!.Value)) > 0.999f && (point.Texture?.Texture.File is null || Vector2.Distance(pixel, point.Texture.Pixel) < 0.5f))
                return true;
        }

        return false;
    }
}
