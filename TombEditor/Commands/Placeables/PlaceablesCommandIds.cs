#nullable enable

namespace TombEditor.Commands.Placeables;

/// <summary>
/// The ids of the Queries of the Placeables group: what the loaded wads of the level offer to place, and what these objects do. Each one reads the level and changes nothing.
/// </summary>
public static class PlaceablesCommandIds
{
    /// <summary>Lists the moveables, static meshes and sprite sequences of the loaded wads with their categories (<see cref="PlaceableListArguments"/>, answering <see cref="PlaceableListResult"/>).</summary>
    public const string List = "placeables.list";

    /// <summary>Tells what the objects of the engine are for, what they bring along and what they need (<see cref="PlaceableDescribeArguments"/>, answering <see cref="PlaceableDescribeResult"/>).</summary>
    public const string Describe = "placeables.describe";
}
