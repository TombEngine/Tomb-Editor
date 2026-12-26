using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.FlybyCameras;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// <c>view.current</c> over the 3D view: the camera in one meaning for every kind of camera, the face or the object that a ray hits by the rules of the pointer, the place where the pointer
/// was, and nothing of the state of the user changed by the read. The view draws nothing here: its camera is taken as a frame takes it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CurrentViewTests
{
    private const float Sector = Level.SectorSizeUnit;
    private const int MouseMove = 0x0200;
    private const int LeftDown = 0x0201;
    private const int LeftUp = 0x0202;
    private const int MouseLeave = 0x02A3;

    [TestMethod]
    public void TheReadIsAQueryWithItsEnglishTexts()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, [new(NavigationCommandIds.Current, CommandKind.Query, "Navigation.Current")]);
        });
    }

    [TestMethod]
    public void TheMiddleNamesTheFaceWithItsPointItsDistanceAndItsTexture()
        => WithView((rig, panel) =>
        {
            Room room = rig.Workspace.Room;
            var texture = new LevelTexture();

            rig.Workspace.Level.Settings.Textures.Add(texture);
            room.Sectors[3, 4].SetFaceTexture(SectorFace.Floor, FaceTextures.Tile with { Texture = texture });
            Aim(panel, new Vector3(3.5f * Sector, 1024.0f, 2.5f * Sector), new Vector3(3.5f * Sector, 0.0f, 4.5f * Sector));

            CurrentViewResult view = Read(rig);
            SeenFace face = GetFace(view.Middle);

            Assert.AreEqual(SeenKind.Face, view.Middle.First);
            Assert.AreEqual((0, 3, 4, SectorFace.Floor), (face.Room, face.X, face.Z, face.Face));
            Assert.AreEqual(room.Name, face.RoomName);
            AssertNear(new Vector3(3.5f * Sector, 0.0f, 4.5f * Sector), face.Point);
            Assert.AreEqual(MathF.Sqrt(1024.0f * 1024.0f + 4.0f * 1024.0f * 1024.0f), face.Distance, 1.0f, "The distance counts from the camera, not from the near plane.");
            Assert.IsFalse(face.InPortal);
            Assert.AreEqual(0, face.Texture?.Texture);
            Assert.AreEqual((0.0f, 0.0f, 64.0f, 64.0f), (face.Texture!.Area!.X0, face.Texture.Area.Y0, face.Texture.Area.X1, face.Texture.Area.Y1));

            Assert.AreEqual(ViewCameraMode.Orbit, view.Camera.Kind);
            AssertNear(new Vector3(3.5f * Sector, 1024.0f, 2.5f * Sector), view.Camera.Position);
            Assert.AreEqual(0.0f, MathF.IEEERemainder(view.Camera.Heading, 360.0f), 0.05f, "North is the higher z.");
            Assert.AreEqual(26.57f, view.Camera.Pitch, 0.05f);
            Assert.AreEqual((0, 3, 2), (view.Camera.Room, view.Camera.X, view.Camera.Z));
            Assert.AreEqual(0, view.SelectedRoom);
            Assert.IsNull(view.Pointer);
            Assert.IsNull(view.Rest);
            Assert.IsNull(view.Image);
        });

    [TestMethod]
    public void ASlopeADiagonalStepAndTheStepOfAWallAreNamedAsTheOtherCommandsNameThem()
        => WithView((rig, panel) =>
        {
            Room room = rig.Workspace.Room;

            // A slope up to the north, a diagonal step whose corner at the higher x and the lower z is higher, and a step of the west wall.
            room.Sectors[5, 5].Floor.SetHeight(SectorEdge.XnZp, 512);
            room.Sectors[5, 5].Floor.SetHeight(SectorEdge.XpZp, 512);
            room.Sectors[9, 5].Floor.DiagonalSplit = DiagonalSplit.XpZn;
            room.Sectors[9, 5].Floor.SetHeight(0);
            room.Sectors[9, 5].Floor.XnZp = 0;
            room.Sectors[9, 5].Floor.XpZn = 1024;
            room.Sectors[9, 5].Floor.XnZn = 1024;
            room.Sectors[9, 5].Floor.XpZp = 1024;
            room.Sectors[0, 8].Floor.SetHeight(512);
            room.BuildGeometry();

            Aim(panel, new Vector3(5.5f * Sector, 1500.0f, 3.0f * Sector), new Vector3(5.5f * Sector, 256.0f, 5.5f * Sector));
            SeenFace slope = GetFace(Read(rig).Middle);
            Assert.AreEqual((5, 5), (slope.X, slope.Z));
            Assert.IsTrue(slope.Face is SectorFace.Floor or SectorFace.Floor_Triangle2, slope.Face.ToString());
            AssertNear(new Vector3(5.5f * Sector, 256.0f, 5.5f * Sector), slope.Point);

            Aim(panel, new Vector3(7.5f * Sector, 512.0f, 7.5f * Sector), new Vector3(9.5f * Sector, 512.0f, 5.5f * Sector));
            SeenFace step = GetFace(Read(rig).Middle);
            Assert.AreEqual((9, 5, SectorFace.Wall_Diagonal_QA), (step.X, step.Z, step.Face));
            AssertNear(new Vector3(9.5f * Sector, 512.0f, 5.5f * Sector), step.Point);

            var before = new Vector3(4.0f * Sector, 700.0f, 8.5f * Sector);

            Aim(panel, before, new Vector3(1.0f * Sector, 256.0f, 8.5f * Sector));
            Assert.AreEqual((0, 8, SectorFace.Wall_PositiveX_QA), NameOf(GetFace(Read(rig).Middle)));
            Aim(panel, before, new Vector3(1.0f * Sector, 900.0f, 8.5f * Sector));
            CurrentViewResult upper = Read(rig);
            Assert.AreEqual((0, 8, SectorFace.Wall_PositiveX_Middle), NameOf(GetFace(upper.Middle)));
            Assert.AreEqual(270.0f, upper.Camera.Heading, 0.05f, "West is the lower x.");
        });

    [TestMethod]
    public void AnOpenPortalIsSeenThrough_AndASurfaceInAPortalNamesTheFaceBehindIt()
        => WithView((rig, panel) =>
        {
            Level level = rig.Workspace.Level;
            Room room = rig.Workspace.Room;

            var pool = new Room(level, room.NumXSectors, room.NumZSectors, Vector3.One, "Pool") { Position = room.Position - new VectorInt3(0, room.GetHighestCorner(), 0) };

            level.Rooms[1] = pool;
            var portal = new PortalInstance(new RectangleInt2(10, 10, 12, 12), PortalDirection.Floor, pool);
            room.AddObject(level, portal);
            room.BuildGeometry();
            pool.BuildGeometry();
            rig.Workspace.Document.AnnounceRoomListChange();
            panel.ShowPortals = true;

            var bottom = new Vector3(11.5f * Sector, pool.WorldPos.Y, 11.5f * Sector);

            Aim(panel, new Vector3(11.4f * Sector, 2000.0f, 11.4f * Sector), bottom);
            SeenPlace open = Read(rig).Middle;
            Assert.AreEqual(1, GetFace(open).Room, "The opening has no face, so the room behind it is seen.");
            Assert.AreEqual((11, 11, SectorFace.Floor), NameOf(GetFace(open)));
            Assert.IsNull(open.FaceBehind);
            AssertNear(bottom, GetFace(open).Point);

            portal.Opacity = PortalOpacity.TraversableFaces;
            portal.FindOppositePortal(room).Opacity = PortalOpacity.TraversableFaces;
            room.BuildGeometry();
            pool.BuildGeometry();
            rig.Workspace.Document.AnnounceObjectChange(portal, ObjectChangeType.Change);

            SeenPlace surface = Read(rig).Middle;
            Assert.AreEqual(0, GetFace(surface).Room);
            Assert.IsTrue(GetFace(surface).InPortal);
            Assert.AreEqual((11, 11, SectorFace.Floor), NameOf(GetFace(surface)));
            Assert.IsNotNull(surface.FaceBehind);
            Assert.AreEqual((1, 11, 11, SectorFace.Floor), (surface.FaceBehind.Room, surface.FaceBehind.X, surface.FaceBehind.Z, surface.FaceBehind.Face));
            AssertNear(bottom, surface.FaceBehind.Point);

            // Without the rooms behind the portals only the selected room is drawn.
            portal.Opacity = PortalOpacity.None;
            portal.FindOppositePortal(room).Opacity = PortalOpacity.None;
            room.BuildGeometry();
            pool.BuildGeometry();
            panel.ShowPortals = false;
            Assert.AreEqual(SeenKind.Nothing, Read(rig).Middle.First);
        });

    [TestMethod]
    public void AHiddenRoomIsPassedAsThePointerPassesIt()
        => WithView((rig, panel) =>
        {
            Aim(panel, new Vector3(3.5f * Sector, 1024.0f, 2.5f * Sector), new Vector3(3.5f * Sector, 0.0f, 4.5f * Sector));
            rig.Workspace.Room.Properties.Hidden = true;
            Assert.AreEqual(SeenKind.Face, Read(rig).Middle.First, "The option is off: a hidden room is drawn and picked as any other.");

            panel.DisablePickingForHiddenRooms = true;
            CurrentViewResult view = Read(rig);
            Assert.AreEqual(SeenKind.Nothing, view.Middle.First);
            Assert.AreEqual(0, view.Faces.Count);
            CollectionAssert.Contains(view.Shown.ToArray(), ViewOption.HiddenRoomsFaded);
        });

    [TestMethod]
    public void AnObjectInFrontIsNamedWithTheFaceBehindIt_AndReadingItSelectsNothing()
        => WithView((rig, panel) =>
        {
            Workspace workspace = rig.Workspace;
            Room room = workspace.Room;
            var target = new Vector3(6.5f * Sector, 512.0f, 6.5f * Sector);
            var camera = new CameraInstance { Position = target };

            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, false).Wait();
            room.AddObject(workspace.Level, camera);
            panel.ShowOtherObjects = true;
            Aim(panel, new Vector3(6.5f * Sector, 1024.0f, 3.5f * Sector), target);

            SeenPlace middle = Read(rig).Middle;
            Assert.AreEqual(SeenKind.Object, middle.First);
            Assert.IsNotNull(middle.Object);
            Assert.AreEqual(0, middle.Object.Summary.Room);
            Assert.AreSame(camera, ObjectAt(room, middle.Object.Summary.Index));
            Assert.IsTrue(middle.Object.Distance < GetFace(middle).Distance);
            Assert.IsTrue(GetFace(middle).Face is SectorFace.Floor or SectorFace.Wall_NegativeZ_Middle, GetFace(middle).Face.ToString());
            Assert.IsNull(workspace.Selection.Object);

            panel.ShowOtherObjects = false;
            Assert.AreEqual(SeenKind.Face, Read(rig).Middle.First, "An object that is not drawn is not seen.");
        });

    [TestMethod]
    public void AGhostBlockKeepsItsSelectedCorner()
        => WithView((rig, panel) =>
        {
            Workspace workspace = rig.Workspace;
            Room room = workspace.Room;
            var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(6, 6) };

            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, false).Wait();
            room.AddObject(workspace.Level, ghost);
            panel.ShowGhostBlocks = true;
            ghost.SelectHandle(true, SectorEdge.XnZp, SurfaceHalf.Main);
            SectorEdge? corner = ghost.SelectedCorner;
            Assert.IsNotNull(corner);

            Vector3 center = ghost.Center(true);
            Aim(panel, center + new Vector3(0.0f, 700.0f, -2500.0f), center);
            Assert.AreEqual(SeenKind.Object, Read(rig).Middle.First);
            Assert.AreEqual(corner, ghost.SelectedCorner, "Only a click takes the selected corner away.");

            // The handles of a selected ghost block are objects of the view too, and looking at one does not take it.
            workspace.Selection.SelectObject(ghost);
            Vector3 other = ghost.GetHandlePosition(true, SectorEdge.XpZn, SurfaceHalf.Main);
            ghost.SelectHandle(true, SectorEdge.XnZp, SurfaceHalf.Main);
            Aim(panel, other + new Vector3(0.0f, 700.0f, -2500.0f), other);
            Read(rig);
            Assert.AreEqual(corner, ghost.SelectedCorner);
        });

    [TestMethod]
    public void TheSameViewInFlyModeHasTheSameNumbersAndTheSameFace_AndZoomingMovesOnlyThePosition()
        => WithView((rig, panel) =>
        {
            Aim(panel, new Vector3(3.2f * Sector, 1500.0f, 2.1f * Sector), new Vector3(7.5f * Sector, 0.0f, 9.5f * Sector));
            CurrentViewResult orbit = Read(rig);

            Assert.AreEqual(ViewCameraMode.Orbit, orbit.Camera.Kind);
            Assert.IsNotNull(orbit.Camera.Pivot);
            AssertNear(new Vector3(7.5f * Sector, 0.0f, 9.5f * Sector), orbit.Camera.Pivot);

            panel.ToggleFlyMode(true);

            try
            {
                panel.UpdateDisplayedCamera();
                CurrentViewResult fly = Read(rig);

                Assert.AreEqual(ViewCameraMode.Fly, fly.Camera.Kind);
                Assert.IsNull(fly.Camera.Pivot);
                Assert.IsNull(fly.Camera.PivotDistance);
                AssertNear(ToVector(orbit.Camera.Position), fly.Camera.Position);
                Assert.AreEqual(orbit.Camera.Heading, fly.Camera.Heading, 0.05f);
                Assert.AreEqual(orbit.Camera.Pitch, fly.Camera.Pitch, 0.05f);
                Assert.AreEqual(orbit.Camera.Direction.X, fly.Camera.Direction.X, 0.001f);
                Assert.AreEqual(orbit.Camera.Direction.Y, fly.Camera.Direction.Y, 0.001f);
                Assert.AreEqual(orbit.Camera.Direction.Z, fly.Camera.Direction.Z, 0.001f);
                Assert.AreEqual(NameOf(GetFace(orbit.Middle)), NameOf(GetFace(fly.Middle)));
                AssertNear(ToVector(GetFace(orbit.Middle).Point), GetFace(fly.Middle).Point);
            }
            finally
            {
                panel.ToggleFlyMode(false);
            }

            Aim(panel, new Vector3(3.2f * Sector, 1500.0f, 2.1f * Sector), new Vector3(7.5f * Sector, 0.0f, 9.5f * Sector));
            panel.Camera.Distance *= 0.5f;
            panel.UpdateDisplayedCamera();
            CurrentViewResult near = Read(rig);

            Assert.IsNotNull(near.Camera.Pivot);
            AssertNear(ToVector(orbit.Camera.Pivot), near.Camera.Pivot);
            Assert.AreEqual(orbit.Camera.Heading, near.Camera.Heading, 0.05f);
            Assert.AreEqual(orbit.Camera.Pitch, near.Camera.Pitch, 0.05f);
            Assert.AreEqual(orbit.Camera.PivotDistance!.Value * 0.5f, near.Camera.PivotDistance!.Value, 1.0f);
            Assert.IsTrue(Vector3.Distance(ToVector(orbit.Camera.Position), ToVector(near.Camera.Position)) > Sector);
        });

    [TestMethod]
    public void APreviewIsReadAsItIsDrawn_NotAsTheCameraOfTheEditor()
        => WithView((rig, panel) =>
        {
            var position = new Vector3(4.5f * Sector, 800.0f, 4.5f * Sector);

            Aim(panel, new Vector3(9.5f * Sector, 1500.0f, 9.5f * Sector), new Vector3(12.5f * Sector, 0.0f, 12.5f * Sector));
            panel.ToggleCameraPreview(true);
            rig.Workspace.Get<ICameraRequests>().ShowPreviewFrame(FlybyFrameState.FromDegrees(position, 90.0f, 20.0f, 15.0f, 70.0f, 0.0f, 0.0f, 0.0f, DofMode.None));
            panel.UpdateDisplayedCamera();

            SeenCamera camera = Read(rig).Camera;

            Assert.AreEqual(ViewCameraMode.Preview, camera.Kind);
            AssertNear(position, camera.Position);
            Assert.AreEqual(90.0f, camera.Heading, 0.05f);
            Assert.AreEqual(-20.0f, camera.Pitch, 0.05f);
            Assert.AreEqual(15.0f, MathF.Abs(camera.Roll), 0.05f);
            Assert.AreEqual(70.0f, camera.FieldOfView, 0.05f);
            Assert.IsNull(camera.Pivot);

            panel.ToggleCameraPreview(false);
        });

    [TestMethod]
    public void ThePointerKeepsThePlaceWhereItRested_AfterItLeftAndTheCameraMoved()
        => WithView((rig, panel) =>
        {
            var pointed = new Vector3(5.5f * Sector, 0.0f, 6.5f * Sector);

            Aim(panel, new Vector3(5.5f * Sector, 1500.0f, 4.5f * Sector), pointed);
            var size = panel.ClientSize;
            int x = size.Width / 2;
            int y = size.Height / 2;

            SendMessage(panel.Handle, MouseMove, 0, Pack(x, y));
            CurrentViewResult inside = Read(rig);
            Assert.IsNotNull(inside.Pointer);
            Assert.IsTrue(inside.Pointer.Inside);
            Assert.AreEqual((5, 6, SectorFace.Floor), NameOf(GetFace(inside.Pointer.Place)));
            Assert.AreEqual(((float)x, (float)y), (inside.Pointer.Place.X, inside.Pointer.Place.Y));

            // A click marks a place at once.
            SendMessage(panel.Handle, LeftDown, 1, Pack(x, y));
            SendMessage(panel.Handle, LeftUp, 0, Pack(x, y));
            SendMessage(panel.Handle, MouseMove, 0, Pack(x + 60, y));
            Assert.AreEqual(((float)x, (float)y), (Read(rig).Rest?.Place.X, Read(rig).Rest?.Place.Y));
            SendMessage(panel.Handle, MouseMove, 0, Pack(x + 1, y));

            // It rests, crosses the view and leaves it at the edge.
            Thread.Sleep(PointerTrail.RestTime + TimeSpan.FromMilliseconds(100));
            SendMessage(panel.Handle, MouseMove, 0, Pack(x + 40, y));
            SendMessage(panel.Handle, MouseMove, 0, Pack(size.Width - 1, y));
            SendMessage(panel.Handle, MouseLeave, 0, 0);

            CurrentViewResult left = Read(rig);
            Assert.IsNotNull(left.Pointer);
            Assert.IsNotNull(left.Rest);
            Assert.AreEqual(x + 1, left.Rest.Place.X);
            Assert.IsFalse(left.Pointer.Inside);
            Assert.AreEqual(size.Width - 1, left.Pointer.Place.X);
            Assert.AreEqual((5, 6, SectorFace.Floor), NameOf(GetFace(left.Rest.Place)));
            Assert.IsFalse(left.Rest.ViewChanged);
            Assert.IsFalse(left.Rest.LevelChanged);
            Assert.IsNull(left.Rest.From);
            Assert.IsTrue(left.Rest.SecondsAgo >= 0.4, left.Rest.SecondsAgo.ToString());

            // The camera turns to another place, and an edit follows: the ray of the pointer stays the ray of then.
            Aim(panel, new Vector3(12.5f * Sector, 1500.0f, 12.5f * Sector), new Vector3(14.5f * Sector, 0.0f, 14.5f * Sector));
            rig.Workspace.Document.AnnounceRoomTextureChange(rig.Workspace.Room);
            CurrentViewResult moved = Read(rig);
            Assert.IsNotNull(moved.Rest?.From);
            Assert.IsTrue(moved.Rest.ViewChanged);
            Assert.IsTrue(moved.Rest.LevelChanged);
            AssertNear(new Vector3(5.5f * Sector, 1500.0f, 4.5f * Sector), moved.Rest.From);
            Assert.AreEqual((5, 6, SectorFace.Floor), NameOf(GetFace(moved.Rest.Place)));
            Assert.AreEqual((14, 14, SectorFace.Floor), NameOf(GetFace(moved.Middle)));

            rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
            panel.UpdateDisplayedCamera();
            Assert.IsNull(Read(rig).Pointer, "The places of another level mean nothing.");
        });

    [TestMethod]
    public void TheUserAimsWithTheCameraAfterAFlight_UntilTheySelectSomething()
        => WithView((rig, panel) =>
        {
            var position = new Vector3(5.5f * Sector, 1500.0f, 4.5f * Sector);
            ISelectionService selection = rig.Workspace.Selection;

            selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(15, 15, 15, 15) });
            Aim(panel, position, new Vector3(5.5f * Sector, 0.0f, 6.5f * Sector));
            Assert.IsFalse(Read(rig).Aiming);
            Assert.AreEqual(false, Read(rig).SelectionInView, "The user looks away from the selected sector.");

            Fly();
            CurrentViewResult after = Read(rig);
            Assert.AreEqual(ViewCameraMode.Orbit, after.Camera.Kind);
            Assert.IsTrue(after.Aiming);
            Assert.AreEqual((5, 6, SectorFace.Floor), NameOf(GetFace(after.Middle)));

            // The pointer crosses the view on its way to another window, and the user turns the camera a little.
            SendMessage(panel.Handle, MouseMove, 0, Pack(panel.ClientSize.Width - 20, 10));
            SendMessage(panel.Handle, MouseLeave, 0, 0);
            Aim(panel, position, new Vector3(5.5f * Sector, 0.0f, 7.5f * Sector));
            Assert.IsTrue(Read(rig).Aiming);
            Assert.AreEqual((5, 7, SectorFace.Floor), NameOf(GetFace(Read(rig).Middle)));

            selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(5, 6, 5, 6) });
            Assert.IsFalse(Read(rig).Aiming, "The selection is newer.");
            Assert.AreEqual(true, Read(rig).SelectionInView);

            Fly();
            Assert.IsTrue(Read(rig).Aiming, "The flight is newer again.");
            selection.SelectSectors(SectorSelection.None);
            Assert.IsTrue(Read(rig).Aiming, "Nothing is selected instead.");
            Assert.IsNull(Read(rig).SelectionInView);

            Click();
            Assert.IsFalse(Read(rig).Aiming, "A click points with the pointer.");

            panel.ToggleFlyMode(true);
            rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
            panel.UpdateDisplayedCamera();
            Assert.IsFalse(Read(rig).Aiming, "The places of another level mean nothing.");

            void Fly()
            {
                panel.ToggleFlyMode(true);
                panel.UpdateDisplayedCamera();
                Assert.IsFalse(Read(rig).Aiming, "The kind of the camera says it while it flies.");
                panel.ToggleFlyMode(false);
                panel.UpdateDisplayedCamera();
            }

            void Click()
            {
                nint place = Pack(panel.ClientSize.Width / 2, panel.ClientSize.Height / 2);

                SendMessage(panel.Handle, LeftDown, 1, place);
                SendMessage(panel.Handle, LeftUp, 0, place);
            }
        });

    [TestMethod]
    public void AskedPointsAreCountedInPartsOrPixels_AndTheFacesThatFillTheViewComeWithTheirShare()
        => WithView((rig, panel) =>
        {
            // Close over one sector, which fills the view.
            Aim(panel, new Vector3(6.5f * Sector, 700.0f, 6.45f * Sector), new Vector3(6.5f * Sector, 0.0f, 6.5f * Sector));
            var size = panel.ClientSize;

            CurrentViewResult parts = Read(rig, new CurrentViewArguments([new(0.5f, 0.5f), new(1.0f, 0.0f)]));
            Assert.AreEqual(2, parts.Points?.Count);
            Assert.AreEqual(NameOf(GetFace(parts.Middle)), NameOf(GetFace(parts.Points![0])));
            Assert.AreEqual(((float)size.Width, 0.0f), (parts.Points[1].X, parts.Points[1].Y));

            CurrentViewResult pixels = Read(rig, new CurrentViewArguments([new(size.Width / 2.0f, size.Height / 2.0f)], ViewPointUnit.View));
            Assert.AreEqual(GetFace(parts.Middle).Point, GetFace(pixels.Points![0]).Point);

            Assert.AreEqual((6, 6, SectorFace.Floor), (parts.Faces[0].X, parts.Faces[0].Z, parts.Faces[0].Face));
            Assert.IsTrue(parts.Faces[0].Percent > 50.0f, parts.Faces[0].Percent.ToString());

            // From far away many faces are seen, and the list stays short.
            Aim(panel, new Vector3(10.0f * Sector, 2900.0f, 2.0f * Sector), new Vector3(10.0f * Sector, 0.0f, 12.0f * Sector));
            CurrentViewResult wide = Read(rig);
            Assert.AreEqual(8, wide.Faces.Count);
            Assert.IsTrue(wide.MoreFaces > 0);
            CollectionAssert.AreEqual(wide.Faces.OrderByDescending(static face => face.Percent).Select(static face => face.Percent).ToArray(), wide.Faces.Select(static face => face.Percent).ToArray());
            Assert.AreEqual(0, Read(rig, new CurrentViewArguments(Faces: 0)).Faces.Count);

            CommandInvalidArgumentsException outside = Assert.ThrowsException<CommandInvalidArgumentsException>(() => Read(rig, new CurrentViewArguments([new(320.0f, 200.0f)])));
            StringAssert.Contains(outside.Message, "pointsIn");
            Assert.ThrowsException<CommandInvalidArgumentsException>(() => Read(rig, new CurrentViewArguments(Faces: 21)));
        });

    [TestMethod]
    public void AFocusAnswersThePivotAndTheDistanceThatTheReadAnswers()
        => WithView((rig, panel) =>
        {
            rig.Workspace.Settings.SetAsync(ViewportSettings.AnimateCameraOnRelocation, false).Wait();
            FocusResult focus = rig.Workspace.Get<INavigationServices>().Focus(new FocusArguments(0, new SectorRect(4, 4, 6, 6)));
            panel.UpdateDisplayedCamera();
            SeenCamera camera = Read(rig).Camera;

            Assert.IsNotNull(camera.Pivot);
            AssertNear(ToVector(focus.CameraTarget), camera.Pivot);
            Assert.AreEqual(focus.CameraDistance, camera.PivotDistance!.Value, 1.0f);
        });

    [TestMethod]
    public void AReadMovesNothingOfTheUser_AndRunsAsAnAgentRunsIt()
        => WithView((rig, panel) =>
        {
            Workspace workspace = rig.Workspace;
            using var host = GroupHostRig.Create(workspace, configure: services => services.AddSingleton<IViewReader>(panel));
            var events = new List<string>();

            Aim(panel, new Vector3(3.5f * Sector, 1024.0f, 2.5f * Sector), new Vector3(3.5f * Sector, 0.0f, 4.5f * Sector));
            workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(1, 1, 2, 3) });
            SectorSelection selection = workspace.Selection.Sectors;
            Vector3 position = panel.Camera.GetPosition();
            var target = panel.Camera.Target;
            bool undo = workspace.Undo.UndoPossible;

            workspace.Hear(change => events.Add(change.GetType().Name));

            CommandRunResult result = host.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(NavigationCommandIds.Current, "{\"points\": [{\"x\": 0.25, \"y\": 0.75}]}")).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreEqual((3, 4, SectorFace.Floor), NameOf(GetFace(result.ReadValue<CurrentViewResult>()!.Middle)));
            Assert.AreEqual(0, result.Attachments.Count, "A picture is large, so it comes only when it is asked for.");
            CollectionAssert.AreEqual(Array.Empty<string>(), events);
            Assert.AreEqual(selection, workspace.Selection.Sectors);
            Assert.IsNull(workspace.Selection.Object);
            Assert.AreEqual((position, target), (panel.Camera.GetPosition(), panel.Camera.Target));
            Assert.AreEqual(undo, workspace.Undo.UndoPossible);
        });

    [TestMethod]
    public void WithoutA3DViewTheReadIsRefused()
        => WithView((rig, panel) =>
        {
            Aim(panel, new Vector3(3.5f * Sector, 1024.0f, 2.5f * Sector), new Vector3(3.5f * Sector, 0.0f, 4.5f * Sector));
            Read(rig);

            // As the 2D map takes the place of the view.
            panel.Visibility = Visibility.Collapsed;
            CommandRefusedException hidden = Assert.ThrowsException<CommandRefusedException>(() => Read(rig));
            StringAssert.Contains(hidden.Message, "3D view");

            panel.Visibility = Visibility.Visible;
            Read(rig);
            Window.GetWindow(panel)!.WindowState = WindowState.Minimized;
            Assert.ThrowsException<CommandRefusedException>(() => Read(rig));
        });

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ThePictureShowsTheFaceThatThePointNames()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        WithView((rig, panel) =>
        {
            using var device = new VkDevice(WindowSystem.Headless);
            Workspace workspace = rig.Workspace;
            Room room = workspace.Room;
            ImageC red = ImageC.CreateNew(64, 64);

            red.Fill(new ColorC(255, 0, 0));
            string file = Path.Combine(Path.GetTempPath(), "te-current-view-" + Guid.NewGuid().ToString("N") + ".png");
            red.SaveToFile(file);

            try
            {
                var texture = new LevelTexture(workspace.Level.Settings, file);

                workspace.Level.Settings.Textures.Add(texture);
                room.Sectors[6, 7].SetFaceTexture(SectorFace.Floor, FaceTextures.Tile with { Texture = texture });
                room.BuildGeometry();
                workspace.Modes.SwitchMode(EditorMode.FaceEdit);
                Aim(panel, new Vector3(5.5f * Sector, 1500.0f, 4.5f * Sector), new Vector3(5.5f * Sector, 0.0f, 6.5f * Sector));

                // The pixel of the middle of the red floor.
                var clip = Vector4.Transform(new Vector4(6.5f * Sector, 0.0f, 7.5f * Sector, 1.0f), panel.Camera.GetViewProjectionMatrix(panel.ClientSize.Width, panel.ClientSize.Height));
                var part = new ViewPoint(clip.X / clip.W * 0.5f + 0.5f, 0.5f - clip.Y / clip.W * 0.5f);

                var services = new CurrentViewServices(panel, new GivenDevice(device));
                CurrentViewAnswer answer = services.Read(new CurrentViewArguments([part], Picture: true));

                Assert.AreEqual((6, 7, SectorFace.Floor), NameOf(GetFace(answer.Result.Points![0])));
                Assert.IsNotNull(answer.Png);

                using var stream = new MemoryStream(answer.Png.Value.ToArray());
                ImageC picture = ImageC.FromStream(stream);

                Assert.AreEqual((answer.Result.ImageWidth, answer.Result.ImageHeight), (picture.Width, picture.Height));
                ColorC pixel = picture.GetPixel((int)(part.X * picture.Width), (int)(part.Y * picture.Height));
                Assert.IsTrue(pixel is { R: > 200, G: < 60, B: < 60 }, $"The pixel is {pixel.R} {pixel.G} {pixel.B}.");
                Assert.AreEqual(0, device.ValidationErrorCount);
            }
            finally
            {
                File.Delete(file);
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void TheCrosshairShowsOnlyWhileTheCameraFliesAndTheOptionIsOn()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        WithView((_, panel) =>
        {
            using var device = new VkDevice(WindowSystem.Headless);
            panel.ShowRoomNames = false;
            panel.ShowCardinalDirections = false;
            Aim(panel, new Vector3(5.5f * Sector, 1500.0f, 4.5f * Sector), new Vector3(5.5f * Sector, 0.0f, 6.5f * Sector));

            Assert.IsTrue(panel.ShowFlyModeCrosshair, "The crosshair is on until a person turns it off.");
            Assert.IsFalse(IsMarked(), "The pointer shows the place while the camera does not fly.");

            panel.ToggleFlyMode(true);

            try
            {
                panel.UpdateDisplayedCamera();
                Assert.IsTrue(IsMarked());

                panel.ShowFlyModeCrosshair = false;
                Assert.IsFalse(IsMarked(), "The option turns it off.");
                panel.ShowFlyModeCrosshair = true;
            }
            finally
            {
                panel.ToggleFlyMode(false);
            }

            panel.UpdateDisplayedCamera();
            Assert.IsFalse(IsMarked(), "The end of the flight takes it away.");
            Assert.AreEqual(0, device.ValidationErrorCount);

            bool IsMarked()
            {
                ImageC picture = panel.Draw(device, 320, 240, []);
                return picture.GetPixel(160, 120) is { R: 255, G: 255, B: 255 } && picture.GetPixel(160, 115) is { R: 255, G: 255, B: 255 };
            }
        });
    }

    // A view of a level with one room, 20 by 20 sectors with its corner at the origin, in a window of 320 pixels, without a graphics device.
    private static void WithView(Action<SurfaceRig, LevelPanel> verify)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using LevelPanel panel = ViewportRig.CreatePanel(rig);

            var window = new Window { Content = panel, Width = 320, Height = 320, Left = -10000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None };

            try
            {
                window.Show();
                panel.ResetCamera(forceNewCamera: true);
                rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
                rig.Workspace.Room.BuildGeometry();
                rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);
                panel.ShowPortals = false;
                panel.ShowAllRooms = false;
                panel.DisablePickingForHiddenRooms = false;
                verify(rig, panel);
            }
            finally
            {
                window.Close();
            }
        });

    // Puts the camera at a point, looking at another, and takes it as the next frame does.
    private static void Aim(LevelPanel panel, Vector3 from, Vector3 to)
    {
        panel.Camera = LookCamera.FromPoints(from, to, 50.0f).ToCamera();
        panel.UpdateDisplayedCamera();
    }

    private static CurrentViewResult Read(SurfaceRig rig, CurrentViewArguments? arguments = null)
        => rig.Provider.GetRequiredService<ICurrentViewServices>().Read(arguments ?? new CurrentViewArguments()).Result;

    private static SeenFace GetFace(SeenPlace place)
        => place.Face ?? throw new AssertFailedException("No face is seen there.");

    private static (int X, int Z, SectorFace Face) NameOf(SeenFace face)
        => (face.X, face.Z, face.Face);

    private static ObjectInstance ObjectAt(Room room, int index)
        => ObjectList.Of(room)[index];

    private static Vector3 ToVector(WorldPoint point)
        => new(point.X, point.Y, point.Z);

    private static void AssertNear(Vector3 expected, WorldPoint actual)
        => Assert.IsTrue(Vector3.Distance(expected, ToVector(actual)) <= 2.0f, $"Expected {expected}, got {actual}.");

    private static nint Pack(int x, int y)
        => (y << 16) | (x & 0xFFFF);

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);

    private sealed class GivenDevice(IRhiDevice device) : IGraphicsDeviceSource
    {
        public IRhiDevice Get()
            => device;
    }
}
