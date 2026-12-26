#nullable enable

namespace TombEditor.Commands.LevelInfo;

/// <summary>
/// The ids of the Queries of the Level info group: the summary of the level and the lists of its portals, triggers, lights, volumes, event sets and textures. Each one reads the level and changes nothing.
/// </summary>
public static class LevelInfoCommandIds
{
    /// <summary>Summarizes the level: the engine, the rooms, the counts of the objects, the files and the settings (no arguments, answering <see cref="LevelSummaryResult"/>).</summary>
    public const string Summary = "level.summary";

    /// <summary>Lists the portals of a room or of the level (<see cref="RoomScopeArguments"/>, answering <see cref="PortalListResult"/>).</summary>
    public const string ListPortals = "portals.list";

    /// <summary>Lists the triggers of a room or of the level (<see cref="RoomScopeArguments"/>, answering <see cref="TriggerListResult"/>).</summary>
    public const string ListTriggers = "triggers.list";

    /// <summary>Lists the lights of a room or of the level (<see cref="RoomScopeArguments"/>, answering <see cref="LightListResult"/>).</summary>
    public const string ListLights = "lights.list";

    /// <summary>Lists the volumes of a room or of the level (<see cref="RoomScopeArguments"/>, answering <see cref="VolumeListResult"/>).</summary>
    public const string ListVolumes = "volumes.list";

    /// <summary>Lists the volume and global event sets of the level (no arguments, answering <see cref="EventSetListResult"/>).</summary>
    public const string ListEventSets = "eventSets.list";

    /// <summary>Lists the level textures and the animated texture sets (no arguments, answering <see cref="TextureListResult"/>).</summary>
    public const string ListTextures = "textures.list";
}
