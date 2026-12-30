#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The faces of the sectors of a room that added faces cover, while a compiler decides which groups of them it writes. Those that no written group covers are left, and the compiler writes them after all, so that
/// a group that is left out leaves no hole.
/// </summary>
/// <param name="groups">The groups of the room.</param>
internal sealed class CoveredFaces(IEnumerable<WrittenAddedGroup> groups)
{
    private readonly Dictionary<FaceId, RoomFace> _left = groups.SelectMany(static group => group.Covered).DistinctBy(static face => face.Id).ToDictionary(static face => face.Id);

    /// <summary>Gets the faces that no written group covers, in the order of their vertices.</summary>
    public IEnumerable<RoomFace> Left
        => _left.Values.OrderBy(static face => face.FirstVertex);

    /// <summary>Gets the number of faces that would be left if a group was written.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The number of faces.</returns>
    public int CountLeftAfter(WrittenAddedGroup group)
        => _left.Count - group.Covered.Count(face => _left.ContainsKey(face.Id));

    /// <summary>Notes that a group is written.</summary>
    /// <param name="group">The group.</param>
    public void Write(WrittenAddedGroup group)
    {
        foreach (RoomFace face in group.Covered)
            _left.Remove(face.Id);
    }
}
