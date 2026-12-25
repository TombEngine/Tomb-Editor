#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Rooms"/>: their entries in the command table (<see cref="AddTo"/>), and the wrappers that their bodies call. A wrapper reads the selection of
/// the editor, calls the core (<see cref="IRoomServices"/>), and shows a refusal of the core as the toast that the old command showed. Every caller of an interactive id (the menu, the keys, the host) runs
/// the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// A wrapper is Interactive, as every interactive id is: it shows a toast, or a prompt. The commands that ask the user in the middle of their work (the delete of rooms, the rotate and the mirror, the merge,
/// the crop, the search by tags, the export and the import) have no wrapper: their bodies show the dialog and run the same service as the
/// core where there is one (the dialog decides what the service takes as an argument). The Rooms group claims the entries but two: the ambient light (the Lights group) and the classic portal mirror,
/// which works on the selected portal (the Sectors group).
/// </remarks>
internal sealed class RoomInteractiveCommands
{
    private readonly Editor _editor;
    private readonly IRoomServices _services;
    private readonly Func<string, MessageBoxOutcome>? _askToUnlock;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoomInteractiveCommands"/> class.
    /// </summary>
    /// <param name="editor">The editor whose selection the wrappers read.</param>
    /// <param name="services">The cores that the wrappers call.</param>
    /// <param name="askToUnlock">Answers the question to unlock locked rooms before a move, or <see langword="null"/> to show the message box (a test answers it).</param>
    public RoomInteractiveCommands(Editor editor, IRoomServices services, Func<string, MessageBoxOutcome>? askToUnlock = null)
    {
        _editor = editor;
        _services = services;
        _askToUnlock = askToUnlock;
    }

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Rooms"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    /// <param name="editAmbientLight">The body of the ambient light command, which opens the color picker of a feature slice.</param>
    /// <param name="applyRoomProperties">The body of the room properties command, which opens the tool window of a feature slice.</param>
    /// <param name="cropRoom">The body of the crop, which opens the resize window of a feature slice.</param>
    /// <param name="selectRoomsByTags">The body of the search by tags, which opens the window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable table, Action<CommandArgs> editAmbientLight, Action<CommandArgs> applyRoomProperties, Action<CommandArgs> cropRoom, Action<CommandArgs> selectRoomsByTags)
    {
        table.Add("SelectPreviousRoom", "Select previous room", CommandType.Rooms, args => For(args.Editor).SelectPrevious());
        table.Add("MoveRoomLeft", "Move room left", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(-1, 0, 0)));
        table.Add("MoveRoomRight", "Move room right", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(1, 0, 0)));
        table.Add("MoveRoomForward", "Move room forward", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(0, 0, 1)));
        table.Add("MoveRoomBack", "Move room back", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(0, 0, -1)));
        table.Add("MoveRoomUp", "Move room up", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(0, args.Editor.IncrementReference, 0)));
        table.Add("MoveRoomDown", "Move room down", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(0, -args.Editor.IncrementReference, 0)));
        table.Add("MoveRoomUp4Clicks", "Move room up (4 clicks)", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(0, args.Editor.IncrementReference * 4, 0)));
        table.Add("MoveRoomDown4Clicks", "Move room down (4 clicks)", CommandType.Rooms, args => For(args.Editor).MoveSelected(new VectorInt3(0, -args.Editor.IncrementReference * 4, 0)));
        table.Add("AddNewRoom", "Add new room", CommandType.Rooms, args => For(args.Editor).Add());
        table.Add("DeleteRooms", "Delete rooms", CommandType.Rooms, DeleteSelected);
        table.Add("DuplicateRoom", "Duplicate rooms", CommandType.Rooms, args => For(args.Editor).Duplicate());
        table.Add("SelectConnectedRooms", "Select connected rooms", CommandType.Rooms, args => For(args.Editor).SelectConnected());
        table.Add("RotateRoomsClockwise", "Rotate rooms clockwise", CommandType.Rooms, args => Transform(args.Editor, new RectTransformation { QuadrantRotation = -1 }, args.Window));
        table.Add("RotateRoomsCounterClockwise", "Rotate rooms counterclockwise", CommandType.Rooms, args => Transform(args.Editor, new RectTransformation { QuadrantRotation = 1 }, args.Window));
        table.Add("MirrorRoomsX", "Mirror rooms on X axis", CommandType.Rooms, args => Transform(args.Editor, new RectTransformation { MirrorX = true }, args.Window));
        table.Add("MirrorRoomsZ", "Mirror rooms on Z axis", CommandType.Rooms, args => Transform(args.Editor, new RectTransformation { MirrorX = true, QuadrantRotation = 2 }, args.Window));
        table.Add("LockRoom", "Lock room position", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.Locked));
        table.Add("HideRoom", "Hide room", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.Hidden));
        table.Add("SplitRoom", "Split room", CommandType.Rooms, args => For(args.Editor).Split(args.Window));
        table.Add("CropRoom", "Crop room...", CommandType.Rooms, cropRoom);
        table.Add("NewRoomUp", "New room up", CommandType.Rooms, args => For(args.Editor).CreateAdjoining(RoomSide.Up));
        table.Add("NewRoomDown", "New room down", CommandType.Rooms, args => For(args.Editor).CreateAdjoining(RoomSide.Down));
        table.Add("NewRoomLeft", "New room left", CommandType.Rooms, args => For(args.Editor).CreateAdjoining(RoomSide.Left));
        table.Add("NewRoomRight", "New room right", CommandType.Rooms, args => For(args.Editor).CreateAdjoining(RoomSide.Right));
        table.Add("NewRoomFront", "New room front", CommandType.Rooms, args => For(args.Editor).CreateAdjoining(RoomSide.Front));
        table.Add("NewRoomBack", "New room back", CommandType.Rooms, args => For(args.Editor).CreateAdjoining(RoomSide.Back));
        table.Add("MergeRoomsHorizontally", "Merge rooms horizontally", CommandType.Rooms, args => Merge(args.Editor, args.Editor.SelectedRooms, args.Window));
        table.Add("ExportRooms", "Export rooms...", CommandType.Rooms, args => RoomFileInteractiveCommands.Export(args.Editor, args.Editor.SelectedRooms, args.Window));
        table.Add("ImportRooms", "Import rooms...", CommandType.Rooms, args => RoomFileInteractiveCommands.Import(args.Editor, args.Window));
        table.Add("EditAmbientLight", "Edit ambient light...", CommandType.Rooms, editAmbientLight);
        table.Add("ApplyRoomProperties", "Apply room properties...", CommandType.Rooms, applyRoomProperties);
        table.Add("ToggleFlipMap", "Toggle flip map", CommandType.Rooms, args => For(args.Editor).SwitchFlip());
        table.Add("ToggleClassicPortalMirror", "Toggle classic portal mirror effect", CommandType.Rooms, args => PortalInteractiveCommands.ToggleClassicMirror(args.Editor));
        table.Add("EditRoomName", "Edit room name", CommandType.Rooms, args => For(args.Editor).Rename(args));
        table.Add("SetRoomOutside", "Set to outside", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.Outside));
        table.Add("SetRoomSkybox", "Set skybox", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.Skybox));
        table.Add("SetRoomNoLensflare", "Disable global lensflare", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.NoLensflare));
        table.Add("SetRoomNoPathfinding", "Exclude from pathfinding", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.NoPathfinding));
        table.Add("SetRoomCold", "Set room to cold (TRNG only)", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.Cold));
        table.Add("SetRoomNoCaustics", "Disable caustics in water rooms", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.NoCaustics));
        table.Add("SetRoomDamage", "Set room to damage (TRNG only)", CommandType.Rooms, args => For(args.Editor).SetFlag(RoomFlag.Damage));
        table.Add("SelectSkyRooms", "Select sky rooms", CommandType.Rooms, args => For(args.Editor).SelectWhere(RoomSelectionKind.Sky));
        table.Add("SelectWaterRooms", "Select water rooms", CommandType.Rooms, args => For(args.Editor).SelectWhere(RoomSelectionKind.Water));
        table.Add("SelectOutsideRooms", "Select outside rooms", CommandType.Rooms, args => For(args.Editor).SelectWhere(RoomSelectionKind.Outside));
        table.Add("SelectQuicksandRooms", "Select quicksand rooms", CommandType.Rooms, args => For(args.Editor).SelectWhere(RoomSelectionKind.Quicksand));
        table.Add("SelectRoomsByTags", "Select rooms by tags...", CommandType.Rooms, selectRoomsByTags);
    }

    /// <summary>
    /// Deletes the selected rooms in the 2D map, or the selected room in the other modes, after a question.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    private static void DeleteSelected(CommandArgs args)
    {
        if (args.Editor.Mode == EditorMode.Map2D)
            Delete(args.Editor, args.Editor.SelectedRooms, args.Window);
        else
            Delete(args.Editor, [args.Editor.SelectedRoom], args.Window);
    }

    /// <summary>Deletes rooms after a question that says how many triggers go with them.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="rooms">The rooms.</param>
    /// <param name="owner">The window that asks, or <see langword="null"/> to delete without a question.</param>
    public static void Delete(Editor editor, IReadOnlyCollection<Room> rooms, IWindowOwner? owner)
        => editor.Service<RoomDeletion>().Delete(rooms, confirm: owner is null ? null
            : question => UserDialogs.Show(owner, question, "Delete rooms?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == MessageBoxOutcome.Yes);

    /// <summary>Deletes the flip room of a room after a question that says how many triggers go with it.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room, or its flip room.</param>
    /// <param name="owner">The window that asks.</param>
    public static void DeleteFlipRoom(Editor editor, Room room, IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, DeletionNotice.FlipRoomQuestion(editor.Level, room.AlternateBaseRoom ?? room),
            "Delete flipped room", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes)
        {
            editor.Service<FlipRooms>().Delete(room);
        }
    }

    /// <summary>Asks whether to unlock the locked rooms that stop a move (<see cref="LockedRooms.StopMove"/>).</summary>
    /// <param name="owner">The window that asks.</param>
    /// <param name="question">The question.</param>
    /// <returns>The answer.</returns>
    public static MessageBoxOutcome AskToUnlock(IWindowOwner? owner, string question)
        => UserDialogs.Show(owner, question, "Locked rooms", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

    /// <summary>Turns or mirrors the selected rooms and selects the new ones, after a question when portals lead to other rooms.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="transformation">The turn or the mirror.</param>
    /// <param name="owner">The window that asks.</param>
    public static void Transform(Editor editor, RectTransformation transformation, IWindowOwner? owner)
        => editor.Service<RoomTransforms>().Transform(editor.SelectedRooms, transformation, portals => UserDialogs.Show(
            owner,
            "The rooms can't have portals to the outside. Do you want to continue by removing all portals to the outside?  Portals to remove: " + string.Join("\n", portals),
            "Outside portals", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes);

    /// <summary>Merges rooms side by side, after a question when they overlap and another when the merged room is bigger than the engine allows.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="rooms">The rooms.</param>
    /// <param name="owner">The window that asks.</param>
    public static void Merge(Editor editor, IReadOnlyCollection<Room> rooms, IWindowOwner? owner)
        => CommandRefusedException.ReportOn(editor, () => editor.Service<RoomMerging>().Merge(
            rooms,
            priority => UserDialogs.Show(
                owner,
                "The selected rooms overlap horizontally. To resolve the conflict manually, put down walls on the overlapped sectors. " +
                    "You can continue anyway, the rooms are then taken in this priority: " + string.Join(", ", priority.Select(static room => room.Name)),
                "Rooms are overlapping", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == MessageBoxOutcome.OK,
            (size, limit) => UserDialogs.Show(
                owner,
                $"After merging all rooms, the new room will have size {size.X} by {size.Y}. It is bigger than {limit} by {limit} which is maximum size for the engine. " +
                    "You can continue anyway, but in game there will be issues with rendering. Are you sure?",
                "Room too big", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes));

    /// <summary>
    /// Creates the wrappers over the cores of an editor, for the command table, which has no container.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The wrappers.</returns>
    public static RoomInteractiveCommands For(Editor editor)
        => new(editor, new RoomServices(new EditorAccessor(() => editor), selectResults: true));

    /// <summary>Selects the room that was selected before the current one.</summary>
    public void SelectPrevious()
        => CommandRefusedException.ReportOn(_editor, () => _services.SelectPrevious());

    /// <summary>Adds a new room in the first free slot.</summary>
    public void Add()
        => CommandRefusedException.ReportOn(_editor, () => _services.Add(new AddRoomArguments()));

    /// <summary>Moves the selected rooms, with their flip rooms. A locked room asks whether to unlock the rooms and go on; undo takes the move back first, and then locks the rooms again.</summary>
    /// <param name="delta">The distance: sectors on X and Z, units on Y.</param>
    public void MoveSelected(VectorInt3 delta)
    {
        if (_editor.SelectedRooms is null)
            return;

        // The step height of the editor can be zero, and a move of no distance is no move.
        if (delta == VectorInt3.Zero)
            return;

        if (_editor.Service<LockedRooms>().StopMove([.. _editor.SelectedRooms.SelectMany(static room => room.Versions).Distinct()], _askToUnlock ?? (static question => AskToUnlock(null, question))))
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
        if (!InteractiveChecks.AreSectorsSelected(_editor))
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
