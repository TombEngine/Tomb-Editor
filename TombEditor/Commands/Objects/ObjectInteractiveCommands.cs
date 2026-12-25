#nullable enable

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using TombEditor.Documents;
using TombEditor.LevelResources;
using TombEditor.Objects;
using TombEditor.Statistics;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Input;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using Clipboard = System.Windows.Clipboard;
using Keys = TombLib.Input.EditorKey;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Objects"/>: their entries in the command table (<see cref="AddTo"/>), and the bodies of the commands of the Objects group
/// (<see cref="ObjectsCommandContributor"/>). Every caller of an interactive id (the menu, the keys, the host) runs the body of its entry, so every path runs the same code. A body that reads the current selection and calls a core of <see cref="IObjectServices"/> shows a
/// refusal of the core as the toast that the old command showed (<see cref="CommandRefusedException.ReportOn(Editor, Action)"/>). The bodies of the commands that have no core (the dialogs, the selection, the
/// clipboard) are here; those that delete objects are in <see cref="ObjectDeletionCommands"/>.
/// </summary>
/// <remarks>
/// <para>
/// A command that does nothing for a selection that it cannot take (no object selected, an object that does not turn around that axis, a sector object that has no position) stays silent, as it always was.
/// </para>
/// <para>
/// What opens a window of a feature slice is not here: the command groups do not reference the feature slices, so the table passes it in.
/// </para>
/// </remarks>
internal static class ObjectInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Objects"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show. The four that manage the wads and
    /// the sound catalogs are in the block too, although the LevelSetup group claims them.
    /// </summary>
    /// <param name="table">The command table.</param>
    /// <param name="askForTrigger">Lets the user edit a new trigger for an object, or for none, in the window of a feature slice, and puts it on the sectors of the selected room.</param>
    /// <param name="editObject">The body of the command that edits the selected object, which opens a window of a feature slice.</param>
    /// <param name="editVolume">Lets the user edit a volume that was added, in the window of a feature slice.</param>
    /// <param name="makeItemGroup">The body of the item group command, which opens a window of a feature slice.</param>
    /// <param name="editObjectTransform">The body of the transform command, which opens the transform window of a feature slice.</param>
    public static void AddTo(
        InteractiveCommandTable table,
        Action<CommandArgs, RectangleInt2, ObjectInstance?> askForTrigger,
        Action<CommandArgs> editObject,
        Action<CommandArgs, VolumeInstance> editVolume,
        Action<CommandArgs> makeItemGroup,
        Action<CommandArgs> editObjectTransform)
    {
        table.Add("AddTrigger", "Add trigger...", CommandType.Objects, args => AddTrigger(args, usesBookmark: false, askForTrigger));
        table.Add("AddTriggerWithBookmark", "Add trigger with bookmarked object", CommandType.Objects, args => AddTrigger(args, usesBookmark: true, askForTrigger));
        table.Add("RenameObject", "Rename object...", CommandType.Objects, args => Rename(args.Editor, args.Editor.SelectedObject, args.Window));
        table.Add("EditObject", "Edit object properties...", CommandType.Objects, editObject);
        table.Add("EditObjectColor", "Edit object color", CommandType.Objects, EditColor);
        table.Add("RotateObjectLeft", "Rotate object left", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.Y, -1.0f));
        table.Add("RotateObjectRight", "Rotate object right", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.Y, 1.0f));
        table.Add("RotateObjectUp", "Rotate object up", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.X, 1.0f));
        table.Add("RotateObjectDown", "Rotate object down", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.X, -1.0f));
        table.Add("MoveObjectLeft", "Move object left (4 clicks)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(-Level.SectorSizeUnit, 0, 0)));
        table.Add("MoveObjectRight", "Move object right (4 clicks)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(Level.SectorSizeUnit, 0, 0)));
        table.Add("MoveObjectForward", "Move object forward (4 clicks)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 0, Level.SectorSizeUnit)));
        table.Add("MoveObjectBack", "Move object back (4 clicks)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 0, -Level.SectorSizeUnit)));
        table.Add("MoveObjectUp", "Move object up", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, Level.SectorSizeUnit, 0)));
        table.Add("MoveObjectDown", "Move object down", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, -Level.SectorSizeUnit, 0)));
        table.Add("SelectFloorBelowObject", "Select floor below current object", CommandType.Objects, args => SelectFloorBelow(args.Editor, args.Editor.SelectedObject));
        table.Add("RotateObject5", "Rotate object (5 degrees)", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.Y, 5.0f));
        table.Add("RotateObject45", "Rotate object (45 degrees)", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.Y, 45.0f));
        table.Add("MoveObjectToCurrentRoom", "Move object to current room", CommandType.Objects, MoveToCurrentRoom);
        table.Add("StampObject", "Stamp object", CommandType.Objects, args => Stamp(args.Editor, args.Editor.SelectedObject));
        table.Add("BookmarkObject", "Bookmark object", CommandType.Objects, args => Bookmark(args.Editor, args.Editor.SelectedObject));
        table.Add("SelectBookmarkedObject", "Select bookmarked object", CommandType.Objects, SelectBookmarked);
        table.Add("AddWad", "Add wad...", CommandType.Objects, args => args.Editor.Service<LevelWadFiles>().Add(args.Window));
        table.Add("RemoveWads", "Remove all wads", CommandType.Objects, args => args.Editor.Service<LevelWadFiles>().RemoveAll(args.Window));
        table.Add("ReloadWads", "Reload all wads", CommandType.Objects, args => args.Editor.Service<WadAndCatalogFiles>().ReloadWads(new GraphicalDialogHandler(args.Window)));
        table.Add("ReloadSounds", "Reload all sound catalogs", CommandType.Objects, args => args.Editor.Service<WadAndCatalogFiles>().ReloadSoundCatalogs(new GraphicalDialogHandler(args.Window)));
        table.Add("AddCamera", "Add camera", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Camera));
        table.Add("AddSprite", "Add room sprite", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Sprite));
        table.Add("AddFlybyCamera", "Add flyby camera", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.FlybyCamera));
        table.Add("AddSink", "Add sink", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Sink));
        table.Add("AddMemo", "Add memo", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Memo));
        table.Add("AddGhostBlock", "Add ghost block", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.GhostBlock));
        table.Add("AddSoundSource", "Add sound source", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.SoundSource));
        table.Add("AddImportedGeometry", "Add imported geometry", CommandType.Objects, BeginImportedGeometryPlacement);
        table.Add("AddBoxVolumeInSelectedArea", "Add box volume in selected area", CommandType.Objects, args => AddBoxVolumeInSelectedArea(args, editVolume));
        table.Add("AddBoxVolume", "Add box volume", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.BoxVolume));
        table.Add("AddSphereVolume", "Add sphere volume", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.SphereVolume));
        table.Add("AddItem", "Add item", CommandType.Objects, args => BeginItemPlacement(args.Editor));
        table.Add("LocateItem", "Locate item", CommandType.Objects, args => LocateItem(args.Editor));
        table.Add("MoveLara", "Move Lara here", CommandType.Objects, MoveLara);
        table.Add("AssignAndClipboardScriptId", "Assign and copy script ID to clipboard", CommandType.Objects, args => AssignScriptIdAndCopy(args.Editor));
        table.Add("GenerateObjectNames", "Generate Lua names for unnamed objects", CommandType.Objects, args => GenerateLuaNames(args.Editor));
        table.Add("SplitSectorObjectOnSelection", "Split sector based object on selection", CommandType.Objects, args => SplitOnSelection(args.Editor, args.Editor.SelectedObject as SectorBasedObjectInstance));
        table.Add("EditObjectTransform", "Edit object transform", CommandType.Objects, editObjectTransform);
        table.Add("AddGhostBlocksToSelection", "Add ghost blocks to selected area", CommandType.Objects, AddGhostBlocksToSelection);
        table.Add("SetStaticMeshesColorToRoomLight", "Set room static meshes color to room color", CommandType.Objects, args => ColorStaticMeshes(args.Editor, null));
        table.Add("SetStaticMeshesColor", "Set room static meshes color...", CommandType.Objects, args => PickColorOfStaticMeshes(args.Editor));
        table.Add("MakeQuickItemGroup", "Make quick itemgroup...", CommandType.Objects, makeItemGroup);
        table.Add("SelectAllObjectsInArea", "Select all objects in selected area", CommandType.Objects, args => SelectInArea(args.Editor, args.Editor.SelectedSectors));
        table.Add("GetObjectStatistics", "Copy object statistics into clipboard", CommandType.Objects, CopyStatistics);
        table.Add("MoveObjectLeftPrecise", "Move object left (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(-8, 0, 0)));
        table.Add("MoveObjectRightPrecise", "Move object right (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(8, 0, 0)));
        table.Add("MoveObjectForwardPrecise", "Move object forward (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 0, 8)));
        table.Add("MoveObjectBackPrecise", "Move object back (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 0, -8)));
        table.Add("MoveObjectUpPrecise", "Move object up (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 8, 0)));
        table.Add("MoveObjectDownPrecise", "Move object down (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, -8, 0)));
    }

    // Asks for a trigger over the selected sectors. It points at the bookmarked object when the command says so, when Shift is held or when no object with a position is selected, else at the selected one.
    private static void AddTrigger(CommandArgs args, bool usesBookmark, Action<CommandArgs, RectangleInt2, ObjectInstance?> askForTrigger)
    {
        Editor editor = args.Editor;

        if (!InteractiveChecks.AreSectorsSelected(editor) || !RectangularRegion.TryRequire(editor, editor.SelectedSectors.Region, "Adding a trigger", out RectangleInt2 area))
            return;

        usesBookmark |= KeyboardState.ModifierKeys.HasFlag(Keys.Shift) || editor.SelectedObject is not PositionBasedObjectInstance;
        askForTrigger(args, area, usesBookmark ? editor.BookmarkedObject : editor.SelectedObject);
    }

    /// <summary>Opens the color picker for the selected object when it can be colored.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void EditColor(CommandArgs args)
    {
        if (args.Editor.SelectedObject.CanBeColored())
            args.Editor.Service<ObjectColors>().Pick((IColorable)args.Editor.SelectedObject);
    }

    /// <summary>Rotates the selected object.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle to add.</param>
    public static void RotateSelected(Editor editor, ObjectRotationAxis axis, float degrees)
    {
        if (editor.SelectedObject is not { } selected)
            return;

        ObjectServices objects = ObjectServices.For(editor);

        // The old command pushed an undo step even when the object did not turn around that axis; it now does nothing.
        if (!objects.CanRotate(selected, axis))
            return;

        CommandRefusedException.ReportOn(editor, () => objects.Rotate(selected, axis, degrees));
    }

    /// <summary>Moves the selected object, which stays silent for an object that has no position.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="delta">The distance in world units.</param>
    public static void MoveSelected(Editor editor, Vector3 delta)
    {
        if (editor.SelectedObject is not PositionBasedObjectInstance selected)
            return;

        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () => objects.Move(selected, delta));
    }

    /// <summary>Selects the sector of the lowest floor below an object, in the room that it belongs to.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object; one without a position is refused with a message.</param>
    public static void SelectFloorBelow(Editor editor, ObjectInstance? instance)
    {
        if (instance is not PositionBasedObjectInstance positioned)
        {
            editor.SendMessage("Please select an object.", PopupType.Error);
            return;
        }

        Room? room = positioned.Room.ProbeLowestSector(positioned.SectorPosition, true, out VectorInt2 sector).Room;

        if (room is null)
        {
            editor.SendMessage("Current object position is out of room bounds.", PopupType.Error);
            return;
        }

        editor.SelectedRoom = room;
        editor.SelectedSectors = new SectorSelection { Start = sector, End = sector };
    }

    /// <summary>Asks for the Lua name of an object, again for as long as another object has it.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object; one that has no Lua name in the game version is left alone.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Rename(Editor editor, ObjectInstance? instance, IWindowOwner? owner)
    {
        if (instance is null)
        {
            editor.SendMessage("Please select an object.", PopupType.Error);
            return;
        }

        if (!InteractiveChecks.IsSupported(editor, editor.Level.Settings.Engine.Objects.HasLuaNames, "Object name"))
            return;

        if (instance is not PositionAndScriptBasedObjectInstance named || !named.SupportsLuaName())
            return;

        while (InputBox.Show(owner, "Edit object name", "Enter new Lua name for this object:", named.LuaName, allowEmpty: true) is { } name)
        {
            if (named.CanSetLuaName(name))
            {
                CommandRefusedException.ReportOn(editor, () => ObjectServices.For(editor).Rename(named, name));
                return;
            }

            UserDialogs.LuaNameAlreadyTakenError(owner);
        }
    }

    /// <summary>Starts the placement mode for copies of an object.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object; one without a place of its own, such as a trigger, is refused with a message. It is selected and bookmarked when nothing is selected.</param>
    public static void Stamp(Editor editor, ObjectInstance? instance)
    {
        if (instance is not ISpatial)
        {
            editor.SendMessage("No object selected. \nYou have to select position-based object before you can copy it.", PopupType.Info);
            return;
        }

        if (editor.SelectedObject is null)
        {
            editor.SelectedObject = instance;
            Bookmark(editor, instance);
        }

        editor.Action = new EditorActionPlace(true, (_, _) => instance.Clone());
    }

    /// <summary>Remembers an object, which the user can then select again and use for triggers.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object, or <see langword="null"/> to forget the one that is remembered.</param>
    public static void Bookmark(Editor editor, ObjectInstance? instance)
    {
        editor.BookmarkedObject = instance;
        editor.SendMessage("Object bookmarked: " + editor.BookmarkedObject, PopupType.Info);
    }

    /// <summary>Cuts a sector object along the selected sectors.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    public static void SplitOnSelection(Editor editor, SectorBasedObjectInstance? instance)
    {
        if (instance is null || !editor.SelectedSectors.Valid)
        {
            editor.SendMessage("Please select a sector object as well as some sectors.", PopupType.Info);
            return;
        }

        SectorRegion region = editor.SelectedSectors.Region;

        CommandRefusedException.ReportOn(editor, () => ObjectServices.For(editor).SplitSectorObject(instance, RectangularRegion.Require(region, "Splitting a sector object")));
    }

    /// <summary>Adds an object to the selected ones, or takes it out when it is one of them. Only objects with a position are selected together; any other object, or a group, changes nothing.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    public static void ToggleSelection(Editor editor, ObjectInstance instance)
    {
        if (instance is PositionBasedObjectInstance toggled and not ObjectGroup)
            editor.SelectedObject = ObjectGroups.Toggle(editor.SelectedObject, toggled);
    }

    /// <summary>Selects the objects on sectors of the selected room together with what is selected already.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="area">The sectors.</param>
    /// <param name="clearsSectors">Whether no sector is selected afterwards.</param>
    public static void SelectInArea(Editor editor, SectorSelection area, bool clearsSectors = true)
    {
        if (editor.SelectedRoom is null || !area.Valid)
        {
            editor.SendMessage("Please define a valid group of sectors.", PopupType.Error);
            return;
        }

        ObjectInstance? selected = editor.SelectedObject;
        bool hasFound = false;

        foreach (PositionBasedObjectInstance instance in editor.SelectedRoom.Objects)
        {
            if (instance == selected || !area.Region.Contains(instance.SectorPosition))
                continue;

            ToggleSelection(editor, instance);
            hasFound = true;
        }

        if (!hasFound && selected is null)
        {
            editor.SendMessage("Defined area has no objects. None were selected.", PopupType.Info);
            return;
        }

        if (clearsSectors)
            editor.SelectedSectors = SectorSelection.None;
    }

    /// <summary>Shows the next object of the item that is chosen in the browsers.</summary>
    /// <param name="editor">The editor.</param>
    public static void LocateItem(Editor editor)
        => CommandRefusedException.ReportOn(editor, () =>
        {
            ItemType item = ObjectServices.For(editor).GetChosenItem();

            if (!editor.Service<ObjectSearch>().ShowNext(instance => instance is ItemInstance found && found.ItemType == item))
                editor.SendMessage("No object of the selected item type found.", PopupType.Info);
        });

    /// <summary>Shows the next object that shows an imported geometry.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="geometry">The geometry, or <see langword="null"/> for none, which shows nothing.</param>
    public static void LocateImportedGeometry(Editor editor, ImportedGeometry? geometry)
    {
        if (geometry is null)
            return;

        if (!editor.Service<ObjectSearch>().ShowNext(instance => instance is ImportedGeometryInstance found && found.Model?.UniqueID == geometry.UniqueID))
            editor.SendMessage("No such imported geometry found.", PopupType.Info);
    }

    /// <summary>Moves the selected object to the selected room.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void MoveToCurrentRoom(CommandArgs args)
    {
        if (args.Editor.SelectedObject is PositionBasedObjectInstance instance)
            MoveToRoom(args.Editor, instance, args.Editor.SelectedRoom);
    }

    /// <summary>Moves an object to another room, where it stays at the same place of the level.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    public static void MoveToRoom(Editor editor, PositionBasedObjectInstance instance, Room room)
        => CommandRefusedException.ReportOn(editor, () => ObjectServices.For(editor).MoveToRoom(instance, room));

    /// <summary>Moves an object to a sector, also of another room.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void MoveToSector(Editor editor, PositionBasedObjectInstance instance, Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(editor, () =>
        {
            FlipRoomObjects.Require(room, instance);
            editor.Service<ObjectTransforms>().MoveToSector(instance, room, sector);
        });

    /// <summary>Colors the static meshes of the selected rooms.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    public static void ColorStaticMeshes(Editor editor, Vector3? color)
        => ObjectServices.For(editor).ColorStaticMeshes([.. editor.SelectedRooms], color);

    /// <summary>Asks for a color and gives it to the static meshes of the selected rooms.</summary>
    /// <param name="editor">The editor.</param>
    public static void PickColorOfStaticMeshes(Editor editor)
    {
        if (ServiceLocator.ResolveService<IColorPickerService>().PickColor(Vector3.Zero) is { } color)
            ColorStaticMeshes(editor, color);
    }

    /// <summary>Selects the bookmarked object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void SelectBookmarked(CommandArgs args)
    {
        args.Editor.SelectedObject = args.Editor.BookmarkedObject;
    }

    /// <summary>Starts the placement mode for a kind of object.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="kind">The kind.</param>
    public static void BeginPlacement(Editor editor, AddableObjectKind kind)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () => objects.BeginPlacement(kind));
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

    /// <summary>Places a box volume over the selected area, for TombEngine levels only, and lets the user edit it.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="editVolume">Lets the user edit the volume.</param>
    public static void AddBoxVolumeInSelectedArea(CommandArgs args, Action<CommandArgs, VolumeInstance> editVolume)
    {
        Editor editor = args.Editor;

        if (!InteractiveChecks.IsSupported(editor, editor.Level.Settings.Engine.Objects.HasVolumes, "Volume") || !InteractiveChecks.AreSectorsSelected(editor))
            return;

        RectangleInt2 area = editor.SelectedSectors.Bounds;

        var box = new BoxVolumeInstance
        {
            Size = new Vector3(area.Width + 1, 1.0f, area.Height + 1) * Level.SectorSizeUnit,
            EventSet = editor.Level.Settings.VolumeEventSets.FirstOrDefault()
        };

        editor.Service<ObjectPlacing>().Place(editor.SelectedRoom, (Vector2)(area.Start + area.End) / 2.0f, box);
        box.Position += new Vector3(0.0f, Level.HalfSectorSizeUnit, 0.0f); // The box stands on the floor.
        editor.UndoManager.PushObjectCreated(box);

        editVolume(args, box);
    }

    /// <summary>Starts the placement mode for the item that is chosen in the item browser.</summary>
    /// <param name="editor">The editor.</param>
    public static void BeginItemPlacement(Editor editor)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, objects.BeginItemPlacement);
    }

    /// <summary>Moves Lara to the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void MoveLara(CommandArgs args)
    {
        if (!InteractiveChecks.AreSectorsSelected(args.Editor))
            return;

        // Lara goes to the start corner of the selection when it is selected (for a shape, the lowest corner of its bounds), else to its first sector.
        SectorSelection selection = args.Editor.SelectedSectors;
        VectorInt2 target = selection.Region.Contains(selection.Start) ? selection.Start : selection.Region.SectorsWidened().First();

        MoveLara(args.Editor, args.Editor.SelectedRoom, target);
    }

    /// <summary>Moves Lara to a sector, or adds her to a level that has none.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void MoveLara(Editor editor, Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(editor, () => ObjectServices.For(editor).MoveLara(room, sector));

    /// <summary>Gives the selected object a script id and copies it to the clipboard.</summary>
    /// <param name="editor">The editor.</param>
    public static void AssignScriptIdAndCopy(Editor editor)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () =>
        {
            uint scriptId = objects.AssignScriptId(editor.SelectedObject);

            Clipboard.SetText(scriptId.ToString());
            editor.SendMessage("Script ID for selected object is " + scriptId + ".\nCopied to clipboard.", PopupType.Info);
        });
    }

    /// <summary>Gives every unnamed object that supports a Lua name a generated one and tells the user how many.</summary>
    /// <param name="editor">The editor.</param>
    public static void GenerateLuaNames(Editor editor)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () =>
        {
            int count = objects.GenerateLuaNames();

            if (count > 0)
                editor.SendMessage("Generated Lua names for " + count + " unnamed objects in level.", PopupType.Info);
            else
                editor.SendMessage("No unnamed objects were found in level. No names were generated.", PopupType.Info);
        });
    }

    /// <summary>Adds ghost blocks to the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddGhostBlocksToSelection(CommandArgs args)
    {
        if (!InteractiveChecks.AreSectorsSelected(args.Editor))
            return;

        CommandRefusedException.ReportOn(args.Editor, () => ObjectServices.For(args.Editor).AddGhostBlocks(args.Editor.SelectedRoom, args.Editor.SelectedSectors.Region));
    }

    /// <summary>Copies the count of each moveable and static of the level to the clipboard.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void CopyStatistics(CommandArgs args)
    {
        TRVersion.Game game = args.Editor.Level.Settings.GameVersion;
        SlotCounts counts = SlotCounts.Of(args.Editor.Level);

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
        args.Editor.SendMessage("Object statistics copied into clipboard!", PopupType.Info);
    }

    /// <summary>Selects every room in the 2D map, or every sector of the selected room in the other modes.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void SelectAll(CommandArgs args)
    {
        if (args.Editor.Mode == EditorMode.Map2D)
            args.Editor.SelectRooms(args.Editor.Level.ExistingRooms, true);
        else
            args.Editor.SelectedSectors = new SectorSelection { Region = args.Editor.SelectedRoom.LocalArea };
    }
}
