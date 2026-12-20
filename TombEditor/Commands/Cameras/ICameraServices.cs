#nullable enable

namespace TombEditor.Commands.Cameras;

/// <summary>
/// The cores of the Cameras command group. Each edit is one undo step of the editor, shows nothing and leaves the selection of the user alone. What a game version cannot hold is refused with
/// <see cref="CommandRefusedException"/>, which names the versions that can.
/// </summary>
public interface ICameraServices
{
    /// <summary>Changes a camera.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The camera after the change.</returns>
    CameraResult EditCamera(EditCameraArguments arguments);

    /// <summary>Lists the flyby sequences.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>A page of the sequences.</returns>
    FlybyListResult ListFlybys(FlybyListArguments arguments);

    /// <summary>Adds a flyby camera.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new camera.</returns>
    FlybyResult AddFlyby(AddFlybyArguments arguments);

    /// <summary>Changes a flyby camera.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The camera after the change.</returns>
    FlybyResult EditFlyby(EditFlybyArguments arguments);

    /// <summary>Changes the strength of a sink.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The sink after the change.</returns>
    SinkResult EditSink(EditSinkArguments arguments);
}
