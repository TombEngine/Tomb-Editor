#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>
/// The legacy wrappers of the Rooms commands: each reads the selection of the editor, calls the core (<see cref="IRoomServices"/>), and shows a refusal of the core as the toast that the old
/// command showed. The bodies of these commands in <see cref="CommandHandler"/> call these methods, and so does every other caller of a legacy id (the menu, the keys, the host), so every path
/// runs the same code.
/// </summary>
/// <remarks>
/// A wrapper is Interactive, as every legacy id is: it shows a toast, or a prompt. The commands that ask the user in the middle of their work (the delete of rooms, the rotate and the mirror, the merge, the
/// crop, the search by tags) have no method here: their bodies in <see cref="CommandHandler"/> call the <see cref="EditorActions"/> method that holds the
/// dialog, and that method runs the same body as the core (the dialog decides what the core takes as an argument).
/// </remarks>
internal sealed class RoomCommandWrappers
{
    private readonly Editor _editor;
    private readonly IRoomServices _services;
    private readonly Func<string, MessageBoxOutcome>? _askToUnlock;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoomCommandWrappers"/> class.
    /// </summary>
    /// <param name="editor">The editor whose selection the wrappers read.</param>
    /// <param name="services">The cores that the wrappers call.</param>
    /// <param name="askToUnlock">Answers the question to unlock locked rooms before a move, or <see langword="null"/> to show the message box (a test answers it).</param>
    public RoomCommandWrappers(Editor editor, IRoomServices services, Func<string, MessageBoxOutcome>? askToUnlock = null)
    {
        _editor = editor;
        _services = services;
        _askToUnlock = askToUnlock;
    }

    /// <summary>
    /// Creates the wrappers over the cores of an editor, for the legacy table, which has no container.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The wrappers.</returns>
    public static RoomCommandWrappers For(Editor editor)
        => new(editor, new RoomServices(new EditorAccessor(() => editor), selectResults: true));

    /// <summary>Selects the room that was selected before the current one.</summary>
    public void SelectPrevious()
        => CommandRefusedException.ReportOn(_editor, () => _services.SelectPrevious());

    /// <summary>Adds a new room in the first free slot.</summary>
    public void Add()
        => CommandRefusedException.ReportOn(_editor, () => _services.Add(new AddRoomArguments()));

    /// <summary>Moves the selected rooms, with their flip rooms. A locked room asks whether to unlock the rooms instead (the unlock ends the command, as it always did).</summary>
    /// <param name="delta">The distance: sectors on X and Z, units on Y.</param>
    public void MoveSelected(VectorInt3 delta)
    {
        if (_editor.SelectedRooms is null)
            return;

        if (EditorActions.CheckForLockedRooms(null, [.. _editor.SelectedRooms.SelectMany(static room => room.Versions).Distinct()], _askToUnlock))
            return;

        // The step height of the editor can be zero, and a move of no distance is no move.
        if (delta == VectorInt3.Zero)
            return;

        CommandRefusedException.ReportOn(_editor, () => _services.Move(new MoveRoomsArguments(GetSlots(_editor.SelectedRooms), delta.X, delta.Y, delta.Z)));
    }

    /// <summary>Copies the selected room.</summary>
    public void Duplicate()
    {
        if (_editor.SelectedRoom is not { } room)
            return;

        CommandRefusedException.ReportOn(_editor, () => _services.Duplicate(new RoomArguments(_services.GetSlot(room))));
    }

    /// <summary>Selects the rooms that are connected to the selected rooms.</summary>
    public void SelectConnected()
        => CommandRefusedException.ReportOn(_editor, () => _services.SelectConnected(new RoomsArguments(GetSlots(_editor.SelectedRooms))));

    /// <summary>Toggles a flag of the selected room.</summary>
    /// <param name="flag">The flag.</param>
    public void SetFlag(RoomFlag flag)
    {
        if (_editor.SelectedRoom is not { } room)
            return;

        CommandRefusedException.ReportOn(_editor, () => _services.SetFlag(new SetRoomFlagArguments(_services.GetSlot(room), flag)));
    }

    /// <summary>Asks for a name for the selected room and renames it.</summary>
    /// <param name="args">The arguments of the command.</param>
    public void Rename(CommandArgs args)
    {
        if (_editor.SelectedRoom is not { } room)
            return;

        string? name = InputBox.Show(args.Window, "Edit room's name", "Insert the name of this room:", room.Name, allowEmpty: true);

        if (name is null)
            return;

        CommandRefusedException.ReportOn(_editor, () => _services.Rename(new RenameRoomArguments(_services.GetSlot(room), name)));
    }

    /// <summary>Splits the selected sectors, with one sector more around them, off the selected room.</summary>
    /// <param name="window">The window that owns the dialogs.</param>
    public void Split(IWindowOwner? window)
    {
        if (!EditorActions.CheckForRoomAndSectorSelection(window))
            return;

        Room room = _editor.SelectedRoom;
        SectorRegion selected = _editor.SelectedSectors.Region;

        CommandRefusedException.ReportOn(
            _editor,
            () =>
            {
                RectangleInt2 area = RectangularRegion.Require(selected, "Splitting a room").Intersect(room.LocalArea);

                // A selection that does not touch the room leaves nothing to split, as it always did.
                if (area.X0 > area.X1 || area.Y0 > area.Y1)
                    throw new CommandRefusedException("Selected area is not suitable for splitting.", PopupType.Error);

                _services.Split(new SplitRoomArguments(_services.GetSlot(room), SectorRect.From(area)));
            });
    }

    /// <summary>Creates a room next to the selected room, at the selected sectors.</summary>
    /// <param name="side">Where the new room is.</param>
    public void CreateAdjoining(RoomSide side)
    {
        if (_editor.SelectedRoom is not { } room)
            return;

        SectorSelection selection = _editor.SelectedSectors;

        CommandRefusedException.ReportOn(
            _editor,
            () =>
            {
                if (!selection.Empty && !selection.Valid)
                    throw new CommandRefusedException("Selection is invalid. Can't create new room.", PopupType.Error);

                SectorRect? area = null;

                if (!selection.Empty)
                {
                    RectangularRegion.Require(selection.Region, "Creating an adjoining room");

                    // The old command moved a selection that sticks out of the room into the room (the selection of an older room size) the way the room does for this side,
                    // and the core takes a rectangle inside the room.
                    SectorSelection clamped = selection.ClampToRoom(room, PortalInstance.GetDirection(RoomServices.ToPortalDirection(side)))
                        ?? throw new CommandRefusedException("Can't create adjoining room. \nSelection is inside border walls.", PopupType.Error);

                    area = SectorRect.From(clamped.Bounds);
                }

                _services.CreateAdjoining(new CreateAdjoiningRoomArguments(_services.GetSlot(room), side, area));
            });
    }

    /// <summary>Selects the rooms of a kind.</summary>
    /// <param name="kind">The kind.</param>
    public void SelectWhere(RoomSelectionKind kind)
        => CommandRefusedException.ReportOn(_editor, () => _services.SelectWhere(new SelectRoomsWhereArguments(kind)));

    /// <summary>Selects the flip room of the selected room, or the base room when a flip room is selected.</summary>
    public void SwitchFlip()
    {
        if (_editor.SelectedRoom is not { } room)
            return;

        CommandRefusedException.ReportOn(_editor, () => _services.SwitchFlip(new RoomArguments(_services.GetSlot(room))));
    }

    private int[] GetSlots(IEnumerable<Room> rooms)
        => [.. rooms.Select(_services.GetSlot)];
}
