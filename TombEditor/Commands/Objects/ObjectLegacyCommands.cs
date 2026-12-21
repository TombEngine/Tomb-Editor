#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Input;
using Clipboard = System.Windows.Clipboard;
using Keys = TombLib.Input.EditorKey;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The legacy commands of the type <see cref="CommandType.Objects"/>: their entries in the legacy table (<see cref="AddTo"/>), and the bodies of the commands of the Objects group
/// (<see cref="ObjectsCommandContributor"/>). Every caller of a legacy id (the menu, the keys, the host) runs the body of its entry, so every path runs the same code. A body that reads the current selection and calls a core of <see cref="IObjectServices"/> shows a
/// refusal of the core as the toast that the old command showed (<see cref="CommandRefusedException.ReportOn"/>). The bodies of the commands that have no core (the dialogs, the selection, the
/// clipboard) call the static methods of <see cref="EditorActions"/>; a command whose whole body is one call of <see cref="EditorActions"/> has no method here, its entry makes that call.
/// </summary>
/// <remarks>
/// <para>
/// A command that does nothing for a selection that it cannot take (no object selected, an object that does not turn around that axis, a sector object that has no position) stays silent, as it always was.
/// </para>
/// <para>
/// The body of <c>EditObjectTransform</c> is not here: it opens the transform window of a feature slice, and the command groups do not reference the feature slices, so the table passes it in.
/// </para>
/// </remarks>
internal static class ObjectLegacyCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Objects"/> to the legacy table, in the order that the keyboard layout dialog and the default hotkeys show. The four that manage the wads and
    /// the sound catalogs are in the block too, although the LevelSetup group claims them.
    /// </summary>
    /// <param name="table">The legacy table.</param>
    /// <param name="editObjectTransform">The body of the transform command, which opens the transform window of a feature slice.</param>
    public static void AddTo(LegacyCommandTable table, Action<CommandArgs> editObjectTransform)
    {
        table.Add("AddTrigger", "Add trigger...", CommandType.Objects, AddTrigger);
        table.Add("AddTriggerWithBookmark", "Add trigger with bookmarked object", CommandType.Objects, AddTriggerWithBookmark);
        table.Add("RenameObject", "Rename object...", CommandType.Objects, args => EditorActions.RenameObject(args.Editor.SelectedObject, args.Window));
        table.Add("EditObject", "Edit object properties...", CommandType.Objects, Edit);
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
        table.Add("SelectFloorBelowObject", "Select floor below current object", CommandType.Objects, SelectFloorBelow);
        table.Add("RotateObject5", "Rotate object (5 degrees)", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.Y, 5.0f));
        table.Add("RotateObject45", "Rotate object (45 degrees)", CommandType.Objects, args => RotateSelected(args.Editor, ObjectRotationAxis.Y, 45.0f));
        table.Add("MoveObjectToCurrentRoom", "Move object to current room", CommandType.Objects, MoveToCurrentRoom);
        table.Add("StampObject", "Stamp object", CommandType.Objects, args => EditorActions.TryStampObject(args.Editor.SelectedObject, args.Window));
        table.Add("BookmarkObject", "Bookmark object", CommandType.Objects, args => EditorActions.BookmarkObject(args.Editor.SelectedObject));
        table.Add("SelectBookmarkedObject", "Select bookmarked object", CommandType.Objects, SelectBookmarked);
        table.Add("AddWad", "Add wad...", CommandType.Objects, args => EditorActions.AddWad(args.Window));
        table.Add("RemoveWads", "Remove all wads", CommandType.Objects, args => EditorActions.RemoveWads(args.Window));
        table.Add("ReloadWads", "Reload all wads", CommandType.Objects, args => EditorActions.ReloadWads(args.Window));
        table.Add("ReloadSounds", "Reload all sound catalogs", CommandType.Objects, args => EditorActions.ReloadSounds(args.Window));
        table.Add("AddCamera", "Add camera", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Camera));
        table.Add("AddSprite", "Add room sprite", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Sprite));
        table.Add("AddFlybyCamera", "Add flyby camera", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.FlybyCamera));
        table.Add("AddSink", "Add sink", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Sink));
        table.Add("AddMemo", "Add memo", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.Memo));
        table.Add("AddGhostBlock", "Add ghost block", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.GhostBlock));
        table.Add("AddSoundSource", "Add sound source", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.SoundSource));
        table.Add("AddImportedGeometry", "Add imported geometry", CommandType.Objects, BeginImportedGeometryPlacement);
        table.Add("AddBoxVolumeInSelectedArea", "Add box volume in selected area", CommandType.Objects, AddBoxVolumeInSelectedArea);
        table.Add("AddBoxVolume", "Add box volume", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.BoxVolume));
        table.Add("AddSphereVolume", "Add sphere volume", CommandType.Objects, args => BeginPlacement(args.Editor, AddableObjectKind.SphereVolume));
        table.Add("AddItem", "Add item", CommandType.Objects, args => BeginItemPlacement(args.Editor));
        table.Add("LocateItem", "Locate item", CommandType.Objects, args => EditorActions.FindItem());
        table.Add("MoveLara", "Move Lara here", CommandType.Objects, MoveLara);
        table.Add("AssignAndClipboardScriptId", "Assign and copy script ID to clipboard", CommandType.Objects, args => AssignScriptIdAndCopy(args.Editor));
        table.Add("GenerateObjectNames", "Generate Lua names for unnamed objects", CommandType.Objects, args => GenerateLuaNames(args.Editor));
        table.Add("SplitSectorObjectOnSelection", "Split sector based object on selection", CommandType.Objects, args => EditorActions.SplitSectorObjectOnSelection(args.Editor.SelectedObject as SectorBasedObjectInstance));
        table.Add("EditObjectTransform", "Edit object transform", CommandType.Objects, editObjectTransform);
        table.Add("AddGhostBlocksToSelection", "Add ghost blocks to selected area", CommandType.Objects, AddGhostBlocksToSelection);
        table.Add("SetStaticMeshesColorToRoomLight", "Set room static meshes color to room color", CommandType.Objects, args => EditorActions.SetStaticMeshesColorToRoomAmbientLight());
        table.Add("SetStaticMeshesColor", "Set room static meshes color", CommandType.Objects, args => EditorActions.SetStaticMeshesColor(args.Window));
        table.Add("MakeQuickItemGroup", "Make quick itemgroup", CommandType.Objects, MakeQuickItemGroup);
        table.Add("SelectAllObjectsInArea", "Select all objects in selected area", CommandType.Objects, args => EditorActions.SelectObjectsInArea(args.Window, args.Editor.SelectedSectors));
        table.Add("GetObjectStatistics", "Copy object statistics into clipboard", CommandType.Objects, CopyStatistics);
        table.Add("MoveObjectLeftPrecise", "Move object left (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(-8, 0, 0)));
        table.Add("MoveObjectRightPrecise", "Move object right (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(8, 0, 0)));
        table.Add("MoveObjectForwardPrecise", "Move object forward (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 0, 8)));
        table.Add("MoveObjectBackPrecise", "Move object back (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 0, -8)));
        table.Add("MoveObjectUpPrecise", "Move object up (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, 8, 0)));
        table.Add("MoveObjectDownPrecise", "Move object down (8 units)", CommandType.Objects, args => MoveSelected(args.Editor, new Vector3(0, -8, 0)));
    }

    /// <summary>Asks for a trigger over the selected area. The trigger points at the selected object, or at the bookmarked object when Shift is held or no positioned object is selected.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddTrigger(CommandArgs args)
    {
        if (EditorActions.CheckForRoomAndSectorSelection(args.Window) &&
            RectangularRegion.TryRequire(args.Editor, args.Editor.SelectedSectors.Region, "Adding a trigger", out RectangleInt2 area))
        {
            if (KeyboardState.ModifierKeys.HasFlag(Keys.Shift) || args.Editor.SelectedObject == null ||
                !(args.Editor.SelectedObject is PositionBasedObjectInstance))
                EditorActions.AddTrigger(args.Editor.SelectedRoom, area, args.Window, args.Editor.BookmarkedObject);
            else
                EditorActions.AddTrigger(args.Editor.SelectedRoom, area, args.Window, args.Editor.SelectedObject);
        }
    }

    /// <summary>Asks for a trigger over the selected area that points at the bookmarked object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddTriggerWithBookmark(CommandArgs args)
    {
        if (EditorActions.CheckForRoomAndSectorSelection(args.Window) &&
            RectangularRegion.TryRequire(args.Editor, args.Editor.SelectedSectors.Region, "Adding a trigger", out RectangleInt2 area))
        {
            EditorActions.AddTrigger(args.Editor.SelectedRoom, area, args.Window, args.Editor.BookmarkedObject);
        }
    }

    /// <summary>Opens the properties of the selected object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Edit(CommandArgs args)
    {
        if (args.Editor.SelectedObject != null)
            EditorActions.EditObject(args.Editor.SelectedObject, args.Window);
    }

    /// <summary>Opens the color picker for the selected object when it can be colored.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void EditColor(CommandArgs args)
    {
        if (args.Editor.SelectedObject.CanBeColored())
            EditorActions.EditColor(args.Window, (IColorable)args.Editor.SelectedObject);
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

    /// <summary>Selects the floor sector below the selected object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void SelectFloorBelow(CommandArgs args)
    {
        if (args.Editor.SelectedObject is PositionBasedObjectInstance)
            EditorActions.SelectFloorBelowObject(args.Editor.SelectedObject as PositionBasedObjectInstance);
        else
            args.Editor.SendMessage("Please select an object.", PopupType.Error);
    }

    /// <summary>Moves the selected object to the selected room.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void MoveToCurrentRoom(CommandArgs args)
    {
        if (args.Editor.SelectedObject is PositionBasedObjectInstance)
            EditorActions.MoveObjectToOtherRoom((PositionBasedObjectInstance)args.Editor.SelectedObject, args.Editor.SelectedRoom);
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

    /// <summary>Starts the placement mode for the imported geometry that is chosen in the imported geometry browser.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void BeginImportedGeometryPlacement(CommandArgs args)
    {
        args.Editor.Action = new EditorActionPlace(false, (l, r) => new ImportedGeometryInstance() { Model = args.Editor.ChosenItems.OfType<ImportedGeometry>().FirstOrDefault() });
    }

    /// <summary>Places a box volume over the selected area, for TombEngine levels only.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddBoxVolumeInSelectedArea(CommandArgs args)
    {
        if (!EditorActions.VersionCheck(args.Editor.Level.IsTombEngine, "Volume"))
            return;
        EditorActions.AddBoxVolumeInSelectedArea(args.Window);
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
        if (!EditorActions.CheckForRoomAndSectorSelection(args.Window))
            return;

        // Lara goes to the start corner of the selection when it is selected (for a shape, the lowest corner of its bounds), else to its first sector.
        SectorSelection selection = args.Editor.SelectedSectors;
        VectorInt2 target = selection.Region.Contains(selection.Start) ? selection.Start : selection.Region.SectorsWidened().First();

        EditorActions.MoveLara(args.Window, args.Editor.SelectedRoom, target);
    }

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
        if (!EditorActions.CheckForRoomAndSectorSelection(args.Window))
            return;
        EditorActions.AddGhostBlocks(args.Editor.SelectedRoom, args.Editor.SelectedSectors.Region);
    }

    /// <summary>Makes an item group of the selected objects, for TRNG levels only.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void MakeQuickItemGroup(CommandArgs args)
    {
        if (!EditorActions.VersionCheck(args.Editor.Level.IsNG, "Item grouping"))
            return;
        EditorActions.MakeQuickItemGroup(args.Window);
    }

    /// <summary>Copies the count of each moveable and static of the level to the clipboard.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void CopyStatistics(CommandArgs args)
    {
        SortedDictionary<WadMoveableId,uint> moveablesCount = new SortedDictionary<WadMoveableId, uint>();
        SortedDictionary<WadStaticId,uint> staticsCount = new SortedDictionary<WadStaticId, uint>();
        int totalMoveablesCount;
        int totalStaticsCount;

        EditorActions.GetObjectStatistics(args.Editor, moveablesCount, staticsCount, out totalMoveablesCount, out totalStaticsCount);

        var sb = new StringBuilder();
        foreach (var kvp in moveablesCount) {
            string name = TrCatalog.GetMoveableName(args.Editor.Level.Settings.GameVersion, kvp.Key.TypeId);
            sb.AppendLine(name + "\t\t\tx" + kvp.Value);
        }
        sb.AppendLine("----------------------------------------------------");
        foreach (var kvp in staticsCount) {
            string name = TrCatalog.GetStaticName(args.Editor.Level.Settings.GameVersion, kvp.Key.TypeId);
            sb.AppendLine(name + "\t\t\tx" + kvp.Value);
        }
        sb.AppendLine("----------------------------------------------------");
        sb.AppendLine("Total Moveables :\t\t\t" + totalMoveablesCount);
        sb.AppendLine("Total Statics :\t\t\t" + totalStaticsCount);
        Clipboard.SetText(sb.ToString());
        args.Editor.SendMessage("Object statistics copied into clipboard!", PopupType.Info);
    }

    /// <summary>Deletes the selected object, or, in the 2D map with no object selected, the selected rooms, each after its confirmation.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Delete(CommandArgs args)
    {
        if (DeleteCommandTarget.IsSelectedObject(args.Editor.Mode, args.Editor.SelectedObject, args.Editor.SelectedRoom))
        {
            EditorActions.DeleteObject(args.Editor.SelectedObject, args.Window);
            return;
        }

        if (args.Editor.Mode == EditorMode.Map2D)
            EditorActions.DeleteRooms(args.Editor.SelectedRooms, args.Window);
    }

    /// <summary>Deletes, after a question, the objects of the level whose wad object or model is missing.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteMissing(CommandArgs args)
    {
        var missing = args.Editor.Level.ExistingRooms.SelectMany(room => EditorActions.FindMissingObjects(args.Editor.Level, room));

        if (UserDialogs.Show(args.Window, DeletionNotice.DeleteMissingObjectsQuestion(args.Editor.Level, missing),
                               "Delete all missing objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            foreach (var room in args.Editor.Level.ExistingRooms)
            {
                var objects = EditorActions.FindMissingObjects(args.Editor.Level, room);

                if (objects.Count > 0)
                    for (int i = objects.Count - 1; i >= 0; i--)
                    {
                        var obj = objects[i];
                        EditorActions.DeleteObjectWithoutUpdate(obj);
                        objects.RemoveAt(i);
                    }
            }
        }
    }

    /// <summary>Deletes, after a question, the positioned objects but the lights of the selected rooms.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteAllObjects(CommandArgs args)
    {
        // The command deletes no room, so the triggers of the selected rooms that point at a deleted object go too, and the question says so.
        if (UserDialogs.Show(args.Window, DeletionNotice.DeleteAllObjectsQuestion(args.Editor.Level, args.Editor.SelectedRooms),
                               "Delete all objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            foreach (var room in args.Editor.SelectedRooms)
            {
                var objects = room.Objects.Where(ob => ob is PositionBasedObjectInstance && !(ob is LightInstance)).ToList();
                if (objects.Count > 0)
                    for (int i = objects.Count - 1; i >= 0; i--)
                    {
                        var obj = objects[i];
                        EditorActions.DeleteObjectWithoutUpdate(obj);
                        objects.RemoveAt(i);
                    }
            }
        }
    }

    /// <summary>Deletes, after a question, the triggers of the selected rooms.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteAllTriggers(CommandArgs args)
    {
        if (UserDialogs.Show(args.Window, "Do you want to delete all triggers in selected rooms? This action can't be undone.",
                               "Delete all triggers", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            foreach (var room in args.Editor.SelectedRooms)
            {
                var triggers = room.Triggers.ToList();
                if (triggers.Count > 0)
                    for (int i = triggers.Count - 1; i >= 0; i--)
                    {
                        var obj = triggers[i];
                        EditorActions.DeleteObjectWithoutUpdate(obj);
                        triggers.RemoveAt(i);
                    }
            }
        }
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

    /// <summary>Deletes, after a question, the lights of the selected rooms.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteAllLights(CommandArgs args)
    {
        if (UserDialogs.Show(args.Window, "Do you want to delete all lights in level? This action can't be undone.",
                           "Delete all lights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            return;

        foreach (var room in args.Editor.SelectedRooms)
        {
            var objects = room.Objects.Where(ob => ob is LightInstance).ToList();
            if (objects.Count > 0)
                for (int i = objects.Count - 1; i >= 0; i--)
                {
                    var obj = objects[i];
                    EditorActions.DeleteObjectWithoutUpdate(obj);
                    objects.RemoveAt(i);
                }
        }
    }
}
