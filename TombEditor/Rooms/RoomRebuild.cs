#nullable enable

using NLog;
using System.Diagnostics;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Rooms;

/// <summary>
/// Builds the geometry of rooms again after their sectors or their portals changed. A room is lit with it only in the lighting mode, at the quality of the light preview of the settings; in the
/// other modes its lighting waits for that mode.
/// </summary>
/// <param name="document">The document of the level, which tells the views that the geometry changed.</param>
/// <param name="modes">The mode, which says whether a room is lit with its geometry.</param>
/// <param name="settings">The settings, which give the quality of the light preview.</param>
/// <param name="shell">Pauses the 3D view while the geometry is built.</param>
public sealed class RoomRebuild(ILevelDocument document, IModeService modes, ISettings settings, IShellCommands shell)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Builds the geometry of a whole room and tells nobody. It may run on any thread.</summary>
    /// <param name="room">The room.</param>
    public void Rebuild(Room room)
        => room.Rebuild(modes.ShouldRelight(), settings.Get(ViewportSettings.HighQualityLightPreview));

    /// <summary>
    /// Builds the geometry of a room and of the rooms that the changed sectors reach through portals (<see cref="Room.SmartBuildGeometry"/>) while the 3D view does not draw, and tells the
    /// views that the geometry of the room changed.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The bounds of the sectors that changed.</param>
    public void RebuildArea(Room room, RectangleInt2 area)
    {
        shell.SuspendRendering();

        try
        {
            var watch = Stopwatch.StartNew();

            room.SmartBuildGeometry(area, modes.ShouldRelight(), settings.Get(ViewportSettings.HighQualityLightPreview));
            s_logger.Debug("Edit geometry time: " + watch.ElapsedMilliseconds + "  ms");
            document.AnnounceRoomGeometryChange(room);
        }
        finally
        {
            shell.ResumeRendering();
        }
    }
}
