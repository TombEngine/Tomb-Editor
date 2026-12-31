using System.Linq;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.LevelProblems;

/// <summary>Goes to the places of the problems of the level of one session.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the session.</param>
/// <param name="navigation">Goes to rooms and objects.</param>
/// <param name="camera">The requests to the 3D view.</param>
public sealed class LevelProblemNavigation(LevelSession session, ISelectionService selection, RoomNavigation navigation, ICameraRequests camera)
{
    /// <summary>
    /// Selects the object of a problem, or its sector, or its room, and shows it in the 3D view. The level can have changed since the problem was found: of an object that is gone the sector is shown, and of a sector
    /// that is gone the room. The camera looks at the height of the object, or between the floor and the ceiling of the sector. An object that was selected before is no longer selected.
    /// </summary>
    /// <param name="finding">The problem.</param>
    /// <param name="place">One of its places (<see cref="LevelFinding.Places"/>), or <see langword="null"/> to go to the problem itself.</param>
    /// <returns><see langword="false"/> when the problem has no room, or a room that is no longer in the level; nothing is selected then.</returns>
    public bool GoTo(LevelFinding finding, LevelFindingPlace? place = null)
    {
        if ((place?.Room ?? finding.Room) is not { } room || !session.Level.Rooms.Contains(room))
            return false;

        navigation.SelectRoom(room);

        VectorInt2? sector = place is null ? finding.Sector : place.Sector;
        RectangleInt2? area = place is null ? finding.Area : place.Area;
        float? height = null;

        if ((place is null ? finding.Object : place.Object) is { } instance && instance.Room == room)
        {
            selection.SelectObject(instance);

            // An object can have been moved since.
            if (instance is PositionBasedObjectInstance placed)
            {
                sector = placed.SectorPosition;
                height = placed.Position.Y;
            }
        }
        else
        {
            selection.SelectObject(null);

            if (sector is { } found && !room.CoordinateInvalid(found))
                selection.SelectSectors(new SectorSelection { Start = found, End = area is { } several && !room.CoordinateInvalid(several.End) ? several.End : found });
        }

        if (sector is { } shown && !room.CoordinateInvalid(shown))
            camera.MoveCameraToSector(shown, height ?? MiddleOf(room, shown));
        else
            camera.ResetCamera();

        return true;
    }

    // A wall has no floor and no ceiling of its own, so the camera stays at the middle of the room there.
    private static float? MiddleOf(Room room, VectorInt2 sector)
    {
        var area = new RectangleInt2(sector, sector);

        return room.Sectors[sector.X, sector.Y].IsAnyWall ? null : (room.GetLowestCorner(area) + room.GetHighestCorner(area)) * 0.5f;
    }
}
