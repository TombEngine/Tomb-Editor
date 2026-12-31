#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Features.Map2D;

/// <summary>What the 2D map and its depth bar do with the rooms of the open level: they show, select and move them.</summary>
/// <param name="document">The document of the open level.</param>
/// <param name="selection">The selection of the open level.</param>
/// <param name="navigation">Selects rooms and frames them in the 3D view.</param>
/// <param name="locked">Keeps locked rooms where they are.</param>
/// <param name="moves">Moves rooms.</param>
/// <param name="history">The undo history of the open level.</param>
/// <param name="camera">The requests to the camera of the 3D view, which follows a room that is dragged.</param>
internal sealed class MapRooms(
    ICurrent<ILevelDocument> document,
    ICurrent<ISelectionService> selection,
    ICurrent<RoomNavigation> navigation,
    ICurrent<LockedRooms> locked,
    ICurrent<RoomMoves> moves,
    ICurrent<EditorUndoManager> history,
    ICameraRequests camera)
{
    /// <summary>Gets the open level.</summary>
    public Level Level => document.Value.Level;

    /// <summary>Gets the selected rooms.</summary>
    public IReadOnlyList<Room> Selected => selection.Value.Rooms;

    /// <summary>Selects rooms, and frames the first one when it is another room than before.</summary>
    /// <param name="rooms">The rooms. The selection stays as it is when there are none.</param>
    public void Select(IEnumerable<Room>? rooms)
    {
        if (rooms is not null)
            navigation.Value.SelectRoomsAndResetCamera(rooms);
    }

    /// <summary>Keeps only the first of the selected rooms selected.</summary>
    public void SelectFirstOnly()
    {
        ISelectionService selected = selection.Value;

        selected.SelectRooms([selected.Room]);
    }

    /// <summary>Tells whether rooms must stay where they are, because one of them is locked and the user keeps it locked.</summary>
    /// <param name="rooms">The rooms that would move.</param>
    /// <param name="ask">Asks the user whether to unlock them.</param>
    /// <returns><see langword="true"/> when the rooms must not be moved.</returns>
    public bool StopMove(IReadOnlyCollection<Room> rooms, Func<string, MessageBoxOutcome> ask)
        => locked.Value.StopMove(rooms, ask);

    /// <summary>Moves rooms, which is no undo step yet (<see cref="RecordMove"/>).</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="delta">How far they move.</param>
    public void Move(HashSet<Room> rooms, VectorInt3 delta)
        => moves.Value.Move(rooms, delta);

    /// <summary>Announces that rooms were moved on the map, and lets the camera of the 3D view follow.</summary>
    /// <param name="rooms">The rooms.</param>
    public void AnnounceMove(HashSet<Room> rooms)
    {
        ILevelDocument changed = document.Value;

        foreach (Room room in rooms)
            changed.AnnounceRoomPositionChange(room);

        camera.ResetCamera();
    }

    /// <summary>Makes a finished move of rooms one undo step.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="delta">How far they were moved in all.</param>
    public void RecordMove(HashSet<Room> rooms, VectorInt3 delta)
        => history.Value.PushRoomsMoved(rooms.ToList(), delta);
}
