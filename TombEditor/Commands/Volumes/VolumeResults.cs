#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Objects;

namespace TombEditor.Commands.Volumes;

/// <summary>What <c>volumes.add</c> and <c>volumes.edit</c> answer.</summary>
/// <param name="Volume">The volume with its address.</param>
/// <param name="Changed">The names of what changed.</param>
public sealed record VolumeResult(
    [property: Description("The volume as volumes.list shows it: its address (room, index and the fingerprint of the object list of its room, for the next command), position, rotation, shape, size and event set.")] VolumeEntry Volume,
    [property: Description("The names of what changed (shape, size, diameter, rotation, eventSet, enabled, detectInAdjacentRooms); empty when the volume already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed);

/// <summary>What <c>eventSets.add</c> and <c>eventSets.edit</c> answer.</summary>
/// <param name="Kind">The list of the set.</param>
/// <param name="Set">The set.</param>
/// <param name="Changed">The names of what changed.</param>
/// <param name="TriggersWithOldName">The triggers that still name the set by its old name.</param>
/// <param name="Fingerprint">The fingerprint of <c>eventSets.list</c> after the change.</param>
public sealed record EventSetResult(
    [property: Description("The list of the set: volume or global.")] EventSetKind Kind,
    [property: Description("The set as eventSets.list shows it, with its index.")] EventSetInfo Set,
    [property: Description("The names of what changed (name, folder, activators, and the event types that changed); empty when the set already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("The triggers that name the set by the name it had before a rename, which the rename does not change; fix them with triggers.edit. Empty without a rename.")] IReadOnlyList<TriggerEntry> TriggersWithOldName,
    [property: Description("The fingerprint of the answer of eventSets.list after the change.")] string Fingerprint);

/// <summary>What <c>eventSets.remove</c> answers.</summary>
/// <param name="Kind">The list of the set.</param>
/// <param name="Removed">The set as it was.</param>
/// <param name="Volumes">The number of volumes that lost the set.</param>
/// <param name="Triggers">The triggers that still name the set.</param>
/// <param name="Fingerprint">The fingerprint of <c>eventSets.list</c> after the change.</param>
public sealed record RemoveEventSetResult(
    [property: Description("The list of the set: volume or global.")] EventSetKind Kind,
    [property: Description("The set as it was, with the index it had; the sets after it moved down by one.")] EventSetInfo Removed,
    [property: Description("The number of volumes that ran the set and now run none.")] int Volumes,
    [property: Description("The triggers that name the removed set, which now do nothing; change them with triggers.edit or delete them with objects.delete.")] IReadOnlyList<TriggerEntry> Triggers,
    [property: Description("The fingerprint of the answer of eventSets.list after the change.")] string Fingerprint);
