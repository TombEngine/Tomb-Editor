#nullable enable

using NLog;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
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
    /// Builds the geometry of a room and of the rooms that the changed sectors reach through portals (<see cref="Room.GetRoomsReachedFrom"/>) while the 3D view does not draw, and tells the
    /// views that the geometry of the room changed.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The bounds of the sectors that changed.</param>
    public void RebuildArea(Room room, RectangleInt2 area)
        => RebuildAreas(new Dictionary<Room, RectangleInt2> { [room] = area });

    /// <summary>
    /// Builds the geometry of several rooms and of the rooms that the changed sectors reach through portals, each once, while the 3D view does not draw, and tells the views that the geometry of
    /// the rooms with changed sectors changed.
    /// </summary>
    /// <param name="areas">The rooms, each with the bounds of its sectors that changed.</param>
    /// <param name="others">More rooms to build as a whole, whose geometry changed too, or <see langword="null"/>.</param>
    /// <returns>The rooms that were built.</returns>
    public IReadOnlyList<Room> RebuildAreas(IReadOnlyDictionary<Room, RectangleInt2> areas, IReadOnlySet<Room>? others = null)
    {
        shell.SuspendRendering();

        try
        {
            var watch = Stopwatch.StartNew();
            Room[] reached = [.. areas.SelectMany(static area => area.Key.GetRoomsReachedFrom(area.Value)).Concat(others ?? new HashSet<Room>()).Distinct()];

            bool relight = modes.ShouldRelight();
            bool isHighQuality = settings.Get(ViewportSettings.HighQualityLightPreview);

            Parallel.ForEach(reached, room => room.Rebuild(relight, isHighQuality));
            s_logger.Debug("Edit geometry time: " + watch.ElapsedMilliseconds + "  ms");

            foreach (Room room in areas.Keys.Union(others ?? new HashSet<Room>()))
                document.AnnounceRoomGeometryChange(room);

            return reached;
        }
        finally
        {
            shell.ResumeRendering();
        }
    }
}
