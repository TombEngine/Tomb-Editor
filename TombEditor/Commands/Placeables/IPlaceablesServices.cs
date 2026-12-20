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
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The offset is negative, or the limit is outside 1 to <see cref="PlaceableListArguments.MaxLimit"/>.</exception>
    PlaceableListResult List(PlaceableListArguments arguments);
}
