#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Cameras;

/// <summary>
/// The Cameras command group: the Query <c>flybys.list</c> and the Actions <c>cameras.edit</c>, <c>flybys.add</c>, <c>flybys.edit</c> and <c>sinks.edit</c> (<see cref="ICameraServices"/>).
/// The group claims no interactive command: the camera, flyby camera and sink windows of the editor stay with the object edit command, which the Objects group declares
/// (<see cref="Objects.ObjectsCommandContributor"/>).
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class CamerasCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ICameraServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "cameras";

    /// <inheritdoc />
    protected override string CategoryKey => "Cameras.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<EditCameraArguments, CameraResult>(CamerasCommandIds.EditCamera, "Cameras.EditCamera", services.EditCamera);
        yield return Query<FlybyListArguments, FlybyListResult>(CamerasCommandIds.ListFlybys, "Cameras.ListFlybys", services.ListFlybys);
        yield return Core<AddFlybyArguments, FlybyResult>(CamerasCommandIds.AddFlyby, "Cameras.AddFlyby", services.AddFlyby);
        yield return Core<EditFlybyArguments, FlybyResult>(CamerasCommandIds.EditFlyby, "Cameras.EditFlyby", services.EditFlyby);
        yield return Core<EditSinkArguments, SinkResult>(CamerasCommandIds.EditSink, "Cameras.EditSink", services.EditSink);
    }
}
