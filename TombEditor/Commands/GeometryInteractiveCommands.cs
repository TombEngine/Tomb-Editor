#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Features.Dialogs.ChooseRoom;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Geometry"/>, which the Geometry group claims (<see cref="GeometryCommandContributor"/>): their entries in the command table
/// (<see cref="AddTo"/>), and their bodies. Each body reads the selection of the editor, calls the core (<see cref="ISectorServices"/>), and shows a refusal of the core as the toast that the old
/// command showed (<see cref="CommandRefusedException.ReportOn"/>). Every caller of an interactive id (the menu, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// An interactive command is Interactive: the selection check shows a toast. Two things stay here because they are not part of a core: the highlighted split and the selected object of the raise and lower
/// commands (the object moves with the same keys, and it is the business of the Objects commands), and the choice of the destination of a portal, which asks the user when more than one room can be
/// connected.
/// </remarks>
internal static class GeometryInteractiveCommands
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Geometry"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("AddPortal", "Add portal", CommandType.Geometry, AddPortal);
        table.Add("RaiseQA1Click", "Raise selected floor or item (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, 1, false, false));
        table.Add("RaiseQA4Click", "Raise selected floor or item (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, 4, false, false));
        table.Add("LowerQA1Click", "Lower selected floor or item (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, -1, false, false));
        table.Add("LowerQA4Click", "Lower selected floor or item (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, -4, false, false));
        table.Add("RaiseWS1Click", "Raise selected ceiling (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, 1, false, false));
        table.Add("RaiseWS4Click", "Raise selected ceiling (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, 4, false, false));
        table.Add("LowerWS1Click", "Lower selected ceiling (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, -1, false, false));
        table.Add("LowerWS4Click", "Lower selected ceiling (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, -4, false, false));
        table.Add("RaiseED1Click", "Raise selected floor split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, 1, false, false));
        table.Add("RaiseED4Click", "Raise selected floor split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, 4, false, false));
        table.Add("LowerED1Click", "Lower selected floor split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, -1, false, false));
        table.Add("LowerED4Click", "Lower selected floor split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, -4, false, false));
        table.Add("RaiseRF1Click", "Raise selected ceiling split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, 1, false, false));
        table.Add("RaiseRF4Click", "Raise selected ceiling split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, 4, false, false));
        table.Add("LowerRF1Click", "Lower selected ceiling split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, -1, false, false));
        table.Add("LowerRF4Click", "Lower selected ceiling split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, -4, false, false));
        table.Add("RaiseQA1ClickSmooth", "Smoothly raise selected floor (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, 1, true, false));
        table.Add("RaiseQA4ClickSmooth", "Smoothly raise selected floor (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, 4, true, false));
        table.Add("LowerQA1ClickSmooth", "Smoothly lower selected floor (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, -1, true, false));
        table.Add("LowerQA4ClickSmooth", "Smoothly lower selected floor (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, -4, true, false));
        table.Add("RaiseWS1ClickSmooth", "Smoothly raise selected ceiling (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, 1, true, false));
        table.Add("RaiseWS4ClickSmooth", "Smoothly raise selected ceiling (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, 4, true, false));
        table.Add("LowerWS1ClickSmooth", "Smoothly lower selected ceiling (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, -1, true, false));
        table.Add("LowerWS4ClickSmooth", "Smoothly lower selected ceiling (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, -4, true, false));
        table.Add("RaiseED1ClickSmooth", "Smoothly raise selected floor split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, 1, true, false));
        table.Add("RaiseED4ClickSmooth", "Smoothly raise selected floor split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, 4, true, false));
        table.Add("LowerED1ClickSmooth", "Smoothly lower selected floor split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, -1, true, false));
        table.Add("LowerED4ClickSmooth", "Smoothly lower selected floor split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Floor2, -4, true, false));
        table.Add("RaiseRF1ClickSmooth", "Smoothly raise selected ceiling split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, 1, true, false));
        table.Add("RaiseRF4ClickSmooth", "Smoothly raise selected ceiling split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, 4, true, false));
        table.Add("LowerRF1ClickSmooth", "Smoothly lower selected ceiling split (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, -1, true, false));
        table.Add("LowerRF4ClickSmooth", "Smoothly lower selected ceiling split (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.Ceiling2, -4, true, false));
        table.Add("RaiseYH1Click", "Raise selected floor diagonal step (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, 1, false, true));
        table.Add("RaiseYH4Click", "Raise selected floor diagonal step (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, 4, false, true));
        table.Add("LowerYH1Click", "Lower selected floor diagonal step (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, -1, false, true));
        table.Add("LowerYH4Click", "Lower selected floor diagonal step (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.QA, -4, false, true));
        table.Add("RaiseUJ1Click", "Raise selected ceiling diagonal step (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, 1, false, true));
        table.Add("RaiseUJ4Click", "Raise selected ceiling diagonal step (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, 4, false, true));
        table.Add("LowerUJ1Click", "Lower selected ceiling diagonal step (1 click)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, -1, false, true));
        table.Add("LowerUJ4Click", "Lower selected ceiling diagonal step (4 clicks)", CommandType.Geometry, args => Raise(args, SectorVerticalPart.WS, -4, false, true));
        table.Add("SmoothRandomFloorUp", "Smooth random floor up", CommandType.Geometry, args => Randomize(args, SectorLayer.Floor, VerticalDirection.Up, false));
        table.Add("SmoothRandomFloorDown", "Smooth random floor down", CommandType.Geometry, args => Randomize(args, SectorLayer.Floor, VerticalDirection.Down, false));
        table.Add("SmoothRandomCeilingUp", "Smooth random ceiling up", CommandType.Geometry, args => Randomize(args, SectorLayer.Ceiling, VerticalDirection.Up, false));
        table.Add("SmoothRandomCeilingDown", "Smooth random ceiling down", CommandType.Geometry, args => Randomize(args, SectorLayer.Ceiling, VerticalDirection.Down, false));
        table.Add("SharpRandomFloorUp", "Sharp random floor up", CommandType.Geometry, args => Randomize(args, SectorLayer.Floor, VerticalDirection.Up, true));
        table.Add("SharpRandomFloorDown", "Sharp random floor down", CommandType.Geometry, args => Randomize(args, SectorLayer.Floor, VerticalDirection.Down, true));
        table.Add("SharpRandomCeilingUp", "Sharp random ceiling up", CommandType.Geometry, args => Randomize(args, SectorLayer.Ceiling, VerticalDirection.Up, true));
        table.Add("SharpRandomCeilingDown", "Sharp random ceiling down", CommandType.Geometry, args => Randomize(args, SectorLayer.Ceiling, VerticalDirection.Down, true));
        table.Add("RealignFloorToStepHeight", "Re-align floor to step height", CommandType.Geometry, args => Realign(args, SectorLayer.Floor));
        table.Add("RealignCeilingToStepHeight", "Re-align ceiling to step height", CommandType.Geometry, args => Realign(args, SectorLayer.Ceiling));
        table.Add("ConvertFloorToQuads", "Convert floor to quads", CommandType.Geometry, args => ConvertToQuads(args, SectorLayer.Floor));
        table.Add("ConvertCeilingToQuads", "Convert ceiling to quads", CommandType.Geometry, args => ConvertToQuads(args, SectorLayer.Ceiling));
        table.Add("SmoothFloor", "Smooth floor", CommandType.Geometry, args => Smooth(args, SectorLayer.Floor));
        table.Add("SmoothCeiling", "Smooth ceiling", CommandType.Geometry, args => Smooth(args, SectorLayer.Ceiling));
        table.Add("AverageFloor", "Average floor", CommandType.Geometry, args => Average(args, SectorLayer.Floor));
        table.Add("AverageCeiling", "Average ceiling", CommandType.Geometry, args => Average(args, SectorLayer.Ceiling));
        table.Add("FlipFloorSplit", "Flip floor split in selected area", CommandType.Geometry, args => FlipSplit(args, SectorLayer.Floor));
        table.Add("FlipCeilingSplit", "Flip ceiling split in selected area", CommandType.Geometry, args => FlipSplit(args, SectorLayer.Ceiling));
        table.Add("DetachFloorHalves", "Detach diagonal floor halves in selected area", CommandType.Geometry, args => DetachHalves(args, SectorLayer.Floor));
        table.Add("DetachCeilingHalves", "Detach diagonal ceiling halves in selected area", CommandType.Geometry, args => DetachHalves(args, SectorLayer.Ceiling));
        table.Add("JoinFloorHalves", "Join diagonal floor halves in selected area", CommandType.Geometry, args => JoinHalves(args, SectorLayer.Floor));
        table.Add("JoinCeilingHalves", "Join diagonal ceiling halves in selected area", CommandType.Geometry, args => JoinHalves(args, SectorLayer.Ceiling));
        table.Add("GridWallsIn3", "Grid walls in 3", CommandType.Geometry, args => GridWalls(args, false, false));
        table.Add("GridWallsIn5", "Grid walls in 5", CommandType.Geometry, args => GridWalls(args, true, false));
        table.Add("GridWallsIn3Squares", "Grid walls in 3 (squares)", CommandType.Geometry, args => GridWalls(args, false, true));
        table.Add("GridWallsIn5Squares", "Grid walls in 5 (squares)", CommandType.Geometry, args => GridWalls(args, true, true));
        table.Add("FlattenFloor", "Flatten floor", CommandType.Geometry, args => Flatten(args, SectorLayer.Floor));
        table.Add("FlattenCeiling", "Flatten ceiling", CommandType.Geometry, args => Flatten(args, SectorLayer.Ceiling));
        table.Add("ResetGeometry", "Reset all geometry", CommandType.Geometry, Reset);
    }

    /// <summary>Raises or lowers the selected sectors, or the selected object (or every selected ghost block) when a spatial object is the last selection.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="part">The surface; a highlighted split of the editor replaces the main surface.</param>
    /// <param name="clicks">The number of clicks of the step height; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonal">Whether to raise the opposite corner of a diagonal step.</param>
    public static void Raise(CommandArgs args, SectorVerticalPart part, int clicks, bool smooth, bool oppositeDiagonal)
    {
        Editor editor = args.Editor;
        int amount = editor.IncrementReference * clicks;

        // A step height of zero (a hand-edited option) is a change of nothing: the command does nothing, and records no step.
        if (amount == 0)
            return;

        if (editor.HighlightedSplit != 0)
            part = GetHighlightedPart(editor, part);

        if (editor.LastSelection == LastSelectionType.Sector && editor.Mode == EditorMode.Geometry && editor.SelectedSectors.Valid)
        {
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
        RunWithStepHeight(args, (services, selected, stepHeight)
            => services.Randomize(new RandomizeArguments(selected.Room, selected.Area, layer, direction, sharp, StepHeight: stepHeight, Cells: selected.Cells)));
    }

    /// <summary>Moves the corners of the selected sectors to the nearest step height.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Realign(CommandArgs args, SectorLayer layer)
        => RunWithStepHeight(args, layer, static (services, arguments) => services.Realign(arguments));

    /// <summary>Converts a surface of the selected sectors to quads.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void ConvertToQuads(CommandArgs args, SectorLayer layer)
        => RunWithStepHeight(args, layer, static (services, arguments) => services.ConvertToQuads(arguments));

    /// <summary>Smooths a surface of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Smooth(CommandArgs args, SectorLayer layer)
        => RunWithStepHeight(args, layer, static (services, arguments) => services.Smooth(arguments));

    /// <summary>Gives the selected sectors the average height of their corners.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void Average(CommandArgs args, SectorLayer layer)
        => RunWithStepHeight(args, layer, static (services, arguments) => services.Average(arguments));

    /// <summary>Flips the split direction of a surface of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void FlipSplit(CommandArgs args, SectorLayer layer)
        => SectorSelectionArguments.Run(args, (services, selected) => services.FlipSplit(new FlipSplitArguments(selected.Room, selected.Area, layer, selected.Cells)));

    /// <summary>
    /// Detaches the diagonal halves of a surface of the selected sectors. With a corner arrow selected, a surface with no split takes the triangle at that corner as its step half.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void DetachHalves(CommandArgs args, SectorLayer layer)
    {
        SectorEdge? stepCorner = args.Editor.SelectedSectors.Arrow switch
        {
            ArrowType.CornerNW => SectorEdge.XnZp,
            ArrowType.CornerNE => SectorEdge.XpZp,
            ArrowType.CornerSE => SectorEdge.XpZn,
            ArrowType.CornerSW => SectorEdge.XnZn,
            _ => null
        };

        SectorSelectionArguments.Run(args, (services, selected) => services.DetachHalves(new DetachHalvesArguments(selected.Room, selected.Area, layer, stepCorner, selected.Cells)));
    }

    /// <summary>Joins the detached diagonal halves of a surface of the selected sectors again.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="layer">The surface.</param>
    public static void JoinHalves(CommandArgs args, SectorLayer layer)
        => SectorSelectionArguments.Run(args, (services, selected) => services.JoinHalves(new JoinHalvesArguments(selected.Room, selected.Area, layer, selected.Cells)));

    /// <summary>Grids the walls of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="squares">Whether to grid in squares.</param>
    public static void GridWalls(CommandArgs args, bool fiveDivisions, bool squares)
        => SectorSelectionArguments.Run(args, (services, selected) => services.GridWalls(new GridWallsArguments(selected.Room, selected.Area, fiveDivisions, squares, selected.Cells)));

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
    /// Adds a portal over the selected sectors, and asks the user which room it leads to when more than one room can be connected.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public static void AddPortal(CommandArgs args)
        => AddPortal(args, SectorServices.For(args.Editor), (candidates, window) => ChoosePortalDestination(args.Editor, candidates, window));

    // Asks which of several rooms a portal leads to. The room that is picked in the window is also selected, so that the user sees it, and stays selected.
    private static Room? ChoosePortalDestination(Editor editor, IEnumerable<Room> candidates, IWindowOwner? owner)
    {
        var chooser = new ChooseRoomWindowViewModel(
            "More than one possible room found that can be connected. Please choose one:",
            candidates,
            room => editor.SelectedRoom = room);

        DialogHost.Show(chooser, owner);

        return chooser.DialogResult == true ? chooser.SelectedRoom : null;
    }

    /// <summary>
    /// Adds a portal over the selected sectors. The only step that the core cannot take is the choice of the destination when more than one room can be connected: this command asks then,
    /// and runs the core with the chosen room as the destination, so the refusals and the toasts are the ones of the core.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="services">The cores.</param>
    /// <param name="choosePortalDestination">Asks which of several rooms the portal leads to and returns the room, or <see langword="null"/> when the user cancels; a test gives an answer.</param>
    internal static void AddPortal(CommandArgs args, ISectorServices services, Func<IEnumerable<Room>, IWindowOwner?, Room?> choosePortalDestination)
    {
        if (!InteractiveChecks.AreSectorsSelected(args.Editor))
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

    // The commands that pass the step height of the editor to a core that takes a surface and a step height.
    private static void RunWithStepHeight(CommandArgs args, SectorLayer layer, Func<SectorServices, SurfaceStepArguments, SectorEditResult> core)
        => RunWithStepHeight(args, (services, selected, stepHeight) => core(services, new SurfaceStepArguments(selected.Room, selected.Area, layer, stepHeight, selected.Cells)));

    // Runs a core on the selection with the step height of the editor.
    private static void RunWithStepHeight(CommandArgs args, Func<SectorServices, SelectedSectors, int, SectorEditResult> core)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (SectorSelectionArguments.Read(args, services) is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        int stepHeight = args.Editor.IncrementReference;

        if (stepHeight <= 0)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => core(services, selected, stepHeight));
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
        else if (editor.SelectedObject is GhostBlockInstance)
        {
            // No group holds ghost blocks, so several of them are selected beside each other.
            GhostBlockInstance[] ghostBlocks = [.. editor.UndoManager.Selection.Objects.OfType<GhostBlockInstance>().Where(static ghostBlock => ghostBlock.Editable)];

            if (ghostBlocks.Length == 0)
                return;

            editor.UndoManager.Push([.. ghostBlocks.Select(ghostBlock => new TransformGhostBlockUndoInstance(editor.UndoManager, ghostBlock))]);

            foreach (GhostBlockInstance ghostBlock in ghostBlocks)
                ghostBlock.Move(amount, part == SectorVerticalPart.QA);

            foreach (Room room in ghostBlocks.Select(static ghostBlock => ghostBlock.Room).Distinct())
                editor.RoomSectorPropertiesChange(room);
        }
    }
}
