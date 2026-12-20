#nullable enable

namespace TombEditor.Commands.Seams;

/// <summary>
/// The Query that checks the room geometry for T-junctions (<c>seams.list</c>): corners of faces that lie inside a vertical edge of another face, within a room and across
/// its portals, where vertex lighting jumps and a crack can show. It reads the level when it runs, changes nothing, and answers a fingerprint of its values.
/// </summary>
/// <remarks>A slot that names no room, an area outside the room or without a room, or an offset or limit out of range throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>.</remarks>
public interface ISeamServices
{
    /// <summary>Lists the T-junctions of a room or of the level, a page at a time.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The page.</returns>
    SeamListResult List(SeamListArguments arguments);
}
