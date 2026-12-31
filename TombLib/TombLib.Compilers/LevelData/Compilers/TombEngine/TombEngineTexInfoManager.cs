#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using TombLib.IO;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>
/// The texture packer of TombEngine. First each face asks for its texture with <see cref="AddTexture"/>, then <see cref="LayOutAllData"/> puts all textures onto atlases. Afterwards the atlases, the
/// texture infos and the animations can go into the level file.
/// </summary>
public class TombEngineTexInfoManager
{
    private const int DefaultMaxTileSize = 4096;

    private readonly Level _level;
    private readonly IProgressReporter _progressReporter;
    private readonly int _maxTileSize;
    private readonly TexInfoCounter _counter = new();
    private readonly TextureAnimations _animations;
    private readonly TextureCollector _collector;

    private bool _dataHasBeenLaidOut;
    private IReadOnlyList<AnimatedSequence> _animatedSequences = [];
    private TombEngineTexInfo[] _texInfos = [];

    /// <summary>Starts with no textures.</summary>
    /// <param name="level">The level.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    /// <param name="maxTileSize">The size of an atlas, in pixels. A size that is no power of two counts as 4096.</param>
    public TombEngineTexInfoManager(Level level, IProgressReporter progressReporter, int maxTileSize = -1)
    {
        LevelSettings settings = level.Settings;

        _level = level;
        _progressReporter = progressReporter;
        _maxTileSize = maxTileSize > 0 && MathC.IsPowerOf2(maxTileSize) ? maxTileSize : DefaultMaxTileSize;

        _animations = PrepareRoomAnimations(settings, _counter, _maxTileSize);

        foreach (Wad2 wad in settings.Wads.Select(static reference => reference.Wad))
        {
            _animations.Prepare(FindSetsOf(wad, wad.Moveables.Values.SelectMany(static moveable => moveable.Meshes)), TextureDestination.Moveable);
            _animations.Prepare(FindSetsOf(wad, wad.Statics.Values.Select(static wadStatic => wadStatic.Mesh)), TextureDestination.Static);
        }

        _collector = new TextureCollector(TexInfoLookupRules.TombEngine, _animations, _counter);
    }

    /// <summary>Gets the number of texture infos.</summary>
    public int TexturesCount
        => _counter.Count;

    /// <summary>Gets the number of animations that scroll. They are the first ones.</summary>
    public int UvRotateCount
        => _animatedSequences.Count(static sequence => sequence.Origin.IsUvRotate);

    /// <summary>Gets the atlases of the rooms.</summary>
    public List<TombEngineAtlas> RoomsAtlas { get; private set; } = [];

    /// <summary>Gets the atlases of the moveables.</summary>
    public List<TombEngineAtlas> MoveablesAtlas { get; private set; } = [];

    /// <summary>Gets the atlases of the statics.</summary>
    public List<TombEngineAtlas> StaticsAtlas { get; private set; } = [];

    /// <summary>Gets the atlas of each animation.</summary>
    public List<TombEngineAtlas> AnimatedAtlas { get; private set; } = [];

    /// <summary>Gets the animated texture set of each animation with the texture infos of its frames.</summary>
    public ReadOnlyCollection<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>> AnimatedTextures
        => _animatedSequences.Select(static sequence => KeyValuePair.Create(sequence.Origin, sequence.Frames.Select(static frame => frame.TexInfoIndex).ToList().AsReadOnly())).ToList().AsReadOnly();

    /// <summary>Prepares the animated texture sets of a level, so that the faces of its rooms can show them.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="counter">Numbers the texture infos.</param>
    /// <param name="maxTileSize">The largest side of the area to which overlapping frames may join, in pixels.</param>
    internal static TextureAnimations PrepareRoomAnimations(LevelSettings settings, TexInfoCounter counter, int maxTileSize = DefaultMaxTileSize)
    {
        var animations = new TextureAnimations(TexInfoLookupRules.TombEngine, maxTileSize, settings.AnimatedTextureSets, counter);

        animations.Prepare(settings.AnimatedTextureSets, TextureDestination.RoomOrAggressive);
        return animations;
    }

    /// <summary>Gets the texture info for what a face asks for.</summary>
    /// <param name="request">What the face asks for.</param>
    /// <exception cref="InvalidOperationException">The textures are on their atlases already.</exception>
    public FaceTexture AddTexture(TextureRequest request)
        => _dataHasBeenLaidOut
            ? throw new InvalidOperationException("Data has been already laid out for this TexInfoManager. Reinitialize it if you want to restart texture collection.")
            : _collector.Add(request with { Area = PixelSnap.Snap(request.Area) });

    /// <summary>Puts all textures onto atlases and makes the texture infos and the animations.</summary>
    public void LayOutAllData()
    {
        if (_dataHasBeenLaidOut)
            return;

        _dataHasBeenLaidOut = true;
        _texInfos = new TombEngineTexInfo[TexturesCount];

        TextureDestination[] destinations = [TextureDestination.RoomOrAggressive, TextureDestination.Moveable, TextureDestination.Static];

        var materials = new TombEngineMaterials(_level.Settings,
            [.. destinations.Select(destination => _collector.GetAreas(destination).Parents), .. _animations.Shown.Select(static animation => animation.Areas.Parents)]);

        RoomsAtlas = LayOut(TextureDestination.RoomOrAggressive, materials);
        MoveablesAtlas = LayOut(TextureDestination.Moveable, materials);
        StaticsAtlas = LayOut(TextureDestination.Static, materials);
        AnimatedAtlas = LayOutAnimations(materials);

        TombEngineDebugAtlases.Save(this);
    }

    /// <summary>Writes the animations to the level file.</summary>
    /// <param name="writer">The writer.</param>
    public void WriteAnimatedTextures(BinaryWriterEx writer)
    {
        writer.Write(_animatedSequences.Count);

        for (int i = 0; i < _animatedSequences.Count; i++)
        {
            (AnimatedTextureSet set, IReadOnlyList<ChildTextureArea> frames) = _animatedSequences[i];
            bool scrolls = set.AnimationType == AnimatedTextureAnimationType.UVRotate;

            byte type = set.AnimationType switch
            {
                AnimatedTextureAnimationType.UVRotate => 1,
                AnimatedTextureAnimationType.Video => 2,
                _ => 0
            };

            writer.Write(i);
            writer.Write((byte)set.Fps);
            writer.Write(type);
            writer.Write(scrolls ? set.TenUvRotateDirection : 0.0f);
            writer.Write(scrolls ? set.TenUvRotateSpeed : 0.0f);
            writer.Write(frames.Count);

            foreach (ChildTextureArea frame in frames)
            {
                foreach (Vector2 corner in _texInfos[frame.TexInfoIndex].TexCoordFloat)
                    writer.Write(corner);
            }
        }
    }

    /// <summary>Gets the texture infos in the order of their numbers.</summary>
    public IReadOnlyList<TombEngineTexInfo> GetObjectTextures()
        => _texInfos;

    /// <summary>Gets the animation that a texture info belongs to.</summary>
    /// <param name="texInfoIndex">The number of the texture info.</param>
    /// <returns>The number of the animation and the place of the frame in it, or <see langword="null"/> when the texture info is no frame.</returns>
    public Tuple<int, int>? GetAnimatedTexture(int texInfoIndex)
    {
        for (int sequence = 0; sequence < _animatedSequences.Count; sequence++)
        {
            IReadOnlyList<ChildTextureArea> frames = _animatedSequences[sequence].Frames;

            for (int frame = 0; frame < frames.Count; frame++)
            {
                if (frames[frame].TexInfoIndex == texInfoIndex)
                    return Tuple.Create(sequence, frame);
            }
        }

        return null;
    }

    // Gets the sets of a wad with a frame in a texture that the meshes use.
    private static List<AnimatedTextureSet> FindSetsOf(Wad2 wad, IEnumerable<WadMesh> meshes)
    {
        var textures = meshes.SelectMany(static mesh => mesh.Polys).Select(static polygon => polygon.Texture.Texture).ToHashSet();

        return [.. wad.AnimatedTextureSets.Where(set => set.Frames.Any(frame => frame.Texture is { } texture && textures.Contains(texture)))];
    }

    private List<TombEngineAtlas> LayOut(TextureDestination destination, TombEngineMaterials materials)
    {
        IReadOnlyList<ParentTextureArea> group = _collector.GetAreas(destination).Parents;
        IReadOnlyList<ParentTextureArea> areas = group;

        if (!_level.Settings.FastMode)
            areas = EqualPictures.Unite(areas);

        areas = [.. areas.OrderBy(static area => area.SortingBlendMode).ThenByDescending(static area => area.Area.Width * area.Area.Height)];

        List<TombEngineAtlas> atlases = TombEngineAtlasBuilder.BuildAtlases(areas, _maxTileSize, _level.Settings, materials, _progressReporter);
        materials.FinishGroup(group);
        CreateTexInfos(areas, 0, new VectorInt2(_maxTileSize, _maxTileSize));

        return atlases;
    }

    // Lists the animations that faces show, those that scroll first, and gives each an atlas of its own.
    private List<TombEngineAtlas> LayOutAnimations(TombEngineMaterials materials)
    {
        List<TextureAnimation> animations = [.. _animations.Shown.OrderBy(static animation => !animation.Origin.IsUvRotate)];
        _animatedSequences = [.. animations.Select(static animation => animation.ToSequence())];

        List<TombEngineAtlas> atlases = [];

        foreach (TextureAnimation animation in animations)
        {
            IReadOnlyList<ParentTextureArea> areas = animation.Areas.Parents;

            // The texture infos of equal frames use the place of the first one, but the others stay on the atlas too.
            if (!_level.Settings.FastMode)
                EqualPictures.Unite(areas);

            TombEngineAtlas atlas = TombEngineAtlasBuilder.BuildAnimationAtlas(animation, _maxTileSize, _level.Settings, materials, _progressReporter);
            materials.FinishGroup(areas);
            CreateTexInfos(areas, atlases.Count, atlas.ColorMap.Size);
            atlases.Add(atlas);
        }

        return atlases;
    }

    private void CreateTexInfos(IReadOnlyList<ParentTextureArea> areas, int firstAtlas, VectorInt2 atlasSize)
    {
        float maxCoordinate = _maxTileSize - (1.0f / (_maxTileSize - 1));

        TextureAlpha.Resolve(areas, _level.Settings.Engine.Textures.HasAlphaBlending);

        foreach (ParentTextureArea area in areas)
        {
            foreach (ChildTextureArea child in area.Children)
            {
                var texInfo = new TombEngineTexInfo(area, child, firstAtlas + area.Page, atlasSize, maxCoordinate);
                BrokenTexInfos.Check(child, texInfo.TexCoord, _progressReporter.ReportWarn);

                _texInfos[child.TexInfoIndex] = texInfo;
            }
        }
    }
}
