#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Rooms"/>: their entries in the command table (<see cref="AddTo"/>), and the wrappers that their bodies call. A wrapper reads the selection of
/// the user, calls the core (<see cref="RoomServices"/>), and shows a refusal of the core as a toast. Every caller of an interactive id (the menu, the keys, the host) runs
/// the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// A wrapper is Interactive, as every interactive id is: it shows a toast, or a prompt. The commands that ask the user in the middle of their work (the delete of rooms, the rotate and the mirror, the merge,
/// the crop, the search by tags, the export and the import) have no wrapper: their bodies (<see cref="RoomStructureCommands"/>, <see cref="RoomFileInteractiveCommands"/>) show the dialog and run the
/// same service as the core where there is one (the dialog decides what the service takes as an argument). The Rooms group claims the entries but two: the ambient light (the Lights group) and the classic portal mirror,
/// which works on the selected portal (the Sectors group).
/// </remarks>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="document">The document of the level, which has the step height.</param>
/// <param name="lockedRooms">Stops a move of locked rooms.</param>
/// <param name="rooms">The cores that make and move rooms, which select what they made.</param>
/// <param name="splitting">Splits rooms.</param>
/// <param name="names">Renames rooms.</param>
/// <param name="properties">The cores that change the properties of rooms.</param>
/// <param name="selecting">The cores that select rooms.</param>
/// <param name="askToUnlock">Answers the question to unlock locked rooms before a move, or <see langword="null"/> to show the message box (a test answers it).</param>
internal sealed class RoomInteractiveCommands(
    ISelectionService selection,
    INotificationService notifications,
    ILevelDocument document,
    LockedRooms lockedRooms,
    RoomServices rooms,
    RoomSplitting splitting,
    RoomNames names,
    RoomPropertyServices properties,
    RoomSelectionServices selecting,
    Func<string, MessageBoxOutcome>? askToUnlock = null)
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Rooms"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    /// <param name="editAmbientLight">The body of the ambient light command, which opens the color picker of a feature slice.</param>
    /// <param name="applyRoomProperties">The body of the room properties command, which opens the tool window of a feature slice.</param>
    /// <param name="cropRoom">The body of the crop, which opens the resize window of a feature slice.</param>
    /// <param name="selectRoomsByTags">The body of the search by tags, which opens the window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable commands, Action<CommandArgs> editAmbientLight, Action<CommandArgs> applyRoomProperties, Action<CommandArgs> cropRoom, Action<CommandArgs> selectRoomsByTags)
    {
        InteractiveCommandTable<RoomInteractiveCommands> table = commands.For<RoomInteractiveCommands>();

        table.Add("SelectPreviousRoom", "Select previous room", CommandType.Rooms, static (rooms, _) => rooms.SelectPrevious());
        table.Add("MoveRoomLeft", "Move room left", CommandType.Rooms, static (rooms, _) => rooms.MoveSelected(new VectorInt3(-1, 0, 0)));
        table.Add("MoveRoomRight", "Move room right", CommandType.Rooms, static (rooms, _) => rooms.MoveSelected(new VectorInt3(1, 0, 0)));
        table.Add("MoveRoomForward", "Move room forward", CommandType.Rooms, static (rooms, _) => rooms.MoveSelected(new VectorInt3(0, 0, 1)));
        table.Add("MoveRoomBack", "Move room back", CommandType.Rooms, static (rooms, _) => rooms.MoveSelected(new VectorInt3(0, 0, -1)));
        table.Add("MoveRoomUp", "Move room up", CommandType.Rooms, static (rooms, _) => rooms.MoveSelectedUp(1));
        table.Add("MoveRoomDown", "Move room down", CommandType.Rooms, static (rooms, _) => rooms.MoveSelectedUp(-1));
        table.Add("MoveRoomUp4Clicks", "Move room up (4 clicks)", CommandType.Rooms, static (rooms, _) => rooms.MoveSelectedUp(4));
        table.Add("MoveRoomDown4Clicks", "Move room down (4 clicks)", CommandType.Rooms, static (rooms, _) => rooms.MoveSelectedUp(-4));
        table.Add("AddNewRoom", "Add new room", CommandType.Rooms, static (rooms, _) => rooms.Add());
        table.Add("DeleteRooms", "Delete rooms", CommandType.Rooms, static (RoomStructureCommands structure, CommandArgs args) => structure.DeleteSelected(args.Window));
        table.Add("DuplicateRoom", "Duplicate rooms", CommandType.Rooms, static (rooms, _) => rooms.Duplicate());
        table.Add("SelectConnectedRooms", "Select connected rooms", CommandType.Rooms, static (rooms, _) => rooms.SelectConnected());
        table.Add("RotateRoomsClockwise", "Rotate rooms clockwise", CommandType.Rooms, static (RoomStructureCommands structure, CommandArgs args) => structure.Transform(new RectTransformation { QuadrantRotation = -1 }, args.Window, args.Values.RemovePortals));
        table.Add("RotateRoomsCounterClockwise", "Rotate rooms counterclockwise", CommandType.Rooms, static (RoomStructureCommands structure, CommandArgs args) => structure.Transform(new RectTransformation { QuadrantRotation = 1 }, args.Window, args.Values.RemovePortals));
        table.Add("MirrorRoomsX", "Mirror rooms on X axis", CommandType.Rooms, static (RoomStructureCommands structure, CommandArgs args) => structure.Transform(new RectTransformation { MirrorX = true }, args.Window, args.Values.RemovePortals));
        table.Add("MirrorRoomsZ", "Mirror rooms on Z axis", CommandType.Rooms, static (RoomStructureCommands structure, CommandArgs args) => structure.Transform(new RectTransformation { MirrorX = true, QuadrantRotation = 2 }, args.Window, args.Values.RemovePortals));
        table.Add("LockRoom", "Lock room position", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.Locked));
        table.Add("HideRoom", "Hide room", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.Hidden));
        table.Add("SplitRoom", "Split room", CommandType.Rooms, static (rooms, args) => rooms.Split(args.Window));
        table.Add("CropRoom", "Crop room...", CommandType.Rooms, cropRoom);
        table.Add("NewRoomUp", "New room up", CommandType.Rooms, static (rooms, _) => rooms.CreateAdjoining(PortalDirection.Ceiling));
        table.Add("NewRoomDown", "New room down", CommandType.Rooms, static (rooms, _) => rooms.CreateAdjoining(PortalDirection.Floor));
        table.Add("NewRoomLeft", "New room left", CommandType.Rooms, static (rooms, _) => rooms.CreateAdjoining(PortalDirection.WallNegativeX));
        table.Add("NewRoomRight", "New room right", CommandType.Rooms, static (rooms, _) => rooms.CreateAdjoining(PortalDirection.WallPositiveX));
        table.Add("NewRoomFront", "New room front", CommandType.Rooms, static (rooms, _) => rooms.CreateAdjoining(PortalDirection.WallPositiveZ));
        table.Add("NewRoomBack", "New room back", CommandType.Rooms, static (rooms, _) => rooms.CreateAdjoining(PortalDirection.WallNegativeZ));
        table.Add("MergeRoomsHorizontally", "Merge rooms horizontally", CommandType.Rooms, static (RoomStructureCommands structure, CommandArgs args) => structure.MergeSelected(args.Window, args.Values));
        table.Add("RemoveAddedFaces", "Remove added faces", CommandType.Rooms, static (AddedFaceRemoval removal, CommandArgs _) => removal.RemoveFromSelectedRooms());
        table.Add("ExportRooms", "Export rooms...", CommandType.Rooms, static (RoomFileInteractiveCommands files, CommandArgs args) => files.ExportSelected(args.Window, args.Values));
        table.Add("ImportRooms", "Import rooms...", CommandType.Rooms, static (RoomFileInteractiveCommands files, CommandArgs args) => files.Import(args.Window, args.Values.Path));
        table.Add("EditAmbientLight", "Edit ambient light...", CommandType.Rooms, editAmbientLight);
        table.Add("ApplyRoomProperties", "Apply room properties...", CommandType.Rooms, applyRoomProperties);
        table.Add("ToggleFlipMap", "Toggle flip map", CommandType.Rooms, static (rooms, _) => rooms.SwitchFlip());
        table.Add("ToggleClassicPortalMirror", "Toggle classic portal mirror effect", CommandType.Rooms, static (PortalInteractiveCommands portals, CommandArgs _) => portals.ToggleClassicMirror());
        table.Add("EditRoomName", "Edit room name", CommandType.Rooms, static (rooms, args) => rooms.Rename(args.Window));
        table.Add("SetRoomOutside", "Set to outside", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.Outside));
        table.Add("SetRoomSkybox", "Set skybox", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.Skybox));
        table.Add("SetRoomNoLensflare", "Disable global lensflare", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.NoLensflare));
        table.Add("SetRoomNoPathfinding", "Exclude from pathfinding", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.NoPathfinding));
        table.Add("SetRoomCold", "Set room to cold", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.Cold));
        table.Add("SetRoomNoCaustics", "Disable caustics in water rooms", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.NoCaustics));
        table.Add("SetRoomDamage", "Set room to damage", CommandType.Rooms, static (rooms, _) => rooms.SetFlag(RoomFlag.Damage));
        table.Add("SelectSkyRooms", "Select sky rooms", CommandType.Rooms, static (rooms, _) => rooms.SelectWhere(RoomSelectionKind.Sky));
        table.Add("SelectWaterRooms", "Select water rooms", CommandType.Rooms, static (rooms, _) => rooms.SelectWhere(RoomSelectionKind.Water));
        table.Add("SelectOutsideRooms", "Select outside rooms", CommandType.Rooms, static (rooms, _) => rooms.SelectWhere(RoomSelectionKind.Outside));
        table.Add("SelectQuicksandRooms", "Select quicksand rooms", CommandType.Rooms, static (rooms, _) => rooms.SelectWhere(RoomSelectionKind.Quicksand));
        table.Add("SelectRoomsByTags", "Select rooms by tags...", CommandType.Rooms, selectRoomsByTags);
    }

    /// <summary>Asks whether to unlock the locked rooms that stop a move (<see cref="LockedRooms.StopMove"/>).</summary>
    /// <param name="owner">The window that asks.</param>
    /// <param name="question">The question.</param>
    /// <returns>The answer.</returns>
    public static MessageBoxOutcome AskToUnlock(IWindowOwner? owner, string question)
        => UserDialogs.Show(owner, question, "Locked rooms", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

    /// <summary>Selects the room that was selected before the current one.</summary>
    public void SelectPrevious()
        => CommandRefusedException.ReportOn(notifications, () => selecting.SelectPrevious());

    /// <summary>Adds a new room in the first free slot.</summary>
    public void Add()
        => CommandRefusedException.ReportOn(notifications, () => rooms.Add());

    /// <summary>Moves the selected rooms, with their flip rooms. A locked room asks whether to unlock the rooms and go on; undo takes the move back first, and then locks the rooms again.</summary>
    /// <param name="delta">The distance: sectors on X and Z, units on Y.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool MoveSelected(VectorInt3 delta)
    {
        // The step height of the editor can be zero, and a move of no distance is no move.
        if (delta == VectorInt3.Zero)
            return false;

        if (lockedRooms.StopMove([.. selection.Rooms.SelectMany(static room => room.Versions).Distinct()], askToUnlock ?? (static question => AskToUnlock(null, question))))
            return false;

        return !CommandRefusedException.ReportOn(notifications, () => rooms.Move(selection.Rooms, delta));
    }

    /// <summary>Moves the selected rooms up by steps of the step height of the editor.</summary>
    /// <param name="steps">The number of steps; negative moves down.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool MoveSelectedUp(int steps)
        => MoveSelected(new VectorInt3(0, document.IncrementReference * steps, 0));

    /// <summary>Copies the selected room.</summary>
    public void Duplicate()
    {
        if (selection.Room is not { } room)
            return;

        CommandRefusedException.ReportOn(notifications, () => rooms.Duplicate(room));
    }

    /// <summary>Selects the rooms that are connected to the selected rooms.</summary>
    public void SelectConnected()
        => selecting.SelectConnected(selection.Rooms);

    /// <summary>Toggles a flag of the selected room.</summary>
    /// <param name="flag">The flag.</param>
    public void SetFlag(RoomFlag flag)
    {
        if (selection.Room is not { } room)
            return;

        CommandRefusedException.ReportOn(notifications, () => properties.ToggleFlag(room, flag));
    }

    /// <summary>Asks for a name for the selected room and renames it.</summary>
    /// <param name="window">The window that owns the dialog.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Rename(IWindowOwner? window)
    {
        if (selection.Room is not { } room)
            return false;

        string? name = InputBox.Show(window, "Edit room's name", "Insert the name of this room:", room.Name, allowEmpty: true);

        if (name is null)
            return false;

        names.Rename(room, name);

        return true;
    }

    /// <summary>Splits the selected sectors, with one sector more around them, off the selected room.</summary>
    /// <param name="window">The window that owns the dialogs.</param>
    public void Split(IWindowOwner? window)
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return;

        SectorRegion selected = selection.Sectors.Region;

        CommandRefusedException.ReportOn(
            notifications,
            () =>
            {
                RectangleInt2 area = RectangularRegion.Require(selected, "Splitting a room").Intersect(room.LocalArea);

                // A selection that does not touch the room leaves nothing to split, as it always did.
                if (area.X0 > area.X1 || area.Y0 > area.Y1)
                    throw new CommandRefusedException("Selected area is not suitable for splitting.", PopupType.Error);

                splitting.Split(room, area);
            });
    }

    /// <summary>Creates a room next to the selected room, at the selected sectors.</summary>
    /// <param name="direction">The side of the room where the new room is.</param>
    public void CreateAdjoining(PortalDirection direction)
    {
        if (selection.Room is not { } room)
            return;

        SectorSelection sectors = selection.Sectors;

        CommandRefusedException.ReportOn(
            notifications,
            () =>
            {
                if (!sectors.Empty && !sectors.Valid)
                    throw new CommandRefusedException("Selection is invalid. Can't create new room.", PopupType.Error);

                if (!sectors.Empty)
                {
                    RectangularRegion.Require(sectors.Region, "Creating an adjoining room");

                    // A selection that sticks out of the room (the selection of an older room size) is moved into the room the way the room does for this side.
                    SectorSelection clamped = sectors.ClampToRoom(room, PortalInstance.GetDirection(direction))
                        ?? throw new CommandRefusedException("Can't create adjoining room. \nSelection is inside border walls.", PopupType.Error);

                    sectors = new SectorSelection { Region = clamped.Bounds };
                }

                rooms.CreateAdjoining(room, direction, sectors);
            });
    }

    /// <summary>Selects the rooms of a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd SelectWhere(RoomSelectionKind kind)
        => selecting.SelectWhere(kind);

    /// <summary>Selects the flip room of the selected room, or the base room when a flip room is selected.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd SwitchFlip()
    {
        if (selection.Room is not { AlternateOpposite: not null } room)
            return CommandEnd.NotPossible("The selected room has no flip room.");

        selecting.SwitchFlip(room);

        return CommandEnd.Done;
    }
}
