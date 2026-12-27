#nullable enable

using TombLib;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>The sector under the pointer in the 3D view.</summary>
/// <param name="Position">The sector in its room.</param>
/// <param name="BelongsToFloor">Whether the pointer is over the floor or a wall that belongs to it, instead of the ceiling.</param>
internal readonly record struct PointedSector(VectorInt2 Position, bool BelongsToFloor);
