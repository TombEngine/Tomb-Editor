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
    /// that is gone the room.
    /// </summary>
    /// <param name="finding">The problem.</param>
    /// <returns><see langword="false"/> when the problem has no room, or a room that is no longer in the level; nothing is selected then.</returns>
    public bool GoTo(LevelFinding finding)
    {
        if (finding.Room is not { } room || !session.Level.Rooms.Contains(room))
            return false;

        navigation.SelectRoom(room);

        VectorInt2? sector = finding.Sector;

        if (finding.Object is { } instance && instance.Room == room)
        {
            selection.SelectObject(instance);

            // An object can have been moved since.
            if (instance is PositionBasedObjectInstance placed)
                sector = placed.SectorPosition;
        }
        else if (sector is { } found && !room.CoordinateInvalid(found))
        {
            selection.SelectSectors(new SectorSelection { Start = found, End = found });
        }

        if (sector is { } shown && !room.CoordinateInvalid(shown))
            camera.MoveCameraToSector(shown);
        else
            camera.ResetCamera();

        return true;
    }
}
