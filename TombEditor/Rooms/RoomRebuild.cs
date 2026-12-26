#nullable enable

using NLog;
using System.Diagnostics;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>
/// Builds the geometry of rooms again after their sectors or their portals changed. A room is lit with it only in the lighting mode, at the quality of the light preview of the settings; in the
/// other modes its lighting waits for that mode.
/// </summary>
/// <param name="editor">The editor whose mode and settings say how a room is lit, and whose views hear of the change.</param>
public sealed class RoomRebuild(Editor editor)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Builds the geometry of a whole room and tells nobody. It may run on any thread.</summary>
    /// <param name="room">The room.</param>
    public void Rebuild(Room room)
        => room.Rebuild(editor.ShouldRelight, editor.Settings.Get(ViewportSettings.HighQualityLightPreview));

    /// <summary>
    /// Builds the geometry of a room and of the rooms that the changed sectors reach through portals (<see cref="Room.SmartBuildGeometry"/>) while the 3D view does not draw, and tells the
    /// views that the geometry of the room changed.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The bounds of the sectors that changed.</param>
    public void RebuildArea(Room room, RectangleInt2 area)
    {
        editor.SuspendRendering();

        try
        {
            var watch = Stopwatch.StartNew();

            room.SmartBuildGeometry(area, editor.ShouldRelight, editor.Settings.Get(ViewportSettings.HighQualityLightPreview));
            s_logger.Debug("Edit geometry time: " + watch.ElapsedMilliseconds + "  ms");
            editor.RoomGeometryChange(room);
        }
        finally
        {
            editor.ResumeRendering();
        }
    }
}
