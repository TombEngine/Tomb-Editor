#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombEditor.Commands.LevelInfo;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The cores of the Texturing group (<see cref="ITexturingServices"/>). The service belongs to one level session.
/// </summary>
/// <remarks>
/// <para>
/// The faces are textured through the texturing of the editor (<see cref="FaceTexturing"/>), so a face looks as it does when the user textures it: <c>perFace</c> is the Fill tool and
/// the Texture floor, Texture ceiling and Texture walls commands, <c>stretch</c> the Group tool. The UV fixer comes from the arguments instead of the toolbar, and the toast about a
/// double-sided texture on a face that is not a portal is left out.
/// </para>
/// <para>
/// The level textures and the animated texture sets change as the level settings window changes them: the settings are replaced by an edited copy in one undo step. A window
/// that lists the animated sets of the replaced settings closes, as it does after an undo of the settings.
/// </para>
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="userSettings">Gives the options of the user.</param>
/// <param name="levelInfo">Gives <c>textures.list</c>, whose fingerprint and entries the answers repeat.</param>
/// <param name="faceTexturing">Textures faces.</param>
/// <param name="textures">Adds, removes and replaces the textures of the level.</param>
public sealed class TexturingServices(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    IModeService modes,
    ISettings userSettings,
    ILevelInfoServices levelInfo,
    FaceTexturing faceTexturing,
    LevelTextureFiles textures)
    : ITexturingServices
{
    /// <summary>The most faces that an answer lists.</summary>
    public const int MaxListedFaces = 64;

    /// <summary>The most faces that <c>textures.apply-faces</c> takes.</summary>
    public const int MaxFaces = 256;

    /// <summary>The most files that <c>textures.load</c> takes.</summary>
    public const int MaxLoadedFiles = 16;

    /// <summary>The most squares of 64 pixels that <c>textures.get-tile-maps</c> reads, those of a texture of 2048 by 2048 pixels.</summary>
    public const int MaxReadSquares = 1024;

    private const int MaxSheetCell = 128;
    private const int MaxAlikeTriangles = 32;

    private static readonly Direction[] s_wallDirections = [Direction.PositiveZ, Direction.NegativeZ, Direction.PositiveX, Direction.NegativeX, Direction.Diagonal];

    private Level Level
        => session.Level;

    /// <inheritdoc />
    public TexturePicture<TexturePreviewResult> Preview(TexturePreviewArguments arguments)
    {
        LevelTexture texture = TextureLookup.GetLoaded(Level.Settings, arguments.Texture);

        if (arguments.Size is < TexturePreviewImages.MinEdge or > TexturePreviewImages.MaxEdge)
            throw new CommandInvalidArgumentsException($"The size {arguments.Size} is not from {TexturePreviewImages.MinEdge} to {TexturePreviewImages.MaxEdge} pixels.");

        Rectangle2 area = TextureLookup.GetPixels(texture, arguments.Texture, arguments.Tile, arguments.TileSize, arguments.Area);

        // A rectangle of partial pixels is widened to whole pixels, inside the image.
        var pixels = new RectangleInt2(
            (int)Math.Floor(area.Start.X),
            (int)Math.Floor(area.Start.Y),
            Math.Min(texture.Image.Width, (int)Math.Ceiling(area.End.X)),
            Math.Min(texture.Image.Height, (int)Math.Ceiling(area.End.Y)));

        ImageC picture = TexturePreviewImages.Cut(texture.Image, pixels, arguments.Size);
        string name = $"texture{arguments.Texture}-{(arguments.Tile is { } tile ? "tile" + tile : $"{pixels.X0}x{pixels.Y0}")}.png";

        var result = new TexturePreviewResult(
            arguments.Texture,
            TextureLookup.NameOf(texture),
            arguments.Tile,
            new TextureRect(pixels.X0, pixels.Y0, pixels.X1, pixels.Y1),
            picture.Width,
            picture.Height,
            TexturePreviewImages.IsBlank(texture.Image, pixels),
            name,
            levelInfo.ListTextures().Fingerprint);

        return new TexturePicture<TexturePreviewResult>(result, name, ToPng(picture));
    }

    /// <inheritdoc />
    public TexturePicture<TextureSheetResult> Sheet(TextureSheetArguments arguments)
    {
        LevelTexture texture = TextureLookup.GetLoaded(Level.Settings, arguments.Texture);
        TextureTileGrid grid = TextureLookup.GetGrid(texture, arguments.TileSize);

        if (arguments.CellSize is < TexturePreviewImages.MinEdge or > MaxSheetCell)
            throw new CommandInvalidArgumentsException($"The cell size {arguments.CellSize} is not from {TexturePreviewImages.MinEdge} to {MaxSheetCell} pixels.");

        if (grid.Count == 0)
        {
            throw new CommandInvalidArgumentsException(
                $"Texture {arguments.Texture} has {texture.Image.Width} by {texture.Image.Height} pixels, smaller than one tile of {arguments.TileSize} pixels. Ask for smaller tiles.");
        }

        int pageCount = TexturePreviewImages.CountPages(grid);

        if (arguments.Page < 0 || arguments.Page >= pageCount)
            throw new CommandInvalidArgumentsException($"Texture {arguments.Texture} has {pageCount} pages of tiles of {arguments.TileSize} pixels, numbered from 0.");

        TextureSheet sheet = TexturePreviewImages.CreateSheet(texture.Image, grid, arguments.Page, arguments.CellSize);
        string name = $"texture{arguments.Texture}-sheet{arguments.TileSize}-page{arguments.Page}.png";

        var result = new TextureSheetResult(
            arguments.Texture,
            TextureLookup.NameOf(texture),
            arguments.TileSize,
            grid.Columns,
            grid.Rows,
            sheet.Page,
            sheet.PageCount,
            sheet.Columns,
            sheet.Rows,
            [.. sheet.Tiles.Select(static tile => new SheetTileInfo(tile.Index, tile.Column, tile.Row, ToRect(tile.Pixels), tile.Blank))],
            name,
            levelInfo.ListTextures().Fingerprint);

        return new TexturePicture<TextureSheetResult>(result, name, ToPng(sheet.Image));
    }

    /// <inheritdoc />
    public TexturingResult Apply(ApplyTextureArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area?.ToArea(arguments.Room, room) ?? room.LocalArea;
        FaceRule rule = ToRule(arguments.Faces);
        bool stretchWalls = arguments.Alignment == TextureAlignment.Stretch && rule.Surfaces.HasFlag(FaceSurfaces.Wall);

        if (stretchWalls && (arguments.Faces.WallParts is not null || arguments.Faces.WallSides is not null))
            throw new CommandInvalidArgumentsException("A texture stretched over the walls covers every wall of the area: leave wallParts and wallSides out, or use perFace.");

        TextureArea texture = TextureLookup.Resolve(Level.Settings, arguments.Texture);
        var options = new FaceTexturingOptions(arguments.UvMode == TextureUvMode.Fit, WarnAboutAttributes: false);
        IReadOnlyList<SectorFaceIdentity> faces = FaceSelector.Select(room, area, rule);

        if (arguments.Alignment == TextureAlignment.PerFace)
            return WithAlikeTriangles(Texture(arguments.Room, room, area, faces, texture, options), room, faces);

        SectorFaceIdentity[] surfaces = [.. faces.Where(static face => !face.Face.IsWall())];
        int walls = stretchWalls ? CountStretchedWalls(room, area) : 0;

        TexturingResult result = Texture(arguments.Room, room, area, surfaces.Length + walls, texture, () =>
        {
            foreach (SectorFaceIdentity face in surfaces)
                ApplyStretched(room, area, face, texture, options);

            if (!stretchWalls)
                return;

            var selection = new SectorSelection { Region = area };

            foreach (Direction direction in s_wallDirections)
                faceTexturing.TexturizeGroup(room, selection, selection, texture, SectorFaceExtensions.GetMiddleFace(direction), false, true, disableUndo: true, options);
        });

        return WithAlikeTriangles(result, room, surfaces);
    }

    /// <inheritdoc />
    public TexturingResult ApplyFaces(ApplyFaceTexturesArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);

        if (arguments.Faces.Count == 0 || arguments.Faces.Count > MaxFaces)
            throw new CommandInvalidArgumentsException($"Give from 1 to {MaxFaces} faces; there are {arguments.Faces.Count}.");

        (SectorFaceIdentity[] faces, SectorFaceIdentity[] undrawn) = DrawnFaces(arguments.Room, room, arguments.Faces);
        TextureArea texture = TextureLookup.Resolve(Level.Settings, arguments.Texture);
        var options = new FaceTexturingOptions(arguments.UvMode == TextureUvMode.Fit, WarnAboutAttributes: false);
        var area = new RectangleInt2(
            faces.Min(static face => face.Position.X),
            faces.Min(static face => face.Position.Y),
            faces.Max(static face => face.Position.X),
            faces.Max(static face => face.Position.Y));

        TexturingResult result = Texture(arguments.Room, room, area, faces, texture, options);

        return undrawn.Length == 0 ? result : result with { Skipped = [.. undrawn.Select(static face => new FaceAddress(face.Position.X, face.Position.Y, face.Face))] };
    }

    /// <inheritdoc />
    public TexturingResult Clear(ClearTexturesArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area?.ToArea(arguments.Room, room) ?? room.LocalArea;
        IReadOnlyList<SectorFaceIdentity> faces = FaceSelector.Select(room, area, ToRule(arguments.Faces));

        return Texture(arguments.Room, room, area, faces, TextureArea.None, new FaceTexturingOptions(UvFixer: true, WarnAboutAttributes: false));
    }

    /// <inheritdoc />
    public CopyTexturingResult CopyRoom(CopyRoomTexturingArguments arguments)
    {
        Room source = RoomLookup.Get(Level, arguments.SourceRoom);
        Room target = RoomLookup.Get(Level, arguments.TargetRoom);
        RectangleInt2 sourceArea = arguments.SourceArea?.ToArea(arguments.SourceRoom, source) ?? source.LocalArea;
        var origin = new VectorInt2(arguments.TargetX ?? sourceArea.X0, arguments.TargetZ ?? sourceArea.Y0);
        var targetArea = new RectangleInt2(origin.X, origin.Y, origin.X + sourceArea.X1 - sourceArea.X0, origin.Y + sourceArea.Y1 - sourceArea.Y0);

        if (targetArea.X0 < 0 || targetArea.Y0 < 0 || targetArea.X1 >= target.NumXSectors || targetArea.Y1 >= target.NumZSectors)
        {
            throw new CommandInvalidArgumentsException(
                $"The copy lands on the sectors ({targetArea.X0}, {targetArea.Y0})-({targetArea.X1}, {targetArea.Y1}), which are not inside room {arguments.TargetRoom}: it has the sectors (0, 0)-({target.NumXSectors - 1}, {target.NumZSectors - 1}). Give a smaller source area or another target corner.");
        }

        RoomTextureCopyPlan plan = RoomTextureCopy.Plan(source, sourceArea, target, origin);
        FaceTextureSnapshot before = FaceTextureSnapshot.Capture(target, targetArea);
        bool changes = plan.Writes.Any(write => target.Sectors[write.Face.Position.X, write.Face.Position.Y].GetFaceTexture(write.Face.Face) != write.Texture);

        if (changes)
        {
            history.PushGeometryChanged(target);
            RoomTextureCopy.Apply(target, plan);
            document.AnnounceRoomTextureChange(target);
        }

        FaceTextureSnapshot after = FaceTextureSnapshot.Capture(target, targetArea);
        IReadOnlyList<SectorFaceIdentity> changed = before.ChangedIn(after);
        (IReadOnlyList<FaceAddress> listed, int more) = FaceTextureSnapshot.List(changed, MaxListedFaces);

        return new CopyTexturingResult(
            arguments.SourceRoom,
            SectorRect.From(sourceArea),
            arguments.TargetRoom,
            SectorRect.From(targetArea),
            changed.Count,
            plan.Skipped,
            listed,
            more,
            after.Fingerprint(Level.Settings));
    }

    /// <inheritdoc />
    public LoadTexturesResult Load(LoadTexturesArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        if (arguments.Paths.Count == 0 || arguments.Paths.Count > MaxLoadedFiles)
            throw new CommandInvalidArgumentsException($"Give from 1 to {MaxLoadedFiles} files; there are {arguments.Paths.Count}.");

        string[] paths = [.. arguments.Paths.Select(path => CommandResources.FullPathOf(settings, path))];
        CheckNotLoaded(settings, paths);

        // The textures keep paths relative to the level folder, as the Load texture dialog stores them, so they still load when the project folder moves.
        LevelTexture[] loaded = [.. paths.Select(path => new LevelTexture(settings, settings.MakeRelative(path, VariableType.LevelDirectory)))];
        string[] failures = [.. paths.Zip(loaded).Where(static pair => pair.Second.LoadException is not null).Select(static pair => $"{pair.First}: {pair.Second.LoadException?.Message}")];

        if (failures.Length > 0)
            throw new CommandRefusedException("No texture was loaded, because these files could not be read: " + string.Join("; ", failures), PopupType.Warning);

        CommandResources.EnsureNoChangePending(history);

        using (history.BeginResourceChange(changed => changed.Textures.AddRange(loaded)))
        {
            settings.Textures.AddRange(loaded);
            document.AnnounceLoadedTexturesChange();
        }

        TextureListResult list = levelInfo.ListTextures();

        return new LoadTexturesResult([.. loaded.Select(texture => list.Textures[settings.Textures.IndexOf(texture)])], list.Fingerprint);
    }

    /// <inheritdoc />
    public RemoveTextureResult Remove(RemoveTextureArguments arguments)
    {
        CheckFingerprint(arguments.Fingerprint);

        LevelTexture texture = TextureLookup.Get(Level.Settings, arguments.Texture);
        string name = TextureLookup.NameOf(texture);
        int faces = Level.ExistingRooms.Sum(room => room.Sectors.Cast<Sector>().Sum(sector => sector.GetFaceTextures().Values.Count(area => area.Texture == texture)));
        int frames = Level.Settings.AnimatedTextureSets.Sum(set => set.Frames.Count(frame => frame.Texture == texture));

        CommandResources.EnsureNoChangePending(history);
        textures.Remove(texture);

        return new RemoveTextureResult(name, faces, frames, levelInfo.ListTextures().Fingerprint);
    }

    /// <inheritdoc />
    public ReplaceTextureResult Replace(ReplaceTextureArguments arguments)
    {
        Level level = Level;
        LevelSettings settings = level.Settings;
        TextureRegion from = arguments.From ?? throw new CommandInvalidArgumentsException("Give from: the area of a texture to replace.");
        LevelTexture source = TextureLookup.GetLoaded(settings, from.Texture);
        Rectangle2 sourceArea = TextureLookup.GetPixels(source, from.Texture, from.Tile, from.TileSize, from.Area);
        LevelTexture? destination = null;
        Rectangle2 destinationArea = sourceArea;
        float scale = 1.0f;

        if (arguments.To is { } to)
        {
            destination = TextureLookup.GetLoaded(settings, to.Texture);
            destinationArea = TextureLookup.GetPixels(destination, to.Texture, to.Tile, to.TileSize, to.Area);
            scale = destinationArea.Width / sourceArea.Width;

            if (MathF.Abs(destinationArea.Height / sourceArea.Height - scale) > 0.001f)
            {
                throw new CommandInvalidArgumentsException(
                    $"to is {destinationArea.Width} by {destinationArea.Height} pixels and from {sourceArea.Width} by {sourceArea.Height}: it must be scaled by the same factor across and down.");
            }

            if (destination == source && destinationArea.Start == sourceArea.Start && scale == 1.0f)
                throw new CommandInvalidArgumentsException("from and to are the same area of the same texture.");
        }

        (int Slot, Room Room)[] rooms = arguments.Rooms is { } slots
            ? [.. slots.Distinct().Select(slot => (slot, RoomLookup.Get(level, slot)))]
            : [.. level.Rooms.Select(static (room, slot) => (slot, room)).Where(static entry => entry.room is not null).Select(static entry => (entry.slot, entry.room!))];

        var remap = new TextureAreaRemap(source, sourceArea, destination, destinationArea.Start, scale);
        (int Slot, Room Room)[] changedRooms = [.. rooms.Where(entry => remap.CountIn(entry.Room) > 0)];
        int frameCount = arguments.AnimatedSets ? settings.AnimatedTextureSets.Sum(set => set.Frames.Count(remap.Matches)) : 0;

        if (changedRooms.Length > 0 || frameCount > 0)
            CommandResources.EnsureNoChangePending(history);

        // The rooms are captured before they change; the moved frames of the animated sets are part of the same undo step.
        UndoRedoInstance[] geometry = [.. changedRooms.Select(entry => (UndoRedoInstance)new GeometryUndoInstance(history, entry.Room))];
        var counts = new List<RoomFaceCount>(changedRooms.Length);

        foreach ((int slot, Room room) in changedRooms)
            counts.Add(new RoomFaceCount(slot, remap.ApplyTo(room)));

        if (frameCount > 0)
        {
            LevelSettings replacement = settings.Clone();

            remap.ApplyTo(replacement.AnimatedTextureSets);
            history.UpdateLevelSettingsWithUndo(replacement, geometry);
        }
        else if (geometry.Length > 0)
        {
            history.Push([.. geometry]);
        }

        foreach ((_, Room room) in changedRooms)
        {
            room.Rebuild(modes.ShouldRelight(), userSettings.Get(Settings.ViewportSettings.HighQualityLightPreview));
            document.AnnounceRoomTextureChange(room);
        }

        TextureRect? answered = destination is null ? null : new TextureRect(destinationArea.X0, destinationArea.Y0, destinationArea.X1, destinationArea.Y1);

        return new ReplaceTextureResult(counts.Sum(static count => count.Faces), counts, frameCount, answered, levelInfo.ListTextures().Fingerprint);
    }

    /// <inheritdoc />
    public AnimatedSetResult AddAnimatedSet(AddAnimatedSetArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        CheckType(settings, arguments.Type);

        var set = new AnimatedTextureSet
        {
            Name = string.IsNullOrEmpty(arguments.Name) ? null : arguments.Name,
            AnimationType = arguments.Type,
            Frames = ToFrames(settings, arguments.Frames)
        };

        SetSpeeds(set, arguments.Fps, arguments.UvRotate, arguments.TenUvRotateDirection, arguments.TenUvRotateSpeed);

        LevelSettings replacement = settings.Clone();
        replacement.AnimatedTextureSets.Add(set);

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

        TextureListResult list = levelInfo.ListTextures();

        return new AnimatedSetResult(list.AnimatedSets[^1], list.Fingerprint);
    }

    /// <inheritdoc />
    public AnimatedSetResult EditAnimatedSet(EditAnimatedSetArguments arguments)
    {
        CheckFingerprint(arguments.Fingerprint);

        LevelSettings settings = Level.Settings;
        int index = CheckSet(settings, arguments.Set);

        if (arguments.Type is { } type)
            CheckType(settings, type);

        List<AnimatedTextureFrame>? frames = arguments.Frames is null ? null : ToFrames(settings, arguments.Frames);
        LevelSettings replacement = settings.Clone();
        AnimatedTextureSet set = replacement.AnimatedTextureSets[index];

        if (arguments.Name is not null)
            set.Name = arguments.Name.Length == 0 ? null : arguments.Name;

        if (arguments.Type is { } newType)
            set.AnimationType = newType;

        if (frames is not null)
            set.Frames = frames;

        SetSpeeds(set, arguments.Fps, arguments.UvRotate, arguments.TenUvRotateDirection, arguments.TenUvRotateSpeed);

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

        TextureListResult list = levelInfo.ListTextures();

        return new AnimatedSetResult(list.AnimatedSets[index], list.Fingerprint);
    }

    /// <inheritdoc />
    public RemoveAnimatedSetResult RemoveAnimatedSet(RemoveAnimatedSetArguments arguments)
    {
        CheckFingerprint(arguments.Fingerprint);

        LevelSettings settings = Level.Settings;
        int index = CheckSet(settings, arguments.Set);
        AnimatedSetInfo removed = levelInfo.ListTextures().AnimatedSets[index];
        LevelSettings replacement = settings.Clone();

        replacement.AnimatedTextureSets.RemoveAt(index);

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

        return new RemoveAnimatedSetResult(removed, levelInfo.ListTextures().Fingerprint);
    }

    /// <inheritdoc />
    public TileMapsResult GetTileMaps(GetTileMapsArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        LevelTexture texture = TextureLookup.GetLoaded(settings, arguments.Texture);
        var region = new TextureRegion(arguments.Texture, Area: arguments.Area ?? new TextureRect(0, 0, texture.Image.Width, texture.Image.Height));
        (_, RectangleInt2 pixels, TextureTileRange tiles) = GetTileArea(settings, region, LevelTexture.FootStepSoundGranularity, static loaded => (loaded.FootStepSoundWidth, loaded.FootStepSoundHeight));
        int squares = CountOf(tiles);

        if (squares > MaxReadSquares)
        {
            throw new CommandInvalidArgumentsException(
                $"The area holds {squares} squares of 64 pixels, more than the {MaxReadSquares} that one answer reads: give an area of texture {arguments.Texture} with fewer squares and read the rest in a second call.");
        }

        string? bumpFile = string.IsNullOrEmpty(texture.BumpPath) ? null : settings.MakeAbsolute(texture.BumpPath);
        IReadOnlyList<IReadOnlyList<BumpMappingLevel>>? bumpLevels = null;

        if (settings.Engine.Textures.HasBumpMaps && bumpFile is null)
        {
            (_, _, TextureTileRange bumpTiles) = GetTileArea(settings, region, LevelTexture.BumpMappingGranularity, static loaded => (loaded.BumpMappingWidth, loaded.BumpMappingHeight));
            bumpLevels = TextureTileMaps.GetBumpMappingLevels(texture, bumpTiles);
        }

        return new TileMapsResult(
            arguments.Texture,
            ToRect(pixels),
            tiles.XMax - tiles.XMin,
            tiles.YMax - tiles.YMin,
            settings.Engine.Textures.HasFootStepSounds ? TextureTileMaps.GetFootStepSounds(texture, tiles) : null,
            bumpLevels,
            bumpFile,
            levelInfo.ListTextures().Fingerprint);
    }

    /// <inheritdoc />
    public SetFootstepResult SetFootstep(SetFootstepArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        TRVersion.Game version = settings.GameVersion;

        if (!settings.Engine.Textures.HasFootStepSounds)
            throw new CommandRefusedException($"{version} levels have no footstep sounds of textures; they start with TR3.", PopupType.Info);

        // The schema lists count, the end of the enumeration, among the sounds; it is no sound in any version.
        if (!EngineSpec.Of(TRVersion.Game.TombEngine).Textures.FootStepSounds.Contains(arguments.Sound))
        {
            throw new CommandInvalidArgumentsException(
                $"{EnumNames.Of(arguments.Sound)} is not a footstep sound; {version} levels have {string.Join(", ", settings.Engine.Textures.FootStepSounds.Select(EnumNames.Of))}.");
        }

        if (!settings.Engine.Textures.FootStepSounds.Contains(arguments.Sound))
        {
            string sound = EnumNames.Of(arguments.Sound);
            string last = EnumNames.Of(settings.Engine.Textures.LastFootStepSound);

            throw new CommandRefusedException(
                arguments.Sound > TextureFootStep.Type.Custom2
                    ? $"The footstep sound {sound} is for Tomb Engine levels only; {version} levels have the sounds up to {last}."
                    : $"{version} levels do not have the footstep sound {sound}; they have the sounds up to {last}.",
                PopupType.Info);
        }

        (int index, RectangleInt2 pixels, TextureTileRange tiles) = GetTileArea(settings, arguments.Area, LevelTexture.FootStepSoundGranularity, static texture => (texture.FootStepSoundWidth, texture.FootStepSoundHeight));
        LevelSettings replacement = settings.Clone();
        LevelTexture texture = replacement.Textures[index];

        texture.DetachTileMaps();
        int changed = TextureTileMaps.SetFootStepSounds(texture, tiles, arguments.Sound);

        if (changed > 0)
        {
            CommandResources.EnsureNoChangePending(history);
            history.UpdateLevelSettingsWithUndo(replacement);
            document.AnnounceTextureSoundsChange();
        }

        return new SetFootstepResult(index, ToRect(pixels), arguments.Sound, CountOf(tiles), changed, levelInfo.ListTextures().Fingerprint);
    }

    /// <inheritdoc />
    public SetBumpResult SetBump(SetBumpArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        TRVersion.Game version = settings.GameVersion;

        if (!settings.Engine.Textures.HasBumpMaps)
            throw new CommandRefusedException($"{version} levels have no bump maps; only TR4, TRNG and Tomb Engine levels have them.", PopupType.Info);

        if (!Enum.IsDefined(arguments.Level))
            throw new CommandInvalidArgumentsException($"The bump level {(int)arguments.Level} is not none, level1, level2 or level3.");

        (int index, RectangleInt2 pixels, TextureTileRange tiles) = GetTileArea(settings, arguments.Area, LevelTexture.BumpMappingGranularity, static texture => (texture.BumpMappingWidth, texture.BumpMappingHeight));

        if (!string.IsNullOrEmpty(settings.Textures[index].BumpPath))
        {
            throw new CommandRefusedException(
                $"Texture {index} uses the custom bump map file '{settings.MakeAbsolute(settings.Textures[index].BumpPath)}', so its squares have no bump levels; remove the file in the Bump maps window first.",
                PopupType.Info);
        }

        LevelSettings replacement = settings.Clone();
        LevelTexture texture = replacement.Textures[index];

        texture.DetachTileMaps();
        int changed = TextureTileMaps.SetBumpMappingLevels(texture, tiles, arguments.Level);

        if (changed > 0)
        {
            CommandResources.EnsureNoChangePending(history);
            history.UpdateLevelSettingsWithUndo(replacement);
            document.AnnounceBumpmapsChange();
        }

        return new SetBumpResult(index, ToRect(pixels), arguments.Level, CountOf(tiles), changed, levelInfo.ListTextures().Fingerprint);
    }

    // The windows snap their selection to squares of 64 pixels; an area off that grid is refused rather than widened, so the answer never covers more than was asked.
    private static (int Index, RectangleInt2 Pixels, TextureTileRange Tiles) GetTileArea(LevelSettings settings, TextureRegion region, float granularity, Func<LevelTexture, (int Columns, int Rows)> getMapSize)
    {
        LevelTexture texture = TextureLookup.GetLoaded(settings, region.Texture);
        Rectangle2 area = TextureLookup.GetPixels(texture, region.Texture, region.Tile, region.TileSize, region.Area);
        int width = texture.Image.Width;
        int height = texture.Image.Height;
        int square = (int)granularity;

        bool OnGrid(float edge, int limit)
            => edge == MathF.Floor(edge) && ((int)edge % square == 0 || (int)edge == limit);

        if (!OnGrid(area.Start.X, width) || !OnGrid(area.Start.Y, height) || !OnGrid(area.End.X, width) || !OnGrid(area.End.Y, height))
        {
            throw new CommandInvalidArgumentsException(
                $"The area ({area.Start.X}, {area.Start.Y})-({area.End.X}, {area.End.Y}) of texture {region.Texture} is not on the grid of squares of {square} pixels: give edges that are multiples of {square} or the edges of the texture ({width} by {height} pixels).");
        }

        var pixels = new RectangleInt2((int)area.Start.X, (int)area.Start.Y, (int)area.End.X, (int)area.End.Y);
        var tiles = new TextureTileRange(
            pixels.X0 / square,
            (pixels.X1 + square - 1) / square,
            pixels.Y0 / square,
            (pixels.Y1 + square - 1) / square);

        (int columns, int rows) = getMapSize(texture);

        if (tiles.XMax > columns || tiles.YMax > rows)
            throw new CommandRefusedException($"The squares of texture {region.Texture} are not ready; reload the texture and try again.", PopupType.Warning);

        return (region.Texture, pixels, tiles);
    }

    private static int CountOf(TextureTileRange tiles)
        => (tiles.XMax - tiles.XMin) * (tiles.YMax - tiles.YMin);

    // Textures each face as the Fill tool does: the whole texture on every face, mirrored first on a ceiling as Texture ceiling mirrors it.
    private TexturingResult Texture(int slot, Room room, RectangleInt2 area, IReadOnlyList<SectorFaceIdentity> faces, TextureArea texture, FaceTexturingOptions options)
    {
        return Texture(slot, room, area, faces.Count, texture, () =>
        {
            foreach (SectorFaceIdentity face in faces)
            {
                TextureArea faceTexture = texture;

                faceTexture.ParentArea = new Rectangle2();

                if (face.Face.IsCeiling())
                    faceTexture.Mirror();

                faceTexturing.ApplyTextureToFace(room, face.Position, face.Face, faceTexture, options: options);
            }
        });
    }

    // Runs a texturing of an area as one undo step, and answers the faces that it changed.
    private TexturingResult Texture(int slot, Room room, RectangleInt2 area, int matched, TextureArea texture, Action apply)
    {
        FaceTextureSnapshot before = FaceTextureSnapshot.Capture(room, area);
        bool wasOutside = room.Properties.FlagHorizon;

        if (matched > 0)
        {
            faceTexturing.PushTextureUndo(room, texture);
            apply();
            document.AnnounceRoomTextureChange(room);
        }

        FaceTextureSnapshot after = FaceTextureSnapshot.Capture(room, area);
        IReadOnlyList<SectorFaceIdentity> changed = before.ChangedIn(after);
        (IReadOnlyList<FaceAddress> listed, int more) = FaceTextureSnapshot.List(changed, MaxListedFaces);

        return new TexturingResult(slot, SectorRect.From(area), matched, changed.Count, listed, more, !wasOutside && room.Properties.FlagHorizon, after.Fingerprint(Level.Settings));
    }

    // Adds the floors and the ceilings that took the texture on both triangles although the triangles are not alike. Where the room draws both as one square, its first face alone counts.
    private static TexturingResult WithAlikeTriangles(TexturingResult result, Room room, IReadOnlyList<SectorFaceIdentity> faces)
    {
        var taken = faces.ToHashSet();
        var alike = new List<AlikeTriangles>();

        foreach (SectorFaceIdentity face in faces.Where(static face => face.Face is SectorFace.Floor or SectorFace.Ceiling))
        {
            (int x, int z) = (face.Position.X, face.Position.Y);

            if (SurfaceTriangles.Of(room, x, z, face.Face == SectorFace.Floor) is not { Difference: not (TriangleDifference.None or TriangleDifference.Wall) } triangles)
                continue;

            if (triangles.IsOneFace || taken.Contains(new SectorFaceIdentity(x, z, triangles.Second.Face)))
                alike.Add(new AlikeTriangles(x, z, triangles));
        }

        if (alike.Count == 0)
            return result;

        return result with
        {
            AlikeTriangles = [.. alike.OrderBy(static sector => sector.Triangles.Difference).Take(MaxAlikeTriangles)],
            MoreAlikeTriangles = Math.Max(0, alike.Count - MaxAlikeTriangles)
        };
    }

    // Textures a floor or ceiling face with its part of the texture, as the Group tool does.
    private void ApplyStretched(Room room, RectangleInt2 area, SectorFaceIdentity face, TextureArea texture, FaceTexturingOptions options)
    {
        bool ceiling = face.Face.IsCeiling();
        TextureArea spread = texture;

        if (ceiling)
            spread.Mirror();

        faceTexturing.ApplyTextureToFace(room, face.Position, face.Face, TextureSpan.ForSector(spread, area, face.Position), autocorrectCeiling: !ceiling, options);
    }

    // The wall faces that the Group tool stretches a texture over on one side of an area: every wall face of a wall sector, and the middle face of a floor sector.
    private static int CountStretchedWalls(Room room, RectangleInt2 area)
    {
        IReadOnlyList<SectorFaceIdentity> walls = FaceSelector.Select(room, area, new FaceRule(FaceSurfaces.Wall));

        return walls.Count(face => room.Sectors[face.Position.X, face.Position.Y].IsAnyWall || face.Face.IsMiddleWall());
    }

    private static FaceRule ToRule(TextureFaceRule faces)
    {
        FaceSurfaces surfaces = faces.Surfaces.Aggregate(FaceSurfaces.None, static (all, surface) => all | ToSurfaces(surface));

        if (surfaces == FaceSurfaces.None)
            throw new CommandInvalidArgumentsException("Name the kinds of faces in surfaces: floor, ceiling, wall or all.");

        WallParts parts = faces.WallParts is null ? WallParts.All : faces.WallParts.Aggregate(WallParts.None, static (all, part) => all | ToParts(part));
        WallSides sides = faces.WallSides is null ? WallSides.All : faces.WallSides.Aggregate(WallSides.None, static (all, side) => all | ToSides(side));

        if (surfaces.HasFlag(FaceSurfaces.Wall) && (parts == WallParts.None || sides == WallSides.None))
            throw new CommandInvalidArgumentsException("wallParts and wallSides must name at least one part and one side, or be left out for all.");

        return new FaceRule(surfaces, faces.Slope, parts, sides, faces.Opening, faces.Half);
    }

    private static FaceSurfaces ToSurfaces(TextureSurface surface)
        => surface switch
        {
            TextureSurface.Floor => FaceSurfaces.Floor,
            TextureSurface.Ceiling => FaceSurfaces.Ceiling,
            TextureSurface.Wall => FaceSurfaces.Wall,
            TextureSurface.All => FaceSurfaces.All,
            _ => throw new CommandInvalidArgumentsException($"The kind of faces {surface} is not floor, ceiling, wall or all.")
        };

    private static WallParts ToParts(TextureWallPart part)
        => part switch
        {
            TextureWallPart.FloorStep => WallParts.FloorStep,
            TextureWallPart.Middle => WallParts.Middle,
            TextureWallPart.CeilingStep => WallParts.CeilingStep,
            _ => throw new CommandInvalidArgumentsException($"The wall part {part} is not floorStep, middle or ceilingStep.")
        };

    private static WallSides ToSides(TextureWallSide side)
        => side switch
        {
            TextureWallSide.PositiveZ => WallSides.PositiveZ,
            TextureWallSide.NegativeZ => WallSides.NegativeZ,
            TextureWallSide.PositiveX => WallSides.PositiveX,
            TextureWallSide.NegativeX => WallSides.NegativeX,
            TextureWallSide.Diagonal => WallSides.Diagonal,
            _ => throw new CommandInvalidArgumentsException($"The wall side {side} is not positiveZ, negativeZ, positiveX, negativeX or diagonal.")
        };

    // The faces of a call, each once and in order: the ones that the room draws, and the others, which a call skips. A call with no drawn face at all is a mistake.
    private static (SectorFaceIdentity[] Drawn, SectorFaceIdentity[] Undrawn) DrawnFaces(int slot, Room room, IReadOnlyList<FaceAddress> faces)
    {
        foreach (FaceAddress face in faces)
            RoomSectors.EnsureInside(slot, room, face.X, face.Z);

        SectorFaceIdentity[] identities = [.. faces.Select(static face => new SectorFaceIdentity(face.X, face.Z, face.Face)).Distinct().Order()];
        ILookup<bool, SectorFaceIdentity> byDrawn = identities.ToLookup(face => room.IsFaceDrawn(face.Position.X, face.Position.Y, face.Face));
        SectorFaceIdentity[] undrawn = [.. byDrawn[false]];

        if (undrawn.Length < identities.Length)
            return ([.. byDrawn[true]], undrawn);

        string listed = string.Join(", ", undrawn.Take(MaxListedFaces).Select(static face => $"{face.Face} of the sector ({face.Position.X}, {face.Position.Y})"));
        string more = undrawn.Length > MaxListedFaces ? $" and {undrawn.Length - MaxListedFaces} more" : string.Empty;

        throw new CommandInvalidArgumentsException($"Room {slot} does not draw any of these faces: {listed}{more}. Nothing was textured.");
    }

    private static void CheckNotLoaded(LevelSettings settings, string[] paths)
    {
        string? repeated = paths.GroupBy(static path => path, StringComparer.OrdinalIgnoreCase).FirstOrDefault(static group => group.Count() > 1)?.Key;

        if (repeated is not null)
            throw new CommandInvalidArgumentsException($"The file '{repeated}' is given twice.");

        for (int index = 0; index < settings.Textures.Count; index++)
        {
            string? loaded = settings.MakeAbsolute(settings.Textures[index].Path);

            if (loaded is not null && paths.Contains(loaded, StringComparer.OrdinalIgnoreCase))
                throw new CommandRefusedException($"The file '{loaded}' is already level texture {index}; nothing was loaded.", PopupType.Info);
        }
    }

    private void CheckFingerprint(string fingerprint)
    {
        if (!string.Equals(fingerprint, levelInfo.ListTextures().Fingerprint, StringComparison.Ordinal))
            throw new CommandRefusedException("The level textures or the animated sets changed; list them again with textures.list.", PopupType.Warning);
    }

    private static int CheckSet(LevelSettings settings, int index)
    {
        if (index < 0 || index >= settings.AnimatedTextureSets.Count)
        {
            throw new CommandInvalidArgumentsException(settings.AnimatedTextureSets.Count == 0
                ? $"The level has no animated texture set {index}: it has none."
                : $"The level has no animated texture set {index}. Pass an index of textures.list, from 0 to {settings.AnimatedTextureSets.Count - 1}.");
        }

        return index;
    }

    private static void CheckType(LevelSettings settings, AnimatedTextureAnimationType type)
    {
        if (AnimatedTextureLimits.DescribeUnsupported(settings.GameVersion, type) is { } reason)
            throw new CommandRefusedException($"The engine of the level ({settings.GameVersion}) {reason}", PopupType.Warning);
    }

    private static List<AnimatedTextureFrame> ToFrames(LevelSettings settings, IReadOnlyList<AnimatedFrameChoice> frames)
    {
        Require(() => AnimatedTextureLimits.RequireFrameCount(frames.Count));

        return [.. frames.Select(frame => ToFrame(settings, frame))];
    }

    private static AnimatedTextureFrame ToFrame(LevelSettings settings, AnimatedFrameChoice frame)
    {
        Require(() => AnimatedTextureLimits.RequireRepeat(frame.Repeat));

        LevelTexture texture = TextureLookup.GetLoaded(settings, frame.Texture);
        TextureArea area = TextureAreas.FromRectangle(texture, TextureLookup.GetPixels(texture, frame.Texture, frame.Tile, frame.TileSize, frame.Area), 0, false, BlendMode.Normal, false);

        return new AnimatedTextureFrame
        {
            Texture = texture,
            TexCoord0 = area.TexCoord0,
            TexCoord1 = area.TexCoord1,
            TexCoord2 = area.TexCoord2,
            TexCoord3 = area.TexCoord3,
            Repeat = frame.Repeat
        };
    }

    private static void SetSpeeds(AnimatedTextureSet set, float? fps, int? uvRotate, float? tenDirection, float? tenSpeed)
        => Require(() => AnimatedTextureLimits.SetSpeeds(set, fps, uvRotate, tenDirection, tenSpeed));

    // The limits are shared with the program that edits the sets of a wad, so they do not know the exceptions of the commands.
    private static void Require(Action check)
    {
        try
        {
            check();
        }
        catch (ArgumentException exception)
        {
            throw new CommandInvalidArgumentsException(exception.Message, exception);
        }
    }

    private static TextureRect ToRect(RectangleInt2 pixels)
        => new(pixels.X0, pixels.Y0, pixels.X1, pixels.Y1);

    private static ReadOnlyMemory<byte> ToPng(ImageC image)
    {
        using var stream = new MemoryStream();

        image.SavePngToStreamFast(stream);

        return stream.ToArray();
    }
}
