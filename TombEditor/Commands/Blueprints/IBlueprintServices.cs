#nullable enable

namespace TombEditor.Commands.Blueprints;

/// <summary>
/// Builds rooms from text: a blueprint written in the grids of <c>rooms.map</c> (the plan, floor and ceiling grids) builds a new room or reshapes a room, as one undo step, and
/// the answer draws the result back in the same grids.
/// </summary>
/// <remarks>
/// A blueprint that cannot be read or built throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> with the line and the column of its first
/// problem, and changes nothing. A new portal that leads to no room, or to more than one when the arguments do not choose, throws <see cref="CommandRefusedException"/> and
/// changes nothing either.
/// </remarks>
public interface IBlueprintServices
{
    /// <summary>Builds a new room, or reshapes a room, from a blueprint.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What was built, with the grids of the result.</returns>
    BuildRoomResult Build(BuildRoomArguments arguments);
}
