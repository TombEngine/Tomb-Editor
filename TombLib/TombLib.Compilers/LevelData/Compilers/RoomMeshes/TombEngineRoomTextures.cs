#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.RoomMeshes;

/// <summary>
/// Gives the faces of all rooms of a level their texture info, their blend mode and their material in the TombEngine level format.
/// </summary>
internal sealed class TombEngineRoomTextures
{
    private readonly TombEngineTexInfoManager _textures;
    private readonly List<string> _materialNames;
    private readonly bool _hasAlphaBlending;

    // The texture infos of the static meshes merged into the rooms. A mesh often stands in a level many times.
    private readonly Dictionary<WadPolygon, FaceTexture> _mergedTextures = [];

    /// <summary>Initializes a new instance of the <see cref="TombEngineRoomTextures"/> class.</summary>
    /// <param name="textures">Receives the textures.</param>
    /// <param name="materialNames">The names of the materials of the level, in the order of the file. The first is the material of the textures without one.</param>
    /// <param name="settings">The settings of the level.</param>
    public TombEngineRoomTextures(TombEngineTexInfoManager textures, List<string> materialNames, LevelSettings settings)
    {
        _textures = textures;
        _materialNames = materialNames;
        _hasAlphaBlending = settings.Engine.Textures.HasAlphaBlending;
    }

    /// <summary>Gets the blend mode of a face: its own, or for a normal face the one that the transparency of its texture asks for.</summary>
    /// <param name="texture">The texture of the face.</param>
    public BlendMode BlendModeOf(TextureArea texture)
        => texture.BlendMode == BlendMode.Normal ? texture.Texture.Image.HasAlpha(_hasAlphaBlending, texture.GetRect()) : texture.BlendMode;

    /// <summary>Gets the number of the material of a texture.</summary>
    /// <param name="texture">The texture.</param>
    public int MaterialOf(Texture texture)
    {
        int index = _materialNames.IndexOf(texture.Image.FileName);
        return index == -1 ? 0 : index;
    }

    /// <summary>Gets the texture info of a face.</summary>
    /// <param name="texture">The texture of the face.</param>
    /// <param name="isTriangle">Whether the face is a triangle.</param>
    /// <param name="blendMode">The blend mode of the face.</param>
    public FaceTexture Add(TextureArea texture, bool isTriangle, BlendMode blendMode)
        => _textures.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: isTriangle) { SortingBlendMode = blendMode });

    /// <summary>Gets the texture info of a face of a static mesh merged into a room.</summary>
    /// <param name="key">The polygon of the mesh, which stands for the face.</param>
    /// <param name="texture">The texture of the face.</param>
    /// <param name="blendMode">The blend mode of the face.</param>
    public FaceTexture AddMerged(WadPolygon key, TextureArea texture, BlendMode blendMode)
    {
        if (!_mergedTextures.TryGetValue(key, out FaceTexture faceTexture))
            _mergedTextures.Add(key, faceTexture = Add(texture, key.IsTriangle, blendMode));

        return faceTexture;
    }
}
