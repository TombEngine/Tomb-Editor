#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Cameras;

/// <summary>
/// What the cameras, the flyby cameras and the sinks of a level can hold in a game version: the camera modes, the move timer and the glide out of a camera, whether flyby sequences exist, the
/// meaning of each flag of a flyby camera, and the limits of the numbers that the compilers write.
/// </summary>
/// <remarks>
/// The rules are those of the camera, flyby camera and sink windows of the editor, and the limits are the widths that the level compilers write: the move timer takes 5 bits of the camera trigger
/// (<c>LevelData/Compilers/FloorData.cs</c>, the camera target, <c>camera.MoveTimer &lt;&lt; 9</c>), and the classic compiler writes the sequence and the number of a flyby camera as bytes and its
/// speed times 655 as a 16-bit number (<c>LevelData/Compilers/LevelCompilerClassicTR.cs</c>, <c>BuildCamerasAndSinks</c>).
/// </remarks>
public static class CameraEngineSupport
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

    /// <summary>Lists the modes that a camera can have in a game version.</summary>
    /// <param name="version">The game version.</param>
    /// <returns>The modes: default always, locked from TR4, sniper in TR5 only.</returns>
    public static IReadOnlyList<CameraInstanceMode> ModesOf(TRVersion.Game version)
    {
        var modes = new List<CameraInstanceMode> { CameraInstanceMode.Default };

        if (version.SupportsLockedCameras())
            modes.Add(CameraInstanceMode.Locked);

        if (version == TRVersion.Game.TR5)
            modes.Add(CameraInstanceMode.Sniper);

        return modes;
    }

    /// <summary>Tells whether a camera has a move timer in a game version: every version but TR3, TR4 and TR5.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the move timer counts.</returns>
    public static bool HasMoveTimer(TRVersion.Game version)
        => version is not (TRVersion.Game.TR3 or TRVersion.Game.TR4 or TRVersion.Game.TR5);

    /// <summary>Tells whether a camera can glide out in a game version: the NG engines only (TRNG and TRNG Community Edition).</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the glide out counts.</returns>
    public static bool HasGlideOut(TRVersion.Game version)
        => version.IsNG();

    /// <summary>Tells whether a level has flyby sequences: from TR4, and in TRX unless the level converts its flyby cameras to cinematic frames.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns><see langword="true"/> when a trigger can start a flyby sequence.</returns>
    public static bool HasFlybys(LevelSettings settings)
        => settings.GameVersion.Native() >= TRVersion.Game.TR4 || (settings.GameVersion.IsTRX() && !settings.TrxConvertFlybysToCinematicFrames);

    /// <summary>Tells whether a flyby camera has the depth of field settings: Tomb Engine only.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the depth of field counts.</returns>
    public static bool HasDepthOfField(TRVersion.Game version)
        => version == TRVersion.Game.TombEngine;

    /// <summary>Gives the meaning of a flag of a flyby camera, in the words of the flyby camera window.</summary>
    /// <param name="bit">The bit of the flag, from 0 to 15.</param>
    /// <param name="version">The game version: four flags mean something else in TR5 and Tomb Engine.</param>
    /// <returns>The meaning.</returns>
    public static string FlybyFlagName(int bit, TRVersion.Game version)
    {
        bool tr5OrTen = version is TRVersion.Game.TR5 or TRVersion.Game.TombEngine;

        return bit switch
        {
            0 => "Make a cut to flyby from Lara camera position",
            1 => tr5OrTen ? "Vignette" : "Track entity position",
            2 => "Infinite loop",
            3 => "Create tracking camera",
            4 => tr5OrTen ? "Hide Lara" : "Focus on Lara's last head position",
            5 => "Focus on Lara's head",
            6 => "Snap back to Lara at the end of sequence",
            7 => "Jump to another camera in sequence (Timer field)",
            8 => "Freeze camera (Timer field)",
            9 => "Disable exit from sequence with \"Look At\" key",
            10 => "Cinematic mode",
            11 => "Let Lara move in cinematic mode",
            12 => tr5OrTen ? "Make fade-in" : "Unused",
            13 => tr5OrTen ? "Make fade-out" : "Unused",
            14 => "Activate heavy trigger",
            _ => "Unused"
        };
    }
}
