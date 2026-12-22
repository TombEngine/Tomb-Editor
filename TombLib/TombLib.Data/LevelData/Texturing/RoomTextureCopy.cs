#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>A face texture that a copy writes: the face of the target room and the texture area that it takes.</summary>
/// <param name="Face">The face, in the coordinates of the target room.</param>
/// <param name="Texture">The texture area.</param>
public sealed record FaceTextureWrite(SectorFaceIdentity Face, TextureArea Texture);

/// <summary>What a copy of the texturing of an area writes, and how many textured faces it leaves out.</summary>
/// <param name="Writes">The faces of the target room and their textures.</param>
/// <param name="Skipped">The textured faces of the source that the target room does not draw.</param>
public sealed record RoomTextureCopyPlan(IReadOnlyList<FaceTextureWrite> Writes, int Skipped);

/// <summary>
/// Copies the texturing of an area of one room onto the sectors of another room (or of the same room), face by face: the texture of each face of a source sector goes to
/// the same face of the target sector at the same offset from the corner of the area. Rooms of the same shape, such as a room and its flipped room or a copy of a room, take
/// the texturing whole.
/// </summary>
/// <remarks>
/// Only the faces that the source draws are copied, and only onto the faces that the target draws, so a face that only one room has is left as it is. The second triangle
/// of a floor or a ceiling that the target draws as a quad takes its texture too, as the Texture floor command of the editor stores it, so the texture stays when the quad is
/// split later. A face of the target that has no textured face in the source keeps its texture.
/// </remarks>
public static class RoomTextureCopy
{
    /// <summary>
    /// Works out what a copy writes, without changing anything.
    /// </summary>
    /// <param name="source">The room to copy from, with its geometry built.</param>
    /// <param name="sourceArea">The sectors to copy, inside the source room.</param>
    /// <param name="target">The room to copy to, with its geometry built.</param>
    /// <param name="targetOrigin">The sector of the target room that takes the texturing of the lowest corner of the source area.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An area is not inside its room.</exception>
    public static RoomTextureCopyPlan Plan(Room source, RectangleInt2 sourceArea, Room target, VectorInt2 targetOrigin)
    {
        CheckInside(source, sourceArea, nameof(sourceArea));

        var targetArea = new RectangleInt2(
            targetOrigin.X,
            targetOrigin.Y,
            targetOrigin.X + sourceArea.X1 - sourceArea.X0,
            targetOrigin.Y + sourceArea.Y1 - sourceArea.Y0);

        CheckInside(target, targetArea, nameof(targetOrigin));

        var writes = new List<FaceTextureWrite>();
        int skipped = 0;

        for (int x = sourceArea.X0; x <= sourceArea.X1; x++)
        {
            for (int z = sourceArea.Y0; z <= sourceArea.Y1; z++)
            {
                int targetX = targetOrigin.X + x - sourceArea.X0;
                int targetZ = targetOrigin.Y + z - sourceArea.Y0;

                foreach ((SectorFace face, TextureArea texture) in source.Sectors[x, z].GetFaceTextures().OrderBy(static pair => pair.Key))
                {
                    if (!IsDrawn(source, x, z, face))
                        continue;

                    if (IsDrawn(target, targetX, targetZ, face))
                        writes.Add(new FaceTextureWrite(new SectorFaceIdentity(targetX, targetZ, face), texture));
                    else
                        skipped++;
                }
            }
        }

        return new RoomTextureCopyPlan(writes, skipped);
    }

    /// <summary>
    /// Writes the textures of a plan into the sectors of the target room and updates its geometry.
    /// </summary>
    /// <param name="target">The room that the plan was made for.</param>
    /// <param name="plan">The plan.</param>
    /// <returns>The faces whose texture changed.</returns>
    public static IReadOnlyList<SectorFaceIdentity> Apply(Room target, RoomTextureCopyPlan plan)
    {
        var changed = new List<SectorFaceIdentity>();

        foreach (FaceTextureWrite write in plan.Writes)
        {
            VectorInt2 position = write.Face.Position;
            Sector sector = target.Sectors[position.X, position.Y];
            bool wasDoubleSided = sector.GetFaceTexture(write.Face.Face).DoubleSided;

            if (!sector.SetFaceTexture(write.Face.Face, write.Texture))
                continue;

            target.RoomGeometry.UpdateFaceTexture(position.X, position.Y, write.Face.Face, sector.GetFaceTexture(write.Face.Face), wasDoubleSided);
            changed.Add(write.Face);
        }

        return changed;
    }

    // The second triangle of a floor or a ceiling counts as drawn when the first is drawn as a quad.
    private static bool IsDrawn(Room room, int x, int z, SectorFace face)
    {
        if (room.IsFaceDefined(x, z, face))
            return true;

        return face switch
        {
            SectorFace.Floor_Triangle2 => room.GetFaceShape(x, z, SectorFace.Floor) == FaceShape.Quad,
            SectorFace.Ceiling_Triangle2 => room.GetFaceShape(x, z, SectorFace.Ceiling) == FaceShape.Quad,
            _ => false
        };
    }

    private static void CheckInside(Room room, RectangleInt2 area, string parameter)
    {
        if (area.X0 < 0 || area.Y0 < 0 || area.X1 >= room.NumXSectors || area.Y1 >= room.NumZSectors || area.X0 > area.X1 || area.Y0 > area.Y1)
            throw new ArgumentOutOfRangeException(parameter, $"The area {area} is not inside the room {room.Name}, which has {room.NumXSectors} by {room.NumZSectors} sectors.");
    }
}
