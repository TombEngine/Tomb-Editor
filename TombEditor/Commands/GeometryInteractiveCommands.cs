#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Objects;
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
/// The interactive commands of the type <see cref="CommandType.Geometry"/>, which the Geometry group claims (<see cref="GeometryCommandContributor"/>): their entries in the command table
/// (<see cref="AddTo"/>), and their bodies. Each body reads the selection of the editor, calls the core (<see cref="ISectorServices"/>), and shows a refusal of the core as the toast that the old
/// command showed (<see cref="CommandRefusedException.ReportOn(INotificationService, Action)"/>). Every caller of an interactive id (the menu, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// An interactive command is Interactive: the selection check shows a toast. Two things stay here because they are not part of a core: the highlighted split and the selected object of the raise and lower
/// commands (the object moves with the same keys, and it is the business of the Objects commands), and the choice of the destination of a portal, which asks the user when more than one room can be
/// connected.
/// </remarks>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="sectors">The cores of the sectors.</param>
/// <param name="arguments">Runs a core on the selected sectors.</param>
/// <param name="transforms">Moves objects.</param>
internal sealed class GeometryInteractiveCommands(
    ISelectionService selection,
    IModeService modes,
    ILevelDocument document,
    EditorUndoManager history,
    INotificationService notifications,
    UserSectorServices sectors,
    SectorSelectionArguments arguments,
    ObjectTransforms transforms)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Geometry"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    /// <param name="choosePortalDestination">Asks which of several rooms a portal leads to, with the window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable commands, Func<Editor, IEnumerable<Room>, IWindowOwner?, Room?> choosePortalDestination)
    {
        InteractiveCommandTable<GeometryInteractiveCommands> table = commands.For<GeometryInteractiveCommands>();

        table.Add("AddPortal", "Add portal", CommandType.Geometry, (geometry, args) => geometry.AddPortal(args, choosePortalDestination));
        table.Add("RaiseQA1Click", "Raise selected floor or item (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 1, false, false));
        table.Add("RaiseQA4Click", "Raise selected floor or item (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 4, false, false));
        table.Add("LowerQA1Click", "Lower selected floor or item (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -1, false, false));
        table.Add("LowerQA4Click", "Lower selected floor or item (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -4, false, false));
        table.Add("RaiseWS1Click", "Raise selected ceiling (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 1, false, false));
        table.Add("RaiseWS4Click", "Raise selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 4, false, false));
        table.Add("LowerWS1Click", "Lower selected ceiling (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -1, false, false));
        table.Add("LowerWS4Click", "Lower selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -4, false, false));
        table.Add("RaiseED1Click", "Raise selected floor split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, 1, false, false));
        table.Add("RaiseED4Click", "Raise selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, 4, false, false));
        table.Add("LowerED1Click", "Lower selected floor split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, -1, false, false));
        table.Add("LowerED4Click", "Lower selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, -4, false, false));
        table.Add("RaiseRF1Click", "Raise selected ceiling split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, 1, false, false));
        table.Add("RaiseRF4Click", "Raise selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, 4, false, false));
        table.Add("LowerRF1Click", "Lower selected ceiling split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, -1, false, false));
        table.Add("LowerRF4Click", "Lower selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, -4, false, false));
        table.Add("RaiseQA1ClickSmooth", "Smoothly raise selected floor (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 1, true, false));
        table.Add("RaiseQA4ClickSmooth", "Smoothly raise selected floor (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 4, true, false));
        table.Add("LowerQA1ClickSmooth", "Smoothly lower selected floor (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -1, true, false));
        table.Add("LowerQA4ClickSmooth", "Smoothly lower selected floor (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -4, true, false));
        table.Add("RaiseWS1ClickSmooth", "Smoothly raise selected ceiling (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 1, true, false));
        table.Add("RaiseWS4ClickSmooth", "Smoothly raise selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 4, true, false));
        table.Add("LowerWS1ClickSmooth", "Smoothly lower selected ceiling (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -1, true, false));
        table.Add("LowerWS4ClickSmooth", "Smoothly lower selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -4, true, false));
        table.Add("RaiseED1ClickSmooth", "Smoothly raise selected floor split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, 1, true, false));
        table.Add("RaiseED4ClickSmooth", "Smoothly raise selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, 4, true, false));
        table.Add("LowerED1ClickSmooth", "Smoothly lower selected floor split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, -1, true, false));
        table.Add("LowerED4ClickSmooth", "Smoothly lower selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, -4, true, false));
        table.Add("RaiseRF1ClickSmooth", "Smoothly raise selected ceiling split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, 1, true, false));
        table.Add("RaiseRF4ClickSmooth", "Smoothly raise selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, 4, true, false));
        table.Add("LowerRF1ClickSmooth", "Smoothly lower selected ceiling split (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, -1, true, false));
        table.Add("LowerRF4ClickSmooth", "Smoothly lower selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, -4, true, false));
        table.Add("RaiseYH1Click", "Raise selected floor diagonal step (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 1, false, true));
        table.Add("RaiseYH4Click", "Raise selected floor diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 4, false, true));
        table.Add("LowerYH1Click", "Lower selected floor diagonal step (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -1, false, true));
        table.Add("LowerYH4Click", "Lower selected floor diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -4, false, true));
        table.Add("RaiseUJ1Click", "Raise selected ceiling diagonal step (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 1, false, true));
        table.Add("RaiseUJ4Click", "Raise selected ceiling diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 4, false, true));
        table.Add("LowerUJ1Click", "Lower selected ceiling diagonal step (1 click)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -1, false, true));
        table.Add("LowerUJ4Click", "Lower selected ceiling diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -4, false, true));
        table.Add("SmoothRandomFloorUp", "Smooth random floor up", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Up, false));
        table.Add("SmoothRandomFloorDown", "Smooth random floor down", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Down, false));
        table.Add("SmoothRandomCeilingUp", "Smooth random ceiling up", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Up, false));
        table.Add("SmoothRandomCeilingDown", "Smooth random ceiling down", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Down, false));
        table.Add("SharpRandomFloorUp", "Sharp random floor up", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Up, true));
        table.Add("SharpRandomFloorDown", "Sharp random floor down", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Down, true));
        table.Add("SharpRandomCeilingUp", "Sharp random ceiling up", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Up, true));
        table.Add("SharpRandomCeilingDown", "Sharp random ceiling down", CommandType.Geometry, static (geometry, _) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Down, true));
        table.Add("RealignFloorToStepHeight", "Re-align floor to step height", CommandType.Geometry, static (geometry, _) => geometry.Realign(SectorLayer.Floor));
        table.Add("RealignCeilingToStepHeight", "Re-align ceiling to step height", CommandType.Geometry, static (geometry, _) => geometry.Realign(SectorLayer.Ceiling));
        table.Add("ConvertFloorToQuads", "Convert floor to quads", CommandType.Geometry, static (geometry, _) => geometry.ConvertToQuads(SectorLayer.Floor));
        table.Add("ConvertCeilingToQuads", "Convert ceiling to quads", CommandType.Geometry, static (geometry, _) => geometry.ConvertToQuads(SectorLayer.Ceiling));
        table.Add("SmoothFloor", "Smooth floor", CommandType.Geometry, static (geometry, _) => geometry.Smooth(SectorLayer.Floor));
        table.Add("SmoothCeiling", "Smooth ceiling", CommandType.Geometry, static (geometry, _) => geometry.Smooth(SectorLayer.Ceiling));
        table.Add("AverageFloor", "Average floor", CommandType.Geometry, static (geometry, _) => geometry.Average(SectorLayer.Floor));
        table.Add("AverageCeiling", "Average ceiling", CommandType.Geometry, static (geometry, _) => geometry.Average(SectorLayer.Ceiling));
        table.Add("FlipFloorSplit", "Flip floor split in selected area", CommandType.Geometry, static (geometry, _) => geometry.FlipSplit(SectorLayer.Floor));
        table.Add("FlipCeilingSplit", "Flip ceiling split in selected area", CommandType.Geometry, static (geometry, _) => geometry.FlipSplit(SectorLayer.Ceiling));
        table.Add("DetachFloorHalves", "Detach diagonal floor halves in selected area", CommandType.Geometry, static (geometry, _) => geometry.DetachHalves(SectorLayer.Floor));
        table.Add("DetachCeilingHalves", "Detach diagonal ceiling halves in selected area", CommandType.Geometry, static (geometry, _) => geometry.DetachHalves(SectorLayer.Ceiling));
        table.Add("JoinFloorHalves", "Join diagonal floor halves in selected area", CommandType.Geometry, static (geometry, _) => geometry.JoinHalves(SectorLayer.Floor));
        table.Add("JoinCeilingHalves", "Join diagonal ceiling halves in selected area", CommandType.Geometry, static (geometry, _) => geometry.JoinHalves(SectorLayer.Ceiling));
        table.Add("GridWallsIn3", "Grid walls in 3", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(false, false));
        table.Add("GridWallsIn5", "Grid walls in 5", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(true, false));
        table.Add("GridWallsIn3Squares", "Grid walls in 3 (squares)", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(false, true));
        table.Add("GridWallsIn5Squares", "Grid walls in 5 (squares)", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(true, true));
        table.Add("FlattenFloor", "Flatten floor", CommandType.Geometry, static (geometry, _) => geometry.Flatten(SectorLayer.Floor));
        table.Add("FlattenCeiling", "Flatten ceiling", CommandType.Geometry, static (geometry, _) => geometry.Flatten(SectorLayer.Ceiling));
        table.Add("ResetGeometry", "Reset all geometry", CommandType.Geometry, static (geometry, _) => geometry.Reset());
    }

    /// <summary>Raises or lowers the selected sectors, or the selected object (or every selected ghost block) when a spatial object is the last selection.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="part">The surface; a highlighted split of the editor replaces the main surface.</param>
    /// <param name="clicks">The number of clicks of the step height; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonal">Whether to raise the opposite corner of a diagonal step. Of the objects only a ghost block with a diagonal of its own has one.</param>
    public static void Raise(CommandArgs args, SectorVerticalPart part, int clicks, bool smooth, bool oppositeDiagonal)
        => For(args.Editor).Raise(part, clicks, smooth, oppositeDiagonal);

    /// <summary>Raises or lowers the selected sectors, or the selected object (or every selected ghost block) when a spatial object is the last selection.</summary>
    /// <param name="part">The surface; a highlighted split of the editor replaces the main surface.</param>
    /// <param name="clicks">The number of clicks of the step height; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonal">Whether to raise the opposite corner of a diagonal step. Of the objects only a ghost block with a diagonal of its own has one.</param>
    public void Raise(SectorVerticalPart part, int clicks, bool smooth, bool oppositeDiagonal)
    {
        int amount = document.IncrementReference * clicks;

        // A step height of zero (a hand-edited option) is a change of nothing: the command does nothing, and records no step.
        if (amount == 0)
            return;

        if (modes.HighlightedSplit != 0)
            part = GetHighlightedPart(part);

        if (selection.LastKind == LastSelectionType.Sector && modes.Mode == EditorMode.Geometry && selection.Sectors.Valid && selection.Room is { } room)
        {
            SectorSelection selected = selection.Sectors;

            if (!arguments.TryGetCells(selected, out IReadOnlyList<SectorRect>? cells) || !TryGetHalves(room, selected, part, smooth, out IReadOnlyList<SectorHalfArgument>? halves))
                return;

            var raise = new RaiseArguments(sectors.GetSlot(room), SectorRect.From(selected.Bounds), amount, part, smooth, oppositeDiagonal, selected.Arrow, cells, halves);

            CommandRefusedException.ReportOn(notifications, () => sectors.Raise(raise));
        }
        else if (selection.LastKind == LastSelectionType.SpatialObject
            && (part == SectorVerticalPart.QA || part == SectorVerticalPart.WS)
            && !smooth)
        {
            MoveSelectedObject(part, amount, oppositeDiagonal);
        }
    }

    /// <summary>Moves the corners of the selected sectors up or down by random steps.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="direction">Up or down.</param>
    /// <param name="sharp">Whether every corner moves on its own.</param>
    public void Randomize(SectorLayer layer, VerticalDirection direction, bool sharp)
    {
        RunWithStepHeight((services, selected, stepHeight)
            => services.Randomize(new RandomizeArguments(selected.Room, selected.Area, layer, direction, sharp, StepHeight: stepHeight, Cells: selected.Cells)));
    }

    /// <summary>Moves the corners of the selected sectors to the nearest step height.</summary>
    /// <param name="layer">The surface.</param>
    public void Realign(SectorLayer layer)
        => RunWithStepHeight(layer, static (services, arguments) => services.Realign(arguments));

    /// <summary>Converts a surface of the selected sectors to quads.</summary>
    /// <param name="layer">The surface.</param>
    public void ConvertToQuads(SectorLayer layer)
        => RunWithStepHeight(layer, static (services, arguments) => services.ConvertToQuads(arguments));

    /// <summary>Smooths a surface of the selected sectors.</summary>
    /// <param name="layer">The surface.</param>
    public void Smooth(SectorLayer layer)
        => RunWithStepHeight(layer, static (services, arguments) => services.Smooth(arguments));

    /// <summary>Gives the selected sectors the average height of their corners.</summary>
    /// <param name="layer">The surface.</param>
    public void Average(SectorLayer layer)
        => RunWithStepHeight(layer, static (services, arguments) => services.Average(arguments));

    /// <summary>Flips the split direction of a surface of the selected sectors.</summary>
    /// <param name="layer">The surface.</param>
    public void FlipSplit(SectorLayer layer)
        => arguments.Run((services, selected) => services.FlipSplit(new FlipSplitArguments(selected.Room, selected.Area, layer, selected.Cells)));

    /// <summary>
    /// Detaches the diagonal halves of a surface of the selected sectors. With a corner arrow selected, a surface with no split takes the triangle at that corner as its step half.
    /// </summary>
    /// <param name="layer">The surface.</param>
    public void DetachHalves(SectorLayer layer)
    {
        SectorEdge? stepCorner = selection.Sectors.Arrow switch
        {
            ArrowType.CornerNW => SectorEdge.XnZp,
            ArrowType.CornerNE => SectorEdge.XpZp,
            ArrowType.CornerSE => SectorEdge.XpZn,
            ArrowType.CornerSW => SectorEdge.XnZn,
            _ => null
        };

        arguments.Run((services, selected) => services.DetachHalves(new DetachHalvesArguments(selected.Room, selected.Area, layer, stepCorner, selected.Cells)));
    }

    /// <summary>Joins the detached diagonal halves of a surface of the selected sectors again.</summary>
    /// <param name="layer">The surface.</param>
    public void JoinHalves(SectorLayer layer)
        => arguments.Run((services, selected) => services.JoinHalves(new JoinHalvesArguments(selected.Room, selected.Area, layer, selected.Cells)));

    /// <summary>Grids the walls of the selected sectors.</summary>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="squares">Whether to grid in squares.</param>
    public void GridWalls(bool fiveDivisions, bool squares)
        => arguments.Run((services, selected) => services.GridWalls(new GridWallsArguments(selected.Room, selected.Area, fiveDivisions, squares, selected.Cells)));

    /// <summary>Flattens a surface of the selected sectors, or of the room without its border when no sectors are selected.</summary>
    /// <param name="layer">The surface.</param>
    public void Flatten(SectorLayer layer)
    {
        if (GetRoomAndOptionalArea() is not { } selected)
            return;

        CommandRefusedException.ReportOn(notifications, () => sectors.Flatten(new FlattenArguments(selected.Room, layer, selected.Area, selected.Cells)));
    }

    /// <summary>Resets the geometry of the selected sectors, or of the room without its border when no sectors are selected.</summary>
    public void Reset()
    {
        if (GetRoomAndOptionalArea() is not { } selected)
            return;

        CommandRefusedException.ReportOn(notifications, () => sectors.Reset(new ResetGeometryArguments(selected.Room, selected.Area, selected.Cells)));
    }

    /// <summary>
    /// Adds a portal over the selected sectors. The only step that the core cannot take is the choice of the destination when more than one room can be connected: this command asks then,
    /// and runs the core with the chosen room as the destination, so the refusals and the toasts are the ones of the core.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="services">The cores.</param>
    /// <param name="choosePortalDestination">Asks which of several rooms the portal leads to and returns the room, or <see langword="null"/> when the user cancels; a test gives an answer.</param>
    internal static void AddPortal(CommandArgs args, ISectorServices services, Func<IEnumerable<Room>, IWindowOwner?, Room?> choosePortalDestination)
        => For(args.Editor).AddPortal(services, choosePortalDestination, args.Window);

    private void AddPortal(CommandArgs args, Func<Editor, IEnumerable<Room>, IWindowOwner?, Room?> choosePortalDestination)
        => AddPortal(sectors, (candidates, window) => choosePortalDestination(args.Editor, candidates, window), args.Window);

    private void AddPortal(ISectorServices services, Func<IEnumerable<Room>, IWindowOwner?, Room?> choosePortalDestination, IWindowOwner? owner)
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return;

        if (!RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Adding a portal", out RectangleInt2 area))
            return;

        try
        {
            int? destination = null;

            // A portal over a corner is refused by the core, which has the toast; the candidates of such an area are not searched for.
            if (!room.CornerSelected(area))
            {
                List<Tuple<PortalDirection, Room>> candidates = PortalCandidates.Find(room.Level, room, area);

                if (candidates.Count > 1)
                {
                    if (choosePortalDestination(candidates.Select(candidate => candidate.Item2), owner) is not { } chosen)
                        return;

                    destination = services.GetSlot(chosen);
                }
            }

            CommandRefusedException.ReportOn(notifications, () => services.AddPortal(new AddPortalArguments(services.GetSlot(room), SectorRect.From(area), destination)));
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to create portal");
            notifications.NotifyOrClear("Unable to create portal. \nException: " + exception.Message, PopupType.Error);
        }
    }

    // The commands that pass the step height of the editor to a core that takes a surface and a step height.
    private void RunWithStepHeight(SectorLayer layer, Func<SectorServices, SurfaceStepArguments, SectorEditResult> core)
        => RunWithStepHeight((services, selected, stepHeight) => core(services, new SurfaceStepArguments(selected.Room, selected.Area, layer, stepHeight, selected.Cells)));

    // Runs a core on the selection with the step height of the editor.
    private void RunWithStepHeight(Func<SectorServices, SelectedSectors, int, SectorEditResult> core)
    {
        if (arguments.Read() is not { } selected)
            return;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        int stepHeight = document.IncrementReference;

        if (stepHeight <= 0)
            return;

        CommandRefusedException.ReportOn(notifications, () => core(sectors, selected, stepHeight));
    }

    // The selected room, and the selected sectors when there are some; nothing when a selection is not valid.
    private (int Room, SectorRect? Area, IReadOnlyList<SectorRect>? Cells)? GetRoomAndOptionalArea()
    {
        if (selection.Room is not { } room || !selection.Sectors.ValidOrNone)
            return null;

        SectorSelection selected = selection.Sectors;

        if (!selected.Valid)
            return (sectors.GetSlot(room), null, null);

        if (!arguments.TryGetCells(selected, out IReadOnlyList<SectorRect>? cells))
            return null;

        return (sectors.GetSlot(room), SectorRect.From(selected.Bounds), cells);
    }

    // The halves argument of a raise of the selection: the selected halves of the raised surface that its split still has, or null for none. A smooth raise and a raise of an extra split
    // move corners that both halves share, so they take the whole sectors, as the selection of other surfaces does.
    private bool TryGetHalves(Room room, SectorSelection selected, SectorVerticalPart part, bool smooth, out IReadOnlyList<SectorHalfArgument>? halves)
    {
        halves = null;

        if (!selected.Region.HasHalves || smooth || part is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return true;

        List<SectorHalfArgument> found = [];

        foreach (SectorCell cell in selected.Region.Resolve(room).Cells)
        {
            if (cell.Part.IsHalf && cell.Part.Surface == part)
                found.Add(new SectorHalfArgument(cell.Position.X, cell.Position.Y, cell.Part.Corner));
        }

        if (found.Count > SectorRect.MaxCells)
        {
            notifications.NotifyOrClear($"The selection holds {found.Count} diagonal halves, and a raise takes at most {SectorRect.MaxCells}. Widen the halves to whole sectors, or raise them in parts.", PopupType.Info);
            return false;
        }

        halves = found.Count == 0 ? null : found;
        return true;
    }

    private SectorVerticalPart GetHighlightedPart(SectorVerticalPart part)
    {
        if (part.IsOnFloor())
            return modes.HighlightedSplit == 1 ? SectorVerticalPart.QA : SectorVerticalPartExtensions.GetExtraFloorSplit(modes.HighlightedSplit - 2);

        if (part.IsOnCeiling())
            return modes.HighlightedSplit == 1 ? SectorVerticalPart.WS : SectorVerticalPartExtensions.GetExtraCeilingSplit(modes.HighlightedSplit - 2);

        return part;
    }

    private void MoveSelectedObject(SectorVerticalPart part, int amount, bool oppositeDiagonal)
    {
        if (selection.Object is PositionBasedObjectInstance instance && part == SectorVerticalPart.QA && !oppositeDiagonal)
        {
            transforms.MoveBy(instance, new Vector3(0, amount, 0));
        }
        else if (selection.Object is GhostBlockInstance)
        {
            // No group holds ghost blocks, so several of them are selected beside each other.
            bool floor = part == SectorVerticalPart.QA;
            GhostBlockInstance[] ghostBlocks = [.. selection.Objects.OfType<GhostBlockInstance>()
                .Where(ghostBlock => ghostBlock.Editable && (!oppositeDiagonal || ghostBlock.HasActingDiagonal(floor)))];

            if (ghostBlocks.Length == 0)
                return;

            history.Push([.. ghostBlocks.Select(ghostBlock => new TransformGhostBlockUndoInstance(history, ghostBlock))]);

            foreach (GhostBlockInstance ghostBlock in ghostBlocks)
                ghostBlock.MoveHalf(amount, floor, oppositeDiagonal ? SurfaceHalf.Step : SurfaceHalf.Main);

            foreach (Room changed in ghostBlocks.Select(static ghostBlock => ghostBlock.Room).Distinct())
                document.AnnounceRoomSectorPropertiesChange(changed);
        }
    }

    // For the callers that still have the editor and not the services of the session.
    private static GeometryInteractiveCommands For(Editor editor)
        => editor.Service<GeometryInteractiveCommands>();
}
