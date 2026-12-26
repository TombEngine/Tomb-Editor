#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Volumes;

/// <summary>
/// The Volumes command group: the Actions <c>volumes.add</c>, <c>volumes.edit</c>, <c>eventSets.add</c>, <c>eventSets.edit</c> and <c>eventSets.remove</c> (<see cref="IVolumeServices"/>).
/// Under their interactive ids (Interactive wrappers) the group declares the two commands of the Edit menu that open the event set editor, for the event sets of the volumes and for the global
/// event sets (<c>EditVolumeEventSets</c> and <c>EditGlobalEventSets</c>, typed <see cref="CommandType.Edit"/>).
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class VolumesCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IVolumeServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including("EditVolumeEventSets", "EditGlobalEventSets"), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "volumes";

    /// <inheritdoc />
    protected override string CategoryKey => "Volumes.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<AddVolumeArguments, VolumeResult>(VolumesCommandIds.Add, "Volumes.Add", services.Add);
        yield return Core<EditVolumeArguments, VolumeResult>(VolumesCommandIds.Edit, "Volumes.Edit", services.Edit);
        yield return Core<AddEventSetArguments, EventSetResult>(VolumesCommandIds.AddEventSet, "Volumes.AddEventSet", services.AddEventSet);
        yield return Core<EditEventSetArguments, EventSetResult>(VolumesCommandIds.EditEventSet, "Volumes.EditEventSet", services.EditEventSet);
        yield return Core<RemoveEventSetArguments, RemoveEventSetResult>(VolumesCommandIds.RemoveEventSet, "Volumes.RemoveEventSet", services.RemoveEventSet);
    }
}
