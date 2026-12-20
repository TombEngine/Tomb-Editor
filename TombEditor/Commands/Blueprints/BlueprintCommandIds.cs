#nullable enable

namespace TombEditor.Commands.Blueprints;

/// <summary>The ids of the commands that build rooms from text.</summary>
public static class BlueprintCommandIds
{
    /// <summary>Builds a new room, or reshapes a room, from a text blueprint in the format of <c>rooms.map</c> (<see cref="BuildRoomArguments"/>, answering <see cref="BuildRoomResult"/>).</summary>
    public const string Build = "rooms.build";
}
