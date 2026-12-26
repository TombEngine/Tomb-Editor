using Moq;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.Dialogs.KeyboardLayout;
using TombEditor.Notifications;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The launcher of the keyboard dialog: the keys that another instance changed are the ones that the dialog shows, a file held for a moment keeps the keys in force, and a second command
/// while the dialog is opening opens no second dialog.
/// </summary>
[TestClass]
[DoNotParallelize]
public class KeyboardDialogLauncherTests
{
    [TestMethod]
    public void TheDialogShowsTheKeysThatAnotherInstanceWroteMeanwhile()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, shared: true);

            // Another instance gives Undo a key and saves.
            WriteUndoKey(rig.KeyFile, "F9");

            string? shown = null;

            Show(rig, dialog => shown = dialog.Rows.Single(static row => row.Command.Name == "Undo").HotkeysText);

            Assert.AreEqual("F9", shown, "The dialog edits the keys of the file, not the picture from the start.");
        });
    }

    [TestMethod]
    public void AFileThatIsHeldForAMomentKeepsTheKeysInForceAndTheDialogOpensOverThem()
    {
        StaUiThread.Run(() =>
        {
            string initial = FileText("Undo", "F9");
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, initial, shared: true);
            string? shown = null;

            Assert.AreEqual("F9", rig.Keys.GetDisplayText("Undo"));

            // A backup tool holds the file without sharing.
            using (new FileStream(rig.KeyFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Show(rig, dialog => shown = dialog.Rows.Single(static row => row.Command.Name == "Undo").HotkeysText);

            Assert.AreEqual("F9", shown, "The customized key is still in force, and the dialog shows it.");
            Assert.AreEqual("F9", rig.Keys.GetDisplayText("Undo"));
            Assert.IsNull(rig.Keys.RejectionReason, "A file that is held for a moment is no refused file.");
        });
    }

    [TestMethod]
    public void ASecondCommandWhileTheDialogIsOpeningOpensNoSecondDialog()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, shared: true);
            int shown = 0;

            // The dialog is modal: the second command arrives while the first dialog is still on the screen.
            Show(rig, _ =>
            {
                shown++;
                Show(rig, _ => shown++);
            });

            Assert.AreEqual(1, shown);

            // Once the dialog is closed, the next command opens one again.
            Show(rig, _ => shown++);

            Assert.AreEqual(2, shown);
        });
    }

    [TestMethod]
    public void AFileThatIsRefusedIsToldToTheUserWhenTheDialogOpens_AndTheDialogStillOpens()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, "this is not json", shared: true);
            var messages = new Mock<IMessageService>();
            int shown = 0;

            Assert.IsNotNull(rig.Keys.RejectionReason);

            Show(rig, _ => shown++, messages);

            Assert.AreEqual(1, shown, "The keys in force can still be looked at.");
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        });
    }

    [TestMethod]
    public void AFileThatIsNotRefusedIsToldToNoOne()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, shared: true);
            var messages = new Mock<IMessageService>();

            Show(rig, _ => { }, messages);

            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        });
    }

    [TestMethod]
    public void AFileThatTheServiceRefusesIsToldToTheUserWithTheReasonOfTheServiceWhenTheDialogOpens()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty, FileText("Undo", "F9"), shared: true);
            var messages = new Mock<IMessageService>();
            List<(string Key, object[] Args)> formats = [];
            int shown = 0;

            Assert.IsNull(rig.Keys.RejectionReason, "The file of the start is fine.");

            // Another instance, or the user, writes a file that parses but gives one key to two commands.
            File.WriteAllText(rig.KeyFile, FileText(("Undo", "F9"), ("Redo", "F9")));

            Show(rig, _ => shown++, messages, formats);

            Assert.AreEqual(1, shown, "The keys in force can still be looked at.");
            Assert.IsNotNull(rig.Keys.RejectionReason);
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Once);

            (string Key, object[] Args) notice = formats.Single(static format => format.Key.EndsWith("RefusedFileNotice", StringComparison.Ordinal));

            Assert.AreEqual(rig.Keys.RejectionReason, notice.Args[0], "The user reads the reason of the service as it is, with no sentence of a log around it.");
            Assert.IsFalse(((string)notice.Args[0]).StartsWith("The reloaded", StringComparison.Ordinal), (string)notice.Args[0]);
            StringAssert.Contains((string)notice.Args[0], "Undo", "The reason is the one of the service, not the fallback text, which names no command.");
            StringAssert.Contains((string)notice.Args[0], "Redo");
        });
    }

    private static void Show(TombEditorKeyRig rig, Action<KeyboardLayoutWindowViewModel> show, Mock<IMessageService>? messageMock = null, List<(string Key, object[] Args)>? formats = null)
    {
        Editor? previous = Editor.Instance;

        try
        {
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());
            var messages = messageMock ?? new Mock<IMessageService>();
            var localization = new Mock<ILocalizationService>();

            localization.Setup(static service => service.WithKeysFor(It.IsAny<System.ComponentModel.INotifyPropertyChanged>())).Returns(localization.Object);
            localization.Setup(static service => service[It.IsAny<string>()]).Returns("text");
            localization.Setup(static service => service.Format(It.IsAny<string>(), It.IsAny<object[]>())).Returns((string key, object[] args) =>
            {
                formats?.Add((key, args));

                return "text";
            });

            UiPump.Await(KeyboardDialogLauncher.ShowAsync(editor.Service<INotificationService>(), new Mock<IWindowOwner>().Object, rig.Keys, messages.Object, (dialog, _) => show(dialog), localization.Object));
        }
        finally
        {
            Editor.Instance = previous;
        }
    }

    private static void WriteUndoKey(string file, string key)
    {
        File.WriteAllText(file, FileText("Undo", key));
    }

    private static string FileText(string command, string key)
        => FileText((command, key));

    private static string FileText(params (string Command, string Key)[] commands)
    {
        string path = Path.Combine(Path.GetTempPath(), "te-launcher-" + Guid.NewGuid().ToString("N") + ".json");
        var overrides = new KeyBindingOverrides();

        foreach ((string command, string key) in commands)
        {
            var entry = new KeyBindingOverrideEntry { CommandId = command };
            var chord = new KeyBindingOverrideChord();

            chord.Strokes.Add(new KeyBindingOverrideStroke { KeyName = key, Modifiers = string.Empty });
            entry.Bindings.Add(chord);
            overrides.Entries.Add(entry);
        }

        JsonKeyBindingOverrideStore.Create(path).SaveAsync(overrides, CancellationToken.None).GetAwaiter().GetResult();

        try
        {
            return File.ReadAllText(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
