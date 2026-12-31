#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Compilers.TexturePacking.Preview;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>The pictures of an animation in the atlas of the level, for the faces that show it.</summary>
internal sealed class AnimatedFacePictures
{
    private const int CornerCount = 4;

    private readonly TextureAtlas.TexRegion[] _regions;
    private readonly Vector2[] _uvs;
    private readonly int[] _layers;
    private Vector2 _tileSize;

    private AnimatedFacePictures(FaceAnimation animation, TexturePlayback playback, TextureAtlas.TexRegion[] regions)
    {
        Animation = animation;
        Playback = playback;
        _regions = regions;
        _uvs = new Vector2[regions.Length * CornerCount];
        _layers = new int[regions.Length];
    }

    /// <summary>Gets the animation.</summary>
    public FaceAnimation Animation { get; }

    /// <summary>Gets what tells the picture of a time.</summary>
    public TexturePlayback Playback { get; }

    /// <summary>Gets the parts of the textures that the atlas needs.</summary>
    public IReadOnlyList<TextureAtlas.TexRegion> Regions
        => _regions;

    /// <summary>Gets how the faces are drawn. A single frame with holes counts for all of them.</summary>
    public LevelRenderer.FacePass Pass { get; private set; }

    /// <summary>Finds what an animation needs from the atlas.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="rules">The rules of the engine that plays it.</param>
    /// <returns>The pictures without their places, or <see langword="null"/> when the face stands still because a frame has no texture or the set has no speed.</returns>
    public static AnimatedFacePictures? Create(FaceAnimation animation, TextureRules rules)
    {
        var playback = new TexturePlayback(animation, rules);

        if (playback.GetNextChange(TimeSpan.Zero) is null)
            return null;

        var regions = new TextureAtlas.TexRegion[animation.Frames.Count];

        for (int i = 0; i < regions.Length; i++)
        {
            TextureArea frame = animation.Frames[i];

            if (!TextureAtlas.TryComputeRegion(frame.Texture, [frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3], out regions[i]))
                return null;

            // A picture that scrolls lies in the atlas once more on each side to which it moves, so that its end and its start meet on the face.
            regions[i] = regions[i] with { TilesX = playback.ScrollStep.X != 0.0f ? 2 : 1, TilesY = playback.ScrollStep.Y != 0.0f ? 2 : 1 };
        }

        return new AnimatedFacePictures(animation, playback, regions);
    }

    /// <summary>Takes the places of the pictures from the atlas, which has the regions now.</summary>
    /// <param name="atlas">The atlas.</param>
    /// <returns><see langword="false"/> when the atlas had no room for one of them, so the face has to stand still.</returns>
    public bool TryPlace(TextureAtlas atlas)
    {
        Pass = Animation.Frames[Animation.PaintedFrame].BlendMode >= BlendMode.Additive ? LevelRenderer.FacePass.Blended : LevelRenderer.FacePass.Solid;

        for (int i = 0; i < _regions.Length; i++)
        {
            TextureAtlas.TexRegion region = _regions[i];

            if (!atlas.TryMapRegion(region, out TextureAtlas.FaceUvMapper mapper))
                return false;

            for (int corner = 0; corner < CornerCount; corner++)
                _uvs[i * CornerCount + corner] = mapper.Map(Animation.Frames[i].GetTexCoord(corner));

            _layers[i] = mapper.Layer;
            _tileSize = mapper.Map(new Vector2(region.X + region.W, region.Y + region.H)) - mapper.Map(new Vector2(region.X, region.Y));

            if (Pass == LevelRenderer.FacePass.Solid && atlas.HasTransparency(region))
                Pass = LevelRenderer.FacePass.Cutout;
        }

        return true;
    }

    /// <summary>Gets the place of a corner of a picture in the atlas.</summary>
    /// <param name="picture">The picture, as <see cref="TexturePlayback.GetPicture"/> tells it.</param>
    /// <param name="corner">The corner of the frame.</param>
    public Vector2 GetUv((int Frame, Vector2 Scroll) picture, int corner)
        => _uvs[picture.Frame * CornerCount + corner] + picture.Scroll * _tileSize;

    /// <summary>Gets the layer of a picture in the atlas.</summary>
    /// <param name="frame">The frame.</param>
    public int GetLayer(int frame)
        => _layers[frame];
}
