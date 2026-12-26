#nullable enable

namespace TombEditor.Commands.Placeables;

/// <summary>
/// The Queries of the Placeables group: what the loaded wads of the level offer to place, as opposed to the objects that are placed (<c>objects.list</c>). Each one reads the level when it runs,
/// changes nothing, and answers the fingerprint of its values.
/// </summary>
public interface IPlaceablesServices
{
    /// <summary>Lists one page of the moveables, static meshes and sprite sequences of the loaded wads that match the filters, with their categories.</summary>
    /// <param name="arguments">The filters and the page.</param>
    /// <returns>The page.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The offset is negative, or the limit is outside 1 to <see cref="AnswerPage.MaxLimit"/>.</exception>
    PlaceableListResult List(PlaceableListArguments arguments);

    /// <summary>Tells what objects are for, what they bring along, what they need and whether Lara can stand on them, for the engine of the level.</summary>
    /// <param name="arguments">The slots or the wish; without either, the answer lists what is described.</param>
    /// <returns>The descriptions.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">Slots and a wish are given together, there are too many slots, or a slot is not one of the engine.</exception>
    PlaceableDescribeResult Describe(PlaceableDescribeArguments arguments);
}
