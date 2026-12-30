using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// What is selected in the open level. It can be used on any thread. Selecting does not change the level and leaves the camera where it is.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>The event is raised on the UI thread, shortly after the change. Several changes in a row can be one notice.</remarks>
public interface ILevelSelection
{
    /// <summary>Raised after something else was selected, also when the same objects or sectors were selected again after the other kind, and after another level was opened.</summary>
    event Func<LevelSelectionNotice, Task> Changed;

    /// <summary>Gets the selected rooms, the one that the editor works in first. The list is empty when no level is open.</summary>
    IReadOnlyList<RoomId> Rooms { get; }

    /// <summary>Gets the selected objects, or none.</summary>
    IReadOnlyList<ObjectId> Objects { get; }

    /// <summary>Gets the selected sectors of the first room as rectangles that do not overlap, or none. A sector of which a half is selected counts whole.</summary>
    IReadOnlyList<SectorArea> Sectors { get; }

    /// <summary>Gets what the user selected last. Both objects and sectors can be selected at the same time, and most commands take what came last.</summary>
    LevelSelectionKind LastSelected { get; }

    /// <summary>
    /// Gets the sectors of which only one half of the floor or of the ceiling is selected, or none. The commands of the editor that raise or lower the floor or the ceiling, or put a texture
    /// on them, change only this half. All others change the whole sector, such as those that flatten, smooth, raise smoothly or move an extra split, and those for walls and flags.
    /// </summary>
    IReadOnlyList<HalfSector> Halves { get; }

    /// <summary>
    /// Selects rooms. With another first room no sectors are selected.
    /// </summary>
    /// <param name="rooms">The rooms, the one to work in first. At least one is needed.</param>
    /// <exception cref="ArgumentException">The list is empty or has a room twice, or the level does not have one of the rooms.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    void SelectRooms(IReadOnlyList<RoomId> rooms);

    /// <summary>
    /// Selects objects. When the room of the first one is not selected, it becomes the selected room.
    /// </summary>
    /// <param name="objects">The objects, or an empty list for none.</param>
    /// <exception cref="ArgumentException">The level does not have one of the objects.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    void SelectObjects(IReadOnlyList<ObjectId> objects);

    /// <summary>
    /// Selects sectors of the first selected room.
    /// </summary>
    /// <param name="sectors">The sectors, or an empty list for none.</param>
    /// <exception cref="ArgumentException">Some of the sectors are outside of the room.</exception>
    /// <exception cref="InvalidOperationException">No level is open, or it has no rooms.</exception>
    void SelectSectors(IReadOnlyList<SectorArea> sectors);

    /// <summary>
    /// Selects sectors of the first selected room, and only one half of some.
    /// </summary>
    /// <remarks>
    /// Both halves of a floor or a ceiling are the whole sector, and so is a half of a sector that is selected whole. Of the floor and the ceiling of one sector, the last half counts.
    /// </remarks>
    /// <param name="sectors">The sectors to select whole, or an empty list for none.</param>
    /// <param name="halves">The halves, each of a floor or a ceiling with a diagonal step or of a diagonal wall (<see cref="LevelSurface.Diagonal"/>).</param>
    /// <exception cref="ArgumentException">Some of the sectors are outside of the room, or one has no such half.</exception>
    /// <exception cref="InvalidOperationException">No level is open, or it has no rooms.</exception>
    void SelectSectors(IReadOnlyList<SectorArea> sectors, IReadOnlyList<HalfSector> halves);
}

/// <summary>
/// What can be selected in a level.
/// </summary>
public enum LevelSelectionKind
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Objects.</summary>
    Objects,

    /// <summary>Sectors.</summary>
    Sectors
}

/// <summary>
/// One half of the floor or of the ceiling of a sector, on one side of its diagonal.
/// </summary>
/// <param name="X">The number of the sector in its room along X.</param>
/// <param name="Z">The number of the sector in its room along Z.</param>
/// <param name="Face">The half (<see cref="LevelFace.FloorHalf"/>, <see cref="LevelFace.CeilingHalf"/>).</param>
/// <example>
/// Puts the texture that the user picked on the selected halves alone:
/// <code>
/// LevelChange[] changes = [.. selection.Halves.Select(half => new ChangeSector(room, half.X, half.Z) { Textures = [new FaceTexture(half.Face, picked)] })];
///
/// await edits.ApplyAsync(new LevelEdit("Texture the halves", changes));
/// </code>
/// </example>
public sealed record HalfSector(int X, int Z, LevelFace Face);

/// <summary>
/// Tells that something else is selected in the level. The selection has it by then.
/// </summary>
public sealed record LevelSelectionNotice;
