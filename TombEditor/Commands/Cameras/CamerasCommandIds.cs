#nullable enable

namespace TombEditor.Commands.Cameras;

/// <summary>
/// The ids of the cores of the Cameras command group: the cameras, the flyby cameras and their sequences, and the sinks. They are placed with <c>objects.add</c> (a flyby camera also with
/// <c>flybys.add</c>), moved with <c>objects.move</c>, turned with <c>objects.rotate</c> and deleted with <c>objects.delete</c>; a trigger starts them with <c>triggers.add</c>.
/// </summary>
public static class CamerasCommandIds
{
    /// <summary>Changes the mode, the move timer and the glide out of a camera (<see cref="EditCameraArguments"/>, answering <see cref="CameraResult"/>).</summary>
    public const string EditCamera = "cameras.edit";

    /// <summary>Lists the flyby sequences with their cameras (<see cref="FlybyListArguments"/>, answering <see cref="FlybyListResult"/>).</summary>
    public const string ListFlybys = "flybys.list";

    /// <summary>Adds a flyby camera to a sequence (<see cref="AddFlybyArguments"/>, answering <see cref="FlybyResult"/>).</summary>
    public const string AddFlyby = "flybys.add";

    /// <summary>Changes a flyby camera (<see cref="EditFlybyArguments"/>, answering <see cref="FlybyResult"/>).</summary>
    public const string EditFlyby = "flybys.edit";

    /// <summary>Changes the strength of a sink (<see cref="EditSinkArguments"/>, answering <see cref="SinkResult"/>).</summary>
    public const string EditSink = "sinks.edit";
}
