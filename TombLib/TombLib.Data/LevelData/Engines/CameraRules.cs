#nullable enable

using System;
using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>What the cameras, the flyby cameras and the sinks of an engine can have.</summary>
/// <remarks>
/// The constants are the same for every engine. They are the widths that the level compilers write: the move timer takes 5 bits of the camera trigger (<c>LevelData/Compilers/FloorData.cs</c>, the
/// camera target, <c>camera.MoveTimer &lt;&lt; 9</c>), and the classic compiler writes the sequence and the number of a flyby camera as bytes
/// (<c>LevelData/Compilers/LevelCompilerClassicTR.cs</c>, <c>BuildCamerasAndSinks</c>).
/// </remarks>
public sealed record CameraRules
{
    /// <summary>The highest move timer of a camera.</summary>
    public const int MaxMoveTimer = 31;

    /// <summary>The highest sequence and number of a flyby camera.</summary>
    public const int MaxFlybyNumber = byte.MaxValue;

    /// <summary>The highest strength of a sink as it is stored; the editor shows the strength plus one, from 1 to 32.</summary>
    public const int MaxSinkStrength = 31;

    /// <summary>The number of flags of a flyby camera.</summary>
    public const int FlybyFlagCount = 16;

    /// <summary>
    /// The highest field of view of a flyby camera, in degrees: the most that the flyby camera window takes (<c>TombEditor/Features/FlybyTimeline/FlybyConstants.cs</c>,
    /// <c>MaxFlybyFieldOfViewDegrees</c>), just under the 180 degrees at which the view would have no depth.
    /// </summary>
    public const float MaxFlybyFov = 179.99f;

    /// <summary>Gets the modes that a camera can be given, in the order they are offered.</summary>
    public required IReadOnlyList<CameraInstanceMode> Modes { get; init; }

    /// <summary>
    /// Gets the mode that a camera gets in the level file in place of one that the engine does not read, for cameras that come from another engine. A mode that is not here is written as it is.
    /// </summary>
    public IReadOnlyDictionary<CameraInstanceMode, CameraInstanceMode> ModesInFile { get; init; } = new Dictionary<CameraInstanceMode, CameraInstanceMode>();

    /// <summary>
    /// Gets a value indicating whether the level file says that a camera glides out. It can be so where the editor does not offer it (<see cref="HasGlideOut"/>), for cameras that come from
    /// another engine.
    /// </summary>
    public required bool WritesGlideOut { get; init; }

    /// <summary>Gets a value indicating whether the move timer of a camera counts.</summary>
    public required bool HasMoveTimer { get; init; }

    /// <summary>Gets a value indicating whether a camera can glide out.</summary>
    public required bool HasGlideOut { get; init; }

    /// <summary>Gets whether a trigger of a level can start a flyby sequence.</summary>
    public required Func<LevelSettings, bool> HasFlybys { get; init; }

    /// <summary>
    /// Gets the highest flyby sequence that the editor offers. A camera that has a higher one keeps it, and the compiler writes it with a warning
    /// (<see cref="TombLib.LevelData.Cameras.FlybyLimits"/>).
    /// </summary>
    public required int MaxFlybySequence { get; init; }

    /// <summary>Gets the most flyby cameras that the engine has room for in a level, or <see langword="null"/> when no limit is known.</summary>
    public required int? MaxFlybyCameras { get; init; }

    /// <summary>
    /// Gets the most cameras of a flyby sequence whose first camera has the flag 3 (a tracking camera), or <see langword="null"/> when no limit is known. The engine loads all cameras of such a
    /// sequence at once, and those of another one a few at a time.
    /// </summary>
    public required int? MaxTrackingFlybyCameras { get; init; }

    /// <summary>Gets a value indicating whether the flag 1 of a flyby camera is the vignette. In the other engines the camera follows the position of an object with it.</summary>
    public required bool HasFlybyVignette { get; init; }

    /// <summary>Gets a value indicating whether the engine draws the vignette (<see cref="HasFlybyVignette"/>). If not, the flag only hides Lara.</summary>
    public required bool DrawsFlybyVignette { get; init; }

    /// <summary>Gets a value indicating whether the flag 4 of a flyby camera hides Lara. In the other engines the camera looks at the last position of the head of Lara with it.</summary>
    public required bool CanHideLaraInFlybys { get; init; }

    /// <summary>Gets a value indicating whether the flag 12 of a flyby camera is the fade-in. It is unused in the other engines.</summary>
    public required bool HasFlybyFadeIn { get; init; }

    /// <summary>Gets a value indicating whether the flag 13 of a flyby camera is the fade-out. It is unused in the other engines.</summary>
    public required bool HasFlybyFadeOut { get; init; }

    /// <summary>Gets the camera whose flag 15 keeps its flyby sequence from starting. The engine sets the flag itself when a one shot trigger has started the sequence.</summary>
    public required FlybyStopCamera FlybyStopCamera { get; init; }

    /// <summary>Gets a value indicating whether a flyby that stops at a camera slows down before it and speeds up behind it. In the other engines it stops and goes on at once.</summary>
    public required bool HasSmoothPause { get; init; }

    /// <summary>Gets a value indicating whether a flyby camera has the depth of field settings.</summary>
    public required bool HasDepthOfField { get; init; }
}
