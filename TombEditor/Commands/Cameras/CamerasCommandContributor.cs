#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Cameras;

/// <summary>
/// The Cameras command group: the Query <c>flybys.list</c> and the Actions <c>cameras.edit</c>, <c>flybys.add</c>, <c>flybys.edit</c> and <c>sinks.edit</c> (<see cref="ICameraServices"/>).
/// The group claims no interactive command: the camera, flyby camera and sink windows of the editor stay with the object edit command, which the Objects group declares
/// (<see cref="Objects.ObjectsCommandContributor"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class CamerasCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ICameraServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "cameras";

    /// <inheritdoc />
    protected override string CategoryKey => "Cameras.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<EditCameraArguments, CameraResult>(CamerasCommandIds.EditCamera, "Cameras.EditCamera", arguments => services.Value.EditCamera(arguments));
        yield return Query<FlybyListArguments, FlybyListResult>(CamerasCommandIds.ListFlybys, "Cameras.ListFlybys", arguments => services.Value.ListFlybys(arguments));
        yield return Core<AddFlybyArguments, FlybyResult>(CamerasCommandIds.AddFlyby, "Cameras.AddFlyby", arguments => services.Value.AddFlyby(arguments));
        yield return Core<EditFlybyArguments, FlybyResult>(CamerasCommandIds.EditFlyby, "Cameras.EditFlyby", arguments => services.Value.EditFlyby(arguments));
        yield return Core<EditSinkArguments, SinkResult>(CamerasCommandIds.EditSink, "Cameras.EditSink", arguments => services.Value.EditSink(arguments));
    }
}
