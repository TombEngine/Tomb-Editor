#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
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
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Geometry"/>, which the Geometry group claims (<see cref="GeometryCommandContributor"/>): their entries in the command table
/// (<see cref="AddTo"/>), and their bodies. Each body reads the selection of the editor, calls the core (<see cref="SectorServices"/>), and shows a refusal of the core as a toast
/// (<see cref="CommandRefusedException.ReportOn(INotificationService, Action)"/>). Every caller of an interactive id (the menu, the keys, the host) runs the body of its entry, so every path runs the same code.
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
    SectorServices sectors,
    SectorSelectionArguments arguments,
    ObjectTransforms transforms)
{
    // Reasons for an extension that runs a command. The user is told nothing, as it always was.
    private const string NoStepHeight = "The step height of the editor is zero.";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static CommandEnd NothingToRaise => CommandEnd.NotPossible("Nothing is selected that the command raises or lowers.");

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Geometry"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    /// <param name="choosePortalDestination">Asks which of several rooms a portal leads to, with the window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable commands, Func<CommandArgs, IEnumerable<Room>, Room?> choosePortalDestination)
    {
        InteractiveCommandTable<GeometryInteractiveCommands> table = commands.For<GeometryInteractiveCommands>();

        table.Add("AddPortal", "Add portal", CommandType.Geometry, (geometry, args) => geometry.AddPortal(candidates => choosePortalDestination(args, candidates)));
        table.Add("RaiseQA1Click", "Raise selected floor or item (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.QA, 1, false, false, args.Values));
        table.Add("RaiseQA4Click", "Raise selected floor or item (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 4, false, false));
        table.Add("LowerQA1Click", "Lower selected floor or item (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.QA, -1, false, false, args.Values));
        table.Add("LowerQA4Click", "Lower selected floor or item (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -4, false, false));
        table.Add("RaiseWS1Click", "Raise selected ceiling (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.WS, 1, false, false, args.Values));
        table.Add("RaiseWS4Click", "Raise selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 4, false, false));
        table.Add("LowerWS1Click", "Lower selected ceiling (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.WS, -1, false, false, args.Values));
        table.Add("LowerWS4Click", "Lower selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -4, false, false));
        table.Add("RaiseED1Click", "Raise selected floor split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Floor2, 1, false, false, args.Values));
        table.Add("RaiseED4Click", "Raise selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, 4, false, false));
        table.Add("LowerED1Click", "Lower selected floor split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Floor2, -1, false, false, args.Values));
        table.Add("LowerED4Click", "Lower selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, -4, false, false));
        table.Add("RaiseRF1Click", "Raise selected ceiling split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Ceiling2, 1, false, false, args.Values));
        table.Add("RaiseRF4Click", "Raise selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, 4, false, false));
        table.Add("LowerRF1Click", "Lower selected ceiling split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Ceiling2, -1, false, false, args.Values));
        table.Add("LowerRF4Click", "Lower selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, -4, false, false));
        table.Add("RaiseQA1ClickSmooth", "Smoothly raise selected floor (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.QA, 1, true, false, args.Values));
        table.Add("RaiseQA4ClickSmooth", "Smoothly raise selected floor (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 4, true, false));
        table.Add("LowerQA1ClickSmooth", "Smoothly lower selected floor (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.QA, -1, true, false, args.Values));
        table.Add("LowerQA4ClickSmooth", "Smoothly lower selected floor (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -4, true, false));
        table.Add("RaiseWS1ClickSmooth", "Smoothly raise selected ceiling (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.WS, 1, true, false, args.Values));
        table.Add("RaiseWS4ClickSmooth", "Smoothly raise selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 4, true, false));
        table.Add("LowerWS1ClickSmooth", "Smoothly lower selected ceiling (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.WS, -1, true, false, args.Values));
        table.Add("LowerWS4ClickSmooth", "Smoothly lower selected ceiling (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -4, true, false));
        table.Add("RaiseED1ClickSmooth", "Smoothly raise selected floor split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Floor2, 1, true, false, args.Values));
        table.Add("RaiseED4ClickSmooth", "Smoothly raise selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, 4, true, false));
        table.Add("LowerED1ClickSmooth", "Smoothly lower selected floor split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Floor2, -1, true, false, args.Values));
        table.Add("LowerED4ClickSmooth", "Smoothly lower selected floor split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Floor2, -4, true, false));
        table.Add("RaiseRF1ClickSmooth", "Smoothly raise selected ceiling split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Ceiling2, 1, true, false, args.Values));
        table.Add("RaiseRF4ClickSmooth", "Smoothly raise selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, 4, true, false));
        table.Add("LowerRF1ClickSmooth", "Smoothly lower selected ceiling split (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.Ceiling2, -1, true, false, args.Values));
        table.Add("LowerRF4ClickSmooth", "Smoothly lower selected ceiling split (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.Ceiling2, -4, true, false));
        table.Add("RaiseYH1Click", "Raise selected floor diagonal step (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.QA, 1, false, true, args.Values));
        table.Add("RaiseYH4Click", "Raise selected floor diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, 4, false, true));
        table.Add("LowerYH1Click", "Lower selected floor diagonal step (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.QA, -1, false, true, args.Values));
        table.Add("LowerYH4Click", "Lower selected floor diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.QA, -4, false, true));
        table.Add("RaiseUJ1Click", "Raise selected ceiling diagonal step (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.WS, 1, false, true, args.Values));
        table.Add("RaiseUJ4Click", "Raise selected ceiling diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, 4, false, true));
        table.Add("LowerUJ1Click", "Lower selected ceiling diagonal step (1 click)", CommandType.Geometry, static (geometry, args) => geometry.Raise(SectorVerticalPart.WS, -1, false, true, args.Values));
        table.Add("LowerUJ4Click", "Lower selected ceiling diagonal step (4 clicks)", CommandType.Geometry, static (geometry, _) => geometry.Raise(SectorVerticalPart.WS, -4, false, true));
        table.Add("SmoothRandomFloorUp", "Smooth random floor up", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Up, false, args.Values.Step));
        table.Add("SmoothRandomFloorDown", "Smooth random floor down", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Down, false, args.Values.Step));
        table.Add("SmoothRandomCeilingUp", "Smooth random ceiling up", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Up, false, args.Values.Step));
        table.Add("SmoothRandomCeilingDown", "Smooth random ceiling down", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Down, false, args.Values.Step));
        table.Add("SharpRandomFloorUp", "Sharp random floor up", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Up, true, args.Values.Step));
        table.Add("SharpRandomFloorDown", "Sharp random floor down", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Floor, VerticalDirection.Down, true, args.Values.Step));
        table.Add("SharpRandomCeilingUp", "Sharp random ceiling up", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Up, true, args.Values.Step));
        table.Add("SharpRandomCeilingDown", "Sharp random ceiling down", CommandType.Geometry, static (geometry, args) => geometry.Randomize(SectorLayer.Ceiling, VerticalDirection.Down, true, args.Values.Step));
        table.Add("RealignFloorToStepHeight", "Re-align floor to step height", CommandType.Geometry, static (geometry, args) => geometry.Realign(SectorLayer.Floor, args.Values.Step));
        table.Add("RealignCeilingToStepHeight", "Re-align ceiling to step height", CommandType.Geometry, static (geometry, args) => geometry.Realign(SectorLayer.Ceiling, args.Values.Step));
        table.Add("ConvertFloorToQuads", "Convert floor to quads", CommandType.Geometry, static (geometry, args) => geometry.ConvertToQuads(SectorLayer.Floor, args.Values.Step));
        table.Add("ConvertCeilingToQuads", "Convert ceiling to quads", CommandType.Geometry, static (geometry, args) => geometry.ConvertToQuads(SectorLayer.Ceiling, args.Values.Step));
        table.Add("SmoothFloor", "Smooth floor", CommandType.Geometry, static (geometry, args) => geometry.Smooth(SectorLayer.Floor, args.Values.Step));
        table.Add("SmoothCeiling", "Smooth ceiling", CommandType.Geometry, static (geometry, args) => geometry.Smooth(SectorLayer.Ceiling, args.Values.Step));
        table.Add("AverageFloor", "Average floor", CommandType.Geometry, static (geometry, args) => geometry.Average(SectorLayer.Floor, args.Values.Step));
        table.Add("AverageCeiling", "Average ceiling", CommandType.Geometry, static (geometry, args) => geometry.Average(SectorLayer.Ceiling, args.Values.Step));
        table.Add("FlipFloorSplit", "Flip floor split in selected area", CommandType.Geometry, static (geometry, _) => geometry.FlipSplit(SectorLayer.Floor));
        table.Add("FlipCeilingSplit", "Flip ceiling split in selected area", CommandType.Geometry, static (geometry, _) => geometry.FlipSplit(SectorLayer.Ceiling));
        table.Add("DetachFloorHalves", "Detach diagonal floor halves in selected area", CommandType.Geometry, static (geometry, args) => geometry.DetachHalves(SectorLayer.Floor, args.Values.Corner));
        table.Add("DetachCeilingHalves", "Detach diagonal ceiling halves in selected area", CommandType.Geometry, static (geometry, args) => geometry.DetachHalves(SectorLayer.Ceiling, args.Values.Corner));
        table.Add("JoinFloorHalves", "Join diagonal floor halves in selected area", CommandType.Geometry, static (geometry, _) => geometry.JoinHalves(SectorLayer.Floor));
        table.Add("JoinCeilingHalves", "Join diagonal ceiling halves in selected area", CommandType.Geometry, static (geometry, _) => geometry.JoinHalves(SectorLayer.Ceiling));
        table.Add("GridWallsIn3", "Grid walls in 3", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(false, false));
        table.Add("GridWallsIn5", "Grid walls in 5", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(true, false));
        table.Add("GridWallsIn3Squares", "Grid walls in 3 (squares)", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(false, true));
        table.Add("GridWallsIn5Squares", "Grid walls in 5 (squares)", CommandType.Geometry, static (geometry, _) => geometry.GridWalls(true, true));
        table.Add("FlattenFloor", "Flatten floor", CommandType.Geometry, static (geometry, args) => geometry.Flatten(SectorLayer.Floor, args.Values.Height));
        table.Add("FlattenCeiling", "Flatten ceiling", CommandType.Geometry, static (geometry, args) => geometry.Flatten(SectorLayer.Ceiling, args.Values.Height));
        table.Add("ResetGeometry", "Reset all geometry", CommandType.Geometry, static (geometry, _) => geometry.Reset());
    }

    /// <summary>Raises or lowers the selected sectors, or the selected object (or every selected ghost block) when a spatial object is the last selection.</summary>
    /// <param name="part">The surface; a highlighted split of the editor replaces the main surface.</param>
    /// <param name="clicks">The number of clicks of the step height; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonal">Whether to raise the opposite corner of a diagonal step. Of the objects only a ghost block with a diagonal of its own has one.</param>
    /// <param name="values">What an extension gives in place of the step height, the arrow and the highlighted split of the editor, and how many times <paramref name="clicks"/> it wants; or <see langword="null"/>.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Raise(SectorVerticalPart part, int clicks, bool smooth, bool oppositeDiagonal, InteractiveCommandValues? values = null)
    {
        values ??= InteractiveCommandValues.None;

        int amount = GetStepHeight(values.Step) * clicks * (values.Clicks ?? 1);
        int split = values.Split ?? modes.HighlightedSplit;

        // A step height of zero (a hand-edited option) is a change of nothing: the command does nothing, and records no step.
        if (amount == 0)
            return CommandEnd.NotPossible(NoStepHeight);

        if (split != 0)
            part = GetPart(part, split);

        if (selection.LastKind is LastSelectionType.Sector or LastSelectionType.ObjectAfterSector && modes.Mode == EditorMode.Geometry && selection.Sectors.Valid && selection.Room is { } room)
        {
            SectorSelection selected = selection.Sectors;

            if (!arguments.TryGetRegion(selected, out SectorRegion region) || !TryAddHalves(room, selected, part, smooth, ref region))
                return CommandEnd.Cancelled;

            return CommandRefusedException.Run(notifications, () => sectors.Raise(room, region, amount, part, smooth, oppositeDiagonal, SectorCornerNames.FindArrow(values.Corners) ?? selected.Arrow));
        }

        if (selection.LastKind == LastSelectionType.SpatialObject
            && (part == SectorVerticalPart.QA || part == SectorVerticalPart.WS)
            && !smooth)
        {
            return MoveSelectedObject(part, amount, oppositeDiagonal);
        }

        return NothingToRaise;
    }

    /// <summary>Moves the corners of the selected sectors up or down by random steps.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="direction">Up or down.</param>
    /// <param name="sharp">Whether every corner moves on its own.</param>
    /// <param name="step">The step height, or <see langword="null"/> for the one of the editor.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Randomize(SectorLayer layer, VerticalDirection direction, bool sharp, string? step = null)
        => RunWithStepHeight(step, (selected, stepHeight) => sectors.Randomize(selected.Room, selected.Region, layer, direction, sharp, stepHeight));

    /// <summary>Moves the corners of the selected sectors to the nearest step height.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="step">The step height, or <see langword="null"/> for the one of the editor.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Realign(SectorLayer layer, string? step = null)
        => RunWithStepHeight(step, (selected, stepHeight) => sectors.Realign(selected.Room, selected.Region, layer, stepHeight));

    /// <summary>Converts a surface of the selected sectors to quads.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="step">The step height, or <see langword="null"/> for the one of the editor.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd ConvertToQuads(SectorLayer layer, string? step = null)
        => RunWithStepHeight(step, (selected, stepHeight) => sectors.ConvertToQuads(selected.Room, selected.Region, layer, stepHeight));

    /// <summary>Smooths a surface of the selected sectors.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="step">The step height, or <see langword="null"/> for the one of the editor.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Smooth(SectorLayer layer, string? step = null)
        => RunWithStepHeight(step, (selected, stepHeight) => sectors.Smooth(selected.Room, selected.Region, layer, stepHeight));

    /// <summary>Gives the selected sectors the average height of their corners.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="step">The step height, or <see langword="null"/> for the one of the editor.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Average(SectorLayer layer, string? step = null)
        => RunWithStepHeight(step, (selected, stepHeight) => sectors.Average(selected.Room, selected.Region, layer, stepHeight));

    /// <summary>Flips the split direction of a surface of the selected sectors.</summary>
    /// <param name="layer">The surface.</param>
    public void FlipSplit(SectorLayer layer)
        => arguments.Run((services, selected) => services.FlipSplit(selected.Room, selected.Region, layer));

    /// <summary>
    /// Detaches the diagonal halves of a surface of the selected sectors. With a corner arrow selected, a surface with no split takes the triangle at that corner as its step half.
    /// </summary>
    /// <param name="layer">The surface.</param>
    /// <param name="corner">The corner that an extension gives in place of the arrow (<see cref="SectorCornerNames"/>), or <see langword="null"/>.</param>
    public void DetachHalves(SectorLayer layer, string? corner = null)
    {
        SectorEdge? stepCorner = (SectorCornerNames.FindArrow(corner) ?? selection.Sectors.Arrow) switch
        {
            ArrowType.CornerNW => SectorEdge.XnZp,
            ArrowType.CornerNE => SectorEdge.XpZp,
            ArrowType.CornerSE => SectorEdge.XpZn,
            ArrowType.CornerSW => SectorEdge.XnZn,
            _ => null
        };

        arguments.Run((services, selected) => services.DetachHalves(selected.Room, selected.Region, layer, stepCorner));
    }

    /// <summary>Joins the detached diagonal halves of a surface of the selected sectors again.</summary>
    /// <param name="layer">The surface.</param>
    public void JoinHalves(SectorLayer layer)
        => arguments.Run((services, selected) => services.JoinHalves(selected.Room, selected.Region, layer));

    /// <summary>Grids the walls of the selected sectors.</summary>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="squares">Whether to grid in squares.</param>
    public void GridWalls(bool fiveDivisions, bool squares)
        => arguments.Run((services, selected) => services.GridWalls(selected.Room, selected.Region, fiveDivisions, squares));

    /// <summary>Flattens a surface of the selected sectors, or of the room without its border when no sectors are selected.</summary>
    /// <param name="layer">The surface.</param>
    /// <param name="height">The height in the room, or <see langword="null"/> for its lowest corner (for the floor) or its highest one (for the ceiling).</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Flatten(SectorLayer layer, int? height = null)
        => GetRoomAndSectors() is { } selected ? CommandRefusedException.Run(notifications, () => sectors.Flatten(selected.Room, selected.Region, layer, height)) : CommandEnd.Cancelled;

    /// <summary>Resets the geometry of the selected sectors, or of the room without its border when no sectors are selected.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd Reset()
        => GetRoomAndSectors() is { } selected ? CommandRefusedException.Run(notifications, () => sectors.Reset(selected.Room, selected.Region)) : CommandEnd.Cancelled;

    /// <summary>
    /// Adds a portal over the selected sectors. The only step that the core cannot take is the choice of the destination when more than one room can be connected: this command asks then,
    /// and runs the core with the chosen room as the destination, so the refusals and the toasts are the ones of the core.
    /// </summary>
    /// <param name="choosePortalDestination">Asks which of several rooms the portal leads to and returns the room, or <see langword="null"/> when the user cancels; a test gives an answer.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    internal bool AddPortal(Func<IEnumerable<Room>, Room?> choosePortalDestination)
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return false;

        if (!RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Adding a portal", out RectangleInt2 area))
            return false;

        try
        {
            Room? destination = null;

            // A portal over a corner is refused by the core, which has the toast; the candidates of such an area are not searched for.
            if (!room.CornerSelected(area))
            {
                List<Tuple<PortalDirection, Room>> candidates = PortalCandidates.Find(room.Level, room, area);

                if (candidates.Count > 1)
                {
                    destination = choosePortalDestination(candidates.Select(candidate => candidate.Item2));

                    if (destination is null)
                        return false;
                }
            }

            return !CommandRefusedException.ReportOn(notifications, () => sectors.AddPortal(room, area, destination));
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to create portal");
            notifications.NotifyOrClear("Unable to create portal. \nException: " + exception.Message, PopupType.Error);

            return false;
        }
    }

    // Runs a core on the selection with a step height, or with the one of the editor.
    private CommandEnd RunWithStepHeight(string? step, Action<SelectedSectors, int> core)
    {
        // The message of the reader says why.
        if (arguments.Read() is not { } selected)
            return CommandEnd.Cancelled;

        // A step height of zero or less (a hand-edited option) is a change of nothing, as for the raise: the command does nothing.
        int stepHeight = GetStepHeight(step);

        return stepHeight <= 0 ? CommandEnd.NotPossible(NoStepHeight) : CommandRefusedException.Run(notifications, () => core(selected, stepHeight));
    }

    private int GetStepHeight(string? step)
        => step is null ? document.IncrementReference : int.Parse(step, CultureInfo.InvariantCulture);

    // The selected room with the selected sectors, or with all but its border when none are selected; nothing when a selection is not valid.
    private SelectedSectors? GetRoomAndSectors()
    {
        if (selection.Room is not { } room || !selection.Sectors.ValidOrNone)
            return null;

        SectorSelection selected = selection.Sectors;

        if (!selected.Valid)
            return new SelectedSectors(room, room.LocalArea.Inflate(-1));

        return arguments.TryGetRegion(selected, out SectorRegion region) ? new SelectedSectors(room, region) : null;
    }

    // Holds the sectors of a raise as the selected halves of the raised surface that its split still has. A smooth raise and a raise of an extra split
    // move corners that both halves share, so they take the whole sectors, as the selection of other surfaces does.
    private bool TryAddHalves(Room room, SectorSelection selected, SectorVerticalPart part, bool smooth, ref SectorRegion region)
    {
        if (!selected.Region.HasHalves || smooth || part is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return true;

        SectorCell[] halves = [.. selected.Region.Resolve(room).Cells.Where(cell => cell.Part.IsHalf && cell.Part.Surface == part)];

        if (halves.Length > SectorSelectionArguments.MaxCells)
        {
            notifications.Refuse($"The selection holds {halves.Length} diagonal halves, and a raise takes at most {SectorSelectionArguments.MaxCells}. Widen the halves to whole sectors, or raise them in parts.", PopupType.Info);
            return false;
        }

        foreach (SectorCell half in halves)
            region = region.WithPart(half.Position, half.Part);

        return true;
    }

    // The first split is the surface itself.
    private static SectorVerticalPart GetPart(SectorVerticalPart part, int split)
    {
        if (part.IsOnFloor())
            return split == 1 ? SectorVerticalPart.QA : SectorVerticalPartExtensions.GetExtraFloorSplit(split - 2);

        if (part.IsOnCeiling())
            return split == 1 ? SectorVerticalPart.WS : SectorVerticalPartExtensions.GetExtraCeilingSplit(split - 2);

        return part;
    }

    private CommandEnd MoveSelectedObject(SectorVerticalPart part, int amount, bool oppositeDiagonal)
    {
        if (selection.Object is PositionBasedObjectInstance instance && part == SectorVerticalPart.QA && !oppositeDiagonal)
        {
            transforms.MoveBy(instance, new Vector3(0, amount, 0));

            return CommandEnd.Done;
        }

        if (selection.Object is GhostBlockInstance)
        {
            // No group holds ghost blocks, so several of them are selected beside each other.
            bool floor = part == SectorVerticalPart.QA;
            GhostBlockInstance[] ghostBlocks = [.. selection.Objects.OfType<GhostBlockInstance>()
                .Where(ghostBlock => ghostBlock.Editable && (!oppositeDiagonal || ghostBlock.HasActingDiagonal(floor)))];

            if (ghostBlocks.Length == 0)
                return NothingToRaise;

            history.Push([.. ghostBlocks.Select(ghostBlock => new TransformGhostBlockUndoInstance(history, ghostBlock))]);

            foreach (GhostBlockInstance ghostBlock in ghostBlocks)
                ghostBlock.MoveHalf(amount, floor, oppositeDiagonal ? SurfaceHalf.Step : SurfaceHalf.Main);

            foreach (Room changed in ghostBlocks.Select(static ghostBlock => ghostBlock.Room).Distinct())
                document.AnnounceRoomSectorPropertiesChange(changed);

            return CommandEnd.Done;
        }

        return NothingToRaise;
    }
}
