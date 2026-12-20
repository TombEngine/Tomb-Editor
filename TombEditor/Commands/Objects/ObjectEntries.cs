#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.Objects;

/// <summary>A portal as the queries list it: its address and what it holds.</summary>
/// <param name="Object">The summary of the portal, with its room, index and sectors.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Portal">The direction, destination and faces of the portal.</param>
public sealed record PortalEntry(
    [property: Description("The portal as objects.list shows it: its room, its index in the object list of the room and its sectors.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of its room, to pass with the room and the index to the objects commands.")] string Fingerprint,
    [property: Description("The direction, the destination and the faces of the portal.")] PortalDetails Portal);

/// <summary>A trigger as the queries list it: its address and what it holds.</summary>
/// <param name="Object">The summary of the trigger, with its room, index and sectors.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Trigger">The type, target and parameters of the trigger.</param>
public sealed record TriggerEntry(
    [property: Description("The trigger as objects.list shows it: its room, its index in the object list of the room, its sectors and the words that the editor uses for it.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of its room, to pass with the room and the index to the objects commands.")] string Fingerprint,
    [property: Description("The type, the target and the parameters of the trigger.")] TriggerDetails Trigger);

/// <summary>A light as the queries list it: its address and its settings.</summary>
/// <param name="Object">The summary of the light, with its room, index and position.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Rotation">The direction of the light.</param>
/// <param name="Light">The settings of the light.</param>
public sealed record LightEntry(
    [property: Description("The light as objects.list shows it: its room, its index in the object list of the room and its position in world units relative to the room.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of its room, to pass with the room and the index to the objects commands.")] string Fingerprint,
    [property: Description("The direction of the light in degrees (y turns it, x tilts it), which matters for spot, sun and shadow lights.")] ObjectRotation Rotation,
    [property: Description("The settings of the light.")] LightDetails Light);

/// <summary>A volume as the queries list it: its address and what it holds.</summary>
/// <param name="Object">The summary of the volume, with its room, index, position, script id and Lua name.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Rotation">The rotation of a box volume.</param>
/// <param name="Volume">The shape, size and event set of the volume.</param>
public sealed record VolumeEntry(
    [property: Description("The volume as objects.list shows it: its room, its index in the object list of the room, its position in world units relative to the room, its script id and its Lua name.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of its room, to pass with the room and the index to the objects commands.")] string Fingerprint,
    [property: Description("The rotation of a box volume in degrees; null for a sphere.")] ObjectRotation? Rotation,
    [property: Description("The shape, the size and the event set of the volume.")] VolumeDetails Volume);
