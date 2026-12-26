#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Texturing;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.LevelData.Texturing;
using static System.FormattableString;

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>
/// The Queries of the texturing assistant (<see cref="ITexturingAssistantServices"/>). The service reads the editor of the accessor when a query runs; it keeps only the tile analyses
/// of the texture pages (<see cref="TileAnalysisCache"/>), so a page is analyzed once until it is reloaded.
/// </summary>
/// <param name="editor">Gives the editor.</param>
/// <param name="levelInfo">Gives <c>textures.list</c>, whose fingerprint the tile analysis repeats.</param>
public sealed class TexturingAssistantServices(EditorAccessor editor, ILevelInfoServices levelInfo) : ITexturingAssistantServices
{
    /// <summary>The number of tiles that <c>textures.tiles</c> answers when the arguments do not say.</summary>
    public const int DefaultTiles = 16;

    /// <summary>The most tiles that <c>textures.tiles</c> answers.</summary>
    public const int MaxTiles = 64;

    /// <summary>The most joins with other tiles that <c>textures.tiles</c> answers per tile.</summary>
    public const int MaxJoins = 32;

    /// <summary>The number of findings that <c>textures.check</c> answers when the arguments do not say.</summary>
    public const int DefaultFindings = 32;

    /// <summary>The most findings that <c>textures.check</c> answers.</summary>
    public const int MaxFindings = 100;

    /// <summary>
    /// The most faces that one run of <c>textures.check</c> takes. The check runs on the thread of the user interface, and its time grows with the faces and with the edges where
    /// textures break: each such edge is read again in every turn and mirror of both faces. A level of broken edges throughout takes about a second for this many faces.
    /// </summary>
    public const int MaxFaces = 16000;

    private const float MinRatio = 1.1f;
    private const float MaxRatio = 100.0f;

    private readonly TileAnalysisCache _tiles = new();

    private Level Level
        => editor.Current.Level;

    /// <inheritdoc />
    public TextureTilesResult Tiles(TextureTilesArguments arguments)
    {
        LevelTexture texture = TextureLookup.GetLoaded(Level.Settings, arguments.Texture);

        if (arguments.MaxJoins is < 1 or > MaxJoins)
            throw new CommandInvalidArgumentsException($"Give maxJoins from 1 to {MaxJoins}; it is {arguments.MaxJoins}.");

        if (arguments.Tiles is null)
            AnswerPage.Check(arguments.Offset, arguments.Limit, MaxTiles);

        TileSizeEstimate size = arguments.TileSize is { } given ? new TileSizeEstimate(given, TileSizeSource.Given, 0.0) : _tiles.EstimateTileSize(texture);
        TextureTileGrid grid = TextureLookup.GetGrid(texture, size.TileSize);

        if (grid.Count == 0)
        {
            throw new CommandInvalidArgumentsException(
                $"Texture {arguments.Texture} has {texture.Image.Width} by {texture.Image.Height} pixels, smaller than one tile of {size.TileSize} pixels. Ask for smaller tiles.");
        }

        // The tiles are checked against the grid before the texture is analyzed, so a refused call does not pay for the analysis.
        (IReadOnlyList<int> indexes, int remaining) = SelectTiles(arguments, grid.Count);
        TextureTileAnalysis analysis = _tiles.Get(texture, size.TileSize);
        TileInfo[] tiles = [.. indexes.Select(index => Describe(analysis, index, arguments.Joins ? arguments.MaxJoins : null))];

        return new TextureTilesResult(
            arguments.Texture,
            TextureLookup.NameOf(texture),
            texture.Image.Width,
            texture.Image.Height,
            size.TileSize,
            size.Source,
            Math.Round(size.Contrast, 2),
            analysis.Grid.Columns,
            analysis.Grid.Rows,
            analysis.Grid.Count,
            analysis.Tiles.Count(static tile => tile.Blank),
            analysis.Grid.Count,
            arguments.Tiles is null ? arguments.Offset : 0,
            tiles,
            remaining,
            levelInfo.ListTextures().Fingerprint);
    }

    /// <inheritdoc />
    public TextureCheckResult Check(TextureCheckArguments arguments)
    {
        IReadOnlyList<(int Slot, Room Room)> rooms = SelectRooms(arguments.Room, arguments.Rooms);
        RectangleInt2? area = SelectArea(arguments.Area, rooms);
        TextureCheckOptions options = ToOptions(arguments);

        // The page is checked before the faces are, so a refused call does not pay for the check.
        AnswerPage.Check(arguments.Offset, arguments.Limit, MaxFindings);

        TexturedFace[] faces = [.. rooms.SelectMany(room => TexturedFaces.Of(room.Room, area))];

        if (faces.Length > MaxFaces)
            throw new CommandInvalidArgumentsException(TooManyFaces(rooms, area, faces.Length));

        TextureCheckReport report = TextureConsistencyCheck.Run(faces, options, texture => _tiles.EstimateTileSize(texture).TileSize);
        Dictionary<Room, int> slots = rooms.ToDictionary(static room => room.Room, static room => room.Slot);
        (IReadOnlyList<TextureFinding> page, int remaining) = AnswerPage.Take(report.Findings, arguments.Offset, arguments.Limit, MaxFindings);
        TextureFindingInfo[] findings = [.. page.Select(finding => Describe(finding, slots))];

        return new TextureCheckResult(
            [.. rooms.Select(static room => room.Slot)],
            report.Faces,
            report.Edges is { } edges ? new TextureEdgeSummary(edges.Count, edges.Seamless, edges.Uncompared, edges.InherentSeams, edges.OtherSeams) : null,
            new TextureFindingCounts(
                report.Findings.Count(static finding => finding.Kind == TextureFindingKind.Stretched),
                report.Findings.Count(static finding => finding.Kind == TextureFindingKind.Scale),
                report.Findings.Count(static finding => finding.Kind == TextureFindingKind.Turned),
                report.Findings.Count(static finding => finding.Kind == TextureFindingKind.Misaligned),
                report.Findings.Count(static finding => finding.IsBySlope)),
            report.Findings.Count,
            arguments.Offset,
            findings,
            remaining,
            Fingerprint(rooms, area));
    }

    private static (IReadOnlyList<int> Indexes, int Remaining) SelectTiles(TextureTilesArguments arguments, int count)
    {
        if (arguments.Tiles is { } listed)
        {
            if (listed.Count is 0 or > MaxTiles)
                throw new CommandInvalidArgumentsException($"Give from 1 to {MaxTiles} tiles; there are {listed.Count}.");

            foreach (int index in listed)
            {
                if (index < 0 || index >= count)
                    throw new CommandInvalidArgumentsException($"The texture has no tile {index}: it has {count} tiles, numbered from 0.");
            }

            return (listed, 0);
        }

        int first = Math.Min(count, arguments.Offset);
        int last = Math.Min(count, first + arguments.Limit);

        return ([.. Enumerable.Range(first, last - first)], count - last);
    }

    // Names the first of the rooms that one check takes, so the agent can check the level in groups of rooms.
    private static string TooManyFaces(IReadOnlyList<(int Slot, Room Room)> rooms, RectangleInt2? area, int total)
    {
        string message = Invariant($"The rooms have {total} textured faces, more than the {MaxFaces} that one check takes. Check fewer rooms at a time");
        var fitting = new List<int>();
        int faces = 0;

        foreach ((int slot, Room room) in rooms)
        {
            int count = TexturedFaces.Of(room, area).Count;

            if (faces + count > MaxFaces)
                break;

            fitting.Add(slot);
            faces += count;
        }

        return fitting.Count == 0
            ? message + Invariant($": room {rooms[0].Slot} alone has more; check it by areas.")
            : message + Invariant($": the first {fitting.Count} of them, rooms {string.Join(", ", fitting)}, have {faces}.");
    }

    private static TileInfo Describe(TextureTileAnalysis analysis, int index, int? maxJoins)
    {
        TileProfile tile = analysis.Tiles[index];
        IReadOnlyList<TileJoin>? joins = maxJoins is null ? null : analysis.GetJoins(index);

        return new TileInfo(
            index,
            index % analysis.Grid.Columns,
            index / analysis.Grid.Columns,
            new TextureRect(tile.Pixels.X0, tile.Pixels.Y0, tile.Pixels.X1, tile.Pixels.Y1),
            tile.Blank,
            tile.RepeatsAcross,
            tile.RepeatsDown,
            [.. tile.SelfJoins.Select(ToInfo)],
            joins is null ? null : [.. joins.Take(maxJoins ?? 0).Select(ToInfo)],
            joins is null ? 0 : Math.Max(0, joins.Count - (maxJoins ?? 0)));
    }

    private static TileJoinInfo ToInfo(TileJoin join)
        => new(join.Tile, join.Side, join.Orientation.QuarterTurns, join.Orientation.Mirror, Math.Round(join.Join.Difference, 1), Math.Round(join.Join.Typical, 1));

    private IReadOnlyList<(int Slot, Room Room)> SelectRooms(int? room, IReadOnlyList<int>? rooms)
    {
        if (RoomLookup.GetAsked(Level, room, rooms) is { } asked)
            return asked;

        var all = new List<(int Slot, Room Room)>();

        for (int slot = 0; slot < Level.Rooms.Length; slot++)
        {
            if (Level.Rooms[slot] is { } present)
                all.Add((slot, present));
        }

        return all;
    }

    private static RectangleInt2? SelectArea(SectorRect? area, IReadOnlyList<(int Slot, Room Room)> rooms)
    {
        if (area is null)
            return null;

        if (rooms.Count != 1)
            throw new CommandInvalidArgumentsException("An area belongs to one room: name it in room, or leave the area out.");

        return area.ToArea(rooms[0].Slot, rooms[0].Room);
    }

    private static TextureCheckOptions ToOptions(TextureCheckArguments arguments)
    {
        if (arguments.StretchRatio is < MinRatio or > MaxRatio || float.IsNaN(arguments.StretchRatio))
            throw new CommandInvalidArgumentsException($"Give stretchRatio from {MinRatio} to {MaxRatio}; it is {arguments.StretchRatio}.");

        if (arguments.ScaleRatio is < MinRatio or > MaxRatio || float.IsNaN(arguments.ScaleRatio))
            throw new CommandInvalidArgumentsException($"Give scaleRatio from {MinRatio} to {MaxRatio}; it is {arguments.ScaleRatio}.");

        if (arguments.Kinds is { Count: 0 })
            throw new CommandInvalidArgumentsException("Give at least one kind, or leave kinds out to look for all of them.");

        bool Wants(TextureFindingKind kind)
            => arguments.Kinds is null || arguments.Kinds.Contains(kind);

        return new TextureCheckOptions(
            Wants(TextureFindingKind.Stretched),
            Wants(TextureFindingKind.Scale),
            Wants(TextureFindingKind.Turned),
            Wants(TextureFindingKind.Misaligned),
            arguments.StretchRatio,
            arguments.ScaleRatio);
    }

    private TextureFindingInfo Describe(TextureFinding finding, Dictionary<Room, int> slots)
    {
        int texture = TextureLookup.IndexOf(Level.Settings, finding.Face.Texture);
        Rectangle2 bounds = finding.Face.GetTextureBounds();
        TextureFaceRef face = ToRef(finding.Face, slots);
        TextureFaceRef[] neighbors = [.. finding.Neighbors.Select(neighbor => ToRef(neighbor, slots))];
        double measure = Math.Round(finding.Measure, 1);
        double reference = Math.Round(finding.Reference, 1);

        return finding.Kind switch
        {
            TextureFindingKind.Stretched => new TextureFindingInfo(
                finding.Kind, face, texture, TextureRect.From(bounds), neighbors,
                Math.Round(finding.Measure / finding.Reference, 2), measure, reference, null, null, null, null,
                Invariant($"The face squeezes its texture: one sector of it shows {measure:0} pixels along one direction and {reference:0} along the other, {finding.Measure / finding.Reference:0.0} times as many. ")
                    + (finding.IsBySlope
                        ? "Only its slope does that: from above it shows the tile evenly, as the floors around it, and no other part of the tile is better. Leave it unless the slope looks wrong."
                        : "Texture it again with uvMode fit, or with a rectangle of the proportions of the face, unless the squeeze is meant."),
                finding.IsBySlope ? true : null),
            TextureFindingKind.Scale => new TextureFindingInfo(
                finding.Kind, face, texture, TextureRect.From(bounds), neighbors,
                null, measure, reference, null, null, null, null,
                Invariant($"The face shows {measure:0} pixels of its texture per sector where most faces with this texture show {reference:0}, so its texture looks {(finding.Measure < finding.Reference ? "larger" : "smaller")} than on the faces around. Texture it again with alignment perFace and a whole tile to match them, unless the size is meant.")),
            _ => new TextureFindingInfo(
                finding.Kind, face, texture, TextureRect.From(bounds), neighbors,
                null, null, null, Math.Round(finding.Measure, 1), finding.MeasureAfterFix is { } after ? Math.Round(after, 1) : null, reference,
                finding.Fix is { } fix ? ToInfo(fix, texture) : null,
                Advice(finding))
        };
    }

    private static TextureFixInfo ToInfo(TextureFaceFix fix, int texture)
    {
        SuggestedTexture? apply = texture >= 0 && fix.Placement is { } placement
            ? new SuggestedTexture(texture, TextureRect.From(placement.Area), placement.Orientation.QuarterTurns, placement.Orientation.Mirror)
            : null;

        return new TextureFixInfo(fix.Change?.Mirror, fix.Change?.QuarterTurns, apply, [.. fix.Uvs.Select(static uv => new TexturePoint(Round(uv.X), Round(uv.Y)))]);
    }

    private static string Advice(TextureFinding finding)
    {
        string where = finding.Neighbors.Count == 1 ? "the edge with its neighbor" : Invariant($"the edges with {finding.Neighbors.Count} neighbors");
        string jump = Invariant($"the color jump falls from {finding.Measure:0} to {finding.MeasureAfterFix ?? 0.0:0} where the texture steps about {finding.Reference:0} from pixel to pixel");

        if (finding.Kind == TextureFindingKind.Misaligned)
            return $"The texture breaks at {where} because the face shows it out of step: shown shifted to continue its neighbor, it runs on ({jump}). Apply fix.apply with textures.apply-faces and uvMode raw, unless the seam is meant.";

        TileOrientation change = finding.Fix?.Change ?? default;
        string turn = change.Mirror
            ? Invariant($"mirrored and then turned {change.QuarterTurns} times")
            : Invariant($"turned {change.QuarterTurns} times");

        return $"The texture breaks at {where}; with the texture of the face {turn} (as Mirror texture and Rotate texture of the editor do), it runs on ({jump}). Apply fix.apply with textures.apply-faces and uvMode raw, unless the seam is meant.";
    }

    private static TextureFaceRef ToRef(TexturedFace face, Dictionary<Room, int> slots)
        => new(slots.GetValueOrDefault(face.Room, -1), face.Identity.Position.X, face.Identity.Position.Y, face.Identity.Face);

    private static float Round(float value)
        => MathF.Round(value, 2);

    private string Fingerprint(IReadOnlyList<(int Slot, Room Room)> rooms, RectangleInt2? area)
        => QueryFingerprint.Of(rooms.Select(room => (room.Slot, FaceTextureSnapshot.Capture(room.Room, area ?? room.Room.LocalArea).Fingerprint(Level.Settings))).ToList());
}
