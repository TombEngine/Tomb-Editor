#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.Input;
using Clipboard = System.Windows.Clipboard;
using Keys = TombLib.Input.EditorKey;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The bodies of the legacy commands of the Objects group (<see cref="ObjectsCommandContributor"/>). The entries of these commands in <see cref="CommandHandler"/> call these methods, and so does every
/// other caller of a legacy id (the menu, the keys, the host), so every path runs the same code. A body that reads the current selection and calls a core of <see cref="IObjectServices"/> shows a
/// refusal of the core as the toast that the old command showed (<see cref="CommandRefusedException.ReportOn"/>). The bodies of the commands that have no core (the dialogs, the selection, the
/// clipboard) call the static methods of <see cref="EditorActions"/>.
/// </summary>
/// <remarks>
/// <para>
/// A command that does nothing for a selection that it cannot take (no object selected, an object that does not turn around that axis, a sector object that has no position) stays silent, as it always was.
/// </para>
/// <para>
/// The body of <c>EditObjectTransform</c> is not here: it opens the transform window of a feature slice, and the command groups do not reference the feature slices.
/// </para>
/// </remarks>
internal static class ObjectLegacyCommands
{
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

    /// <summary>Asks for a new name of the selected object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Rename(CommandArgs args)
    {
        EditorActions.RenameObject(args.Editor.SelectedObject, args.Window);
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

    /// <summary>Starts to stamp copies of the selected object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Stamp(CommandArgs args)
    {
        EditorActions.TryStampObject(args.Editor.SelectedObject, args.Window);
    }

    /// <summary>Bookmarks the selected object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Bookmark(CommandArgs args)
    {
        EditorActions.BookmarkObject(args.Editor.SelectedObject);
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

    /// <summary>Selects the next placed instance of the item that is chosen in the item browser.</summary>
    public static void LocateItem()
    {
        EditorActions.FindItem();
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

    /// <summary>Splits the selected sector based object along the selected area.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void SplitSectorObject(CommandArgs args)
    {
        EditorActions.SplitSectorObjectOnSelection(args.Editor.SelectedObject as SectorBasedObjectInstance);
    }

    /// <summary>Adds ghost blocks to the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddGhostBlocksToSelection(CommandArgs args)
    {
        if (!EditorActions.CheckForRoomAndSectorSelection(args.Window))
            return;
        EditorActions.AddGhostBlocks(args.Editor.SelectedRoom, args.Editor.SelectedSectors.Region);
    }

    /// <summary>Gives the static meshes of the selected room the ambient light of the room as their color.</summary>
    public static void SetStaticMeshesColorToRoomLight()
    {
        EditorActions.SetStaticMeshesColorToRoomAmbientLight();
    }

    /// <summary>Asks for a color and gives it to the static meshes of the selected room.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void SetStaticMeshesColor(CommandArgs args)
    {
        EditorActions.SetStaticMeshesColor(args.Window);
    }

    /// <summary>Makes an item group of the selected objects, for TRNG levels only.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void MakeQuickItemGroup(CommandArgs args)
    {
        if (!EditorActions.VersionCheck(args.Editor.Level.IsNG, "Item grouping"))
            return;
        EditorActions.MakeQuickItemGroup(args.Window);
    }

    /// <summary>Selects every object in the selected area.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void SelectAllInArea(CommandArgs args)
    {
        EditorActions.SelectObjectsInArea(args.Window, args.Editor.SelectedSectors);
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
}
