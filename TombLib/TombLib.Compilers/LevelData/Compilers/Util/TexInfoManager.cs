#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.IO;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>
/// The texture packer of the classic engines. First each face asks for its texture with <see cref="AddTexture"/>, then <see cref="LayOutAllData"/> puts all textures onto pages. Afterwards the pages, the
/// texture infos and the animations can go into the level file.
/// </summary>
public class TexInfoManager
{
    private const int DefaultMaxTileSize = 256;

    // The largest width and height of the texture of one face, in pixels.
    private const float MaxFaceSize = 256.0f;

    private readonly Level _level;
    private readonly IProgressReporter _progressReporter;
    private readonly int _maxTileSize;
    private readonly TexInfoCounter _counter = new();
    private readonly TextureAnimations _animations;
    private readonly TextureCollector _collector;

    private bool _dataHasBeenLaidOut;
    private IReadOnlyList<AnimatedSequence> _animatedSequences = [];
    private ClassicTexInfo[] _texInfos = [];

    /// <summary>Starts with no textures.</summary>
    /// <param name="level">The level.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    /// <param name="maxTileSize">The largest side of a texture with its border, in pixels. A size that is no power of two counts as 256.</param>
    public TexInfoManager(Level level, IProgressReporter progressReporter, int maxTileSize = -1)
    {
        LevelSettings settings = level.Settings;

        _level = level;
        _progressReporter = progressReporter;
        _maxTileSize = maxTileSize > 0 && MathC.IsPowerOf2(maxTileSize) ? maxTileSize : DefaultMaxTileSize;

        _animations = PrepareRoomAnimations(settings, _counter, _maxTileSize);
        _collector = new TextureCollector(TexInfoLookupRules.Classic, _animations, _counter);
    }

    /// <summary>Gets the number of texture infos.</summary>
    public int TexInfoCount
        => _counter.Count;

    /// <summary>Gets the number of sequences that scroll. They are the first ones.</summary>
    public int UvRotateCount
        => _animatedSequences.Count(static sequence => sequence.Origin.IsUvRotate);

    /// <summary>Gets the number of pages of the rooms.</summary>
    public int NumRoomPages { get; private set; }

    /// <summary>Gets the pages of the rooms, one below the other.</summary>
    public ImageC RoomPages { get; private set; }

    /// <summary>Gets the number of pages of the objects, after <see cref="UpdateTiles"/> with those of the sprites.</summary>
    public int NumObjectsPages { get; private set; }

    /// <summary>Gets the pages of the objects, one below the other.</summary>
    public ImageC ObjectsPages { get; private set; }

    /// <summary>Gets the number of pages of the rooms whose textures have bump maps. There are as many pages with the bump maps.</summary>
    public int NumBumpPages { get; private set; }

    /// <summary>Gets the pages of the rooms whose textures have bump maps, one below the other, and then the pages with the bump maps.</summary>
    public ImageC BumpPages { get; private set; }

    /// <summary>Gets the animated texture set of each sequence with the texture infos of its frames.</summary>
    public ReadOnlyCollection<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<ushort>>> AnimatedTextures
        => _animatedSequences.Select(static sequence => KeyValuePair.Create(sequence.Origin, sequence.Frames.Select(static frame => (ushort)frame.TexInfoIndex).ToList().AsReadOnly()))
            .ToList().AsReadOnly();

    /// <summary>Prepares the animated texture sets of a level, so that the faces of its rooms can show them.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="counter">Numbers the texture infos.</param>
    /// <param name="maxTileSize">The largest side of the area to which overlapping frames may join, in pixels.</param>
    internal static TextureAnimations PrepareRoomAnimations(LevelSettings settings, TexInfoCounter counter, int maxTileSize = DefaultMaxTileSize)
    {
        bool findCopies = settings.RemapAnimatedTextures && !settings.FastMode;

        var animations = new TextureAnimations(TexInfoLookupRules.Classic, maxTileSize, settings.AnimatedTextureSets, counter, findCopies)
        {
            ScrollTrianglesAsQuads = settings.Engine.Textures.Plays(AnimatedTextureAnimationType.UVRotate)
        };

        animations.Prepare(settings.AnimatedTextureSets, TextureDestination.RoomOrAggressive);
        return animations;
    }

    /// <summary>Gets the texture info for what a face asks for.</summary>
    /// <param name="request">What the face asks for.</param>
    /// <returns>The texture info. A face whose texture is larger than a page or lies outside of its picture gets the first one of the level.</returns>
    /// <exception cref="InvalidOperationException">The textures are on their pages already.</exception>
    public FaceTexture AddTexture(TextureRequest request)
    {
        if (_dataHasBeenLaidOut)
            throw new InvalidOperationException("Data has been already laid out for this TexInfoManager. Reinitialize it if you want to restart texture collection.");

        request = request with { Area = PixelSnap.Snap(request.Area) };
        TextureArea area = request.Area;

        if (request.IsForTriangle ? area.AreTriangleCoordsOutOfBounds(MaxFaceSize) : area.AreQuadCoordsOutOfBounds(MaxFaceSize))
        {
            _progressReporter.ReportWarn("Texture (" + area.TexCoord0 + ", " + area.TexCoord1 + ", " + area.TexCoord2 + ", " + area.TexCoord3 + ") is out of bounds and will be ignored.");
            return new FaceTexture();
        }

        if (area.ParentArea.Width > _maxTileSize || area.ParentArea.Height > _maxTileSize)
        {
            _progressReporter.ReportWarn("Texture (" + area.TexCoord0 + ", " + area.TexCoord1 + ", " + area.TexCoord2 + ", " + area.TexCoord3 + ") has incorrect parent area which has been reset. "
                + "Possibly UV-mapped mesh with texture bigger than " + _maxTileSize + " in size.");

            area.ParentArea = Rectangle2.Zero;
            request = request with { Area = area };
        }

        return _collector.Add(request);
    }

    /// <summary>Puts all textures onto pages and makes the texture infos and the animations.</summary>
    public void LayOutAllData()
    {
        if (_dataHasBeenLaidOut)
            return;

        _dataHasBeenLaidOut = true;

        LevelSettings settings = _level.Settings;
        List<TextureAnimation> animations = ListAnimations();
        List<ParentTextureArea> roomAreas = [];
        List<ParentTextureArea> bumpedAreas = [];
        List<ParentTextureArea> objectAreas = [];

        IEnumerable<ParentTextureArea> areas = _collector.GetAreas(TextureDestination.RoomOrAggressive).Parents
            .Concat(_collector.GetAreas(TextureDestination.Object).Parents)
            .Concat(animations.SelectMany(static animation => animation.Areas.Parents));

        foreach (ParentTextureArea area in areas)
        {
            if (area.Destination == TextureDestination.Object)
                objectAreas.Add(area);
            else if (GetBumpLevel(area) != BumpMappingLevel.None)
                bumpedAreas.Add(area);
            else
                roomAreas.Add(area);
        }

        if (!settings.FastMode)
        {
            roomAreas = EqualPictures.Unite(roomAreas);
            objectAreas = EqualPictures.Unite(objectAreas);
            bumpedAreas = EqualPictures.Unite(bumpedAreas);
        }

        if (settings.AgressiveTexturePacking)
            roomAreas = SortForPages(roomAreas);
        else
            objectAreas = SortForPages(objectAreas);

        int borderSize = settings.TexturePadding;

        // Objects always have a border, because the corners of their textures are not moved away from the edge.
        ClassicTexturePages rooms = ClassicTexturePages.Build(roomAreas, _maxTileSize, borderSize, false, settings, _progressReporter);
        ClassicTexturePages objects = ClassicTexturePages.Build(objectAreas, _maxTileSize, Math.Max(borderSize, 1), false, settings, _progressReporter);
        ClassicTexturePages bumped = ClassicTexturePages.Build(bumpedAreas, _maxTileSize, borderSize, true, settings, _progressReporter);

        (NumRoomPages, RoomPages) = (rooms.Count, rooms.Image);
        (NumObjectsPages, ObjectsPages) = (objects.Count, objects.Image);
        (NumBumpPages, BumpPages) = (bumped.Count, bumped.Image);

        CreateTexInfos([.. roomAreas, .. objectAreas, .. bumpedAreas]);
    }

    /// <summary>Counts the pages of the sprites, which the level file has between those of the objects and those with bump maps, into the texture infos.</summary>
    /// <param name="numSpritesPages">The number of pages of the sprites.</param>
    public void UpdateTiles(int numSpritesPages)
    {
        foreach (ClassicTexInfo texInfo in _texInfos)
        {
            if (!texInfo.IsForRoom)
                texInfo.Page += NumRoomPages;
            else if (texInfo.BumpLevel != BumpMappingLevel.None)
                texInfo.Page += NumRoomPages + NumObjectsPages + numSpritesPages;
        }

        NumObjectsPages += numSpritesPages;
    }

    /// <summary>Writes the animations to the level file.</summary>
    /// <param name="writer">The writer.</param>
    public void WriteAnimatedTextures(BinaryWriterEx writer)
    {
        writer.Write((uint)(1 + _animatedSequences.Sum(static sequence => sequence.Frames.Count + 1)));
        writer.Write((ushort)_animatedSequences.Count);

        foreach (AnimatedSequence sequence in _animatedSequences)
        {
            writer.Write((ushort)(sequence.Frames.Count - 1));

            foreach (ChildTextureArea frame in sequence.Frames)
                writer.Write((ushort)frame.TexInfoIndex);
        }
    }

    /// <summary>Writes the texture infos to the level file.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="level">The level, for the format of its engine.</param>
    public void WriteTextureInfos(BinaryWriterEx writer, Level level)
    {
        ClassicFileFormat format = ClassicFileFormat.Of(level.Settings.GameVersion);
        ushort highestBlendMode = level.Settings.Engine.Textures.HighestCompiledBlendMode is BlendMode highest ? (ushort)highest : ushort.MaxValue;

        writer.Write(_texInfos.Length);

        foreach (ClassicTexInfo texInfo in _texInfos)
            texInfo.Write(writer, format, highestBlendMode);
    }

    // Lists the animations that faces show, and their sequences before the areas of their frames join equal pictures. Those that scroll come first, since the engine counts them, and the parts of frames
    // last, since they are left out first where the engine has no room.
    private List<TextureAnimation> ListAnimations()
    {
        List<TextureAnimation> animations = [.. _animations.Shown.OrderBy(static animation => !animation.Origin.IsUvRotate).ThenBy(static animation => animation.ShowsPart)];
        bool isTrng = ClassicFileFormat.Of(_level.Settings.GameVersion).IsTrng;

        if (isTrng)
            animations.InsertRange(0, TrngScrollingTextures.CreatePlainAnimations(animations, _counter));

        _animatedSequences = [.. animations.Select(static animation => animation.ToSequence())];

        if (isTrng)
            _animatedSequences = TrngScrollingTextures.Fit(TrngAnimationTables.Fit(_animatedSequences, _progressReporter.ReportWarn), _progressReporter.ReportWarn);

        return animations;
    }

    private BumpMappingLevel GetBumpLevel(ParentTextureArea area)
        => _level.Settings.Engine.Textures.GetsBumpMaps ? area.GetBumpLevel() : BumpMappingLevel.None;

    // The waterfalls first, because only the top of a page needs no border.
    private static List<ParentTextureArea> SortForPages(IEnumerable<ParentTextureArea> areas)
        => [.. areas.OrderBy(static area => !area.TopmostAndUnpadded).ThenByDescending(static area => area.Area.Width * area.Area.Height)];

    private void CreateTexInfos(IReadOnlyList<ParentTextureArea> areas)
    {
        ClassicFileFormat format = ClassicFileFormat.Of(_level.Settings.GameVersion);
        float maxCoordinate = _maxTileSize - (1.0f / 255.0f);
        _texInfos = new ClassicTexInfo[TexInfoCount];

        TextureAlpha.Resolve(areas, _level.Settings.Engine.Textures.HasAlphaBlending);

        foreach (ParentTextureArea area in areas)
        {
            foreach (ChildTextureArea child in area.Children)
            {
                var texInfo = new ClassicTexInfo(area, child, GetBumpLevel(area), format, maxCoordinate);
                BrokenTexInfos.Check(child, texInfo.Corners, _progressReporter.ReportWarn);

                _texInfos[child.TexInfoIndex] = texInfo;
            }
        }
    }
}
