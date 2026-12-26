#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Volumes;

/// <summary>
/// The Volumes command group: the Actions <c>volumes.add</c>, <c>volumes.edit</c>, <c>eventSets.add</c>, <c>eventSets.edit</c> and <c>eventSets.remove</c> (<see cref="IVolumeServices"/>).
/// Under their interactive ids (Interactive wrappers) the group declares the two commands of the Edit menu that open the event set editor, for the event sets of the volumes and for the global
/// event sets (<c>EditVolumeEventSets</c> and <c>EditGlobalEventSets</c>, typed <see cref="CommandType.Edit"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class VolumesCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IVolumeServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including("EditVolumeEventSets", "EditGlobalEventSets"), runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "volumes";

    /// <inheritdoc />
    protected override string CategoryKey => "Volumes.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<AddVolumeArguments, VolumeResult>(VolumesCommandIds.Add, "Volumes.Add", arguments => services.Value.Add(arguments));
        yield return Core<EditVolumeArguments, VolumeResult>(VolumesCommandIds.Edit, "Volumes.Edit", arguments => services.Value.Edit(arguments));
        yield return Core<AddEventSetArguments, EventSetResult>(VolumesCommandIds.AddEventSet, "Volumes.AddEventSet", arguments => services.Value.AddEventSet(arguments));
        yield return Core<EditEventSetArguments, EventSetResult>(VolumesCommandIds.EditEventSet, "Volumes.EditEventSet", arguments => services.Value.EditEventSet(arguments));
        yield return Core<RemoveEventSetArguments, RemoveEventSetResult>(VolumesCommandIds.RemoveEventSet, "Volumes.RemoveEventSet", arguments => services.Value.RemoveEventSet(arguments));
    }
}
