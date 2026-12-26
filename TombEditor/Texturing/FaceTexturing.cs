#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Texturing;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Texturing;

/// <summary>
/// The texturing of faces in the editor: what the Fill, Group, Brush, Pencil and Grid paint tools, the Texture floor, Texture ceiling and Texture walls commands, the clearing of
/// textures and the agent cores of texturing (<see cref="TexturingServices"/>) do to the faces of a room.
/// </summary>
/// <remarks>
/// <para>
/// An application pushes its undo step first (unless the caller disabled it to push its own, as a drag does), fits the texture to the shape of each face when the UV fixer of the toolbar is on,
/// and raises the change of the textures of the room once. Applying the invisible texture can switch the room to a skybox (an option of the configuration), in the same undo step.
/// </para>
/// <para>
/// The toast about a double-sided texture on a face that is not a portal is shown once and then again every twentieth time. The count is kept for the whole program, so it goes on when another
/// level is opened.
/// </para>
/// </remarks>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selectionService">The selection of the user.</param>
/// <param name="modes">Holds the tool of the user, which says whether the UV fixer of the toolbar is on.</param>
/// <param name="settings">The settings, which say whether to warn about attributes and whether the invisible texture makes a skybox.</param>
/// <param name="notifications">Shows messages to the user.</param>
public sealed class FaceTexturing(
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selectionService,
    IModeService modes,
    ISettings settings,
    INotificationService notifications)
{
    // The two triangles of a floor and of a ceiling, which texturing a whole sector covers both of.
    private static readonly SectorFace[] s_floorTriangles = [SectorFace.Floor, SectorFace.Floor_Triangle2];
    private static readonly SectorFace[] s_ceilingTriangles = [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

    private static bool s_attributeWarningShown;
    private static int s_attributeWarningCount;

    /// <summary>
    /// Removes the textures of every face of every room of a level, as one undo step for the rooms that had a textured face.
    /// </summary>
    /// <param name="level">The level.</param>
    public void ClearAll(Level level)
    {
        var emptyTexture = new TextureArea() { Texture = null };

        // One undo step for the geometry of every room that has a textured face, taken before any texture changes.
        var texturedRooms = level.ExistingRooms
            .Where(room => room.Sectors.Cast<Sector>().Any(sector => sector.GetFaceTextures().Values.Any(texture => texture.Texture != null)))
            .ToList();

        if (texturedRooms.Count > 0)
            history.PushGeometryChanged(texturedRooms);

        foreach (var room in level.Rooms)
        {
            if (room is not null)
            {
                var selection = new SectorSelection { Region = new RectangleInt2(VectorInt2.Zero, new VectorInt2(room.NumXSectors - 1, room.NumZSectors - 1)) };

                TexturizeAll(room, selection, emptyTexture, SectorFaceType.Floor, disableUndo: true);
                TexturizeAll(room, selection, emptyTexture, SectorFaceType.Ceiling, disableUndo: true);
                TexturizeAll(room, selection, emptyTexture, SectorFaceType.Wall, disableUndo: true);
            }
        }
    }

    private static bool FaceIsPortal(Room room, VectorInt2 pos, SectorFace face)
    {
        if (face.IsNonDiagonalWall())
            return room.Sectors[pos.X, pos.Y].WallPortal != null;
        else if (face.IsFloor())
            return room.Sectors[pos.X, pos.Y].FloorPortal != null;
        else if (face.IsCeiling())
            return room.Sectors[pos.X, pos.Y].CeilingPortal != null;
        else if (face.IsDiagonal())
            return false; // TODO: In TombEngine, possibly diagonal portals can be implemented?
        else
            return false;
    }

    private void CheckTextureAttributes(Room room, VectorInt2 pos, SectorFace face, TextureArea texture)
    {
        if (!settings.Get(TextureMapSettings.WarnAboutIncorrectAttributes))
            return;

        // Identify if double-sided texture is applied to non-double-sided face

        if (texture.DoubleSided && !FaceIsPortal(room, pos, face))
        {
            if (!s_attributeWarningShown)
                notifications.NotifyOrClear("Double-sided texture is applied to a single-sided face.\n" +
                                            "Check if it's intentional.", PopupType.Warning);

            // Increase message count and reset it every 20th time to make sure user is aware of the message.

            s_attributeWarningCount++;

            if (s_attributeWarningCount > 20)
            {
                s_attributeWarningCount = 0;
                s_attributeWarningShown = false;
            }
            else
                s_attributeWarningShown = true;
        }
        else
            s_attributeWarningShown = false;
    }

    private bool ShouldAutoSwitchToSkybox(Room room, TextureArea texture)
        => settings.Get(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture) &&
            !room.Properties.FlagHorizon && texture.Texture == TextureInvisible.Instance; // Clearing a texture (null) does not make a skybox.

    private void SwitchToSkybox(Room room)
    {
        room.Properties.FlagHorizon = true;
        document.AnnounceRoomPropertiesChange(room);
    }

    /// <summary>
    /// Pushes the undo step of a texture application. When the application switches the room to a skybox, the step holds the geometry and the room properties, so one undo restores both,
    /// and the switch happens here.
    /// </summary>
    /// <param name="room">The room that is textured.</param>
    /// <param name="texture">The texture that is applied.</param>
    public void PushTextureUndo(Room room, TextureArea texture)
    {
        if (!ShouldAutoSwitchToSkybox(room, texture))
        {
            history.PushGeometryChanged(room);
            return;
        }

        history.PushGeometryAndRoomPropertiesChanged(room, room);
        SwitchToSkybox(room);
    }

    /// <summary>
    /// Applies a texture to one face without an undo step and without the change event of the room; the caller pushes the step and raises the event once for all its faces.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The sector in the room.</param>
    /// <param name="face">The face.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="autocorrectCeiling">Whether a texture on a ceiling face is mirrored first, which makes it read as it does on a floor.</param>
    /// <param name="options">The UV fixer and the warnings that an agent command gives explicitly, or <see langword="null"/> for the toolbar and the configuration.</param>
    /// <returns><see langword="true"/> when the face changed.</returns>
    public bool ApplyTextureToFace(Room room, VectorInt2 pos, SectorFace face, TextureArea texture, bool autocorrectCeiling = true, FaceTexturingOptions? options = null)
    {
        bool uvFixer = options?.UvFixer ?? modes.Tool.TextureUVFixer;
        bool warn = options?.WarnAboutAttributes ?? true;

        // Callers that push their own undo step switch the room before this point. Only callers that disabled
        // undo (brush and grid-paint drags) get here with the switch pending, and it gets its own step.
        if (ShouldAutoSwitchToSkybox(room, texture))
        {
            history.PushRoomPropertiesChanged(room);
            SwitchToSkybox(room);
        }

        Sector sector = room.GetSector(pos);
        FaceShape shape = room.GetFaceShape(pos.X, pos.Y, face);
        bool wasDoubleSided = sector.GetFaceTexture(face).DoubleSided;
        bool textureApplied = false;

        // FIXME: Do we really need that now, when TextureOutOfBounds function was fixed?
        texture.ClampToBounds();

        // HACK: Ceiling vertex order is hardly messed up, we need to do some transforms.
        if (autocorrectCeiling && face.IsCeiling()) texture.Mirror();

        if (!uvFixer ||
            (shape == FaceShape.Triangle && texture.TextureIsTriangle))
        {
            if (shape == FaceShape.Triangle)
            {
                if (face.IsCeiling())
                    texture.Rotate(3); // WTF? But it works!
                texture.TexCoord3 = texture.TexCoord2;
            }

            textureApplied = sector.SetFaceTexture(face, texture);

            if (textureApplied)
            {
                TextureArea currentTexture = sector.GetFaceTexture(face);
                if (warn)
                    CheckTextureAttributes(room, pos, face, currentTexture);
                room.RoomGeometry.UpdateFaceTexture(pos.X, pos.Y, face, currentTexture, wasDoubleSided);
            }

            return textureApplied;
        }

        TextureArea processedTexture = texture;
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
                        Swap.Do(ref processedTexture.TexCoord0, ref processedTexture.TexCoord2);
                        processedTexture.TexCoord1 = processedTexture.TexCoord3;
                    }
                }
                else
                {
                    processedTexture.TexCoord0 = processedTexture.TexCoord1;
                    processedTexture.TexCoord1 = processedTexture.TexCoord2;
                    processedTexture.TexCoord2 = processedTexture.TexCoord3;
                }
                processedTexture.TexCoord3 = processedTexture.TexCoord2;
                break;

            case SectorFace.Floor_Triangle2:
            case SectorFace.Ceiling_Triangle2:
                SectorSurface surface2 = face == SectorFace.Floor_Triangle2 ? sector.Floor : sector.Ceiling;
                if (shape == FaceShape.Quad)
                    break;
                if (!(room.RoomGeometry.IsCutAlongXEqualsZ(pos.X, pos.Y, face) ?? surface2.SplitDirectionIsXEqualsZWithDiagonalSplit))
                {
                    processedTexture.TexCoord2 = processedTexture.TexCoord1;
                    processedTexture.TexCoord1 = processedTexture.TexCoord0;
                    processedTexture.TexCoord0 = processedTexture.TexCoord3;
                }
                else
                {
                    if (surface2.DiagonalSplit != DiagonalSplit.None)
                    {
                        Swap.Do(ref processedTexture.TexCoord0, ref processedTexture.TexCoord2);
                        processedTexture.TexCoord1 = processedTexture.TexCoord3;
                    }
                }
                processedTexture.TexCoord3 = processedTexture.TexCoord2;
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
                            processedTexture.TexCoord0.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta0;
                            processedTexture.TexCoord1.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta1;
                            processedTexture.TexCoord2.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta2;
                            processedTexture.TexCoord3.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta3;
                        }
                        else
                        {
                            processedTexture.TexCoord0.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta0;
                            processedTexture.TexCoord1.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta1;
                            processedTexture.TexCoord2.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta2;
                            processedTexture.TexCoord3.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta3;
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
                                processedTexture.TexCoord0.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta0;
                                processedTexture.TexCoord1.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta1;
                                processedTexture.TexCoord2.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta2;
                                processedTexture.TexCoord3.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta3;
                            }
                            else
                            {
                                processedTexture.TexCoord0.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta0;
                                processedTexture.TexCoord1.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta1;
                                processedTexture.TexCoord2.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta2;
                                processedTexture.TexCoord3.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta3;
                            }

                            processedTexture.TexCoord3 = processedTexture.TexCoord0;
                            processedTexture.TexCoord0 = processedTexture.TexCoord1;
                            processedTexture.TexCoord1 = processedTexture.TexCoord2;
                            processedTexture.TexCoord2 = processedTexture.TexCoord3;
                        }
                        else
                        {

                            float delta0 = (minDown - p0.Y) / difference;
                            float delta1 = (maxUp - p0.Y) / difference;
                            float delta2 = (maxUp - p1.Y) / difference;
                            float delta3 = (minDown - p2.Y) / difference;

                            if (texture.TexCoord0.X == texture.TexCoord1.X && texture.TexCoord3.X == texture.TexCoord2.X)
                            {
                                processedTexture.TexCoord0.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta0;
                                processedTexture.TexCoord1.Y += (texture.TexCoord0.Y - texture.TexCoord1.Y) * delta1;
                                processedTexture.TexCoord2.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta2;
                                processedTexture.TexCoord3.Y += (texture.TexCoord3.Y - texture.TexCoord2.Y) * delta3;
                            }
                            else
                            {
                                processedTexture.TexCoord0.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta0;
                                processedTexture.TexCoord1.X += (texture.TexCoord0.X - texture.TexCoord1.X) * delta1;
                                processedTexture.TexCoord2.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta2;
                                processedTexture.TexCoord3.X += (texture.TexCoord3.X - texture.TexCoord2.X) * delta3;
                            }

                            processedTexture.TexCoord0 = processedTexture.TexCoord3;

                            Vector2 tempTexCoord = processedTexture.TexCoord2;
                            processedTexture.TexCoord2 = processedTexture.TexCoord3;
                            processedTexture.TexCoord3 = processedTexture.TexCoord0;
                            processedTexture.TexCoord0 = processedTexture.TexCoord1;
                            processedTexture.TexCoord1 = tempTexCoord;
                        }
                    }
                }
                break;
        }

        // FIXME: Do we really need that now, when TextureOutOfBounds function was fixed?
        processedTexture.ClampToBounds();

        // Try to apply texture (returns false if same texture is already applied)
        textureApplied = sector.SetFaceTexture(face, processedTexture);

        // Check if texture attributes are correct
        if (textureApplied)
        {
            TextureArea currentTexture = sector.GetFaceTexture(face);
            if (warn)
                CheckTextureAttributes(room, pos, face, currentTexture);
            room.RoomGeometry?.UpdateFaceTexture(pos.X, pos.Y, face, currentTexture, wasDoubleSided);
        }

        return textureApplied;
    }

    /// <summary>
    /// Applies a texture to one face, as the Brush and Pencil tools do.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The sector in the room.</param>
    /// <param name="face">The face.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="disableUndo">Whether the caller pushed the undo step itself (a drag pushes one for all its faces).</param>
    /// <returns><see langword="true"/> when the face changed.</returns>
    public bool ApplyTexture(Room room, VectorInt2 pos, SectorFace face, TextureArea texture, bool disableUndo = false)
    {
        if (!disableUndo)
            PushTextureUndo(room, texture);

        texture = KeepParentAreaOfPart(texture);

        bool textureApplied = ApplyTextureToFace(room, pos, face, texture);

        if (textureApplied)
            document.AnnounceRoomTextureChange(room);

        return textureApplied;
    }

    // A part that a group tool cut out of a texture keeps the whole texture as its parent area on other faces too, so it plays the same animation there. An area that is not around the texture,
    // which would show the face as out of bounds, and one that is the texture itself say nothing about it.
    private static TextureArea KeepParentAreaOfPart(TextureArea texture)
    {
        // The corners of a part are rounded, so they can be a little outside.
        const float margin = 0.01f;

        Rectangle2 area = texture.GetRect();

        if (!texture.ParentArea.Inflate(margin).Contains(area) || area.Inflate(margin).Contains(texture.ParentArea))
            texture.ClearParentArea();

        return texture;
    }

    /// <summary>
    /// Gets the wall faces of one side of a sector that a section takes, each with its highest and its lowest point.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The sector in the room.</param>
    /// <param name="direction">The side of the sector.</param>
    /// <param name="section">The floor part, the ceiling part or the whole wall.</param>
    /// <returns>The faces, each with its highest and its lowest point in world units, or <see langword="null"/> for a sector outside the room.</returns>
    public static Dictionary<SectorFace, float[]>? GetFaces(Room room, VectorInt2 pos, Direction direction, SectorFaceType section)
    {
        var sector = room.GetSectorTry(pos.X, pos.Y);
        if (sector == null)
            return null;

        bool sectionIsWall = sector.IsAnyWall;

        var segments = new Dictionary<SectorFace, float[]>();

        switch (direction)
        {
            case Direction.PositiveZ:
                if (section == SectorFaceType.Ceiling || sectionIsWall)
                {
                    var positiveZ_WS = SectorFace.Wall_PositiveZ_WS;

                    if (room.IsFaceDefined(pos.X, pos.Y, positiveZ_WS))
                        segments.Add(positiveZ_WS, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, positiveZ_WS), room.GetFaceLowestPoint(pos.X, pos.Y, positiveZ_WS) });

                    for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.PositiveZ, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }
                if (section == SectorFaceType.Floor || sectionIsWall)
                {
                    var positiveZ_QA = SectorFace.Wall_PositiveZ_QA;

                    if (room.IsFaceDefined(pos.X, pos.Y, positiveZ_QA))
                        segments.Add(positiveZ_QA, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, positiveZ_QA), room.GetFaceLowestPoint(pos.X, pos.Y, positiveZ_QA) });

                    for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraFloorSplitFace(Direction.PositiveZ, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }

                var positiveZ_Middle = SectorFace.Wall_PositiveZ_Middle;

                if (room.IsFaceDefined(pos.X, pos.Y, positiveZ_Middle))
                    segments.Add(positiveZ_Middle, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, positiveZ_Middle), room.GetFaceLowestPoint(pos.X, pos.Y, positiveZ_Middle) });
                break;

            case Direction.NegativeZ:
                if (section == SectorFaceType.Ceiling || sectionIsWall)
                {
                    var negativeZ_WS = SectorFace.Wall_NegativeZ_WS;

                    if (room.IsFaceDefined(pos.X, pos.Y, negativeZ_WS))
                        segments.Add(negativeZ_WS, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, negativeZ_WS), room.GetFaceLowestPoint(pos.X, pos.Y, negativeZ_WS) });

                    for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.NegativeZ, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }
                if (section == SectorFaceType.Floor || sectionIsWall)
                {
                    var negativeZ_QA = SectorFace.Wall_NegativeZ_QA;

                    if (room.IsFaceDefined(pos.X, pos.Y, negativeZ_QA))
                        segments.Add(negativeZ_QA, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, negativeZ_QA), room.GetFaceLowestPoint(pos.X, pos.Y, negativeZ_QA) });

                    for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraFloorSplitFace(Direction.NegativeZ, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }

                var negativeZ_Middle = SectorFace.Wall_NegativeZ_Middle;

                if (room.IsFaceDefined(pos.X, pos.Y, negativeZ_Middle))
                    segments.Add(negativeZ_Middle, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, negativeZ_Middle), room.GetFaceLowestPoint(pos.X, pos.Y, negativeZ_Middle) });
                break;

            case Direction.PositiveX:
                if (section == SectorFaceType.Ceiling || sectionIsWall)
                {
                    var positiveX_WS = SectorFace.Wall_PositiveX_WS;

                    if (room.IsFaceDefined(pos.X, pos.Y, positiveX_WS))
                        segments.Add(positiveX_WS, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, positiveX_WS), room.GetFaceLowestPoint(pos.X, pos.Y, positiveX_WS) });

                    for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.PositiveX, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }
                if (section == SectorFaceType.Floor || sectionIsWall)
                {
                    var positiveX_QA = SectorFace.Wall_PositiveX_QA;

                    if (room.IsFaceDefined(pos.X, pos.Y, positiveX_QA))
                        segments.Add(positiveX_QA, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, positiveX_QA), room.GetFaceLowestPoint(pos.X, pos.Y, positiveX_QA) });

                    for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraFloorSplitFace(Direction.PositiveX, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }

                var positiveX_Middle = SectorFace.Wall_PositiveX_Middle;

                if (room.IsFaceDefined(pos.X, pos.Y, positiveX_Middle))
                    segments.Add(positiveX_Middle, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, positiveX_Middle), room.GetFaceLowestPoint(pos.X, pos.Y, positiveX_Middle) });
                break;

            case Direction.NegativeX:
                if (section == SectorFaceType.Ceiling || sectionIsWall)
                {
                    var negativeX_WS = SectorFace.Wall_NegativeX_WS;

                    if (room.IsFaceDefined(pos.X, pos.Y, negativeX_WS))
                        segments.Add(negativeX_WS, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, negativeX_WS), room.GetFaceLowestPoint(pos.X, pos.Y, negativeX_WS) });

                    for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.NegativeX, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }
                if (section == SectorFaceType.Floor || sectionIsWall)
                {
                    var negativeX_QA = SectorFace.Wall_NegativeX_QA;

                    if (room.IsFaceDefined(pos.X, pos.Y, negativeX_QA))
                        segments.Add(negativeX_QA, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, negativeX_QA), room.GetFaceLowestPoint(pos.X, pos.Y, negativeX_QA) });

                    for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraFloorSplitFace(Direction.NegativeX, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }

                var negativeX_Middle = SectorFace.Wall_NegativeX_Middle;

                if (room.IsFaceDefined(pos.X, pos.Y, negativeX_Middle))
                    segments.Add(negativeX_Middle, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, negativeX_Middle), room.GetFaceLowestPoint(pos.X, pos.Y, negativeX_Middle) });
                break;

            case Direction.Diagonal:
                if (section == SectorFaceType.Ceiling || sectionIsWall)
                {
                    // A step whose halves cross also has a face on its other side.
                    foreach (SectorFace face in (ReadOnlySpan<SectorFace>)[SectorFace.Wall_Diagonal_WS, SectorFace.Wall_Diagonal_WS_Reverse])
                    {
                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, [room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face)]);
                    }

                    for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.Diagonal, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }
                if (section == SectorFaceType.Floor || sectionIsWall)
                {
                    foreach (SectorFace face in (ReadOnlySpan<SectorFace>)[SectorFace.Wall_Diagonal_QA, SectorFace.Wall_Diagonal_QA_Reverse])
                    {
                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, [room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face)]);
                    }

                    for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
                    {
                        var face = SectorFaceExtensions.GetExtraFloorSplitFace(Direction.Diagonal, i);

                        if (room.IsFaceDefined(pos.X, pos.Y, face))
                            segments.Add(face, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, face), room.GetFaceLowestPoint(pos.X, pos.Y, face) });
                    }
                }

                var diagonalMiddle = SectorFace.Wall_Diagonal_Middle;

                if (room.IsFaceDefined(pos.X, pos.Y, diagonalMiddle))
                    segments.Add(diagonalMiddle, new float[2] { room.GetFaceHighestPoint(pos.X, pos.Y, diagonalMiddle), room.GetFaceLowestPoint(pos.X, pos.Y, diagonalMiddle) });
                break;
        }

        return segments;
    }

    private static float[] GetAreaExtremums(Room room, RectangleInt2 area, Direction direction, SectorFaceType type)
    {
        float maxHeight = float.MinValue;
        float minHeight = float.MaxValue;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                var segments = GetFaces(room, new VectorInt2(x, z), direction, type);
                if (segments == null)
                    continue;

                foreach (var segment in segments)
                {
                    minHeight = Math.Min(minHeight, segment.Value[1]);
                    maxHeight = Math.Max(maxHeight, segment.Value[0]);
                }
            }

        return new float[2] { minHeight, maxHeight };
    }

    /// <summary>
    /// Textures the faces of one side of a sector that a section takes, stretched over their height, or over the given heights, and optionally a part of the width.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The sector in the room.</param>
    /// <param name="direction">The side of the sector.</param>
    /// <param name="section">The floor part, the ceiling part or the whole wall.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="subdivisions">The number of further sectors that share the width of the texture.</param>
    /// <param name="iteration">Which part of the width this sector takes, from 0.</param>
    /// <param name="overrideHeights">The lowest and the highest point that the texture spans, or <see langword="null"/> for the faces of this side.</param>
    /// <param name="options">The UV fixer and the warnings that an agent command gives explicitly, or <see langword="null"/> for the toolbar and the configuration.</param>
    /// <param name="rows">The row of the texture that each face takes instead of a part by its height, or <see langword="null"/> for the heights.</param>
    public void TexturizeWallSection(Room room, VectorInt2 pos, Direction direction, SectorFaceType section, TextureArea texture, int subdivisions = 0, int iteration = 0, float[]? overrideHeights = null, FaceTexturingOptions? options = null, WallPieceRows? rows = null)
    {
        if (subdivisions < 0 || iteration < 0)
            subdivisions = 0;

        if (overrideHeights?.Count() != 2)
            overrideHeights = null;

        var segments = GetFaces(room, pos, direction, section) ?? throw new ArgumentOutOfRangeException(nameof(pos), pos, "The sector is outside the room.");

        var processedTexture = texture;
        processedTexture.ParentArea = texture.GetRect();
        float minSectionHeight = float.MaxValue;
        float maxSectionHeight = float.MinValue;

        if (overrideHeights == null)
        {
            foreach (var segment in segments)
            {
                minSectionHeight = Math.Min(minSectionHeight, segment.Value[1]);
                maxSectionHeight = Math.Max(maxSectionHeight, segment.Value[0]);
            }
        }
        else
        {
            minSectionHeight = overrideHeights[0];
            maxSectionHeight = overrideHeights[1];
        }

        float sectionHeight = maxSectionHeight - minSectionHeight;
        bool inverted = false;

        foreach (var segment in segments)
        {
            float currentHighestPoint = Math.Abs(segment.Value[0] - maxSectionHeight) / sectionHeight;
            float currentLowestPoint = Math.Abs(maxSectionHeight - segment.Value[1]) / sectionHeight;

            if (rows is not null)
            {
                int row = rows.RowOf(segment.Key);

                currentHighestPoint = (float)row / rows.Count;
                currentLowestPoint = (float)(row + 1) / rows.Count;
            }

            if (texture.TexCoord0.X == texture.TexCoord1.X && texture.TexCoord3.X == texture.TexCoord2.X)
            {
                float textureHeight = texture.TexCoord0.Y - texture.TexCoord1.Y;

                processedTexture.TexCoord0.Y = texture.TexCoord1.Y + textureHeight * currentLowestPoint;
                processedTexture.TexCoord3.Y = texture.TexCoord2.Y + textureHeight * currentLowestPoint;
                processedTexture.TexCoord1.Y = texture.TexCoord1.Y + textureHeight * currentHighestPoint;
                processedTexture.TexCoord2.Y = texture.TexCoord2.Y + textureHeight * currentHighestPoint;

                if (subdivisions > 0)
                {
                    float stride = (texture.TexCoord2.X - texture.TexCoord1.X) / (subdivisions + 1);

                    if (inverted == false & (direction == Direction.NegativeX || direction == Direction.PositiveZ))
                    {
                        inverted = true;
                        iteration = subdivisions - iteration;
                    }

                    processedTexture.TexCoord0.X = texture.TexCoord0.X + stride * iteration;
                    processedTexture.TexCoord1.X = texture.TexCoord1.X + stride * iteration;
                    processedTexture.TexCoord3.X = texture.TexCoord3.X - stride * (subdivisions - iteration);
                    processedTexture.TexCoord2.X = texture.TexCoord2.X - stride * (subdivisions - iteration);
                }

            }
            else
            {
                float textureWidth = texture.TexCoord3.X - texture.TexCoord2.X;

                processedTexture.TexCoord3.X = texture.TexCoord2.X + textureWidth * currentLowestPoint;
                processedTexture.TexCoord0.X = texture.TexCoord1.X + textureWidth * currentLowestPoint;
                processedTexture.TexCoord2.X = texture.TexCoord2.X + textureWidth * currentHighestPoint;
                processedTexture.TexCoord1.X = texture.TexCoord1.X + textureWidth * currentHighestPoint;

                if (subdivisions > 0)
                {
                    float stride = (texture.TexCoord0.Y - texture.TexCoord3.Y) / (subdivisions + 1);

                    if (inverted == false & (direction == Direction.PositiveX || direction == Direction.NegativeZ))
                    {
                        inverted = true;
                        iteration = subdivisions - iteration;
                    }

                    processedTexture.TexCoord2.Y = texture.TexCoord2.Y + stride * iteration;
                    processedTexture.TexCoord3.Y = texture.TexCoord3.Y + stride * iteration;
                    processedTexture.TexCoord1.Y = texture.TexCoord1.Y - stride * (subdivisions - iteration);
                    processedTexture.TexCoord0.Y = texture.TexCoord0.Y - stride * (subdivisions - iteration);
                }
            }

            ApplyTextureToFace(room, pos, segment.Key, processedTexture, options: options);
        }
    }

    /// <summary>
    /// Stretches one texture over an area, as the Group and Grid paint tools do: over the floors or the ceilings, or over the walls of the side of the picked face.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="selection">The area that the texture spans, or <see cref="SectorSelection.None"/> for the area of the selected room.</param>
    /// <param name="workArea">The sectors that take the texture, or <see cref="SectorSelection.None"/> for all of the area.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="pickedFace">The face that the user picked; its kind and side decide the faces that are textured.</param>
    /// <param name="subdivideWalls">Whether each wall sector takes the whole texture instead of a part of it.</param>
    /// <param name="unifyHeight">Whether the walls share the height of the highest and the lowest wall of the area.</param>
    /// <param name="disableUndo">Whether the caller pushed the undo step itself.</param>
    /// <param name="options">The UV fixer and the warnings that an agent command gives explicitly, or <see langword="null"/> for the toolbar and the configuration.</param>
    /// <param name="rows">The rows of the texture that the pieces of the walls take, whatever their heights are, or <see langword="null"/> to stretch the texture over the height of the walls.</param>
    public void TexturizeGroup(Room room, SectorSelection selection, SectorSelection workArea, TextureArea texture, SectorFace pickedFace, bool subdivideWalls, bool unifyHeight, bool disableUndo = false, FaceTexturingOptions? options = null, WallPieceRows? rows = null)
    {
        if (!disableUndo)
            PushTextureUndo(room, texture);

        if (pickedFace.IsCeiling()) texture.Mirror();
        RectangleInt2 area = selection != SectorSelection.None ? selection.Bounds : (selectionService.Room ?? room).LocalArea;

        if (pickedFace.IsWall())
        {
            int xSubs = subdivideWalls ? 0 : area.X1 - area.X0;
            int zSubs = subdivideWalls ? 0 : area.Y1 - area.Y0;

            for (int x = area.X0, iterX = 0; x <= area.X1; x++, iterX++)
                for (int z = area.Y0, iterZ = 0; z <= area.Y1; z++, iterZ++)
                {
                    if (room.CoordinateInvalid(x, z) || (workArea != SectorSelection.None && !workArea.Region.Contains(x, z)))
                        continue;

                    Direction direction = pickedFace.GetDirection();
                    SectorFaceType faceType = pickedFace.GetFaceType();

                    switch (direction)
                    {
                        case Direction.PositiveZ:
                        case Direction.NegativeZ:
                            TexturizeWallSection(room, new VectorInt2(x, z), direction, faceType, texture, xSubs, iterX, unifyHeight ? GetAreaExtremums(room, area, direction, faceType) : null, options, rows);
                            break;

                        case Direction.PositiveX:
                        case Direction.NegativeX:
                            TexturizeWallSection(room, new VectorInt2(x, z), direction, faceType, texture, zSubs, iterZ, unifyHeight ? GetAreaExtremums(room, area, direction, faceType) : null, options, rows);
                            break;

                        case Direction.Diagonal:
                            TexturizeWallSection(room, new VectorInt2(x, z), Direction.Diagonal, faceType, texture, options: options, rows: rows);
                            break;
                    }
                }
        }
        else
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    if (room.CoordinateInvalid(x, z) || (workArea != SectorSelection.None && !workArea.Region.Contains(x, z)))
                        continue;

                    TextureArea currentTexture = TextureSpan.ForSector(texture, area, new VectorInt2(x, z));

                    // A sector held as one diagonal half takes the texture on that half's triangle only.
                    SectorPart part = workArea != SectorSelection.None ? workArea.Region.PartAt(x, z) : SectorPart.Whole;
                    bool ceiling = pickedFace is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2;

                    if (!ceiling && pickedFace is not (SectorFace.Floor or SectorFace.Floor_Triangle2))
                        continue;

                    foreach (SectorFace face in ceiling ? s_ceilingTriangles : s_floorTriangles)
                    {
                        if (SectorHalf.TexturesFace(room.Sectors[x, z], part, face))
                            ApplyTextureToFace(room, new VectorInt2(x, z), face, currentTexture, !ceiling, options);
                    }
                }
            }
        }

        document.AnnounceRoomTextureChange(room);
    }

    /// <summary>
    /// Applies one texture to every face of a kind in an area, as the Fill tool and the Texture floor, Texture ceiling and Texture walls commands do.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="selection">The sectors, or an invalid selection for the area of the selected room; a sector held as one diagonal half takes the texture on that half only.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="type">The floors, the ceilings or the walls.</param>
    /// <param name="disableUndo">Whether the caller pushed the undo step itself.</param>
    public void TexturizeAll(Room room, SectorSelection selection, TextureArea texture, SectorFaceType type, bool disableUndo = false)
    {
        if (!disableUndo)
            PushTextureUndo(room, texture);

        if (type == SectorFaceType.Ceiling) texture.Mirror();
        SectorRegion region = selection.Valid ? selection.Region : (selectionService.Room ?? room).LocalArea;
        RectangleInt2 area = region.Bounds;

        texture = KeepParentAreaOfPart(texture);

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];
                SectorPart part = region.PartAt(x, z);

                switch (type)
                {
                    case SectorFaceType.Floor:
                    case SectorFaceType.Ceiling:
                        if (sector.IsFullWall)
                            break;

                        // A sector held as one diagonal half takes the texture on that half's triangle only.
                        foreach (SectorFace face in type == SectorFaceType.Floor ? s_floorTriangles : s_ceilingTriangles)
                        {
                            if (SectorHalf.TexturesFace(sector, part, face))
                                ApplyTextureToFace(room, new VectorInt2(x, z), face, texture);
                        }
                        break;

                    case SectorFaceType.Wall:
                        foreach (SectorFace face in SectorFaceExtensions.GetWalls())
                            if (room.IsFaceDefined(x, z, face))
                                ApplyTextureToFace(room, new VectorInt2(x, z), face, texture);
                        break;
                }

            }

        document.AnnounceRoomTextureChange(room);
    }
}
