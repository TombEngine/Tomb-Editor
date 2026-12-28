using System.Reflection;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The end of a drag of a ghost block renews the room that holds it, with its slide arrows and the marks of illegal slopes. A click in the view can select an object of any room without selecting the
/// room, so that need not be the selected one. The view has no graphics device here and so no gizmo: the test tells the view that the gizmo was held.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class GhostBlockDragTests
{
    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public void TheEndOfADragRenewsTheRoomOfTheGhostBlock(bool isInSelectedRoom, bool isInterrupted) => StaUiThread.Run(() =>
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        using SurfaceRig rig = SurfaceRig.Create();
        using LevelPanel panel = ViewportRig.CreatePanel(rig);
        using IDisposable window = ViewportRig.Show(panel);
        Workspace workspace = rig.Workspace;
        Room selected = rig.Handles.Hall;

        // A room without a portal to the selected one, so that nothing else renews it.
        Room room = isInSelectedRoom
            ? selected
            : workspace.Level.ExistingRooms.First(other => other != selected && other.NumXSectors > 4 && !selected.Portals.Any(portal => portal.AdjoiningRoom == other));

        var ghostBlock = new GhostBlockInstance { SectorPosition = room.Sectors[2, 2].HasGhostBlock ? new VectorInt2(3, 2) : new VectorInt2(2, 2) };
        room.AddObject(workspace.Level, ghostBlock);
        workspace.Selection.SelectRooms([selected]);
        workspace.Selection.SelectObject(ghostBlock);
        Assert.AreSame(selected, workspace.Selection.Room, "The room stays selected.");

        panel.ResetCamera(forceNewCamera: true);
        typeof(LevelPanel).GetField("_gizmoEnabled", Hidden)!.SetValue(panel, true);
        ghostBlock.SelectedCorner = SectorEdge.XnZp;
        ghostBlock.Move(4 * Level.FullClickHeight);

        var renewed = new List<Room>();

        void Hear(object message)
        {
            if (message is RoomSectorPropertiesChangedMessage changed)
                renewed.Add(changed.Room);
        }

        using (workspace.Hear(Hear))
        {
            // An interrupted drag is one that loses the focus with the button still down.
            if (isInterrupted)
                typeof(LevelPanel).GetMethod("OnPointerCanceled", Hidden)!.Invoke(panel, null);
            else
                typeof(LevelPanel).GetMethod("OnMouseButtonUpLeft", Hidden)!.Invoke(panel, [new System.Drawing.Point(5, 5)]);
        }

        CollectionAssert.AreEqual(new[] { room }, renewed);
    });
}
