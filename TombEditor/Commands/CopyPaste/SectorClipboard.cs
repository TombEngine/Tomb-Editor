#nullable enable

using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands.CopyPaste;

/// <summary>Copies, cuts and pastes the selected sectors for the interactive commands of the Clipboard group (<see cref="ClipboardInteractiveCommands"/>).</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="rebuild">Rebuilds the geometry of rooms.</param>
internal sealed class SectorClipboard(
    LevelSession session,
    ISelectionService selection,
    ILevelDocument document,
    EditorUndoManager history,
    INotificationService notifications,
    RoomRebuild rebuild)
{
    /// <summary>Copies the selected sectors, or tells the user that they are not a rectangle.</summary>
    /// <returns><see langword="true"/> when the clipboard holds them; only then may a cut flatten them.</returns>
    public bool TryCopySelected()
    {
        if (!RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Copying sectors", out RectangleInt2 area) || selection.Room is not { } room)
            return false;

        ClipboardHelper.Copy(new SectorsClipboardData(room, area));

        return true;
    }

    /// <summary>Gives the selected sectors a flat floor and ceiling, as one undo step.</summary>
    public void FlattenSelected()
    {
        if (selection.Room is not { } room)
            return;

        SectorRegion region = selection.Sectors.Region;

        history.PushGeometryChanged(room);
        SurfaceHeightEdits.Flatten(room, region, null, false, true);
        SectorShapeEdits.SetSurface(room, region, false);
        SectorShapeEdits.SetSurface(room, region, true);
        SurfaceHeightEdits.Flatten(room, region, null, true, true);
        rebuild.RebuildArea(room, region.Bounds);
    }

    /// <summary>
    /// Pastes sectors from the first selected sector on, as one undo step. One selected sector, or none, takes them all; several take only what lies within the selection. Nothing happens when no
    /// sector is left within the border walls.
    /// </summary>
    /// <param name="data">The copied sectors.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool Paste(SectorsClipboardData data)
    {
        if (selection.Room is not { } room)
            return false;

        SectorSelection selected = selection.Sectors;

        return Paste(room, selected.Bounds.Start, selected.Empty || selected.Single ? null : selected.Region, data);
    }

    /// <summary>Pastes sectors into a room, as one undo step. Nothing happens when no sector is left within the border walls.</summary>
    /// <param name="room">The room.</param>
    /// <param name="corner">The sector that takes the first copied sector.</param>
    /// <param name="within">The sectors that the paste may change, or <see langword="null"/> for all.</param>
    /// <param name="data">The copied sectors.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool Paste(Room room, VectorInt2 corner, SectorRegion? within, SectorsClipboardData data)
    {
        if (SectorPaste.GetArea(room, corner, new VectorInt2(data.Width, data.Height)) is not { } area)
            return false;

        history.PushGeometryChanged(room);
        SectorPaste.Apply(session.Level, room, area, within, data.GetSectors(session.Level.Settings.Textures));
        rebuild.RebuildArea(room, area);

        foreach (Room neighbor in SectorPaste.GetNeighborsTouched(room, area))
            document.AnnounceRoomGeometryChange(neighbor);

        document.AnnounceRoomSectorPropertiesChange(room);

        return true;
    }
}
