#nullable enable

using System.Threading.Tasks;
using TombEditor.Shell;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.LevelProblems;

/// <summary>Checks the level for the user, who goes on meanwhile: the panel of the problems shows how far the checks are, can stop them, and shows what they found.</summary>
/// <param name="problems">The problems of the level.</param>
/// <param name="shell">The requests to the main window.</param>
/// <param name="localization">The texts of the program.</param>
internal sealed class LevelCheckCommand(ILevelProblemList problems, IShellCommands shell, ILocalizationService localization)
{
    /// <summary>Brings the panel of the problems forward and starts the checks.</summary>
    /// <returns>The end of the command, which comes in the background: done when all checks ran to their end and their findings are in the list.</returns>
    public CommandEnd Run()
    {
        // First, so that the user sees how the check goes on. After the end the user is somewhere else.
        shell.ActivateDefaultControl("LevelProblems");

        return CommandEnd.InBackground(FollowAsync(problems.CheckAsync()));
    }

    private async Task<CommandEnd> FollowAsync(Task<LevelCheckEnd> run) => await run switch
    {
        LevelCheckEnd.Done => CommandEnd.Done,
        LevelCheckEnd.Stopped => CommandEnd.Cancelled,
        LevelCheckEnd.Changed => CommandEnd.NotPossible(localization["~TombEditor.LevelProblems.StoppedByChange"]),
        LevelCheckEnd.Busy => CommandEnd.NotPossible(localization["~TombEditor.LevelProblems.AlreadyChecking"]),
        _ => CommandEnd.NotPossible(localization["~TombEditor.LevelProblems.LevelClosed"])
    };
}
