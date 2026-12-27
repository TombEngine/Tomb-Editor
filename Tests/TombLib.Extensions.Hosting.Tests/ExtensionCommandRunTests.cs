using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// What a command of an extension gets for a run.
/// </summary>
[TestClass]
public sealed class ExtensionCommandRunTests
{
    [TestMethod]
    public async Task ACancelledRun_CancelsTheTokenThatTheCommandGot()
    {
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource();
        var command = new ExtensionCommand("Wait", "Wait", async run =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, run.CancellationToken);
        });
        var commands = new ExtensionCommands([new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), string.Empty, [command], [])]);
        using var host = new CommandHost();
        var contributor = new ExtensionCommandContributor(commands);

        host.Register(contributor.Contributor, [.. contributor.CreateCommands(host)]);

        Task<CommandRunResult> run = host.RunAsync(new CommandRunRequest("extension.Test.A.Wait"), cancellation.Token);
        await started.Task;
        cancellation.Cancel();

        Assert.AreEqual(CommandRunOutcome.Canceled, (await run).Outcome);
    }
}
