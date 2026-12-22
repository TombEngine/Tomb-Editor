#nullable enable

namespace TombEditor.Commands.Placeables;

/// <summary>
/// The ids of the Queries of the Placeables group: what the loaded wads of the level offer to place. Each one reads the level and changes nothing.
/// </summary>
public static class PlaceablesCommandIds
{
    /// <summary>Lists the moveables, static meshes and sprite sequences of the loaded wads with their categories (<see cref="PlaceableListArguments"/>, answering <see cref="PlaceableListResult"/>).</summary>
    public const string List = "placeables.list";
}
