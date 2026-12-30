using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// Names one of the faces that extensions added to the sectors. The sector and the face that it belongs to stand beside it.
/// </summary>
/// <param name="Extension">The name of the extension that added it.</param>
/// <param name="Set">The name of the set (<see cref="ChangeAddedFaces.Set"/>).</param>
/// <param name="Index">The place of the face in <see cref="AddedFaces.Faces"/>. Both triangles of a bent quad have that of the quad.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public sealed record AddedFaceHit(string Extension, string Set, int Index)
{
    /// <summary>Gets whether the extension that reads this added the face. Only those can be changed.</summary>
    public bool IsOwn { get; init; }
}
