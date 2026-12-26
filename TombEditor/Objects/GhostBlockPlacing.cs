#nullable enable

using TombEditor.Documents;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Puts ghost blocks on sectors and tells the views. It makes no undo step.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="selection">The selection of the level.</param>
public sealed class GhostBlockPlacing(ILevelDocument document, ISelectionService selection)
{
    /// <summary>Puts a ghost block on a sector that has none.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    /// <param name="ghostBlock">The ghost block.</param>
    /// <param name="selects">Whether the ghost block is selected.</param>
    /// <returns><see langword="false"/> when the sector has a ghost block already.</returns>
    public bool TryPlace(Room room, VectorInt2 sector, GhostBlockInstance ghostBlock, bool selects = true)
    {
        if (room.GetSector(sector).HasGhostBlock)
            return false;

        ghostBlock.SectorPosition = sector;
        room.AddObject(room.Level, ghostBlock);
        document.AnnounceObjectChange(ghostBlock, ObjectChangeType.Add);

        if (selects)
            selection.SelectObject(ghostBlock);

        document.AnnounceRoomSectorPropertiesChange(room);

        return true;
    }
}
