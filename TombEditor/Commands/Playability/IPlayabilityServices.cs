#nullable enable

namespace TombEditor.Commands.Playability;

/// <summary>
/// The Query that plays the level through from Lara's start (<c>level.playability</c>): the rooms, sectors, pickups, keys, puzzle items and secrets she reaches, and whether every door,
/// key hole and puzzle hole has its switch, trigger or item within her reach before it. It reads the level when it runs, changes nothing, and answers a fingerprint of its values.
/// </summary>
/// <remarks>A slot that names no room or the version of a room that is not there, a link from or to a wall, an object of openDoors that is no door, or an offset or limit out of range, throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>.</remarks>
public interface IPlayabilityServices
{
    /// <summary>Plays the level through and answers a page of what Lara reaches.</summary>
    /// <param name="arguments">The filters and the page.</param>
    /// <returns>The answer.</returns>
    PlayabilityResult Check(PlayabilityArguments arguments);
}
