using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Composition;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Characterization;

/// <summary>What a run of a core measured: how it ended and everything that it showed the user or changed.</summary>
/// <param name="Result">How the run ended.</param>
/// <param name="Messages">The toasts that the editor raised during the run.</param>
/// <param name="RefusedWindows">The windows that the run tried to open (the guard refused them).</param>
/// <param name="ServiceCalls">The calls that the strict dialog, message and picker services received.</param>
/// <param name="DumpBefore">The dump of the level before the run.</param>
/// <param name="DumpAfter">The dump of the level after the run.</param>
internal sealed record StrictCoreRun(CommandRunResult Result, IReadOnlyList<string> Messages, IReadOnlyList<string> RefusedWindows, int ServiceCalls, string DumpBefore, string DumpAfter)
{
    /// <summary>Gets a value indicating whether the run changed the level.</summary>
    public bool ChangedLevel
        => DumpBefore != DumpAfter;

    /// <summary>
    /// Fails when the run showed anything: a window, a toast, a call to a dialog, message or picker service.
    /// </summary>
    /// <param name="what">What ran, for the message.</param>
    public void AssertShowedNothing(string what)
    {
        Assert.AreEqual(0, RefusedWindows.Count, what + " opened a window: " + string.Join("; ", RefusedWindows));
        Assert.AreEqual(0, Messages.Count, what + " showed a toast: " + string.Join("; ", Messages));
        Assert.AreEqual(0, ServiceCalls, what + " called a dialog, message or picker service.");
    }
}

/// <summary>
/// Runs a command of the host by its id on a fresh fixture, with the dialogs strict: a window that opens is refused and counted, a toast is counted, and a call to the dialog, message or
/// picker service counts and throws. This is the strict-dialog check of the recipe for the Actions and Queries of a command group.
/// </summary>
internal static class StrictCoreRuns
{
    // The runner of the characterization works on a command of the legacy table; this one is silent, and the action of the case replaces it.
    private const string CarrierCommand = "SwitchTool3";

    /// <summary>
    /// Runs a command by its id.
    /// </summary>
    /// <param name="selection">What is selected in the fixture when the command runs.</param>
    /// <param name="id">The id of the command.</param>
    /// <param name="argumentsJson">The arguments as the JSON text of an agent, or <see langword="null"/> for none.</param>
    /// <param name="configure">Adds registrations after the root of the editor, for example a command group of the test.</param>
    /// <returns>What the run measured.</returns>
    public static StrictCoreRun Run(Selection selection, string id, string? argumentsJson = null, Action<IServiceCollection>? configure = null)
    {
        using var strict = new StrictDialogServices();

        CommandRunResult? result = null;
        var commandCase = new CommandCase(CarrierCommand, string.Empty, selection, Action: (editor, _) => result = RunOnHost(editor, id, argumentsJson, configure));

        return CommandRunner.Run(
            commandCase,
            execution => new StrictCoreRun(
                result ?? throw new InvalidOperationException("The command did not run: " + execution.Exception),
                execution.Messages,
                execution.RefusedWindows,
                strict.Calls,
                execution.DumpBefore,
                execution.DumpAfter));
    }

    private static CommandRunResult RunOnHost(Editor editor, string id, string? argumentsJson, Action<IServiceCollection>? configure)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddTombEditor(() => editor);
        configure?.Invoke(services);

        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<CommandHost>().RunAsync(GroupHostRig.CreateRequest(id, argumentsJson)).GetAwaiter().GetResult();
    }
}
