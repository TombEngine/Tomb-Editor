#nullable enable

using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// A part of the level whose menu is open and that is not selected.
/// </summary>
/// <param name="Room">The room, or the one of the object or the sector.</param>
/// <param name="Object">The object, or <see langword="null"/>.</param>
/// <param name="Sector">The sector, or <see langword="null"/>.</param>
public sealed record ClickedPart(Room Room, ObjectInstance? Object = null, VectorInt2? Sector = null)
{
    /// <summary>Gets a value indicating whether the part is still in the level.</summary>
    public bool Exists => Room.ExistsInLevel && (Object is null || Object.Room == Room);
}
