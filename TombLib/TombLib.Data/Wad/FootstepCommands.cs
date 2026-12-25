#nullable enable

namespace TombLib.Wad;

/// <summary>
/// The animation commands that leave a footprint. TR3 to TR5 have one flip effect for both feet, which prints the left foot when the command has the condition for it and otherwise the right one.
/// TombEngine reads no condition and has a flip effect for each foot. TR1 and TR2 have no footprints.
/// </summary>
public static class FootstepCommands
{
    private const short FootstepOfOldGames = 32;
    private const short LeftFootstepOfTombEngine = 32;
    private const short RightFootstepOfTombEngine = 33;

    /// <summary>Changes a footprint of TR3 to TR5 to the same footprint of TombEngine. Every other command stays as it is.</summary>
    /// <param name="command">The command, which is changed itself.</param>
    public static void ConvertToTombEngine(WadAnimCommand command)
    {
        if (command.Type != WadAnimCommandType.FlipEffect || command.Parameter2 != FootstepOfOldGames)
            return;

        command.Parameter2 = (WadFootstepFlipeffectCondition)command.Parameter3 == WadFootstepFlipeffectCondition.LeftFoot ? LeftFootstepOfTombEngine : RightFootstepOfTombEngine;
        command.Parameter3 = (short)WadFootstepFlipeffectCondition.Always;
    }

    /// <summary>Changes a footprint of TombEngine to the same footprint of TR3 to TR5. Every other command stays as it is.</summary>
    /// <param name="command">The command, which is changed itself.</param>
    public static void ConvertFromTombEngine(WadAnimCommand command)
    {
        if (command.Type != WadAnimCommandType.FlipEffect || command.Parameter2 is not (LeftFootstepOfTombEngine or RightFootstepOfTombEngine))
            return;

        bool isRight = GetTombEngineNumber(command) == RightFootstepOfTombEngine;

        command.Parameter2 = FootstepOfOldGames;
        command.Parameter3 = (short)(isRight ? WadFootstepFlipeffectCondition.RightFoot : WadFootstepFlipeffectCondition.LeftFoot);
    }

    /// <summary>
    /// Gets the number of the flip effect that a level of TombEngine needs for a command of a TombEngine wad. Wads that were converted by earlier versions can still have the footprint of the older
    /// games with the condition for the right foot, which TombEngine would print as the left one.
    /// </summary>
    /// <param name="command">The command, which is a flip effect.</param>
    /// <returns>The number of the flip effect.</returns>
    public static short GetTombEngineNumber(WadAnimCommand command)
        => command.Parameter2 == FootstepOfOldGames && (WadFootstepFlipeffectCondition)command.Parameter3 == WadFootstepFlipeffectCondition.RightFoot
            ? RightFootstepOfTombEngine
            : command.Parameter2;
}
