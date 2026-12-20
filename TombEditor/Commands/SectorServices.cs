#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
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

    private Level Level
        => _editor.Current.Level;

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

        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.EditSectorGeometry(room, area, arguments.Arrow, arguments.Part, arguments.Amount, arguments.Smooth, arguments.OppositeDiagonal);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Randomize(RandomizeArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);
        var random = arguments.Seed is { } seed ? new Random(seed) : new Random();
        float strength = ToStrength(arguments.Direction);
        int stepHeight = GetStepHeight(arguments.StepHeight);

        if (arguments.Sharp)
            EditorActions.SharpRandom(room, area, strength, ToPart(arguments.Surface), random, stepHeight);
        else
            EditorActions.SmoothRandom(room, area, strength, ToPart(arguments.Surface), random, stepHeight);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Realign(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.RealignToStepHeight(room, area, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult ConvertToQuads(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.ConvertAreaToQuads(room, area, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Smooth(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.SmoothArea(room, area, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Average(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.AverageSectors(room, area, ToPart(arguments.Surface), GetStepHeight(arguments.StepHeight));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult FlipSplit(FlipSplitArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        if (ToPart(arguments.Surface) == SectorVerticalPart.QA)
            EditorActions.FlipFloorSplit(room, area);
        else
            EditorActions.FlipCeilingSplit(room, area);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult GridWalls(GridWallsArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        if (arguments.Squares)
            EditorActions.GridWallsSquares(room, area, arguments.FiveDivisions);
        else
            EditorActions.GridWalls(room, area, arguments.FiveDivisions);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Flatten(FlattenArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.FlattenRoomArea(room, area, null, ToPart(arguments.Surface) == SectorVerticalPart.WS, false, true);

        return Result(arguments.Room, area);
    }

    /// <inheritdoc />
    public SectorEditResult Reset(ResetGeometryArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.FlattenRoomArea(room, area, null, false, true, false);
        EditorActions.FlattenRoomArea(room, area, null, true, true, true, true);

        return Result(arguments.Room, area);
    }

    /// <inheritdoc />
    public SectorEditResult AddPortal(AddPortalArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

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
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        switch (arguments.Kind)
        {
            case SectorKind.Floor:
                EditorActions.SetFloor(room, area);
                break;

            case SectorKind.Ceiling:
                EditorActions.SetCeiling(room, area);
                break;

            case SectorKind.Wall:
                EditorActions.SetWall(room, area);
                break;

            default:
                throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.");
        }

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult SetFlag(SetSectorFlagArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);
        TRVersion.Game version = Level.Settings.GameVersion;

        if (arguments.Flag is SectorFlag.DeathLava or SectorFlag.DeathElectricity)
            throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} can be read with sectors.get, but the editor has no command that sets it.");

        (SectorFlags flag, bool supported, string feature) = MapFlag(arguments.Flag, version);

        if (!supported)
            throw new CommandRefusedException(feature + " is not supported in current game version.", PopupType.Info);

        EditorActions.ToggleSectorFlag(room, area, flag);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult SetDiagonal(SetDiagonalArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        switch (arguments.Target)
        {
            case DiagonalTarget.FloorStep:
                EditorActions.SetDiagonalFloorSplit(room, area);
                break;

            case DiagonalTarget.CeilingStep:
                EditorActions.SetDiagonalCeilingSplit(room, area);
                break;

            case DiagonalTarget.Wall:
                EditorActions.SetDiagonalWall(room, area);
                break;

            default:
                throw new CommandInvalidArgumentsException($"The diagonal target {arguments.Target} is not known.");
        }

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult ToggleForceFloorSolid(SectorAreaArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.ToggleForceFloorSolid(room, area);

        return new SectorEditResult(arguments.Room, arguments.Area);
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

    private static SectorEditResult Result(int room, RectangleInt2 area)
        => new(room, SectorRect.From(area));

    private static int GetStepHeight(int? requested)
    {
        if (requested is not { } stepHeight)
            return DefaultStepHeight;

        return stepHeight > 0 ? stepHeight : throw new CommandInvalidArgumentsException($"The step height {stepHeight} must be greater than zero.");
    }

    // Without a rectangle the area is the whole room without its border sectors, which is what the flatten commands take when nothing is selected.
    private (Room Room, RectangleInt2 Area) Resolve(int slot, SectorRect? rectangle)
    {
        Room room = RoomLookup.Get(Level, slot);

        return (room, rectangle is null ? room.LocalArea.Inflate(-1) : rectangle.ToArea(slot, room));
    }
}
