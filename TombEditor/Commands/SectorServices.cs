#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombEditor.SectorEditing;
using TombEditor.Services;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands (<see cref="ISectorServices"/>). Each core finds its room by the slot, checks the rectangle, and calls the <see cref="EditorActions"/> method that
/// the legacy command called, so both paths push the same undo instances and raise the same events.
/// </summary>
/// <remarks>
/// <para>
/// The editor comes from the <see cref="EditorAccessor"/> and is read when a core runs. The <see cref="EditorActions"/> methods still reach the editor through <see cref="Editor.Instance"/>
/// (their honest limit: they are static), so the editor of the accessor must be that instance in production, as it is in every test of the editor.
/// </para>
/// <para>
/// <b>Random source.</b> The random cores take an optional seed. A run with a seed is repeatable (a test or an agent can ask for the same result again); a run without one is as unseeded as the
/// legacy commands, which use a new <see cref="Random"/> each time.
/// </para>
/// </remarks>
public sealed class SectorServices : ISectorServices
{
    /// <summary>The most sectors that <c>sectors.get</c> reads in one call, of any shape (16 by 16, or a strip of 256 by 1), so that an answer stays small.</summary>
    public const int MaxReadSectors = 256;

    /// <summary>The step height of the cores that take an optional one, when it is left out: one click. The commands of the user pass the step height of the toolbar.</summary>
    public const int DefaultStepHeight = Level.FullClickHeight;

    private readonly EditorAccessor _editor;
    private readonly bool _selectResults;

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorServices"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the cores change.</param>
    /// <param name="selectResults">
    /// Whether the cores reset the selection and the tool action of the user, as the commands of the menu and the keys do (the portal command does). The agent leaves them alone (the default).
    /// </param>
    public SectorServices(EditorAccessor editor, bool selectResults = false)
    {
        _editor = editor;
        _selectResults = selectResults;
    }

    /// <summary>
    /// Creates the cores over an editor for the legacy commands, which have no container: they reset the selection as the commands of the menu and the keys do.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The cores.</returns>
    public static SectorServices For(Editor editor)
        => new(new EditorAccessor(() => editor), selectResults: true);

    private Level Level
        => _editor.Current.Level;

    // The option of the user that a raise of the whole face also moves the halves of split sectors that meet the sectors around them.
    private bool RaisesConnectedHalves
        => ((IEditorConfiguration)_editor.Current).Configuration.Editor_RaiseConnectedDiagonalHalves;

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

        TRVersion.Game version = Level.Settings.GameVersion;
        List<LevelTexture>? textures = arguments.Faces ? Level.Settings.Textures : null;
        var sectors = new List<SectorInfo>(width * depth);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                sectors.Add(Describe(room.Sectors[x, z], x, z, version, textures));
        }

        return new SectorsResult(arguments.Room, arguments.Area, sectors, QueryFingerprint.Of(sectors));
    }

    /// <inheritdoc />
    public SectorEditResult Raise(RaiseArguments arguments)
    {
        if (arguments.Amount == 0)
            throw new CommandInvalidArgumentsException("The amount must not be zero: a change of nothing would still be recorded as a step.");

        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        if (arguments.Halves is { } halves)
            region = WithHalves(region, halves, arguments, room);

        if (!arguments.Smooth && !SectorArrowEdit.NamesAnyCorner(room, region, arguments.Arrow, arguments.Part, arguments.OppositeDiagonal))
            throw new CommandRefusedException(NothingToMoveMessage(arguments.Part, arguments.OppositeDiagonal), PopupType.Info);

        EditorActions.EditSectorGeometry(room, region, arguments.Arrow, arguments.Part, arguments.Amount, arguments.Smooth, arguments.OppositeDiagonal, raiseConnectedHalves: RaisesConnectedHalves);

        return Result(arguments.Room, region, arguments.Cells) with { Halves = arguments.Halves };
    }

    /// <inheritdoc />
    public SectorEditResult Randomize(RandomizeArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        var random = arguments.Seed is { } seed ? new Random(seed) : new Random();
        float strength = ToStrength(arguments.Direction);
        int stepHeight = GetStepHeight(arguments.StepHeight);

        if (arguments.Sharp)
            EditorActions.SharpRandom(room, region, strength, ToPart(arguments.Surface), random, stepHeight);
        else
            EditorActions.SmoothRandom(room, region, strength, ToPart(arguments.Surface), random, stepHeight);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult Realign(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.RealignToStepHeight(room, region, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult ConvertToQuads(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.ConvertAreaToQuads(room, region, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult Smooth(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.SmoothArea(room, region, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult Average(SurfaceStepArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.AverageSectors(room, region, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult FlipSplit(FlipSplitArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        if (ToPart(arguments.Surface) == SectorVerticalPart.QA)
            EditorActions.FlipFloorSplit(room, region);
        else
            EditorActions.FlipCeilingSplit(room, region);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult GridWalls(GridWallsArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        if (arguments.Squares)
            EditorActions.GridWallsSquares(room, region, arguments.FiveDivisions);
        else
            EditorActions.GridWalls(room, region, arguments.FiveDivisions);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult Flatten(FlattenArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.FlattenRoomArea(room, region, null, ToPart(arguments.Surface) == SectorVerticalPart.WS, false, true);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult Reset(ResetGeometryArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.FlattenRoomArea(room, region, null, false, true, false);
        EditorActions.FlattenRoomArea(room, region, null, true, true, true, true);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult DetachHalves(DetachHalvesArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        SectorVerticalPart surface = ToPart(arguments.Surface);

        if (arguments.StepCorner is { } corner && corner is < SectorEdge.XnZp or > SectorEdge.XnZn)
            throw new CommandInvalidArgumentsException("The step corner must be xnZp, xpZp, xpZn or xnZn.");

        IReadOnlyList<SectorHalfArgument> changed = EditHalves(room, region, surface,
            sector => DiagonalHalves.CanDetach(sector, surface), sector => DiagonalHalves.Detach(sector, surface, arguments.StepCorner),
            $"No sector of the area has a {(surface == SectorVerticalPart.QA ? "floor" : "ceiling")} whose halves can be detached: they are detached already, or the sectors are walls, or a surface with no split has a portal.");

        return Result(arguments.Room, region, arguments.Cells) with { Halves = changed };
    }

    /// <inheritdoc />
    public SectorEditResult JoinHalves(JoinHalvesArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        SectorVerticalPart surface = ToPart(arguments.Surface);

        IReadOnlyList<SectorHalfArgument> changed = EditHalves(room, region, surface,
            sector => DiagonalHalves.CanJoin(sector, surface), sector => DiagonalHalves.Join(sector, surface),
            $"No sector of the area has a {(surface == SectorVerticalPart.QA ? "floor" : "ceiling")} with detached halves to join.");

        return Result(arguments.Room, region, arguments.Cells) with { Halves = changed };
    }

    /// <inheritdoc />
    public SectorEditResult AddPortal(AddPortalArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);

        if (room.CornerSelected(area))
            throw new CommandRefusedException(EditorActions.PortalCornerMessage, PopupType.Error);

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
            throw new CommandRefusedException(EditorActions.PortalNoCandidatesMessage, PopupType.Error);

        EditorActions.CreatePortal(room, area, candidates[0].Item1, candidates[0].Item2, _selectResults);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult SetKind(SetSectorKindArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        switch (arguments.Kind)
        {
            case SectorKind.Floor:
                EditorActions.SetFloor(room, region);
                break;

            case SectorKind.Ceiling:
                EditorActions.SetCeiling(room, region);
                break;

            case SectorKind.Wall:
                EditorActions.SetWall(room, region);
                break;

            default:
                throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.");
        }

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult SetFlag(SetSectorFlagArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);
        TRVersion.Game version = Level.Settings.GameVersion;

        if (arguments.Flag is SectorFlag.DeathLava or SectorFlag.DeathElectricity)
            throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} can be read with sectors.get, but the editor has no command that sets it.");

        (SectorFlags flag, bool supported, string feature) = MapFlag(arguments.Flag, version);

        if (!supported)
            throw new CommandRefusedException(feature + " is not supported in current game version.", PopupType.Info);

        EditorActions.ToggleSectorFlag(room, region, flag);

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult SetDiagonal(SetDiagonalArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        switch (arguments.Target)
        {
            case DiagonalTarget.FloorStep:
                EditorActions.SetDiagonalFloorSplit(room, region);
                break;

            case DiagonalTarget.CeilingStep:
                EditorActions.SetDiagonalCeilingSplit(room, region);
                break;

            case DiagonalTarget.Wall:
                EditorActions.SetDiagonalWall(room, region);
                break;

            default:
                throw new CommandInvalidArgumentsException($"The diagonal target {arguments.Target} is not known.");
        }

        return Result(arguments.Room, region, arguments.Cells);
    }

    /// <inheritdoc />
    public SectorEditResult ToggleForceFloorSolid(SectorAreaArguments arguments)
    {
        (Room room, SectorRegion region) = Resolve(arguments.Room, arguments.Area, arguments.Cells);

        EditorActions.ToggleForceFloorSolid(room, region);

        return Result(arguments.Room, region, arguments.Cells);
    }

    // The flag of the sector that a SectorFlag stands for, and whether the game version has it.
    private static (SectorFlags Flag, bool Supported, string Feature) MapFlag(SectorFlag flag, TRVersion.Game version)
        => flag switch
        {
            SectorFlag.Box => (SectorFlags.Box, true, string.Empty),
            SectorFlag.Death => (SectorFlags.DeathFire, true, string.Empty),
            SectorFlag.DeathLava => (SectorFlags.DeathLava, true, string.Empty),
            SectorFlag.DeathElectricity => (SectorFlags.DeathElectricity, true, string.Empty),
            SectorFlag.Monkeyswing => (SectorFlags.Monkey, version.SupportsMonkeySwing(), "Monkeyswing"),
            SectorFlag.ClimbNorth => (SectorFlags.ClimbPositiveZ, version.SupportsClimbing(), "Climbing"),
            SectorFlag.ClimbEast => (SectorFlags.ClimbPositiveX, version.SupportsClimbing(), "Climbing"),
            SectorFlag.ClimbSouth => (SectorFlags.ClimbNegativeZ, version.SupportsClimbing(), "Climbing"),
            SectorFlag.ClimbWest => (SectorFlags.ClimbNegativeX, version.SupportsClimbing(), "Climbing"),
            SectorFlag.NotWalkable => (SectorFlags.NotWalkableFloor, true, string.Empty),
            SectorFlag.Beetle => (SectorFlags.Beetle, version >= TRVersion.Game.TR3, "This flag"),
            SectorFlag.TriggerTriggerer => (SectorFlags.TriggerTriggerer, version >= TRVersion.Game.TR3, "This flag"),
            _ => throw new CommandInvalidArgumentsException($"The flag {flag} is not known.")
        };

    // The textures are the level textures when the faces were asked for, or null to leave the faces out.
    private static SectorInfo Describe(Sector sector, int x, int z, TRVersion.Game version, List<LevelTexture>? textures)
        => new(
            x,
            z,
            sector.Type,
            Heights(sector.Floor),
            Heights(sector.Ceiling),
            [.. sector.ExtraFloorSplits.Select(Heights)],
            [.. sector.ExtraCeilingSplits.Select(Heights)],
            [.. Enum.GetValues<SectorFlag>().Where(flag => sector.HasFlag(MapFlag(flag, version).Flag))],
            sector.ForceFloorSolid,
            textures is null ? null : Faces(sector, textures));

    private static SurfaceHeights Heights(SectorSurface surface)
    {
        SurfaceDiagonal diagonal = surface.SplitDirectionIsXEqualsZWithDiagonalSplit ? SurfaceDiagonal.XnZnToXpZp : SurfaceDiagonal.XpZnToXnZp;

        return new SurfaceHeights(surface.XnZn, surface.XpZn, surface.XpZp, surface.XnZp, surface.DiagonalSplit, diagonal);
    }

    private static SplitHeights Heights(SectorSplit split)
        => new(split.XnZn, split.XpZn, split.XpZp, split.XnZp);

    private static List<FaceTexture> Faces(Sector sector, List<LevelTexture> textures)
    {
        var faces = new List<FaceTexture>();

        foreach ((SectorFace face, TextureArea texture) in sector.GetFaceTextures().OrderBy(static pair => pair.Key))
        {
            if (texture == TextureArea.None)
                continue;

            bool invisible = texture.TextureIsInvisible;
            int index = texture.Texture is LevelTexture levelTexture ? textures.FindIndex(candidate => ReferenceEquals(candidate, levelTexture)) : -1;

            faces.Add(new FaceTexture(face, index >= 0 ? index : null, invisible, invisible ? null : TextureRect.From(texture.GetRect()), texture.BlendMode, texture.DoubleSided));
        }

        return faces;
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
    private IReadOnlyList<SectorHalfArgument> EditHalves(Room room, SectorRegion region, SectorVerticalPart surface, Func<Sector, bool> canEdit, Func<Sector, bool> edit, string refusal)
    {
        List<VectorInt2> sectors = [.. region.SectorsWidened().Where(position => canEdit(room.Sectors[position.X, position.Y]))];

        if (sectors.Count == 0)
            throw new CommandRefusedException(refusal, PopupType.Info);

        _editor.Current.UndoManager.PushGeometryChanged(room);

        var changed = new List<SectorHalfArgument>(sectors.Count);

        foreach (VectorInt2 position in sectors)
        {
            Sector sector = room.Sectors[position.X, position.Y];

            if (!edit(sector))
                continue;

            DiagonalSplit split = surface == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
            changed.Add(new SectorHalfArgument(position.X, position.Y, split.GetApex()));
        }

        EditorActions.SmartBuildGeometry(room, region.Bounds);
        return changed;
    }

    // Why a raise by an edge, corner or diagonal arrow moves nothing: on every sector the arrow names only corners of the half that the raise does not move. The keys for the diagonal
    // step are the oppositeDiagonal argument of the core.
    private static string NothingToMoveMessage(SectorVerticalPart part, bool oppositeDiagonal)
    {
        bool floor = part == SectorVerticalPart.QA;

        if (oppositeDiagonal)
        {
            return floor
                ? "The arrow names no corner of a step half of the floor here. Move the main halves with the keys that raise and lower the floor, or choose another arrow."
                : "The arrow names no corner of a step half of the ceiling here. Move the main halves with the keys that raise and lower the ceiling, or choose another arrow.";
        }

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
    private static SectorEditResult Result(int room, SectorRegion region, IReadOnlyList<SectorRect>? cells)
        => new(room, SectorRect.From(region.Bounds), region.IsWholeRectangle ? null : cells);

    private static int GetStepHeight(int? requested)
    {
        if (requested is not { } stepHeight)
            return DefaultStepHeight;

        return stepHeight > 0 ? stepHeight : throw new CommandInvalidArgumentsException($"The step height {stepHeight} must be greater than zero.");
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
