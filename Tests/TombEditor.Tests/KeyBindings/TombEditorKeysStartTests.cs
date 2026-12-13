using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The start of the shortcuts (<see cref="TombEditorKeys.StartAsync"/>) over the container of the editor, and the reporter that tells the user when a command that a key started failed.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorKeysStartTests
{
    [TestMethod]
    public void StartAsyncBringsTheShortcutTextsAndTheRouterToLife_AndAFailedCommandReachesTheUserOnce()
    {
        StaUiThread.Run(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), "te-keys-start-" + Guid.NewGuid().ToString("N") + ".json");
            var messages = new Mock<IMessageService>();
            var services = new ServiceCollection();

            services.AddSingleton(messages.Object);
            services.AddTombEditor(static () => null, file);

            using ServiceProvider provider = services.BuildServiceProvider();
            Window window = OffscreenWindow.Create();

            try
            {
                UiPump.Await(TombEditorKeys.StartAsync(provider, window));

                var texts = provider.GetRequiredService<ShortcutTexts>();

                Assert.AreEqual("Ctrl+Z", texts["Undo"], "The texts follow the key bindings once they are loaded.");

                // No editor exists, so the command of the key fails: the reporter shows it.
                KeyEventArgs e = SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.F1);

                window.RaiseEvent(e);
                UiPump.WaitUntil(() => messages.Invocations.Any(static call => call.Method.Name == nameof(IMessageService.ShowError)), "the failure to reach the user");
                UiPump.Flush();

                Assert.IsFalse(e.Handled, "The key of Switch2DMode ran its command and goes on to the control, as it did with the old filter.");
                messages.Verify(static service => service.ShowError(It.IsAny<string>(), "Tomb Editor"), Times.Once());
            }
            finally
            {
                window.Close();
            }

            Assert.IsFalse(File.Exists(file), "Starting writes no file.");
        });
    }

    [TestMethod]
    public void AnAgentRunNeverShowsAMessageBox_ItGetsTheFailedResult()
    {
        StaUiThread.Run(() =>
        {
            var messages = new Mock<IMessageService>();
            var services = new ServiceCollection();

            services.AddSingleton(messages.Object);
            services.AddTombEditor(static () => null, Path.Combine(Path.GetTempPath(), "te-keys-start-" + Guid.NewGuid().ToString("N") + ".json"));

            using ServiceProvider provider = services.BuildServiceProvider();

            _ = provider.GetRequiredService<CommandFailureReporter>();

            var host = provider.GetRequiredService<CommandHost>();
            var result = host.CreateRunner().RunAsync(new CommandRunRequest("Switch2DMode")).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome, "No editor exists.");
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        });
    }
}
