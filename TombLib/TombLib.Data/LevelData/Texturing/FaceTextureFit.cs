#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Which corners of a texture a face gets when the texture is applied to it: a triangle takes its half of the texture, a wall with a sloped edge the part of its height, and a ceiling the mirrored
/// texture.
/// </summary>
public static class FaceTextureFit
{
    /// <summary>Gets the texture that a face holds after a texture was applied to it. Nothing changes.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="pos">The sector in the room.</param>
    /// <param name="face">The face.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="uvFixer">Whether the texture is fitted to the shape of the face, as the UV fixer of the toolbar does; otherwise its corners go to the corners of the face as they are.</param>
    /// <param name="autocorrectCeiling">Whether a texture on a ceiling face is mirrored first, which makes it read as it does on a floor.</param>
    /// <param name="fitted">The texture that the face holds.</param>
    /// <returns><see langword="false"/> for a wall face that the room does not draw, which takes no fitted texture.</returns>
    public static bool TryFit(Room room, VectorInt2 pos, SectorFace face, TextureArea texture, bool uvFixer, bool autocorrectCeiling, out TextureArea fitted)
    {
        Sector sector = room.GetSector(pos);
        FaceShape shape = room.GetFaceShape(pos.X, pos.Y, face);

        // FIXME: Do we really need that now, when TextureOutOfBounds function was fixed?
        texture.ClampToBounds();

        // HACK: Ceiling vertex order is hardly messed up, we need to do some transforms.
        if (autocorrectCeiling && face.IsCeiling()) texture.Mirror();

        fitted = texture;

        if (!uvFixer ||
            (shape == FaceShape.Triangle && texture.TextureIsTriangle))
        {
            if (shape == FaceShape.Triangle)
            {
                if (face.IsCeiling())
                    fitted.Rotate(3); // WTF? But it works!
                fitted.TexCoord3 = fitted.TexCoord2;
            }

            return true;
        }

        switch (face)
        {
            case SectorFace.Floor:
            case SectorFace.Ceiling:
                SectorSurface surface = face == SectorFace.Floor ? sector.Floor : sector.Ceiling;
                if (shape == FaceShape.Quad)
                    break;
                if (room.RoomGeometry.IsCutAlongXEqualsZ(pos.X, pos.Y, face) ?? surface.SplitDirectionIsXEqualsZWithDiagonalSplit)
                {
                    if (surface.DiagonalSplit == DiagonalSplit.None)
                    {
                        Swap.Do(ref fitted.TexCoord0, ref fitted.TexCoord2);
                        fitted.TexCoord1 = fitted.TexCoord3;
                    }
                }
                else
                {
                    fitted.TexCoord0 = fitted.TexCoord1;
                    fitted.TexCoord1 = fitted.TexCoord2;
                    fitted.TexCoord2 = fitted.TexCoord3;
                }
                fitted.TexCoord3 = fitted.TexCoord2;
                break;

            case SectorFace.Floor_Triangle2:
            case SectorFace.Ceiling_Triangle2:
                SectorSurface surface2 = face == SectorFace.Floor_Triangle2 ? sector.Floor : sector.Ceiling;
                if (shape == FaceShape.Quad)
                    break;
                if (!(room.RoomGeometry.IsCutAlongXEqualsZ(pos.X, pos.Y, face) ?? surface2.SplitDirectionIsXEqualsZWithDiagonalSplit))
                {
                    fitted.TexCoord2 = fitted.TexCoord1;
                    fitted.TexCoord1 = fitted.TexCoord0;
                    fitted.TexCoord0 = fitted.TexCoord3;
                }
                else
                {
                    if (surface2.DiagonalSplit != DiagonalSplit.None)
                    {
                        Swap.Do(ref fitted.TexCoord0, ref fitted.TexCoord2);
                        fitted.TexCoord1 = fitted.TexCoord3;
                    }
                }
                fitted.TexCoord3 = fitted.TexCoord2;
                break;

            default:
                if (room.RoomGeometry != null)
                {
                    // Get current face
                    VertexRange vertexRange = new VertexRange(0, 0);
                    if (!room.RoomGeometry.VertexRangeLookup.TryGetValue(new SectorFaceIdentity(pos.X, pos.Y, face), out vertexRange))
                        return false;

                    if (vertexRange.Count == 6)
                    {
                        Vector3 p0 = room.RoomGeometry.VertexPositions[vertexRange.Start + 2];
                        Vector3 p1 = room.RoomGeometry.VertexPositions[vertexRange.Start + 0];
                        Vector3 p2 = room.RoomGeometry.VertexPositions[vertexRange.Start + 1];
                        Vector3 p3 = room.RoomGeometry.VertexPositions[vertexRange.Start + 3];

                        float maxUp = Math.Max(p0.Y, p1.Y);
                        float minDown = Math.Min(p2.Y, p3.Y);

                        float difference = maxUp - minDown;

                        float delta0 = (minDown - p3.Y) / difference;
                        float delta1 = (maxUp - p0.Y) / difference;
                        float delta2 = (maxUp - p1.Y) / difference;
                        float delta3 = (minDown - p2.Y) / difference;

                        if (texture.TexCoord0.X == texture.TexCoord1.X && texture.TexCoord3.X == texture.TexCoord2.X)
                        {
                            fitted.TexCoord0.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta0;
                            fitted.TexCoord1.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta1;
                            fitted.TexCoord2.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta2;
                            fitted.TexCoord3.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta3;
                        }
                        else
                        {
                            fitted.TexCoord0.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta0;
                            fitted.TexCoord1.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta1;
                            fitted.TexCoord2.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta2;
                            fitted.TexCoord3.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta3;
                        }
                    }
                    else
                    {
                        Vector3 p0 = room.RoomGeometry.VertexPositions[vertexRange.Start + 0];
                        Vector3 p1 = room.RoomGeometry.VertexPositions[vertexRange.Start + 1];
                        Vector3 p2 = room.RoomGeometry.VertexPositions[vertexRange.Start + 2];

                        float maxUp = Math.Max(Math.Max(p0.Y, p1.Y), p2.Y);
                        float minDown = Math.Min(Math.Min(p0.Y, p1.Y), p2.Y);
                        float difference = maxUp - minDown;

                        if (p0.X == p2.X && p0.Z == p2.Z)
                        {
                            float delta0 = (minDown - p2.Y) / difference;
                            float delta1 = (maxUp - p0.Y) / difference;
                            float delta2 = (maxUp - p1.Y) / difference;
                            float delta3 = (minDown - p1.Y) / difference;

                            if (texture.TexCoord0.X == texture.TexCoord1.X && texture.TexCoord3.X == texture.TexCoord2.X)
                            {
                                fitted.TexCoord0.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta0;
                                fitted.TexCoord1.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta1;
                                fitted.TexCoord2.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta2;
                                fitted.TexCoord3.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta3;
                            }
                            else
                            {
                                fitted.TexCoord0.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta0;
                                fitted.TexCoord1.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta1;
                                fitted.TexCoord2.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta2;
                                fitted.TexCoord3.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta3;
                            }

                            fitted.TexCoord3 = fitted.TexCoord0;
                            fitted.TexCoord0 = fitted.TexCoord1;
                            fitted.TexCoord1 = fitted.TexCoord2;
                            fitted.TexCoord2 = fitted.TexCoord3;
                        }
                        else
                        {

                            float delta0 = (minDown - p0.Y) / difference;
                            float delta1 = (maxUp - p0.Y) / difference;
                            float delta2 = (maxUp - p1.Y) / difference;
                            float delta3 = (minDown - p2.Y) / difference;

                            if (texture.TexCoord0.X == texture.TexCoord1.X && texture.TexCoord3.X == texture.TexCoord2.X)
                            {
                                fitted.TexCoord0.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta0;
                                fitted.TexCoord1.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta1;
                                fitted.TexCoord2.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta2;
                                fitted.TexCoord3.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta3;
                            }
                            else
                            {
                                fitted.TexCoord0.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta0;
                                fitted.TexCoord1.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta1;
                                fitted.TexCoord2.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta2;
                                fitted.TexCoord3.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta3;
                            }

                            fitted.TexCoord0 = fitted.TexCoord3;

                            Vector2 tempTexCoord = fitted.TexCoord2;
                            fitted.TexCoord2 = fitted.TexCoord3;
                            fitted.TexCoord3 = fitted.TexCoord0;
                            fitted.TexCoord0 = fitted.TexCoord1;
                            fitted.TexCoord1 = tempTexCoord;
                        }
                    }
                }
                break;
        }

        // FIXME: Do we really need that now, when TextureOutOfBounds function was fixed?
        fitted.ClampToBounds();

        return true;
    }
}
