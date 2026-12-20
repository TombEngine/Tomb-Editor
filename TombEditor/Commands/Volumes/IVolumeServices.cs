#nullable enable

namespace TombEditor.Commands.Volumes;

/// <summary>
/// The cores of the Volumes command group: what the commands <c>volumes.*</c> and the edits <c>eventSets.*</c> run for an agent. Volumes and event sets are Tomb Engine only: in another game
/// version every core refuses with <see cref="CommandRefusedException"/> and says so. Each edit is one undo step of the editor, shows nothing and leaves the selection of the user alone.
/// </summary>
public interface IVolumeServices
{
    /// <summary>Adds a volume to a sector of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new volume.</returns>
    VolumeResult Add(AddVolumeArguments arguments);

    /// <summary>Changes a volume.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The volume after the change.</returns>
    VolumeResult Edit(EditVolumeArguments arguments);

    /// <summary>Adds an event set.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new set.</returns>
    EventSetResult AddEventSet(AddEventSetArguments arguments);

    /// <summary>Changes an event set.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The set after the change.</returns>
    EventSetResult EditEventSet(EditEventSetArguments arguments);

    /// <summary>Removes an event set; the volumes that ran it run none.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The removed set.</returns>
    RemoveEventSetResult RemoveEventSet(RemoveEventSetArguments arguments);
}
