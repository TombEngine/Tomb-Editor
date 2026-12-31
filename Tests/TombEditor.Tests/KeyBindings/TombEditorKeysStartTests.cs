using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using System.IO;
using System.Windows;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;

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
            services.AddTombEditor(keyBindingsFile: file);

            using ServiceProvider provider = services.BuildServiceProvider();
            Window window = OffscreenWindow.Create();

            try
            {
                UiPump.Await(provider.GetRequiredService<TombEditorKeys>().StartAsync(window, []));

                var texts = provider.GetRequiredService<ShortcutTexts>();

                Assert.AreEqual("Ctrl+Z", texts["Undo"], "The texts follow the key bindings once they are loaded.");

                // No editor exists, so the command of the key fails: the reporter shows it.
                KeyEventArgs e = SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.F1);

                window.RaiseEvent(e);
                UiPump.WaitUntil(() => messages.Invocations.Any(static call => call.Method.Name == nameof(IMessageService.ShowError)), "the failure to reach the user");
                UiPump.Flush();

                Assert.IsFalse(e.Handled, "The key of Switch2DMode ran its command and goes on to the control, as it did with the legacy filter.");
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
    public void ARefusedKeyFileIsShownToTheUser_AndSoIsAStartThatFails()
    {
        StaUiThread.Run(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), "te-keys-refused-" + Guid.NewGuid().ToString("N") + ".json");

            File.WriteAllText(file, "this is not json");

            try
            {
                using var workspace = new Workspace(TestSettings.Create(), Level.CreateSimpleLevel());
                var messages = new List<NotificationPostedMessage>();

                // A refused file: the defaults apply, and the user is told why and that changes are not saved.
                var services = new ServiceCollection();

                services.AddSingleton(new Mock<IMessageService>().Object);
                services.AddTombEditor(keyBindingsFile: file);

                using (ServiceProvider provider = services.BuildServiceProvider())
                {
                    Window window = OffscreenWindow.Create();

                    RecordNotifications(provider, messages);

                    try
                    {
                        UiPump.Await(provider.GetRequiredService<TombEditorKeys>().StartAsync(window, []));
                    }
                    finally
                    {
                        window.Close();
                    }
                }

                Assert.AreEqual(1, messages.Count);
                Assert.AreEqual(PopupType.Warning, messages[0].Type);
                StringAssert.Contains(messages[0].Text, "default shortcuts apply");
                Assert.AreEqual("this is not json", File.ReadAllText(file), "The file is left as it is.");

                // A start that fails: a part of the program declares its keys wrongly.
                messages.Clear();

                using (ServiceProvider provider = CreateProviderWithBrokenKeys(workspace))
                {
                    Window window = OffscreenWindow.Create();

                    RecordNotifications(provider, messages);

                    try
                    {
                        UiPump.Await(provider.GetRequiredService<TombEditorKeys>().StartAsync(window, []));
                    }
                    finally
                    {
                        window.Close();
                    }
                }

                Assert.IsTrue(messages.Any(static message => message.Type == PopupType.Error && message.Text.Contains("could not be started", StringComparison.Ordinal)), "The user is told that the keys do not work.");
            }
            finally
            {
                File.Delete(file);
            }
        });
    }

    [TestMethod]
    public void AFileThatGivesCtrlZToUndoAndToRedoIsShownAsRefused_AndTheDefaultKeysWork()
    {
        // The file parses, and the key service refuses it: one key on two commands. The shortcuts must still start, with the defaults and the reason.
        StaUiThread.Run(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), "te-keys-twice-" + Guid.NewGuid().ToString("N") + ".json");
            var overrides = new KeyBindingOverrides();

            foreach (string command in new[] { "Undo", "Redo" })
            {
                var entry = new KeyBindingOverrideEntry { CommandId = command };
                var chord = new KeyBindingOverrideChord();

                chord.Strokes.Add(new KeyBindingOverrideStroke { KeyName = "Z", Modifiers = "Control" });
                entry.Bindings.Add(chord);
                overrides.Entries.Add(entry);
            }

            JsonKeyBindingOverrideStore.Create(file).SaveAsync(overrides, CancellationToken.None).GetAwaiter().GetResult();

            string written = File.ReadAllText(file);

            try
            {
                using var workspace = new Workspace(TestSettings.Create(), Level.CreateSimpleLevel());
                var messages = new List<NotificationPostedMessage>();

                var services = new ServiceCollection();

                services.AddSingleton(new Mock<IMessageService>().Object);
                services.AddTombEditor(keyBindingsFile: file);

                using ServiceProvider provider = services.BuildServiceProvider();
                Window window = OffscreenWindow.Create();

                RecordNotifications(provider, messages);

                try
                {
                    UiPump.Await(provider.GetRequiredService<TombEditorKeys>().StartAsync(window, []));

                    Assert.AreEqual(1, messages.Count(static message => message.Type == PopupType.Warning && message.Text.Contains("default shortcuts apply", StringComparison.Ordinal)), "The refusal is shown.");
                    Assert.AreEqual(0, messages.Count(static message => message.Type == PopupType.Error), "The start did not fail.");

                    var texts = provider.GetRequiredService<ShortcutTexts>();

                    Assert.AreEqual("Ctrl+Z", texts["Undo"], "The default keys apply.");
                    Assert.AreEqual("Ctrl+Y", texts["Redo"]);

                    // The router works: Ctrl+Y runs Redo.
                    var host = provider.GetRequiredService<CommandHost>();
                    var ran = new List<string>();

                    host.CommandRunCompleted += (_, completed) => ran.Add(completed.Request.CommandId);
                    window.RaiseEvent(SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.Y, ModifierKeys.Control));
                    UiPump.WaitUntil(() => ran.Contains("Redo"), "the key of Redo to run it");
                }
                finally
                {
                    window.Close();
                }

                Assert.AreEqual(written, File.ReadAllText(file), "The file is left as it is.");
            }
            finally
            {
                File.Delete(file);
            }
        });
    }

    [TestMethod]
    public void AKeyOfACommandThatTheEditorDoesNotHaveIsLeftOut_AndTheOtherKeysOfTheFileWork()
    {
        StaUiThread.Run(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), "te-keys-gone-" + Guid.NewGuid().ToString("N") + ".json");
            var overrides = new KeyBindingOverrides();

            foreach ((string command, string key) in new[] { ("NoSuchCommand", "F9"), ("Undo", "U") })
            {
                var entry = new KeyBindingOverrideEntry { CommandId = command };
                var chord = new KeyBindingOverrideChord();

                chord.Strokes.Add(new KeyBindingOverrideStroke { KeyName = key, Modifiers = "Control, Alt" });
                entry.Bindings.Add(chord);
                overrides.Entries.Add(entry);
            }

            JsonKeyBindingOverrideStore.Create(file).SaveAsync(overrides, CancellationToken.None).GetAwaiter().GetResult();

            try
            {
                using var workspace = new Workspace(TestSettings.Create(), Level.CreateSimpleLevel());
                var messages = new List<NotificationPostedMessage>();
                var services = new ServiceCollection();

                services.AddSingleton(new Mock<IMessageService>().Object);
                services.AddTombEditor(keyBindingsFile: file);

                using ServiceProvider provider = services.BuildServiceProvider();
                Window window = OffscreenWindow.Create();

                RecordNotifications(provider, messages);

                try
                {
                    UiPump.Await(provider.GetRequiredService<TombEditorKeys>().StartAsync(window, []));

                    Assert.AreEqual(0, messages.Count, string.Join(' ', messages.Select(static message => message.Text)));
                    Assert.AreEqual("Ctrl+Alt+U", provider.GetRequiredService<ShortcutTexts>()["Undo"]);
                }
                finally
                {
                    window.Close();
                }
            }
            finally
            {
                File.Delete(file);
            }
        });
    }

    // The notifications that the start posts for the user, as the main window receives them.
    private static void RecordNotifications(IServiceProvider provider, List<NotificationPostedMessage> messages)
        => provider.GetRequiredService<IMessenger>().Register<List<NotificationPostedMessage>, NotificationPostedMessage>(messages, static (log, message) => log.Add(message));

    private static ServiceProvider CreateProviderWithBrokenKeys(Workspace workspace)
    {
        var services = new ServiceCollection();

        services.AddSingleton(new Mock<IMessageService>().Object);
        services.AddTombEditor(keyBindingsFile: Path.Combine(Path.GetTempPath(), "te-keys-broken-" + Guid.NewGuid().ToString("N") + ".json"));
        services.AddKeyBindingContributor<BrokenKeyContributor>();

        return services.BuildServiceProvider();
    }

    [TestMethod]
    public void ARunOfARunnerOfItsOwnShowsNoMessageBox_ItGetsTheFailedResult()
    {
        StaUiThread.Run(() =>
        {
            var messages = new Mock<IMessageService>();
            var services = new ServiceCollection();

            services.AddSingleton(messages.Object);
            services.AddTombEditor(keyBindingsFile: Path.Combine(Path.GetTempPath(), "te-keys-start-" + Guid.NewGuid().ToString("N") + ".json"));

            using ServiceProvider provider = services.BuildServiceProvider();

            _ = provider.GetRequiredService<CommandFailureReporter>();

            var host = provider.GetRequiredService<CommandHost>();
            var result = host.CreateRunner().RunAsync(new CommandRunRequest("Switch2DMode")).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome, "No editor exists.");
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        });
    }

    /// <summary>A contributor whose declarations cannot be read.</summary>
    public sealed class BrokenKeyContributor : IKeyBindingContributor
    {
        /// <inheritdoc/>
        public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
            => throw new InvalidOperationException("The keys of the test are broken.");
    }
}
