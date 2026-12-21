#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The bodies of the legacy commands of the Geometry group (<see cref="GeometryCommandContributor"/>): each reads the selection of the editor, calls the core (<see cref="ISectorServices"/>), and
/// shows a refusal of the core as the toast that the old command showed (<see cref="CommandRefusedException.ReportOn"/>). The entries of these commands in <see cref="CommandHandler"/> call these
/// methods, and so does every other caller of a legacy id (the menu, the keys, the host), so every path runs the same code.
/// </summary>
/// <remarks>
/// A legacy command is Interactive: the selection check shows a toast. Two things stay here because they are not part of a core: the highlighted split and the selected object of the raise and lower
/// commands (the object moves with the same keys, and it is the business of the Objects commands), and the choice of the destination of a portal, which asks the user when more than one room can be
/// connected.
/// </remarks>
internal static class GeometryLegacyCommands
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Raises or lowers the selected sectors, or the selected object when a spatial object is the last selection.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="part">The surface; a highlighted split of the editor replaces the main surface.</param>
    /// <param name="clicks">The number of clicks of the step height; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonal">Whether to raise the opposite corner of a diagonal step.</param>
    public static void Raise(CommandArgs args, SectorVerticalPart part, int clicks, bool smooth, bool oppositeDiagonal)
    {
        Editor editor = args.Editor;
        int amount = editor.IncrementReference * clicks;

        if (editor.HighlightedSplit != 0)
            part = GetHighlightedPart(editor, part);

        if (editor.LastSelection == LastSelectionType.Sector && editor.Mode == EditorMode.Geometry && editor.SelectedSectors.Valid)
        {
            // A step height of zero (a hand-edited option) is a change of nothing: the command does nothing, and records no step.
            if (amount == 0)
                return;

            SectorSelection selection = editor.SelectedSectors;

            if (!SectorSelectionArguments.TryGetCells(editor, selection, out IReadOnlyList<SectorRect>? cells) || !TryGetHalves(editor, selection, part, smooth, out IReadOnlyList<SectorHalfArgument>? halves))
                return;

            SectorServices services = SectorServices.For(editor);
            int slot = services.GetSlot(editor.SelectedRoom);
            var arguments = new RaiseArguments(slot, SectorRect.From(selection.Bounds), amount, part, smooth, oppositeDiagonal, selection.Arrow, cells, halves);

            CommandRefusedException.ReportOn(editor, () => services.Raise(arguments));
        }
        else if (editor.LastSelection == LastSelectionType.SpatialObject
            && (part == SectorVerticalPart.QA || part == SectorVerticalPart.WS)
            && !oppositeDiagonal
            && !smooth)
        {
            MoveSelectedObject(editor, part, amount);
        }
    }

    /// <summary>Moves the corners of the selected sectors up or down by random steps.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="direction">Up or down.</param>
    /// <param name="sharp">Whether every corner moves on its own.</param>
    public static void Randomize(CommandArgs args, SectorLayer layer, VerticalDirection direction, bool sharp)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        if (args.Editor.IncrementReference <= 0)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.Randomize(new RandomizeArguments(selected.Room, selected.Area, layer, direction, sharp, StepHeight: args.Editor.IncrementReference, Cells: selected.Cells)));
    }

    /// <summary>Moves the corners of the selected sectors to the nearest step height.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Realign(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        if (args.Editor.IncrementReference <= 0)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.Realign(new SurfaceStepArguments(selected.Room, selected.Area, layer, args.Editor.IncrementReference, selected.Cells)));
    }

    /// <summary>Converts a surface of the selected sectors to quads.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void ConvertToQuads(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        if (args.Editor.IncrementReference <= 0)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.ConvertToQuads(new SurfaceStepArguments(selected.Room, selected.Area, layer, args.Editor.IncrementReference, selected.Cells)));
    }

    /// <summary>Smooths a surface of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Smooth(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        if (args.Editor.IncrementReference <= 0)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.Smooth(new SurfaceStepArguments(selected.Room, selected.Area, layer, args.Editor.IncrementReference, selected.Cells)));
    }

    /// <summary>Gives the selected sectors the average height of their corners.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Average(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        if (args.Editor.IncrementReference <= 0)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.Average(new SurfaceStepArguments(selected.Room, selected.Area, layer, args.Editor.IncrementReference, selected.Cells)));
    }

    /// <summary>Flips the split direction of a surface of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void FlipSplit(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.FlipSplit(new FlipSplitArguments(selected.Room, selected.Area, layer, selected.Cells)));
    }

    /// <summary>
    /// Detaches the diagonal halves of a surface of the selected sectors. With a corner arrow selected, a surface with no split takes the triangle at that corner as its step half.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void DetachHalves(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        SectorEdge? stepCorner = args.Editor.SelectedSectors.Arrow switch
        {
            ArrowType.CornerNW => SectorEdge.XnZp,
            ArrowType.CornerNE => SectorEdge.XpZp,
            ArrowType.CornerSE => SectorEdge.XpZn,
            ArrowType.CornerSW => SectorEdge.XnZn,
            _ => null
        };

        CommandRefusedException.ReportOn(args.Editor, () => services.DetachHalves(new DetachHalvesArguments(selected.Room, selected.Area, layer, stepCorner, selected.Cells)));
    }

    /// <summary>Joins the detached diagonal halves of a surface of the selected sectors again.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void JoinHalves(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.JoinHalves(new JoinHalvesArguments(selected.Room, selected.Area, layer, selected.Cells)));
    }

    /// <summary>Grids the walls of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="squares">Whether to grid in squares.</param>
    public static void GridWalls(CommandArgs args, bool fiveDivisions, bool squares)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.GridWalls(new GridWallsArguments(selected.Room, selected.Area, fiveDivisions, squares, selected.Cells)));
    }

    /// <summary>Flattens a surface of the selected sectors, or of the room without its border when no sectors are selected.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Flatten(CommandArgs args, SectorLayer layer)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (GetRoomAndOptionalArea(args.Editor, services) is not { } selected)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.Flatten(new FlattenArguments(selected.Room, layer, selected.Area, selected.Cells)));
    }

    /// <summary>Resets the geometry of the selected sectors, or of the room without its border when no sectors are selected.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Reset(CommandArgs args)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (GetRoomAndOptionalArea(args.Editor, services) is not { } selected)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => services.Reset(new ResetGeometryArguments(selected.Room, selected.Area, selected.Cells)));
    }

    /// <summary>
    /// Adds a portal over the selected sectors, and asks the user which room it leads to when more than one room can be connected. The question is the room chooser of
    /// <see cref="EditorActions.ChoosePortalDestination"/>, which keeps the dialog out of the command layer.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddPortal(CommandArgs args)
        => AddPortal(args, SectorServices.For(args.Editor), EditorActions.ChoosePortalDestination);

    /// <summary>
    /// Adds a portal over the selected sectors. The only step that the core cannot take is the choice of the destination when more than one room can be connected: this command asks then,
    /// and runs the core with the chosen room as the destination, so the refusals and the toasts are the ones of the core.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="services">The cores.</param>
    /// <param name="choosePortalDestination">Asks which of several rooms the portal leads to and returns the room, or <see langword="null"/> when the user cancels; a test gives an answer.</param>
    internal static void AddPortal(CommandArgs args, ISectorServices services, Func<IEnumerable<Room>, IWindowOwner?, Room?> choosePortalDestination)
    {
        if (!EditorActions.CheckForRoomAndSectorSelection(args.Window))
            return;

        Editor editor = args.Editor;

        if (!RectangularRegion.TryRequire(editor, editor.SelectedSectors.Region, "Adding a portal", out RectangleInt2 area))
            return;

        try
        {
            Room room = editor.SelectedRoom;
            int? destination = null;

            // A portal over a corner is refused by the core, which has the toast; the candidates of such an area are not searched for.
            if (!room.CornerSelected(area))
            {
                List<Tuple<PortalDirection, Room>> candidates = PortalCandidates.Find(editor.Level, room, area);

                if (candidates.Count > 1)
                {
                    if (choosePortalDestination(candidates.Select(candidate => candidate.Item2), args.Window) is not { } chosen)
                        return;

                    destination = services.GetSlot(chosen);
                }
            }

            CommandRefusedException.ReportOn(editor, () => services.AddPortal(new AddPortalArguments(services.GetSlot(room), SectorRect.From(area), destination)));
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to create portal");
            editor.SendMessage("Unable to create portal. \nException: " + exception.Message, PopupType.Error);
        }
    }

    // The selected room, and the selected sectors when there are some; nothing when a selection is not valid.
    private static (int Room, SectorRect? Area, IReadOnlyList<SectorRect>? Cells)? GetRoomAndOptionalArea(Editor editor, ISectorServices services)
    {
        if (editor.SelectedRoom is null || !editor.SelectedSectors.ValidOrNone)
            return null;

        SectorSelection selection = editor.SelectedSectors;

        if (!selection.Valid)
            return (services.GetSlot(editor.SelectedRoom), null, null);

        if (!SectorSelectionArguments.TryGetCells(editor, selection, out IReadOnlyList<SectorRect>? cells))
            return null;

        return (services.GetSlot(editor.SelectedRoom), SectorRect.From(selection.Bounds), cells);
    }

    // The halves argument of a raise of the selection: the selected halves of the raised surface that its split still has, or null for none. A smooth raise and a raise of an extra split
    // move corners that both halves share, so they take the whole sectors, as the selection of other surfaces does.
    private static bool TryGetHalves(Editor editor, SectorSelection selection, SectorVerticalPart part, bool smooth, out IReadOnlyList<SectorHalfArgument>? halves)
    {
        halves = null;

        if (!selection.Region.HasHalves || smooth || part is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return true;

        List<SectorHalfArgument> found = [];

        foreach (SectorCell cell in selection.Region.Resolve(editor.SelectedRoom).Cells)
        {
            if (cell.Part.IsHalf && cell.Part.Surface == part)
                found.Add(new SectorHalfArgument(cell.Position.X, cell.Position.Y, cell.Part.Corner));
        }

        if (found.Count > SectorRect.MaxCells)
        {
            editor.SendMessage($"The selection holds {found.Count} diagonal halves, and a raise takes at most {SectorRect.MaxCells}. Widen the halves to whole sectors, or raise them in parts.", PopupType.Info);
            return false;
        }

        halves = found.Count == 0 ? null : found;
        return true;
    }

    private static SectorVerticalPart GetHighlightedPart(Editor editor, SectorVerticalPart part)
    {
        if (part.IsOnFloor())
            return editor.HighlightedSplit == 1 ? SectorVerticalPart.QA : SectorVerticalPartExtensions.GetExtraFloorSplit(editor.HighlightedSplit - 2);

        if (part.IsOnCeiling())
            return editor.HighlightedSplit == 1 ? SectorVerticalPart.WS : SectorVerticalPartExtensions.GetExtraCeilingSplit(editor.HighlightedSplit - 2);

        return part;
    }

    private static void MoveSelectedObject(Editor editor, SectorVerticalPart part, int amount)
    {
        if (editor.SelectedObject is PositionBasedObjectInstance instance && part == SectorVerticalPart.QA)
        {
            EditorActions.MoveObjectRelative(instance, new Vector3(0, amount, 0), new Vector3(), true);
        }
        else if (editor.SelectedObject is GhostBlockInstance ghostBlock)
        {
            ghostBlock.Move(amount, part == SectorVerticalPart.QA);
            editor.RoomSectorPropertiesChange(editor.SelectedRoom);
        }
    }
}
