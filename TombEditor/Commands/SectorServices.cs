#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Texturing;
using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands (<see cref="ISectorServices"/>). Each core finds its room by the slot, checks the rectangle, records the undo step, changes the sectors with the
/// edits of <c>TombEditor.SectorEditing</c>, and rebuilds the geometry and announces the change. The interactive commands call the same cores, so both paths push the same undo instances and raise
/// the same events; the tools of the 3D view raise, lower and flip splits through <see cref="EditGeometry"/> and <see cref="FlipSplitDirection"/>.
/// </summary>
/// <remarks>
/// <para>
/// The cores are made for each level session, once for the user (<see cref="UserSectorServices"/>) and once for an agent (<see cref="AgentSectorServices"/>): a class names the ones it runs, so
/// a registration cannot give it the others. The document of the level (<see cref="ILevelDocument"/>) announces the changes. The geometry is rebuilt by <see cref="RoomRebuild"/>, and a portal is
/// made by <see cref="RoomPortals"/>.
/// </para>
/// <para>
/// <b>Random source.</b> The random cores take an optional seed. A run with a seed is repeatable (a test or an agent can ask for the same result again); a run without one is as unseeded as the
/// interactive commands, which use a new <see cref="Random"/> each time.
/// </para>
/// </remarks>
public abstract class SectorServices : ISectorServices
{
    /// <summary>The most sectors that <c>sectors.get</c> reads in one call, of any shape (16 by 16, or a strip of 256 by 1), so that an answer stays small.</summary>
    public const int MaxReadSectors = 256;

    /// <summary>The step height of the cores that take an optional one, when it is left out: one click. The commands of the user pass the step height of the toolbar.</summary>
    public const int DefaultStepHeight = Level.FullClickHeight;

    /// <summary>The refusal of a portal over a corner of the room.</summary>
    public const string PortalCornerMessage = "You have selected one of the four room's corners.";

    /// <summary>The refusal of a portal that has no room to lead to.</summary>
    public const string PortalNoCandidatesMessage = "There are no possible room candidates for a portal.";

    private readonly LevelSession _session;
    private readonly EditorUndoManager _history;
    private readonly ILevelDocument _document;
    private readonly ISettings _settings;
    private readonly RoomRebuild _rebuild;
    private readonly RoomPortals _portals;
    private readonly bool _selectResults;

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorServices"/> class.
    /// </summary>
    /// <param name="session">The level session whose level the cores change.</param>
    /// <param name="history">The undo history of the level.</param>
    /// <param name="document">Announces the changes of the level.</param>
    /// <param name="settings">Gives the options of the user.</param>
    /// <param name="rebuild">Rebuilds the geometry of rooms.</param>
    /// <param name="portals">Makes the portals.</param>
    /// <param name="selectResults">
    /// Whether the cores reset the selection and the tool action of the user, as the commands of the menu and the keys do (the portal command does), or leave them alone, as those of an agent do.
    /// </param>
    protected SectorServices(LevelSession session, EditorUndoManager history, ILevelDocument document, ISettings settings, RoomRebuild rebuild, RoomPortals portals, bool selectResults)
    {
        _session = session;
        _history = history;
        _document = document;
        _settings = settings;
        _rebuild = rebuild;
        _portals = portals;
        _selectResults = selectResults;
    }

    private Level Level
        => _session.Level;

    // The option of the user that a raise of the whole face also moves the halves of split sectors that meet the sectors around them.
    private bool RaisesConnectedHalves
        => _settings.Get(ViewportSettings.RaiseConnectedDiagonalHalves);

    /// <inheritdoc />
    public int GetSlot(Room room)
        => RoomLookup.GetSlot(Level, room);

    /// <inheritdoc />
    public SectorsResult Get(GetSectorsArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);
        int width = area.X1 - area.X0 + 1;
        int depth = area.Y1 - area.Y0 + 1;

        if (width * depth > MaxReadSectors)
        {
            throw new CommandInvalidArgumentsException(
                $"The area is {width} by {depth} = {width * depth} sectors; at most {MaxReadSectors} sectors of any shape can be read at once. Ask for several smaller areas.");
        }

        SectorRules rules = Level.Settings.Engine.Sectors;
        List<LevelTexture>? textures = arguments.Faces ? Level.Settings.Textures : null;
        var sectors = new List<SectorInfo>(width * depth);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                sectors.Add(Describe(room, x, z, rules, textures));
        }

        return new SectorsResult(arguments.Room, arguments.Area, sectors, QueryFingerprint.Of(sectors));
    }

    /// <inheritdoc />
    public SectorEditResult Raise(RaiseArguments arguments)
    {
        if (arguments.Amount == 0)
            throw new CommandInvalidArgumentsException("The amount must not be zero: a change of nothing would still be recorded as a step.");

        // The extra splits only divide the texture of a wall, so they may stand at any height.
        if (arguments.Part is SectorVerticalPart.QA or SectorVerticalPart.WS)
            RequireWholeClicks(arguments.Amount, "The amount", arguments.VisualOffset);

        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);

        if (arguments.Halves is { } halves)
            region = WithHalves(region, halves, arguments, room);

        if (!arguments.Smooth && !SectorArrowEdit.NamesAnyCorner(room, region, arguments.Arrow, arguments.Part, arguments.OppositeDiagonal))
            throw new CommandRefusedException(NothingToMoveMessage(region, arguments.Part, arguments.OppositeDiagonal), PopupType.Info);

        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        MovedSectorsFinder? moved = FindMoved(room, region, SectorRegionRaise.RoomsTouched(room, region.Bounds, arguments.Smooth));

        EditGeometry(room, region, arguments.Arrow, arguments.Part, arguments.Amount, arguments.Smooth, triangles, arguments.OppositeDiagonal, raiseConnectedHalves: RaisesConnectedHalves);

        SectorEditResult result = Result(arguments.Room, region, arguments.Cells, addressed) with { Halves = arguments.Halves, AlsoMoved = moved?.Find(), NewTriangles = triangles.Made };

        List<string> notes = arguments.Smooth || addressed is null ? [] : [.. addressed.DescribeStopped(region, arguments)];

        if (result.AlsoMoved is not null && moved?.DescribeOpenings() is { } openings)
            notes.Add(openings);

        if (moved?.DescribeCoveredSplits(arguments.Part) is { } covered)
            notes.Add(covered);

        return notes.Count > 0 ? result with { Notes = [.. notes, .. result.Notes ?? []] } : result;
    }

    /// <inheritdoc />
    public SectorEditResult Randomize(RandomizeArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);
        var random = arguments.Seed is { } seed ? new Random(seed) : new Random();
        float strength = ToStrength(arguments.Direction);
        int stepHeight = GetStepHeight(arguments.StepHeight, arguments.VisualOffset);
        SectorVerticalPart part = ToPart(arguments.Surface);

        if (arguments.Sharp)
            EditRoomGeometry(room, region, () => SurfaceHeightEdits.SharpRandom(room, region, strength, part, random, stepHeight), triangles);
        else
            EditRoomGeometry(room, region, () => SurfaceHeightEdits.SmoothRandom(room, region, strength, part, random, stepHeight), triangles);

        return Result(arguments.Room, region, arguments.Cells, addressed) with { NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult Realign(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        SectorVerticalPart part = ToPart(arguments.Surface);
        int stepHeight = GetStepHeight(arguments.StepHeight, arguments.VisualOffset);

        EditRoomGeometry(room, region, () => SurfaceHeightEdits.RealignToStepHeight(room, region, part, stepHeight), triangles);

        return Result(arguments.Room, region, arguments.Cells, addressed) with { NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult ConvertToQuads(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        SectorVerticalPart part = ToPart(arguments.Surface);
        int stepHeight = GetStepHeight(arguments.StepHeight, arguments.VisualOffset);

        EditRoomGeometry(room, region, () => SurfaceHeightEdits.ConvertToQuads(room, region, part, stepHeight), triangles);

        return Result(arguments.Room, region, arguments.Cells, addressed) with { NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult Smooth(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        SectorVerticalPart part = ToPart(arguments.Surface);
        int stepHeight = GetStepHeight(arguments.StepHeight, arguments.VisualOffset);

        List<Room> touched = [.. SurfaceHeightEdits.SmoothingRooms(room, region.Bounds)];
        MovedSectorsFinder? moved = FindMoved(room, region, touched);

        if (Record(touched, () => SurfaceHeightEdits.SmoothArea(room, region, part, stepHeight), triangles).Count > 0)
            _rebuild.RebuildArea(room, region.Bounds);

        return Result(arguments.Room, region, arguments.Cells, addressed) with { AlsoMoved = moved?.Find(), NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult Average(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        SectorVerticalPart part = ToPart(arguments.Surface);
        int stepHeight = GetStepHeight(arguments.StepHeight, arguments.VisualOffset);

        EditRoomGeometry(room, region, () => SurfaceHeightEdits.Average(room, region, part, stepHeight), triangles);

        return Result(arguments.Room, region, arguments.Cells, addressed) with { NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult FlipSplit(FlipSplitArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);

        FlipSplitDirection(room, region, ToPart(arguments.Surface) != SectorVerticalPart.QA);

        return Result(arguments.Room, region, arguments.Cells, addressed);
    }

    /// <inheritdoc />
    public SectorEditResult GridWalls(GridWallsArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);

        int stepHeight = _document.IncrementReference;

        if (arguments.Squares)
            EditRoomGeometry(room, region, () => WallGrid.GridSquares(room, region, arguments.FiveDivisions, stepHeight));
        else
            EditRoomGeometry(room, region, () => WallGrid.Grid(room, region, arguments.FiveDivisions, stepHeight));

        return Result(arguments.Room, region, arguments.Cells, addressed);
    }

    /// <inheritdoc />
    public SectorEditResult Flatten(FlattenArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);

        bool ceiling = ToPart(arguments.Surface) == SectorVerticalPart.WS;

        EditRoomGeometry(room, region, () => SurfaceHeightEdits.Flatten(room, region, null, ceiling, false));

        return Result(arguments.Room, region, arguments.Cells, addressed);
    }

    /// <inheritdoc />
    public SectorEditResult Reset(ResetGeometryArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);

        EditRoomGeometry(room, region, () =>
        {
            SurfaceHeightEdits.Flatten(room, region, null, false, true);
            SurfaceHeightEdits.Flatten(room, region, null, true, true);
        });

        return Result(arguments.Room, region, arguments.Cells, addressed);
    }

    /// <inheritdoc />
    public SectorEditResult DetachHalves(DetachHalvesArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);
        SectorVerticalPart surface = ToPart(arguments.Surface);

        if (arguments.StepCorner is { } corner && corner is < SectorEdge.XnZp or > SectorEdge.XnZn)
            throw new CommandInvalidArgumentsException("The step corner must be xnZp, xpZp, xpZn or xnZn.");

        IReadOnlyList<SectorHalfArgument> changed = EditHalves(room, region, surface,
            sector => DiagonalHalves.CanDetach(sector, surface), sector => DiagonalHalves.Detach(sector, surface, arguments.StepCorner), triangles,
            $"No sector of the area has a {(surface == SectorVerticalPart.QA ? "floor" : "ceiling")} whose halves can be detached: they are detached already, or the sectors are walls, or a surface with no split has a portal.");

        return Result(arguments.Room, region, arguments.Cells, addressed) with { Halves = changed, NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult JoinHalves(JoinHalvesArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        SectorVerticalPart surface = ToPart(arguments.Surface);

        IReadOnlyList<SectorHalfArgument> changed = EditHalves(room, region, surface,
            sector => DiagonalHalves.CanJoin(sector, surface), sector => DiagonalHalves.Join(sector, surface), TriangleGuard.None,
            $"No sector of the area has a {(surface == SectorVerticalPart.QA ? "floor" : "ceiling")} with detached halves to join.");

        return Result(arguments.Room, region, arguments.Cells, addressed) with { Halves = changed };
    }

    /// <inheritdoc />
    public SectorEditResult AddPortal(AddPortalArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);

        if (room.CornerSelected(area))
            throw new CommandRefusedException(PortalCornerMessage, PopupType.Error);

        List<Tuple<PortalDirection, Room>> candidates = PortalCandidates.Find(Level, room, area);

        if (arguments.Destination is { } destinationSlot)
        {
            Room destination = RoomLookup.Get(Level, destinationSlot);

            candidates.RemoveAll(candidate => candidate.Item2 != destination);
        }

        if (candidates.Count > 1)
        {
            string slots = string.Join(", ", candidates.Select(candidate => GetSlot(candidate.Item2)).Distinct());

            throw new CommandRefusedException(
                $"More than one possible room can be connected (slots {slots}). Pass the slot of the room as 'destination'.",
                PopupType.Error);
        }

        if (candidates.Count != 1)
            throw new CommandRefusedException(PortalNoCandidatesMessage, PopupType.Error);

        FaceTextureWatch? textures = _selectResults ? null : new FaceTextureWatch(Level, room, candidates[0].Item2);

        _portals.Create(room, area, candidates[0].Item1, candidates[0].Item2, _selectResults);

        return new SectorEditResult(arguments.Room, arguments.Area, UntexturedFaces: textures?.FindUntextured(), ResizedFaces: textures?.FindResized());
    }

    /// <inheritdoc />
    public SectorEditResult SetKind(SetSectorKindArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        bool changed = arguments.Kind switch
        {
            SectorKind.Floor => EditRoomGeometry(room, region, () => SectorShapeEdits.SetSurface(room, region, false, wholeWalls: true), triangles),
            SectorKind.Ceiling => EditRoomGeometry(room, region, () => SectorShapeEdits.SetSurface(room, region, true, wholeWalls: true), triangles),
            SectorKind.Wall => EditRoomGeometry(room, region, () => SectorShapeEdits.SetWall(room, region)),
            _ => throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.")
        };

        if (changed)
            _document.AnnounceRoomSectorPropertiesChange(room);

        return Result(arguments.Room, region, arguments.Cells, addressed) with { NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult SetFlag(SetSectorFlagArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        SectorRules rules = Level.Settings.Engine.Sectors;

        if (arguments.Flag is SectorFlag.DeathLava or SectorFlag.DeathElectricity)
            throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} can be read with sectors.get, but the editor has no command that sets it.");

        (SectorFlags flag, bool supported, string feature) = MapFlag(arguments.Flag, rules);

        if (!supported)
            throw new CommandRefusedException(feature + " is not supported in current game version.", PopupType.Info);

        bool probeThroughPortals = _settings.Get(InterfaceSettings.ProbeAttributesThroughPortals);
        List<Room> rooms = SectorFlagEdits.RoomsOf(room, region, probeThroughPortals);

        void Edit()
        {
            if (arguments.On is { } isOn)
                SectorFlagEdits.Set(room, region, flag, isOn, probeThroughPortals);
            else
                SectorFlagEdits.Toggle(room, region, flag, probeThroughPortals, _settings.Get(InterfaceSettings.SetAttributesAtOnce));
        }

        if (_history.RecordGeometry(rooms, Edit).Count == 0)
            return Result(arguments.Room, region, arguments.Cells);

        foreach (Room changed in rooms)
            _document.AnnounceRoomSectorPropertiesChange(changed);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult SetDiagonal(SetDiagonalArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);
        TriangleGuard triangles = Triangles(arguments.AllowTriangles);

        switch (arguments.Target)
        {
            case DiagonalTarget.FloorStep:
            case DiagonalTarget.CeilingStep:
                EditRoomGeometry(room, region, () => SectorShapeEdits.SetDiagonalSplit(room, region, arguments.Target == DiagonalTarget.CeilingStep), triangles);
                break;

            case DiagonalTarget.Wall:
                if (EditRoomGeometry(room, region, () => SectorShapeEdits.SetDiagonalWall(room, region), triangles))
                    _document.AnnounceRoomSectorPropertiesChange(room);

                break;

            default:
                throw new CommandInvalidArgumentsException($"The diagonal target {arguments.Target} is not known.");
        }

        return Result(arguments.Room, region, arguments.Cells, addressed) with { NewTriangles = triangles.Made };
    }

    /// <inheritdoc />
    public SectorEditResult ToggleForceFloorSolid(SectorAreaArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        AddressedSectors? addressed = Addressed(room, region);

        if (EditRoomGeometry(room, region, () => SectorFlagEdits.ToggleForceFloorSolid(room, region)))
        {
            _document.AnnounceRoomGeometryChange(room);
            _document.AnnounceRoomSectorPropertiesChange(room);
        }

        return Result(arguments.Room, region, arguments.Cells, addressed);
    }

    /// <summary>
    /// Raises or lowers a surface of the sectors of a region (<see cref="SectorRegionRaise.Apply"/>) as one geometry undo step of the rooms that it can change, and rebuilds the geometry. The raise
    /// core runs it, and so do the drag tool and the brushes of the 3D view, which record their own undo step when the drag starts.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonalCorner">Whether to move the other diagonal half.</param>
    /// <param name="autoSwitchDiagonals">Whether a step that turns round switches its diagonal, as the drag tool does.</param>
    /// <param name="autoUpdateThroughPortal">Whether a sector seen through a floor or ceiling portal moves with the sector of the room.</param>
    /// <param name="disableUndo">Whether to record no undo step.</param>
    /// <param name="grabbedFace">Whether <paramref name="oppositeDiagonalCorner"/> names the triangle that a drag grabbed.</param>
    /// <param name="raiseConnectedHalves">Whether a raise of the whole face also moves the connected halves of split sectors.</param>
    public void EditGeometry(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, int increment, bool smooth, bool oppositeDiagonalCorner = false, bool autoSwitchDiagonals = false,
        bool autoUpdateThroughPortal = true, bool disableUndo = false, bool grabbedFace = false, bool raiseConnectedHalves = false)
        => EditGeometry(room, region, arrow, vertical, increment, smooth, TriangleGuard.None, oppositeDiagonalCorner, autoSwitchDiagonals, autoUpdateThroughPortal, disableUndo, grabbedFace, raiseConnectedHalves);

    private void EditGeometry(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, int increment, bool smooth, TriangleGuard triangles, bool oppositeDiagonalCorner = false,
        bool autoSwitchDiagonals = false, bool autoUpdateThroughPortal = true, bool disableUndo = false, bool grabbedFace = false, bool raiseConnectedHalves = false)
    {
        if (disableUndo)
        {
            Apply(_rebuild.RebuildArea);
            return;
        }

        // The rebuild marks the level as changed, so it waits until it is known that something changed.
        var changedAreas = new List<(Room Room, RectangleInt2 Area)>();

        if (Record(SectorRegionRaise.RoomsTouched(room, region.Bounds, smooth), () => Apply((changed, area) => changedAreas.Add((changed, area))), triangles).Count > 0)
        {
            foreach ((Room changed, RectangleInt2 area) in changedAreas)
                _rebuild.RebuildArea(changed, area);
        }

        void Apply(Action<Room, RectangleInt2> areaChanged)
            => SectorRegionRaise.Apply(room, region, arrow, vertical, increment, smooth, oppositeDiagonalCorner, autoSwitchDiagonals, autoUpdateThroughPortal, grabbedFace,
                raiseConnectedHalves, areaChanged);
    }

    /// <summary>
    /// Turns the split diagonal of the floor or the ceiling of the sectors of a region (<see cref="SectorShapeEdits.FlipSplit"/>) as one geometry undo step, and rebuilds the geometry. The
    /// core runs it, and so does a click of the 3D view on a split.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="ceiling">Whether to turn the ceiling instead of the floor.</param>
    public void FlipSplitDirection(Room room, SectorRegion region, bool ceiling)
        => EditRoomGeometry(room, region, () => SectorShapeEdits.FlipSplit(room, region, ceiling));

    // One geometry undo step of the room, the edit of its sectors, and the rebuild of the geometry of the bounds of the region. An edit that changes nothing does none of it and answers false.
    private bool EditRoomGeometry(Room room, SectorRegion region, Action edit, TriangleGuard? triangles = null)
    {
        if (Record([room], edit, triangles ?? TriangleGuard.None).Count == 0)
            return false;

        _rebuild.RebuildArea(room, region.Bounds);
        return true;
    }

    // One geometry undo step of the rooms that the edit can change, unless it makes triangles that the guard refuses: then the rooms are as before and nothing is recorded. Answers the
    // rooms that changed.
    private IReadOnlyList<Room> Record(IEnumerable<Room> rooms, Action edit, TriangleGuard triangles)
    {
        List<Room> touched = [.. rooms];

        triangles.Watch(touched);

        return _history.RecordGeometry(touched, edit, triangles.Check);
    }

    // The commands of the menu and the keys make every shape; only an agent is held to the rule of the level.
    private TriangleGuard Triangles(bool allowed)
        => _selectResults ? TriangleGuard.None : TriangleGuard.Of(Level, allowed);

    // The flag of the sector that a SectorFlag stands for, and whether the game version has it.
    private static (SectorFlags Flag, bool Supported, string Feature) MapFlag(SectorFlag flag, SectorRules rules)
        => flag switch
        {
            SectorFlag.Box => (SectorFlags.Box, true, string.Empty),
            SectorFlag.Death => (SectorFlags.DeathFire, true, string.Empty),
            SectorFlag.DeathLava => (SectorFlags.DeathLava, true, string.Empty),
            SectorFlag.DeathElectricity => (SectorFlags.DeathElectricity, true, string.Empty),
            SectorFlag.Monkeyswing => (SectorFlags.Monkey, rules.HasMonkeySwing, "Monkeyswing"),
            SectorFlag.ClimbNorth => (SectorFlags.ClimbPositiveZ, rules.HasClimbing, "Climbing"),
            SectorFlag.ClimbEast => (SectorFlags.ClimbPositiveX, rules.HasClimbing, "Climbing"),
            SectorFlag.ClimbSouth => (SectorFlags.ClimbNegativeZ, rules.HasClimbing, "Climbing"),
            SectorFlag.ClimbWest => (SectorFlags.ClimbNegativeX, rules.HasClimbing, "Climbing"),
            SectorFlag.NotWalkable => (SectorFlags.NotWalkableFloor, true, string.Empty),
            SectorFlag.Beetle => (SectorFlags.Beetle, rules.HasBeetle, "This flag"),
            SectorFlag.TriggerTriggerer => (SectorFlags.TriggerTriggerer, rules.HasTriggerTriggerer, "This flag"),
            _ => throw new CommandInvalidArgumentsException($"The flag {flag} is not known.")
        };

    // The textures are the level textures when the faces were asked for, or null to leave the faces out.
    private static SectorInfo Describe(Room room, int x, int z, SectorRules rules, List<LevelTexture>? textures)
    {
        Sector sector = room.Sectors[x, z];

        return new SectorInfo(
            x,
            z,
            sector.Type,
            Heights(sector.Floor),
            Heights(sector.Ceiling),
            [.. sector.ExtraFloorSplits.Select(Heights)],
            [.. sector.ExtraCeilingSplits.Select(Heights)],
            [.. Enum.GetValues<SectorFlag>().Where(flag => sector.HasFlag(MapFlag(flag, rules).Flag))],
            sector.ForceFloorSolid,
            textures is null ? null : Faces(room, x, z, textures),
            UnlikeTriangles(room, x, z, floor: true),
            UnlikeTriangles(room, x, z, floor: false));
    }

    private static SurfaceTriangles? UnlikeTriangles(Room room, int x, int z, bool floor)
        => SurfaceTriangles.Of(room, x, z, floor) is { Difference: not TriangleDifference.None } triangles ? triangles : null;

    private static SurfaceHeights Heights(SectorSurface surface)
    {
        SurfaceDiagonal diagonal = surface.SplitDirectionIsXEqualsZWithDiagonalSplit ? SurfaceDiagonal.XnZnToXpZp : SurfaceDiagonal.XpZnToXnZp;

        return new SurfaceHeights(surface.XnZn, surface.XpZn, surface.XpZp, surface.XnZp, surface.DiagonalSplit, diagonal, StepHalfHeights.Of(surface));
    }

    private static SplitHeights Heights(SectorSplit split)
        => new(split.XnZn, split.XpZn, split.XpZp, split.XnZp);

    private static List<FaceTexture> Faces(Room room, int x, int z, List<LevelTexture> textures)
    {
        var faces = new List<FaceTexture>();

        foreach ((SectorFace face, TextureArea texture) in room.Sectors[x, z].GetFaceTextures().OrderBy(static pair => pair.Key))
        {
            if (texture == TextureArea.None)
                continue;

            faces.Add(Describe(room, x, z, face, texture, textures));
        }

        return faces;
    }

    /// <summary>Describes the texture of a face of a sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The X of the sector.</param>
    /// <param name="z">The Z of the sector.</param>
    /// <param name="face">The face.</param>
    /// <param name="texture">The texture of the face.</param>
    /// <param name="textures">The level textures, in the order of their indexes.</param>
    /// <returns>The description, as <c>sectors.get</c> answers it.</returns>
    internal static FaceTexture Describe(Room room, int x, int z, SectorFace face, TextureArea texture, List<LevelTexture> textures)
    {
        bool invisible = texture.TextureIsInvisible;
        int index = texture.Texture is LevelTexture levelTexture ? textures.FindIndex(candidate => ReferenceEquals(candidate, levelTexture)) : -1;

        RectangleTexture? rectangle = !invisible && room.IsFaceDrawn(x, z, face) ? RectangleTexture.Find(room, new VectorInt2(x, z), face, texture) : null;

        return new FaceTexture(
            face,
            index >= 0 ? index : null,
            invisible,
            invisible ? null : TextureRect.From(texture.GetRect()),
            texture.BlendMode,
            texture.DoubleSided,
            room.IsFaceDefined(x, z, face),
            rectangle?.QuarterTurns,
            rectangle?.Mirror,
            rectangle is { UvFixer: false } ? TextureUvMode.Raw : null);
    }

    private static SectorVerticalPart ToPart(SectorLayer surface)
    {
        return surface switch
        {
            SectorLayer.Floor => SectorVerticalPart.QA,
            SectorLayer.Ceiling => SectorVerticalPart.WS,
            _ => throw new CommandInvalidArgumentsException($"The surface {surface} is not known.")
        };
    }

    private static float ToStrength(VerticalDirection direction)
    {
        return direction switch
        {
            VerticalDirection.Up => 1.0f,
            VerticalDirection.Down => -1.0f,
            _ => throw new CommandInvalidArgumentsException($"The direction {direction} is not known.")
        };
    }

    // Detaches or joins the halves of the sectors of a region as one geometry undo step, and answers the step half of each sector that changed. A run that would change nothing is
    // refused before anything is recorded: the sectors are read as they are, portals included, so the check and the edit agree.
    private IReadOnlyList<SectorHalfArgument> EditHalves(Room room, SectorRegion region, SectorVerticalPart surface, Func<Sector, bool> canEdit, Func<Sector, bool> edit,
        TriangleGuard triangles, string refusal)
    {
        List<VectorInt2> sectors = [.. region.SectorsWidened().Where(position => canEdit(room.Sectors[position.X, position.Y]))];

        if (sectors.Count == 0)
            throw new CommandRefusedException(refusal, PopupType.Info);

        var changed = new List<SectorHalfArgument>(sectors.Count);

        EditRoomGeometry(room, region, () =>
        {
            foreach (VectorInt2 position in sectors)
            {
                Sector sector = room.Sectors[position.X, position.Y];

                if (!edit(sector))
                    continue;

                DiagonalSplit split = surface == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
                changed.Add(new SectorHalfArgument(position.X, position.Y, split.GetApex()));
            }
        }, triangles);

        return changed;
    }

    // Why a raise by an edge, corner or diagonal arrow moves nothing: on every sector the arrow names only corners of the half that the raise does not move, or the steps of an area
    // keep their shape. The keys for the diagonal step are the oppositeDiagonal argument of the core.
    private static string NothingToMoveMessage(SectorRegion region, SectorVerticalPart part, bool oppositeDiagonal)
    {
        bool floor = part == SectorVerticalPart.QA;

        if (oppositeDiagonal)
        {
            return floor
                ? "The arrow names no corner of a step half of the floor here. Move the main halves with the keys that raise and lower the floor, or choose another arrow."
                : "The arrow names no corner of a step half of the ceiling here. Move the main halves with the keys that raise and lower the ceiling, or choose another arrow.";
        }

        if (SectorArrowEdit.KeepsSteps(region))
            return "Diagonal steps keep their shape while several sectors are moved by an edge or a corner. Select one step, or one of its halves, to shape it.";

        return floor
            ? "The arrow names only corners of the step halves of the floor here. Move them with the keys of the floor diagonal step, or choose another arrow."
            : "The arrow names only corners of the step halves of the ceiling here. Move them with the keys of the ceiling diagonal step, or choose another arrow.";
    }

    // Holds the sectors that the halves argument of a raise names as those halves, after checking that each is a half the sector has and that the raise can move a half alone.
    private static SectorRegion WithHalves(SectorRegion region, IReadOnlyList<SectorHalfArgument> halves, RaiseArguments arguments, Room room)
    {
        if (halves.Count == 0)
            throw new CommandInvalidArgumentsException("The halves hold no sector; leave them out to move every sector whole.");

        if (halves.Count > SectorRect.MaxCells)
            throw new CommandInvalidArgumentsException($"The halves hold {halves.Count} sectors; at most {SectorRect.MaxCells} can be given at once. Split the change into several calls.");

        if (arguments.Part is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            throw new CommandInvalidArgumentsException($"Only the floor (qa) and the ceiling (ws) have diagonal halves; the part {EnumNames.Of(arguments.Part)} has none.");

        if (arguments.Smooth)
            throw new CommandInvalidArgumentsException("A half moves only without smooth: smoothing moves corners that both halves of a sector share.");

        string surface = arguments.Part == SectorVerticalPart.QA ? "floor" : "ceiling";
        var seen = new HashSet<VectorInt2>();

        foreach (SectorHalfArgument half in halves)
        {
            var position = new VectorInt2(half.X, half.Z);

            if (!region.Contains(position))
                throw new CommandInvalidArgumentsException($"The half of the sector ({half.X}, {half.Z}) is not on a sector of the area and the cells.");

            if (!seen.Add(position))
                throw new CommandInvalidArgumentsException($"The sector ({half.X}, {half.Z}) is in the halves more than once; a sector moves one half.");

            if (half.Corner is < SectorEdge.XnZp or > SectorEdge.XnZn)
                throw new CommandInvalidArgumentsException($"The corner of the half of the sector ({half.X}, {half.Z}) must be xnZp, xpZp, xpZn or xnZn.");

            SectorPart part = SectorPart.Half(half.Corner, arguments.Part);
            Sector sector = room.Sectors[half.X, half.Z];

            if (!part.IsValidOn(sector))
            {
                DiagonalSplit split = arguments.Part == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;

                throw new CommandInvalidArgumentsException(
                    $"The {surface} of the sector ({half.X}, {half.Z}) has no half at the corner {EnumNames.Of(half.Corner)}: its diagonal split is {EnumNames.Of(split)}, and a half needs a split whose diagonal leaves that corner at a right angle.");
            }

            region = region.WithPart(position, part);
        }

        return region;
    }

    // The cells are answered as they were given, so the answer is no longer than the arguments; a shape split into rectangles can need many more of them.
    private SectorEditResult Result(int room, SectorRegion region, IReadOnlyList<SectorRect>? cells, AddressedSectors? addressed = null)
    {
        return new SectorEditResult(room, SectorRect.From(region.Bounds), region.IsWholeRectangle ? null : cells, Notes: DiagonalStepNotes.Of(RoomLookup.Get(Level, room), region),
            SectorsChanged: addressed?.CountChanged(), UntexturedFaces: addressed?.Textures.FindUntextured(), ResizedFaces: addressed?.Textures.FindResized());
    }

    // The user sees what moved in the 3D view, so only the answer to an agent is worth the comparisons.
    private AddressedSectors? Addressed(Room room, SectorRegion region)
        => _selectResults ? null : new AddressedSectors(Level, room, region);

    private MovedSectorsFinder? FindMoved(Room room, SectorRegion region, IEnumerable<Room> touched)
        => _selectResults ? null : new MovedSectorsFinder(Level, room, region, touched);

    private int GetStepHeight(int? requested, bool visualOffset)
    {
        if (requested is not { } stepHeight)
            return DefaultStepHeight;

        if (stepHeight <= 0)
            throw new CommandInvalidArgumentsException($"The step height {stepHeight} must be greater than zero.");

        RequireWholeClicks(stepHeight, "The step height", visualOffset);

        return stepHeight;
    }

    // The commands of the menu and the keys move by the step height of the toolbar, whatever it is; only an agent is held to whole clicks.
    private void RequireWholeClicks(int value, string what, bool visualOffset)
    {
        if (!_selectResults)
            WholeClicks.Require(Level, value, what, visualOffset);
    }

    // Without a rectangle the area is the whole room without its border sectors, which is what the flatten commands take when nothing is selected; cells need the rectangle that bounds them.
    private (Room Room, SectorRegion Region) Resolve(int slot, SectorRect? rectangle, IReadOnlyList<SectorRect>? cells)
    {
        Room room = RoomLookup.Get(Level, slot);

        if (rectangle is null)
        {
            if (cells is not null)
                throw new CommandInvalidArgumentsException("The cells need the area: give the area as the bounds of the cells.");

            return (room, room.LocalArea.Inflate(-1));
        }

        return (room, SectorRect.ToRegion(rectangle.ToArea(slot, room), cells, slot, room));
    }
}
