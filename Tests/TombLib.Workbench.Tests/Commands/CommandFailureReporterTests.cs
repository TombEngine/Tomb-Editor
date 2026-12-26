using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Tests.Commands;

[TestClass]
public class CommandFailureReporterTests
{
    [TestMethod]
    public async Task AFailedRunOfTheUser_ShowsTheTitleOfTheCommandAndTheReason_WithTheCaption()
    {
        using var kit = new ReporterKit();

        CommandRunResult result = await kit.Host.RunAsync(new CommandRunRequest("file.save"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        Assert.AreEqual(1, kit.Messages.Errors.Count);
        Assert.AreEqual("Save File: The disk is full.", kit.Messages.Errors[0]);
        Assert.AreEqual("Test Program", kit.Messages.Captions[0]);
    }

    [TestMethod]
    public async Task ACommandThatTheHostDoesNotKnow_ShowsNothing()
    {
        using var kit = new ReporterKit();

        CommandRunResult result = await kit.Host.RunAsync(new CommandRunRequest("no.such.command"));

        Assert.AreEqual(CommandRunOutcome.NotFound, result.Outcome);
        Assert.AreEqual(0, kit.Messages.Errors.Count, "A command that is not found is no failed run.");
    }

    [TestMethod]
    public async Task ARunThatSucceeds_ShowsNothing()
    {
        using var kit = new ReporterKit();

        CommandRunResult result = await kit.Host.RunAsync(new CommandRunRequest("file.open"));

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome);
        Assert.AreEqual(0, kit.Messages.Errors.Count);
    }

    [TestMethod]
    public async Task AFailedRunOfAnAgent_ShowsNothing()
    {
        using var kit = new ReporterKit();

        CommandRunResult result = await kit.Host.CreateRunner().RunAsync(new CommandRunRequest("file.save"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        Assert.AreEqual(0, kit.Messages.Errors.Count, "An agent gets the failed result and no box.");
    }

    [TestMethod]
    public void TheCaption_MustNotBeBlank()
    {
        using var host = new CommandHost();

        Assert.ThrowsException<ArgumentException>(() => new CommandFailureReporter(host, new RecordingMessages(), " "));
    }

    private sealed class ReporterKit : IDisposable
    {
        public ReporterKit()
        {
            Host = new CommandHost(new CommandHostOptions { Dispatcher = InlineUiDispatcher.Instance });
            Host.Register(
                "test",
                [
                    CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, (_, _) => throw new InvalidOperationException("The disk is full."))
                        .WithTitle("Save File"),
                    CommandDescriptor.CreateWithoutResult("file.open", CommandKind.Action, (_, _) => Task.CompletedTask)
                ]);

            Reporter = new CommandFailureReporter(Host, Messages, "Test Program");
        }

        public CommandHost Host { get; }

        public RecordingMessages Messages { get; } = new();

        public CommandFailureReporter Reporter { get; }

        public void Dispose()
            => Host.Dispose();
    }

    private sealed class RecordingMessages : IMessageService
    {
        public List<string> Errors { get; } = [];

        public List<string> Captions { get; } = [];

        public void ShowInformation(string message, string caption = "Information")
        {
            // Not used by the reporter.
        }

        public void ShowError(string message, string caption = "Error")
        {
            Errors.Add(message);
            Captions.Add(caption);
        }

        public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
            => false;

        public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue, T? cancelValue = null, T? defaultValue = null, bool isRisky = false)
            where T : struct
            => noValue;
    }
}
