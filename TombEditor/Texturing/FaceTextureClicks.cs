#nullable enable

using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Texturing;

/// <summary>
/// The clicks of the texturing mouse in the 3D view that work on the texture that a face has: Shift turns it, Ctrl mirrors it and Alt picks it. The clicks that put the selected texture on faces
/// are in <see cref="FaceTexturing"/>.
/// </summary>
/// <param name="editor">The editor.</param>
public sealed class FaceTextureClicks(Editor editor)
{
    /// <summary>Turns the texture of a face by one corner, as one geometry step of the selected room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector.</param>
    /// <param name="face">The face.</param>
    public void Rotate(Room room, VectorInt2 position, SectorFace face)
    {
        TextureArea texture = room.GetSector(position).GetFaceTexture(face);

        texture.Rotate(1, IsTriangle(room, position, face));
        Replace(room, position, face, texture);
    }

    /// <summary>Mirrors the texture of a face, as one geometry step of the selected room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector.</param>
    /// <param name="face">The face.</param>
    public void Mirror(Room room, VectorInt2 position, SectorFace face)
    {
        TextureArea texture = room.GetSector(position).GetFaceTexture(face);

        texture.Mirror(IsTriangle(room, position, face));
        Replace(room, position, face, texture);
    }

    /// <summary>
    /// Selects the texture of a face and shows it on the texture map. A setting keeps the blend mode and the sides of the texture that was selected before. A face without a texture changes nothing.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector.</param>
    /// <param name="face">The face.</param>
    public void Pick(Room room, VectorInt2 position, SectorFace face)
    {
        TextureArea texture = room.GetSector(position).GetFaceTexture(face);

        if (texture.TextureIsUnavailable)
            return;

        bool isInvisible = texture.TextureIsInvisible;

        if (isInvisible)
            texture = TextureArea.Invisible;

        if (editor.Settings.Get(TextureMapSettings.PickTextureWithoutAttributes))
        {
            texture.BlendMode = editor.SelectedTexture.BlendMode;
            texture.DoubleSided = editor.SelectedTexture.DoubleSided;
        }

        if (isInvisible)
        {
            editor.SelectedTexture = texture;
            return;
        }

        if (face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2)
            texture.Mirror(texture.TextureIsTriangle);

        editor.SelectTextureAndCenterView(texture.RestoreQuad());
    }

    private void Replace(Room room, VectorInt2 position, SectorFace face, TextureArea texture)
    {
        editor.UndoManager.PushGeometryChanged(editor.SelectedRoom);
        room.GetSector(position).SetFaceTexture(face, texture);
        room.RoomGeometry.UpdateFaceTexture(position.X, position.Y, face, texture, texture.DoubleSided);
        editor.RoomTextureChange(room);
    }

    private static bool IsTriangle(Room room, VectorInt2 position, SectorFace face)
        => room.GetFaceShape(position.X, position.Y, face) == FaceShape.Triangle;
}
