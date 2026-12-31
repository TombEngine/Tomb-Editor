using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Composition;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs a command through the command host of a workspace, from the UI thread and with no owner window (as the runner of the characterization goldens gives), so a
/// command that asks the user only when it has an owner is silent.
/// </summary>
internal static class HostRuns
{
    /// <summary>
    /// Runs a command by its id and gives how the run ended.
    /// </summary>
    /// <param name="workspace">The workspace that the commands run on.</param>
    /// <param name="id">The id of the command.</param>
    /// <returns>The result of the run.</returns>
    public static CommandRunResult Run(Workspace workspace, string id)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);

        // A command that opens or saves a level never writes the recent files of the user.
        services.AddSingleton<IRecentLevelFiles>(new RecordedRecentLevelFiles());
        services.AddStateOf(workspace);
        services.AddTombEditor();

        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Runs a command by its id and throws when the command throws. A command that cannot do its work, and has told the user so, ends as unavailable.
    /// </summary>
    /// <param name="workspace">The workspace that the commands run on.</param>
    /// <param name="id">The id of the command.</param>
    public static void RunToEnd(Workspace workspace, string id)
    {
        CommandRunResult result = Run(workspace, id);

        if (result.Outcome is not (CommandRunOutcome.Completed or CommandRunOutcome.Unavailable))
            throw result.Exception ?? new InvalidOperationException(result.Outcome + ": " + result.Message);
    }

    /// <summary>
    /// Runs a command by its id and throws when the run does not complete, with the exception of the command when there is one (so a case that expects an exception sees it).
    /// </summary>
    /// <param name="workspace">The workspace that the commands run on.</param>
    /// <param name="id">The id of the command.</param>
    public static void RunToCompletion(Workspace workspace, string id)
    {
        CommandRunResult result = Run(workspace, id);

        if (result.Outcome != CommandRunOutcome.Completed)
            throw result.Exception ?? new InvalidOperationException(result.Outcome + ": " + result.Message);
    }
}
