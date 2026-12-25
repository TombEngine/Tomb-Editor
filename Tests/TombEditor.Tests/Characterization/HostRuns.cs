using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Composition;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.Services;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs a command through the command host of an editor of a test, from the thread of the editor and with no owner window (as the runner of the characterization goldens gives), so a
/// command that asks the user only when it has an owner is silent.
/// </summary>
internal static class HostRuns
{
    /// <summary>
    /// Runs a command by its id and gives how the run ended.
    /// </summary>
    /// <param name="editor">The editor that the commands run on.</param>
    /// <param name="id">The id of the command.</param>
    /// <param name="argumentsJson">The arguments as the JSON text of an agent, or <see langword="null"/> for none.</param>
    /// <param name="configure">Adds registrations after the root of the editor, for example a command group of the test.</param>
    /// <param name="messages">The message service of the container, or <see langword="null"/> for none. With one, the failure reporter of the editor is resolved before the run, so it
    /// shows an error box (a call of this service) for every failed run of the runner of the surfaces.</param>
    /// <param name="asAgent">Whether to run through the runner of an agent (<see cref="CommandHost.CreateRunner"/>), which the failure reporter does not watch, instead of the runner of the surfaces.</param>
    /// <returns>The result of the run.</returns>
    public static CommandRunResult Run(Editor editor, string id, string? argumentsJson = null, Action<IServiceCollection>? configure = null, IMessageService? messages = null, bool asAgent = false)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);

        if (messages is not null)
            services.AddSingleton(messages);

        // A command that opens or saves a level never writes the recent files of the user.
        services.AddSingleton<IRecentLevelFiles>(new RecordedRecentLevelFiles());
        services.AddStateOf(editor);
        services.AddTombEditor(() => editor);
        configure?.Invoke(services);

        using var provider = services.BuildServiceProvider();

        var host = provider.GetRequiredService<CommandHost>();

        if (messages is not null)
            _ = provider.GetRequiredService<CommandFailureReporter>();

        CommandRunRequest request = GroupHostRig.CreateRequest(id, argumentsJson);

        return asAgent ? host.CreateRunner().RunAsync(request).GetAwaiter().GetResult() : host.RunAsync(request).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Runs a command by its id and throws when the run does not complete, with the exception of the command when there is one (so a case that expects an exception sees it).
    /// </summary>
    /// <param name="editor">The editor that the commands run on.</param>
    /// <param name="id">The id of the command.</param>
    /// <param name="argumentsJson">The arguments as the JSON text of an agent, or <see langword="null"/> for none.</param>
    public static void RunToCompletion(Editor editor, string id, string? argumentsJson = null)
    {
        CommandRunResult result = Run(editor, id, argumentsJson);

        if (result.Outcome != CommandRunOutcome.Completed)
            throw result.Exception ?? new InvalidOperationException(result.Outcome + ": " + result.Message);
    }
}
