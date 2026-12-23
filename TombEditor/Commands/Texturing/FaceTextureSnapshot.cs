#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The textures stored on the faces of an area of a room at one moment, so a command can tell which faces it changed and answer a fingerprint of the result.
/// </summary>
internal sealed class FaceTextureSnapshot
{
    private readonly Dictionary<SectorFaceIdentity, TextureArea> _textures;

    private FaceTextureSnapshot(Dictionary<SectorFaceIdentity, TextureArea> textures)
        => _textures = textures;

    /// <summary>
    /// Records the textures of the faces of an area.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors, inside the room.</param>
    /// <returns>The snapshot.</returns>
    public static FaceTextureSnapshot Capture(Room room, RectangleInt2 area)
    {
        var textures = new Dictionary<SectorFaceIdentity, TextureArea>();

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                foreach ((SectorFace face, TextureArea texture) in room.Sectors[x, z].GetFaceTextures())
                    textures[new SectorFaceIdentity(x, z, face)] = texture;
            }
        }

        return new FaceTextureSnapshot(textures);
    }

    /// <summary>
    /// Gets the faces whose texture differs between this snapshot and a later one, in the order of the sectors and faces.
    /// </summary>
    /// <param name="later">The later snapshot of the same area.</param>
    /// <returns>The faces.</returns>
    public IReadOnlyList<SectorFaceIdentity> ChangedIn(FaceTextureSnapshot later)
    {
        return [.. _textures.Keys.Union(later._textures.Keys)
            .Where(face => _textures.GetValueOrDefault(face) != later._textures.GetValueOrDefault(face))
            .Order()];
    }

    /// <summary>
    /// Computes the fingerprint of the textures of the snapshot: the level texture, the four texture coordinates, the blending mode and the sides of each textured face.
    /// </summary>
    /// <param name="settings">The settings of the level, whose textures give the indexes.</param>
    /// <returns>The fingerprint.</returns>
    public string Fingerprint(LevelSettings settings)
    {
        var entries = _textures
            .Where(static pair => pair.Value != TextureArea.None)
            .OrderBy(static pair => pair.Key)
            .Select(pair => (
                pair.Key.Position.X,
                pair.Key.Position.Y,
                pair.Key.Face,
                Texture: pair.Value.TextureIsInvisible ? -2 : TextureLookup.IndexOf(settings, pair.Value.Texture),
                Coordinates: new[]
                {
                    pair.Value.TexCoord0.X, pair.Value.TexCoord0.Y, pair.Value.TexCoord1.X, pair.Value.TexCoord1.Y,
                    pair.Value.TexCoord2.X, pair.Value.TexCoord2.Y, pair.Value.TexCoord3.X, pair.Value.TexCoord3.Y
                },
                pair.Value.BlendMode,
                pair.Value.DoubleSided))
            .ToList();

        return QueryFingerprint.Of(entries);
    }

    /// <summary>
    /// Lists faces for an answer, at most a given number.
    /// </summary>
    /// <param name="faces">The faces.</param>
    /// <param name="limit">The most faces to list.</param>
    /// <returns>The listed faces and the number that are left out.</returns>
    public static (IReadOnlyList<FaceAddress> Listed, int More) List(IReadOnlyList<SectorFaceIdentity> faces, int limit)
        => ([.. faces.Take(limit).Select(static face => new FaceAddress(face.Position.X, face.Position.Y, face.Face))], Math.Max(0, faces.Count - limit));
}
