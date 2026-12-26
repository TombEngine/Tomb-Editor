#nullable enable

using TombEditor.Documents;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Texturing;

/// <summary>
/// The clicks of the texturing mouse in the 3D view that work on the texture that a face has: Shift turns it, Ctrl mirrors it and Alt picks it. The clicks that put the selected texture on faces
/// are in <see cref="FaceTexturing"/>.
/// </summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">Holds the texture that painting applies.</param>
/// <param name="settings">The settings, which say whether a picked texture keeps the attributes of the one before.</param>
/// <param name="shell">Shows a picked texture in the texture panel.</param>
public sealed class FaceTextureClicks(
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    IPickService picks,
    ISettings settings,
    IShellCommands shell)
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

        if (settings.Get(TextureMapSettings.PickTextureWithoutAttributes))
        {
            texture.BlendMode = picks.Texture.BlendMode;
            texture.DoubleSided = picks.Texture.DoubleSided;
        }

        if (isInvisible)
        {
            picks.SelectTexture(texture);
            return;
        }

        if (face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2)
            texture.Mirror(texture.TextureIsTriangle);

        shell.ShowTexture(texture.RestoreQuad());
    }

    private void Replace(Room room, VectorInt2 position, SectorFace face, TextureArea texture)
    {
        if (selection.Room is { } selected)
            history.PushGeometryChanged(selected);

        room.GetSector(position).SetFaceTexture(face, texture);
        room.RoomGeometry.UpdateFaceTexture(position.X, position.Y, face, texture, texture.DoubleSided);
        document.AnnounceRoomTextureChange(room);
    }

    private static bool IsTriangle(Room room, VectorInt2 position, SectorFace face)
        => room.GetFaceShape(position.X, position.Y, face) == FaceShape.Triangle;
}
