#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>The faces that an extension added to a face of a sector, as both compilers write them: all of them or none.</summary>
/// <param name="Faces">The faces that the compilers write. A group can cover a face with nothing.</param>
/// <param name="Covered">The faces of the sector that are not drawn because of the group.</param>
/// <param name="HasPlaces">Whether the level file has a number for the place of each corner. Otherwise the group is left out.</param>
internal sealed record WrittenAddedGroup(IReadOnlyList<WrittenAddedFace> Faces, IReadOnlyList<RoomFace> Covered, bool HasPlaces);
