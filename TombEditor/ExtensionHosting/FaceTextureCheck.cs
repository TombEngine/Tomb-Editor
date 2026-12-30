#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the textures that an edit gives to the faces of a sector, and finds them in the level.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="refusals">Says why a texture is refused.</param>
internal sealed class FaceTextureCheck(LevelSession session, LevelEditRefusals refusals)
{
    /// <summary>Checks the textures of a sector.</summary>
    /// <param name="given">The faces and their textures.</param>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector.</param>
    /// <param name="files">The textures of the level.</param>
    /// <returns>The textures of the level for the faces.</returns>
    /// <exception cref="LevelEditRefusedException">One of the textures is not possible.</exception>
    public List<FaceTexturePlan> Check(IReadOnlyList<FaceTexture> given, Room room, VectorInt2 position, LevelTextures files)
    {
        List<FaceTexturePlan> plans = [];
        HashSet<LevelFace> taken = [];

        foreach (FaceTexture face in given)
        {
            if (taken.Any(other => IsSameFace(other, face.Face)) || !taken.Add(face.Face))
                throw refusals.Create("FaceTwice");

            // A texture without corners fits every face.
            bool isFitted = face.IsFitted && face.Texture?.File is not null;

            plans.Add(new FaceTexturePlan(face.Face, isFitted ? FindShown(face, room, position, files) ?? Find(face.Texture, files) : Find(face.Texture, files), isFitted));
        }

        return plans;
    }

    /// <summary>Checks a texture and finds it in the level.</summary>
    /// <param name="texture">The texture of the extension, or <see langword="null"/> for none.</param>
    /// <param name="files">The textures of the level.</param>
    /// <returns>The texture.</returns>
    /// <exception cref="LevelEditRefusedException">The texture is not possible.</exception>
    public TextureArea Find(PickedTexture? texture, LevelTextures files)
    {
        if (texture?.File is not { } file)
            return files.Find(texture);

        if (files.FindFile(file) is not { } found)
            throw refusals.Create("TextureMissing", file);

        if (!LevelTextures.TryGetBlend(texture.Blend, out BlendMode blend) || !session.Level.Settings.Engine.Textures.BlendModes(session.Level.Settings).Contains(blend))
            throw refusals.Create("NoBlend", texture.Blend);

        Vector2[] corners = [texture.Corner1, texture.Corner2, texture.Corner3, texture.Corner4];

        if (!corners.All(corner => corner.X >= 0 && corner.X <= found.Image.Width && corner.Y >= 0 && corner.Y <= found.Image.Height))
            throw refusals.Create("TextureOutside", found.Image.Width, found.Image.Height);

        TextureArea area = files.Find(texture);

        return area.TextureIsDegenerate ? throw refusals.Create("TextureEmpty") : area;
    }

    // A half is a part of the whole surface.
    private static bool IsSameFace(LevelFace first, LevelFace second)
        => first == second || (first.Kind == second.Kind && first.Kind != LevelFaceKind.Wall && (first.Half == SectorCorner.None || second.Half == SectorCorner.None));

    // What a face shows already is not checked, because an old level can hold what the editor would not make, and it keeps what extensions do not see of it.
    private static TextureArea? FindShown(FaceTexture given, Room room, VectorInt2 position, LevelTextures files)
    {
        if (SectorFaces.Find(room.Drawn, position.X, position.Y, given.Face, isOne: true) is not [SectorFace face])
            return null;

        TextureArea shown = room.GetSector(position).GetFaceTexture(face);

        return files.Create(shown) == given.Texture ? shown : null;
    }
}
