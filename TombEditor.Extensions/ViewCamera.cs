using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// Where the camera of the 3D view stands and looks (<see cref="ILevelView"/>). It turns around the point that it looks at.
/// </summary>
/// <param name="Target">The point that it looks at, in the level, in units.</param>
/// <param name="RotationY">The turn around the upright axis in degrees, as a flyby camera that looks the same way has it (<see cref="LevelObject.RotationY"/>).</param>
/// <param name="RotationX">The tilt in degrees, from -90 for straight down to 90 for straight up (<see cref="LevelObject.RotationX"/>).</param>
/// <param name="Distance">The distance from <paramref name="Target"/> in units.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record ViewCamera(Vector3 Target, float RotationY, float RotationX, float Distance)
{
    /// <summary>
    /// Gets the room that the view is in, the first selected one. Without one (<see langword="null"/>), <see cref="ILevelView.SetCamera"/> leaves the selection as it is.
    /// </summary>
    public RoomId? Room { get; init; }

    /// <summary>Gets the way that the camera looks, with the length 1.</summary>
    public Vector3 Direction
        => Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(float.DegreesToRadians(RotationY), -float.DegreesToRadians(RotationX), 0.0f));

    /// <summary>Gets the place of the camera in the level, in units.</summary>
    public Vector3 Position => Target - (Direction * Distance);
}
