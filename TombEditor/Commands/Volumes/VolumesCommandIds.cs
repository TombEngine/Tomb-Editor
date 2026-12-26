#nullable enable

namespace TombEditor.Commands.Volumes;

/// <summary>
/// The ids of the cores of the Volumes command group: the volumes and the event sets of a Tomb Engine level. They are read back with <c>volumes.list</c>, <c>eventSets.list</c> and
/// <c>objects.get</c>; a volume is moved with <c>objects.move</c>, renamed with <c>objects.rename</c> and deleted with <c>objects.delete</c>.
/// </summary>
public static class VolumesCommandIds
{
    /// <summary>Adds a box or sphere volume to a sector of a room (<see cref="AddVolumeArguments"/>, answering <see cref="VolumeResult"/>).</summary>
    public const string Add = "volumes.add";

    /// <summary>Changes the size, the rotation, the event set and the switches of a volume (<see cref="EditVolumeArguments"/>, answering <see cref="VolumeResult"/>).</summary>
    public const string Edit = "volumes.edit";

    /// <summary>Adds an event set (<see cref="AddEventSetArguments"/>, answering <see cref="EventSetResult"/>).</summary>
    public const string AddEventSet = "eventSets.add";

    /// <summary>Changes the name, the folder, the activators and the events of an event set (<see cref="EditEventSetArguments"/>, answering <see cref="EventSetResult"/>).</summary>
    public const string EditEventSet = "eventSets.edit";

    /// <summary>Removes an event set (<see cref="RemoveEventSetArguments"/>, answering <see cref="RemoveEventSetResult"/>).</summary>
    public const string RemoveEventSet = "eventSets.remove";
}
