using System.Numerics;
using System.Reflection;
using System.Windows;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Rendering;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering.Graphics.Text;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// What the middle of the 3D view points at: the faces of slopes, steps and walls, the room behind an open portal, hidden rooms and objects; and when the crosshair marks it. The view draws nothing
/// here: its camera is taken as a frame takes it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportPickingTests
{
    private const float Sector = Level.SectorSizeUnit;

    [TestMethod]
    public void ASlopeADiagonalStepAndTheStepOfAWallAreFacesOfTheirOwn()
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
            Seen slope = Pick(panel);
            Assert.AreEqual(new VectorInt2(5, 5), slope.Position);
            Assert.IsTrue(slope.Face is SectorFace.Floor or SectorFace.Floor_Triangle2, slope.Face.ToString());

            Aim(panel, new Vector3(7.5f * Sector, 512.0f, 7.5f * Sector), new Vector3(9.5f * Sector, 512.0f, 5.5f * Sector));
            Assert.AreEqual(new Seen(room, new VectorInt2(9, 5), SectorFace.Wall_Diagonal_QA, null), Pick(panel));

            var before = new Vector3(4.0f * Sector, 700.0f, 8.5f * Sector);

            Aim(panel, before, new Vector3(1.0f * Sector, 256.0f, 8.5f * Sector));
            Assert.AreEqual(new Seen(room, new VectorInt2(0, 8), SectorFace.Wall_PositiveX_QA, null), Pick(panel));
            Aim(panel, before, new Vector3(1.0f * Sector, 900.0f, 8.5f * Sector));
            Assert.AreEqual(new Seen(room, new VectorInt2(0, 8), SectorFace.Wall_PositiveX_Middle, null), Pick(panel));
        });

    [TestMethod]
    public void AnOpenPortalIsSeenThrough_AndASurfaceInAPortalIsAFace()
        => WithView((rig, panel) =>
        {
            Level level = rig.Workspace.Level;
            Room room = rig.Workspace.Room;

            var pool = new Room(level, room.NumXSectors, room.NumZSectors, Vector3.One, "Pool") { Position = room.Position - new VectorInt3(0, room.GetHighestCorner(), 0) };

            level.Rooms[1] = pool;
            var portal = new PortalInstance(new RectangleInt2(10, 10, 12, 12), PortalDirection.Floor, pool);
            room.AddObject(level, portal);
            SetOpacity(PortalOpacity.None);
            rig.Workspace.Document.AnnounceRoomListChange();
            panel.ShowPortals = true;

            Aim(panel, new Vector3(11.4f * Sector, 2000.0f, 11.4f * Sector), new Vector3(11.5f * Sector, pool.WorldPos.Y, 11.5f * Sector));
            Assert.AreEqual(new Seen(pool, new VectorInt2(11, 11), SectorFace.Floor, null), Pick(panel), "The opening has no face, so the room behind it is seen.");

            SetOpacity(PortalOpacity.TraversableFaces);
            rig.Workspace.Document.AnnounceObjectChange(portal, ObjectChangeType.Change);
            Assert.AreEqual(new Seen(room, new VectorInt2(11, 11), SectorFace.Floor, null), Pick(panel));

            // Without the rooms behind the portals only the selected room is drawn.
            SetOpacity(PortalOpacity.None);
            panel.ShowPortals = false;
            Assert.AreEqual(default, Pick(panel));

            void SetOpacity(PortalOpacity opacity)
            {
                portal.Opacity = opacity;
                portal.FindOppositePortal(room).Opacity = opacity;
                room.BuildGeometry();
                pool.BuildGeometry();
            }
        });

    [TestMethod]
    public void AHiddenRoomIsPassedWhenTheOptionIsOn()
        => WithView((rig, panel) =>
        {
            Aim(panel, new Vector3(3.5f * Sector, 1024.0f, 2.5f * Sector), new Vector3(3.5f * Sector, 0.0f, 4.5f * Sector));
            rig.Workspace.Room.Properties.Hidden = true;
            Assert.AreSame(rig.Workspace.Room, Pick(panel).Room, "The option is off: a hidden room is drawn and picked as any other.");

            panel.DisablePickingForHiddenRooms = true;
            Assert.AreEqual(default, Pick(panel));
        });

    [TestMethod]
    public void AnObjectIsPickedBeforeTheFaceBehindIt_WhileItIsDrawn()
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

            Assert.AreSame(camera, Pick(panel).Object);
            Assert.AreSame(room, Pick(panel, skipObjects: true).Room);

            panel.ShowOtherObjects = false;
            Assert.AreSame(room, Pick(panel).Room, "An object that is not drawn is not picked.");
        });

    [TestMethod]
    public void TheCrosshairShowsOnlyWhileTheCameraFliesAndTheOptionIsOn()
        => WithView((_, panel) =>
        {
            panel.UpdateDisplayedCamera();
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

            bool IsMarked()
                => ((RenderScene)Call(panel, "CreateScene", Array.Empty<TextLabel>(), null, null)!).CrosshairScale > 0.0f;
        });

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
        Vector3 back = from - to;
        float distance = back.Length();

        panel.Camera = new ArcBallCamera(to, MathF.Asin(back.Y / distance), MathF.Atan2(back.X, back.Z), -1.57f, 1.57f, distance, 1.0f, 1000000.0f, MathC.DegToRad(50.0f));
        Assert.IsTrue(Vector3.Distance(from, panel.Camera.GetPosition()) < 2.0f, $"The camera is at {panel.Camera.GetPosition()} and not at {from}.");
        panel.UpdateDisplayedCamera();
    }

    // What a press of a mouse button in the middle of the view would point at.
    private static Seen Pick(LevelPanel panel, bool skipObjects = false)
    {
        panel.CollectVisibleRooms();

        object ray = Call(panel, "GetRay", panel.ClientSize.Width / 2.0f, panel.ClientSize.Height / 2.0f)!;

        if (Call(panel, "DoPicking", ray, true, skipObjects, false, null, null) is not { } hit)
            return default;

        return Get("ObjectInstance") is ObjectInstance instance ? new Seen(null, default, default, instance) : new Seen((Room)Get("Room")!, (VectorInt2)Get("Pos")!, (SectorFace)Get("Face")!, null);

        object? Get(string property)
            => hit.GetType().GetProperty(property)?.GetValue(hit);
    }

    private static object? Call(LevelPanel panel, string method, params object?[] arguments)
        => typeof(LevelPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(panel, arguments);

    // A face of a room or an object. Nothing is the default.
    private readonly record struct Seen(Room? Room, VectorInt2 Position, SectorFace Face, ObjectInstance? Object);
}
