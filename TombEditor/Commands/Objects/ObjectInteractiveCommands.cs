#nullable enable

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Statistics;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using Clipboard = System.Windows.Clipboard;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Objects"/>: their entries in the command table (<see cref="AddTo"/>), and the bodies of the commands of the Objects group
/// (<see cref="ObjectsCommandContributor"/>). Every caller of an interactive id (the menu, the keys, the host) runs the body of its entry, so every path runs the same code. A body that reads the current selection and calls a core of <see cref="IObjectServices"/> shows a
/// refusal of the core as the toast that the old command showed (<see cref="CommandRefusedException.ReportOn(INotificationService, Action)"/>). The bodies of the commands that have no core (the dialogs, the
/// clipboard) are here; those that select, find or stamp objects are in <see cref="ObjectSelectionCommands"/>, those that add them in <see cref="ObjectPlacementCommands"/> and those that delete them in
/// <see cref="ObjectDeletionCommands"/>.
/// </summary>
/// <remarks>
/// <para>
/// A command that does nothing for a selection that it cannot take (no object selected, an object that does not turn around that axis, a sector object that has no position) stays silent, as it always was.
/// </para>
/// <para>
/// What opens a window of a feature slice is not here: the command groups do not reference the feature slices, so the table passes it in.
/// </para>
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="objects">The cores of the objects.</param>
/// <param name="colors">Colors objects.</param>
/// <param name="transforms">Moves objects.</param>
internal sealed class ObjectInteractiveCommands(
    LevelSession session,
    ISelectionService selection,
    INotificationService notifications,
    ObjectServices objects,
    ObjectColors colors,
    ObjectTransforms transforms)
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Objects"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show. The four that manage the wads and
    /// the sound catalogs are in the block too, although the LevelSetup group claims them.
    /// </summary>
    /// <param name="commands">The command table.</param>
    /// <param name="askForTrigger">Lets the user edit a new trigger for an object, or for none, in the window of a feature slice, and puts it on the sectors of the selected room.</param>
    /// <param name="editObject">The body of the command that edits the selected object, which opens a window of a feature slice.</param>
    /// <param name="editVolume">Lets the user edit a volume that was added, in the window of a feature slice.</param>
    /// <param name="makeItemGroup">The body of the item group command, which opens a window of a feature slice.</param>
    /// <param name="editObjectTransform">The body of the transform command, which opens the transform window of a feature slice.</param>
    public static void AddTo(
        InteractiveCommandTable commands,
        Action<CommandArgs, RectangleInt2, ObjectInstance?> askForTrigger,
        Action<CommandArgs> editObject,
        Action<CommandArgs, VolumeInstance> editVolume,
        Action<CommandArgs> makeItemGroup,
        Action<CommandArgs> editObjectTransform)
    {
        InteractiveCommandTable<ObjectInteractiveCommands> table = commands.For<ObjectInteractiveCommands>();

        table.Add("AddTrigger", "Add trigger...", CommandType.Objects, (ObjectPlacementCommands placement, CommandArgs args) => placement.AddTrigger(usesBookmark: false, (area, target) => askForTrigger(args, area, target)));
        table.Add("AddTriggerWithBookmark", "Add trigger with bookmarked object", CommandType.Objects, (ObjectPlacementCommands placement, CommandArgs args) => placement.AddTrigger(usesBookmark: true, (area, target) => askForTrigger(args, area, target)));
        table.Add("RenameObject", "Rename object...", CommandType.Objects, static (objects, args) => objects.RenameSelected(args.Window));
        table.Add("EditObject", "Edit object properties...", CommandType.Objects, editObject);
        table.Add("EditObjectColor", "Edit object color", CommandType.Objects, static (objects, _) => objects.EditColor());
        table.Add("RotateObjectLeft", "Rotate object left", CommandType.Objects, static (objects, _) => objects.RotateSelected(ObjectRotationAxis.Y, -1.0f));
        table.Add("RotateObjectRight", "Rotate object right", CommandType.Objects, static (objects, _) => objects.RotateSelected(ObjectRotationAxis.Y, 1.0f));
        table.Add("RotateObjectUp", "Rotate object up", CommandType.Objects, static (objects, _) => objects.RotateSelected(ObjectRotationAxis.X, 1.0f));
        table.Add("RotateObjectDown", "Rotate object down", CommandType.Objects, static (objects, _) => objects.RotateSelected(ObjectRotationAxis.X, -1.0f));
        table.Add("MoveObjectLeft", "Move object left (4 clicks)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(-Level.SectorSizeUnit, 0, 0)));
        table.Add("MoveObjectRight", "Move object right (4 clicks)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(Level.SectorSizeUnit, 0, 0)));
        table.Add("MoveObjectForward", "Move object forward (4 clicks)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, 0, Level.SectorSizeUnit)));
        table.Add("MoveObjectBack", "Move object back (4 clicks)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, 0, -Level.SectorSizeUnit)));
        table.Add("MoveObjectUp", "Move object up", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, Level.SectorSizeUnit, 0)));
        table.Add("MoveObjectDown", "Move object down", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, -Level.SectorSizeUnit, 0)));
        table.Add("SelectFloorBelowObject", "Select floor below current object", CommandType.Objects, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.SelectFloorBelowSelected());
        table.Add("RotateObject5", "Rotate object (5 degrees)", CommandType.Objects, static (objects, _) => objects.RotateSelected(ObjectRotationAxis.Y, 5.0f));
        table.Add("RotateObject45", "Rotate object (45 degrees)", CommandType.Objects, static (objects, _) => objects.RotateSelected(ObjectRotationAxis.Y, 45.0f));
        table.Add("MoveObjectToCurrentRoom", "Move object to current room", CommandType.Objects, static (objects, _) => objects.MoveToCurrentRoom());
        table.Add("StampObject", "Stamp object", CommandType.Objects, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.StampSelected());
        table.Add("BookmarkObject", "Bookmark object", CommandType.Objects, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.BookmarkSelected());
        table.Add("SelectBookmarkedObject", "Select bookmarked object", CommandType.Objects, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.SelectBookmarked());
        table.Add("AddWad", "Add wad...", CommandType.Objects, static (LevelWadFiles wads, CommandArgs args) => wads.Add(args.Window));
        table.Add("RemoveWads", "Remove all wads", CommandType.Objects, static (LevelWadFiles wads, CommandArgs args) => wads.RemoveAll(args.Window));
        table.Add("ReloadWads", "Reload all wads", CommandType.Objects, static (WadAndCatalogFiles files, CommandArgs args) => files.ReloadWads(new GraphicalDialogHandler(args.Window)));
        table.Add("ReloadSounds", "Reload all sound catalogs", CommandType.Objects, static (WadAndCatalogFiles files, CommandArgs args) => files.ReloadSoundCatalogs(new GraphicalDialogHandler(args.Window)));
        table.Add("AddCamera", "Add camera", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.Camera));
        table.Add("AddSprite", "Add room sprite", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.Sprite));
        table.Add("AddFlybyCamera", "Add flyby camera", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.FlybyCamera));
        table.Add("AddSink", "Add sink", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.Sink));
        table.Add("AddMemo", "Add memo", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.Memo));
        table.Add("AddGhostBlock", "Add ghost block", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.GhostBlock));
        table.Add("AddSoundSource", "Add sound source", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.SoundSource));
        table.Add("AddImportedGeometry", "Add imported geometry", CommandType.Objects, static args => BeginImportedGeometryPlacement(args));
        table.Add("AddBoxVolumeInSelectedArea", "Add box volume in selected area", CommandType.Objects, (ObjectPlacementCommands placement, CommandArgs args) => placement.AddBoxVolumeInSelectedArea(volume => editVolume(args, volume)));
        table.Add("AddBoxVolume", "Add box volume", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.BoxVolume));
        table.Add("AddSphereVolume", "Add sphere volume", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginPlacement(AddableObjectKind.SphereVolume));
        table.Add("AddItem", "Add item", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.BeginItemPlacement());
        table.Add("LocateItem", "Locate item", CommandType.Objects, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.LocateItem());
        table.Add("MoveLara", "Move Lara here", CommandType.Objects, static (objects, _) => objects.MoveLara());
        table.Add("AssignAndClipboardScriptId", "Assign and copy script ID to clipboard", CommandType.Objects, static (objects, _) => objects.AssignScriptIdAndCopy());
        table.Add("GenerateObjectNames", "Generate Lua names for unnamed objects", CommandType.Objects, static (objects, _) => objects.GenerateLuaNames());
        table.Add("SplitSectorObjectOnSelection", "Split sector based object on selection", CommandType.Objects, static (objects, _) => objects.SplitSelectedOnSelection());
        table.Add("EditObjectTransform", "Edit object transform", CommandType.Objects, editObjectTransform);
        table.Add("AddGhostBlocksToSelection", "Add ghost blocks to selected area", CommandType.Objects, static (ObjectPlacementCommands placement, CommandArgs _) => placement.AddGhostBlocksToSelection());
        table.Add("SetStaticMeshesColorToRoomLight", "Set room static meshes color to room color", CommandType.Objects, static (objects, _) => objects.ColorStaticMeshes(null));
        table.Add("SetStaticMeshesColor", "Set room static meshes color...", CommandType.Objects, static (objects, _) => objects.PickColorOfStaticMeshes());
        table.Add("MakeQuickItemGroup", "Make quick itemgroup...", CommandType.Objects, makeItemGroup);
        table.Add("SelectAllObjectsInArea", "Select all objects in selected area", CommandType.Objects, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.SelectInSelectedArea());
        table.Add("GetObjectStatistics", "Copy object statistics into clipboard", CommandType.Objects, static (objects, _) => objects.CopyStatistics());
        table.Add("MoveObjectLeftPrecise", "Move object left (8 units)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(-8, 0, 0)));
        table.Add("MoveObjectRightPrecise", "Move object right (8 units)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(8, 0, 0)));
        table.Add("MoveObjectForwardPrecise", "Move object forward (8 units)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, 0, 8)));
        table.Add("MoveObjectBackPrecise", "Move object back (8 units)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, 0, -8)));
        table.Add("MoveObjectUpPrecise", "Move object up (8 units)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, 8, 0)));
        table.Add("MoveObjectDownPrecise", "Move object down (8 units)", CommandType.Objects, static (objects, _) => objects.MoveSelected(new Vector3(0, -8, 0)));
    }

    /// <summary>Starts the placement mode for the imported geometry that is chosen in the imported geometry browser, or for the first one of the level when none is chosen.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void BeginImportedGeometryPlacement(CommandArgs args)
    {
        args.Editor.Action = new EditorActionPlace(false, (l, r) => new ImportedGeometryInstance() { Model = GetGeometryToPlace(args.Editor) });
    }

    // A chosen item leaves no geometry chosen. The browser of the geometries shows the first one that is loaded until another one is picked.
    private static ImportedGeometry? GetGeometryToPlace(Editor editor)
        => editor.ChosenItems.OfType<ImportedGeometry>().FirstOrDefault()
            ?? editor.Level.Settings.ImportedGeometries.FirstOrDefault(static geometry => geometry.LoadException is null && geometry.LoadedModel is not null);

    /// <summary>Opens the color picker for the selected object when it can be colored.</summary>
    public void EditColor()
    {
        if (selection.Object is { } selected && selected.CanBeColored())
            colors.Pick((IColorable)selected);
    }

    /// <summary>Rotates the selected object.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle to add.</param>
    public void RotateSelected(ObjectRotationAxis axis, float degrees)
    {
        if (selection.Object is not { } selected)
            return;

        // The old command pushed an undo step even when the object did not turn around that axis; it now does nothing.
        if (!objects.CanRotate(selected, axis))
            return;

        CommandRefusedException.ReportOn(notifications, () => objects.Rotate(selected, axis, degrees));
    }

    /// <summary>Moves the selected object, which stays silent for an object that has no position.</summary>
    /// <param name="delta">The distance in world units.</param>
    public void MoveSelected(Vector3 delta)
    {
        if (selection.Object is not PositionBasedObjectInstance selected)
            return;

        CommandRefusedException.ReportOn(notifications, () => objects.Move(selected, delta));
    }

    /// <summary>Asks for the Lua name of the selected object (<see cref="Rename(ObjectInstance?, IWindowOwner?)"/>).</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    public void RenameSelected(IWindowOwner? owner)
        => Rename(selection.Object, owner);

    /// <summary>Asks for the Lua name of an object, again for as long as another object has it.</summary>
    /// <param name="instance">The object; one that has no Lua name in the game version is left alone.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public void Rename(ObjectInstance? instance, IWindowOwner? owner)
    {
        if (instance is null)
        {
            notifications.NotifyOrClear("Please select an object.", PopupType.Error);
            return;
        }

        if (!InteractiveChecks.IsSupported(notifications, session.Level.Settings.Engine.Objects.HasLuaNames, "Object name"))
            return;

        if (instance is not PositionAndScriptBasedObjectInstance named || !named.SupportsLuaName())
            return;

        while (InputBox.Show(owner, "Edit object name", "Enter new Lua name for this object:", named.LuaName, allowEmpty: true) is { } name)
        {
            if (named.CanSetLuaName(name))
            {
                CommandRefusedException.ReportOn(notifications, () => objects.Rename(named, name));
                return;
            }

            UserDialogs.LuaNameAlreadyTakenError(owner);
        }
    }

    /// <summary>Cuts the selected sector object along the selected sectors.</summary>
    public void SplitSelectedOnSelection()
        => SplitOnSelection(selection.Object as SectorBasedObjectInstance);

    /// <summary>Cuts a sector object along the selected sectors.</summary>
    /// <param name="instance">The object.</param>
    public void SplitOnSelection(SectorBasedObjectInstance? instance)
    {
        if (instance is null || !selection.Sectors.Valid)
        {
            notifications.NotifyOrClear("Please select a sector object as well as some sectors.", PopupType.Info);
            return;
        }

        SectorRegion region = selection.Sectors.Region;

        CommandRefusedException.ReportOn(notifications, () => objects.SplitSectorObject(instance, RectangularRegion.Require(region, "Splitting a sector object")));
    }

    /// <summary>Moves the selected object to the selected room.</summary>
    public void MoveToCurrentRoom()
    {
        if (selection.Object is PositionBasedObjectInstance instance && selection.Room is { } room)
            MoveToRoom(instance, room);
    }

    /// <summary>Moves an object to another room, where it stays at the same place of the level.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    public void MoveToRoom(PositionBasedObjectInstance instance, Room room)
        => CommandRefusedException.ReportOn(notifications, () => objects.MoveToRoom(instance, room));

    /// <summary>Moves an object to a sector, also of another room.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void MoveToSector(PositionBasedObjectInstance instance, Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(notifications, () =>
        {
            FlipRoomObjects.Require(room, instance);
            transforms.MoveToSector(instance, room, sector);
        });

    /// <summary>Colors the static meshes of the selected rooms.</summary>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    public void ColorStaticMeshes(Vector3? color)
        => objects.ColorStaticMeshes([.. selection.Rooms], color);

    /// <summary>Asks for a color and gives it to the static meshes of the selected rooms.</summary>
    public void PickColorOfStaticMeshes()
    {
        if (ServiceLocator.ResolveService<IColorPickerService>().PickColor(Vector3.Zero) is { } color)
            ColorStaticMeshes(color);
    }

    /// <summary>Moves Lara to the selected sectors.</summary>
    public void MoveLara()
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return;

        // Lara goes to the start corner of the selection when it is selected (for a shape, the lowest corner of its bounds), else to its first sector.
        SectorSelection sectors = selection.Sectors;
        VectorInt2 target = sectors.Region.Contains(sectors.Start) ? sectors.Start : sectors.Region.SectorsWidened().First();

        MoveLara(room, target);
    }

    /// <summary>Moves Lara to a sector, or adds her to a level that has none.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void MoveLara(Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(notifications, () => objects.MoveLara(room, sector));

    /// <summary>Gives the selected object a script id and copies it to the clipboard.</summary>
    public void AssignScriptIdAndCopy()
    {
        CommandRefusedException.ReportOn(notifications, () =>
        {
            uint scriptId = objects.AssignScriptId(selection.Object);

            Clipboard.SetText(scriptId.ToString());
            notifications.NotifyOrClear("Script ID for selected object is " + scriptId + ".\nCopied to clipboard.", PopupType.Info);
        });
    }

    /// <summary>Gives every unnamed object that supports a Lua name a generated one and tells the user how many.</summary>
    public void GenerateLuaNames()
    {
        CommandRefusedException.ReportOn(notifications, () =>
        {
            int count = objects.GenerateLuaNames();

            if (count > 0)
                notifications.NotifyOrClear("Generated Lua names for " + count + " unnamed objects in level.", PopupType.Info);
            else
                notifications.NotifyOrClear("No unnamed objects were found in level. No names were generated.", PopupType.Info);
        });
    }

    /// <summary>Copies the count of each moveable and static of the level to the clipboard.</summary>
    public void CopyStatistics()
    {
        TRVersion.Game game = session.Level.Settings.GameVersion;
        SlotCounts counts = SlotCounts.Of(session.Level);

        var sb = new StringBuilder();

        foreach ((WadMoveableId id, int count) in counts.Moveables)
            sb.AppendLine(TrCatalog.GetMoveableName(game, id.TypeId) + "\t\t\tx" + count);

        sb.AppendLine("----------------------------------------------------");

        foreach ((WadStaticId id, int count) in counts.Statics)
            sb.AppendLine(TrCatalog.GetStaticName(game, id.TypeId) + "\t\t\tx" + count);

        sb.AppendLine("----------------------------------------------------");
        sb.AppendLine("Total Moveables :\t\t\t" + counts.Moveables.Values.Sum());
        sb.AppendLine("Total Statics :\t\t\t" + counts.Statics.Values.Sum());
        Clipboard.SetText(sb.ToString());
        notifications.NotifyOrClear("Object statistics copied into clipboard!", PopupType.Info);
    }

    /// <summary>Asks for the Lua name of an object, again for as long as another object has it.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object; one that has no Lua name in the game version is left alone.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Rename(Editor editor, ObjectInstance? instance, IWindowOwner? owner)
        => For(editor).Rename(instance, owner);

    /// <summary>Cuts a sector object along the selected sectors.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    public static void SplitOnSelection(Editor editor, SectorBasedObjectInstance? instance)
        => For(editor).SplitOnSelection(instance);

    /// <summary>Moves the selected object to the selected room.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void MoveToCurrentRoom(CommandArgs args)
        => For(args.Editor).MoveToCurrentRoom();

    /// <summary>Moves an object to another room, where it stays at the same place of the level.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    public static void MoveToRoom(Editor editor, PositionBasedObjectInstance instance, Room room)
        => For(editor).MoveToRoom(instance, room);

    /// <summary>Moves an object to a sector, also of another room.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void MoveToSector(Editor editor, PositionBasedObjectInstance instance, Room room, VectorInt2 sector)
        => For(editor).MoveToSector(instance, room, sector);

    /// <summary>Colors the static meshes of the selected rooms.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    public static void ColorStaticMeshes(Editor editor, Vector3? color)
        => For(editor).ColorStaticMeshes(color);

    /// <summary>Asks for a color and gives it to the static meshes of the selected rooms.</summary>
    /// <param name="editor">The editor.</param>
    public static void PickColorOfStaticMeshes(Editor editor)
        => For(editor).PickColorOfStaticMeshes();

    /// <summary>Moves Lara to a sector, or adds her to a level that has none.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void MoveLara(Editor editor, Room room, VectorInt2 sector)
        => For(editor).MoveLara(room, sector);

    /// <summary>Selects the sector of the lowest floor below an object, in the room that it belongs to.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object; one without a position is refused with a message.</param>
    public static void SelectFloorBelow(Editor editor, ObjectInstance? instance)
        => SelectionFor(editor).SelectFloorBelow(instance);

    /// <summary>Starts the placement mode for copies of an object.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object; one without a place of its own, such as a trigger, is refused with a message. It is selected and bookmarked when nothing is selected.</param>
    public static void Stamp(Editor editor, ObjectInstance? instance)
        => SelectionFor(editor).Stamp(instance);

    /// <summary>Remembers an object, which the user can then select again and use for triggers.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object, or <see langword="null"/> to forget the one that is remembered.</param>
    public static void Bookmark(Editor editor, ObjectInstance? instance)
        => SelectionFor(editor).Bookmark(instance);

    /// <summary>Adds an object to the selected ones, or takes it out when it is one of them. Only objects with a position are selected together; any other object, or a group, changes nothing.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    public static void ToggleSelection(Editor editor, ObjectInstance instance)
        => SelectionFor(editor).ToggleSelection(instance);

    /// <summary>Selects the objects on sectors of the selected room together with what is selected already.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="area">The sectors.</param>
    /// <param name="clearsSectors">Whether no sector is selected afterwards.</param>
    public static void SelectInArea(Editor editor, SectorSelection area, bool clearsSectors = true)
        => SelectionFor(editor).SelectInArea(area, clearsSectors);

    /// <summary>Shows the next object of the item that is chosen in the browsers.</summary>
    /// <param name="editor">The editor.</param>
    public static void LocateItem(Editor editor)
        => SelectionFor(editor).LocateItem();

    /// <summary>Shows the next object that shows an imported geometry.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="geometry">The geometry, or <see langword="null"/> for none, which shows nothing.</param>
    public static void LocateImportedGeometry(Editor editor, ImportedGeometry? geometry)
        => SelectionFor(editor).LocateImportedGeometry(geometry);

    /// <summary>Places a box volume over the selected area, for TombEngine levels only, and lets the user edit it.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="editVolume">Lets the user edit the volume.</param>
    public static void AddBoxVolumeInSelectedArea(CommandArgs args, Action<CommandArgs, VolumeInstance> editVolume)
        => args.Editor.Service<ObjectPlacementCommands>().AddBoxVolumeInSelectedArea(volume => editVolume(args, volume));

    /// <summary>Adds ghost blocks to the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddGhostBlocksToSelection(CommandArgs args)
        => args.Editor.Service<ObjectPlacementCommands>().AddGhostBlocksToSelection();

    // For the callers that still have the editor and not the services of the session.
    private static ObjectInteractiveCommands For(Editor editor)
        => editor.Service<ObjectInteractiveCommands>();

    private static ObjectSelectionCommands SelectionFor(Editor editor)
        => editor.Service<ObjectSelectionCommands>();
}
