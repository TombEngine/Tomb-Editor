using System.Collections.Generic;
using System.Numerics;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// What the links need of a level.
/// </summary>
/// <param name="Revision">The revision that it is at least as new as.</param>
/// <param name="Rooms">The places of the rooms.</param>
/// <param name="Objects">The objects, in the order of the level.</param>
/// <param name="EventSets">The event sets, or none when the engine has none.</param>
internal sealed record LevelCopy(long Revision, IReadOnlyDictionary<RoomId, Vector3> Rooms, IReadOnlyDictionary<ObjectId, LevelObject> Objects, IReadOnlyList<LevelEventSet> EventSets)
{
    /// <summary>Gets the links of these objects.</summary>
    public LinkIndex Links { get; init; } = LinkIndex.Empty;

    /// <summary>Gets a value indicating whether the engine runs the events of volumes and triggers.</summary>
    public bool HasEvents { get; init; }
}
