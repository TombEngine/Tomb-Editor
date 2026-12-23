#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>The faces of a room's own geometry (its floors, ceilings and walls) that the compilers write.</summary>
internal static class RoomGeometryFaces
{
    /// <summary>
    /// Gets the faces of a room that a compiler writes, sector by sector (Z outer, X inner) in the order of the faces of each sector. A hidden room has
    /// none. A face without geometry, with the invisible texture, with a texture whose image is missing, or with texture coordinates out of bounds is
    /// left out; the last two are reported as warnings.
    /// </summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="maxTexCoordSpan">The largest span of texture coordinates the engine can draw on one face, in pixels.</param>
    /// <param name="reporter">Receives the warnings of the faces left out, or <see langword="null"/> to leave them out silently.</param>
    public static IEnumerable<RoomGeometryFace> Written(Room room, float maxTexCoordSpan, IProgressReporter? reporter)
    {
        if (room.Properties.Hidden)
            yield break;

        for (int z = 0; z < room.NumZSectors; ++z)
        {
            for (int x = 0; x < room.NumXSectors; ++x)
            {
                foreach (SectorFace face in room.Sectors[x, z].GetFaceTextures().Keys)
                {
                    var range = room.RoomGeometry.VertexRangeLookup.TryGetOrDefault(new SectorFaceIdentity(x, z, face));
                    var shape = room.GetFaceShape(x, z, face);

                    if (range.Count == 0)
                        continue;

                    TextureArea texture = room.Sectors[x, z].GetFaceTexture(face);

                    if (texture.TextureIsInvisible)
                        continue;

                    if (texture.TextureIsUnavailable)
                    {
                        reporter?.ReportWarn("Missing texture at sector (" + x + "," + z + ") in room " + room.Name + ". Check texture file location.");
                        continue;
                    }

                    if ((shape == FaceShape.Triangle && texture.AreTriangleCoordsOutOfBounds(maxTexCoordSpan)) ||
                        (shape == FaceShape.Quad && texture.AreQuadCoordsOutOfBounds(maxTexCoordSpan)))
                    {
                        reporter?.ReportWarn("Texture is out of bounds at sector (" + x + "," + z + ") in room " + room.Name + ". Wrong or resized texture file?");
                        continue;
                    }

                    yield return new RoomGeometryFace(x, z, face, shape, texture, range.Start);
                }
            }
        }
    }
}
