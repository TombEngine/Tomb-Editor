#nullable enable

using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Cameras;

/// <summary>Says what each flag of a flyby camera does, in the words of the flyby camera window.</summary>
public static class FlybyFlagNames
{
    /// <summary>Gives the meaning of a flag of a flyby camera.</summary>
    /// <param name="bit">The bit of the flag, from 0 to one less than <see cref="CameraRules.FlybyFlagCount"/>.</param>
    /// <param name="version">The game version; the flags 1, 4, 12 and 13 mean something else in some engines (<see cref="CameraRules"/>).</param>
    /// <returns>The meaning.</returns>
    public static string Of(int bit, TRVersion.Game version)
    {
        CameraRules cameras = EngineSpec.OfOrUnknown(version).Cameras;

        return bit switch
        {
            0 => "Make a cut to flyby from Lara camera position",
            1 => cameras.HasFlybyVignette ? "Vignette" : "Track entity position",
            2 => "Infinite loop",
            3 => "Create tracking camera",
            4 => cameras.CanHideLaraInFlybys ? "Hide Lara" : "Focus on Lara's last head position",
            5 => "Focus on Lara's head",
            6 => "Snap back to Lara at the end of sequence",
            7 => "Jump to another camera in sequence (Timer field)",
            8 => "Freeze camera (Timer field)",
            9 => "Disable exit from sequence with \"Look At\" key",
            10 => "Cinematic mode",
            11 => "Let Lara move in cinematic mode",
            12 => cameras.HasFlybyFadeIn ? "Make fade-in" : "Unused",
            13 => cameras.HasFlybyFadeOut ? "Make fade-out" : "Unused",
            14 => "Activate heavy trigger",
            _ => "Unused"
        };
    }
}
