#nullable enable

namespace TombEditor.Commands.LightingAssistant;

/// <summary>
/// The ids of the Queries of the lighting assistant: the light levels of a room and the check of rooms that are too dark or flat. Each one reads the level and changes nothing;
/// an agent places and changes lights with the <c>lights.*</c> Actions.
/// </summary>
public static class LightingAssistantCommandIds
{
    /// <summary>Estimates the light of a room per sector (<see cref="RoomLightLevelsArguments"/>, answering <see cref="RoomLightLevelsResult"/>).</summary>
    public const string Levels = "lights.levels";

    /// <summary>Reports the rooms that are too dark or flat, with a sun light for each flat one (<see cref="LightingCheckArguments"/>, answering <see cref="LightingCheckResult"/>).</summary>
    public const string Check = "lights.check";
}
