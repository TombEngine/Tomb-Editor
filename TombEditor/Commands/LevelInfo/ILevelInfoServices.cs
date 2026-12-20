#nullable enable

namespace TombEditor.Commands.LevelInfo;

/// <summary>
/// The Queries of the Level info group: a summary of the level and the lists of its portals, triggers, lights, volumes, event sets and textures. Each one reads the level when it runs and changes
/// nothing, and each answer carries the fingerprint of its values.
/// </summary>
/// <remarks>
/// The lists of the objects of a kind give each object with its address as the objects commands take it (the slot of its room, its index in the object list of the room and the fingerprint of that
/// list), so an agent can pass it to <c>objects.get</c> or to an edit without listing the room again. A slot that names no room throws
/// <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>.
/// </remarks>
public interface ILevelInfoServices
{
    /// <summary>Summarizes the level: the engine, the rooms, the counts of the objects, the files and the main settings.</summary>
    /// <returns>The summary.</returns>
    LevelSummaryResult Summary();

    /// <summary>Lists the portals of a room or of the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The portals.</returns>
    PortalListResult ListPortals(RoomScopeArguments arguments);

    /// <summary>Lists the triggers of a room or of the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The triggers.</returns>
    TriggerListResult ListTriggers(RoomScopeArguments arguments);

    /// <summary>Lists the lights of a room or of the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The lights.</returns>
    LightListResult ListLights(RoomScopeArguments arguments);

    /// <summary>Lists the volumes of a room or of the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The volumes.</returns>
    VolumeListResult ListVolumes(RoomScopeArguments arguments);

    /// <summary>Lists the volume and global event sets of the level.</summary>
    /// <returns>The event sets.</returns>
    EventSetListResult ListEventSets();

    /// <summary>Lists the level textures and the animated texture sets.</summary>
    /// <returns>The textures.</returns>
    TextureListResult ListTextures();
}
