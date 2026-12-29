using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Extensions;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// A button among the options of an extension: it works with the values that the page shows, shows what came of it, and changes nothing by itself.
/// </summary>
[TestClass]
public sealed class ButtonOptionRowTests
{
    [TestMethod]
    public void TheButtonShowsThatItWorks_AndThenTheAnswer()
        => WpfTestHost.Run(static () =>
        {
            var answer = new TaskCompletionSource<ButtonAnswer?>();
            var values = new List<IReadOnlyDictionary<string, object>>();
            var address = new TextOption("address", "Address", "localhost");
            var form = new ExtensionOptionForm([address, new ButtonOption("test", "Test the connection", static _ => throw new NotSupportedException())]);
            var row = (ButtonOptionRow)form.Rows[1];

            form.ConnectButtons((_, given, _) =>
            {
                values.Add(given);

                return answer.Task;
            });
            form.Rows[0].Value = "example.org";

            row.RunCommand.Execute(null);

            Assert.AreEqual("example.org", values.Single()["address"]);
            Assert.AreEqual(1, values[0].Count, "The button is no value.");
            Assert.IsTrue(row.RunCommand.IsRunning);
            Assert.IsFalse(row.RunCommand.CanExecute(null));

            answer.SetResult(new ButtonAnswer(string.Empty));
            WpfTestHost.WaitUntil(() => !row.RunCommand.IsRunning, "the end of the work");
            Assert.AreEqual((true, false, false), (row.IsDone, row.IsFailed, row.HasFailed));

            answer = new TaskCompletionSource<ButtonAnswer?>();
            answer.SetResult(new ButtonAnswer("No server.") { HasFailed = true });
            row.RunCommand.Execute(null);
            WpfTestHost.WaitUntil(() => !row.RunCommand.IsRunning, "the end of the second try");
            Assert.AreEqual((false, false, true, "No server."), (row.IsDone, row.IsFailed, row.HasFailed, row.Answer?.Text));

            answer = new TaskCompletionSource<ButtonAnswer?>();
            row.RunCommand.Execute(null);
            Assert.IsNull(row.Answer, "The old answer is gone while the button works.");
            row.RunCancelCommand.Execute(null);
            answer.SetResult(null);
            WpfTestHost.WaitUntil(() => !row.RunCommand.IsRunning, "the end after a cancel");
            Assert.IsNull(row.Answer);
        });

    [TestMethod]
    public void TheOptionsThatAreOpenedAgain_ShowTheWorkThatGoesOn()
        => WpfTestHost.Run(static () =>
        {
            var environment = new ExtensionEnvironment("TestProgram", "Test Program", Path.GetTempPath(), Path.GetTempPath(), static () => "en");
            var buttons = new ExtensionButtons(new ExtensionProgram(environment, new ExtensionNotices(new NoMessages())), new ExtensionRuns(), new ExtensionLogs());
            var end = new TaskCompletionSource<ButtonAnswer>();
            CancellationToken token = default;
            int runs = 0;
            var button = new ButtonOption("download", "Download", run =>
            {
                runs++;
                token = run.CancellationToken;

                return end.Task;
            });
            var running = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), string.Empty, [], [button]);

            Assert.IsFalse(Open().RunCommand.IsRunning);
            Open().RunCommand.Execute(null);

            // The program makes a new page each time that the options are opened.
            ButtonOptionRow row = Open();

            Assert.AreEqual((true, false, 1), (row.RunCommand.IsRunning, row.RunCommand.CanExecute(null), runs));
            row.RunCancelCommand.Execute(null);
            Assert.IsTrue(token.IsCancellationRequested);
            end.SetResult(new ButtonAnswer("Half of it."));
            WpfTestHost.WaitUntil(() => !row.RunCommand.IsRunning, "the end of the work");
            Assert.AreEqual("Half of it.", row.Answer?.Text);
            Assert.IsFalse(Open().RunCommand.IsRunning);

            ButtonOptionRow Open()
            {
                var page = new ExtensionOptionsViewModel([running]);

                page.ConnectButtons(buttons);
                page.ShowRunningButtons(buttons);

                return (ButtonOptionRow)page.Groups.Single().Rows.Single();
            }
        });

    [TestMethod]
    public void AButtonHasNothingToStore()
    {
        var button = new ButtonOption("test", "Test", static _ => throw new NotSupportedException());
        var page = new ExtensionOptionsViewModel([new(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), string.Empty, [], [button])]);

        page.Show(new Dictionary<string, string> { ["Test.A/test"] = "x" });
        page.ShowDefaults();

        Assert.AreEqual(0, page.GetChanges().Count);
        Assert.AreEqual("x", page.Collect(new Dictionary<string, string> { ["Test.A/test"] = "x" }).Single().Value);
    }

    private sealed class NoMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
