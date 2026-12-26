#nullable enable

using System;
using TombEditor.Services;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Puts ghost blocks on sectors and tells the views. It makes no undo step.</summary>
/// <param name="changes">Announces what changed.</param>
/// <param name="select">Selects an object.</param>
public sealed class GhostBlockPlacing(IEditorChanges changes, Action<ObjectInstance> select)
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
        changes.ObjectChange(ghostBlock, ObjectChangeType.Add);

        if (selects)
            select(ghostBlock);

        changes.RoomSectorPropertiesChange(room);

        return true;
    }
}
