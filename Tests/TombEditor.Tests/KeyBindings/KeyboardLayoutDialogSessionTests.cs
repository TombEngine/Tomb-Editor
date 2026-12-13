using Keys = TombLib.Input.EditorKey;
using Moq;
using System.ComponentModel;
using TombEditor.Commands;
using TombEditor.Features.Dialogs.KeyboardLayout;
using TombEditor.Tests.Characterization;
using TombLib.LevelData;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The keyboard dialog over the key bindings: the keys that the user records go into the working copy, OK writes them through the key binding service, and a key that two commands hold keeps the dialog open.
/// </summary>
[TestClass]
[DoNotParallelize]
public class KeyboardLayoutDialogSessionTests
{
    [TestMethod]
    public void TheKeysThatTheUserRecordsAreWrittenWhenTheUserPressesOk()
    {
        WithDialog((rig, editor, messages, dialog) =>
        {
            KeyboardLayoutWindowViewModel.HotkeyRow row = dialog.Rows.Single(static row => row.Command.Name == "AddItem");

            Assert.AreEqual(string.Empty, row.HotkeysText);

            Record(dialog, row, Keys.F9);

            Assert.AreEqual("F9", row.HotkeysText, "The row shows the key at once.");
            Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("AddItem"), "Nothing is written before OK.");

            dialog.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual("F9", rig.Keys.GetDisplayText("AddItem"));
            Assert.AreEqual(true, dialog.DialogResult);
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        });
    }

    [TestMethod]
    public void AKeyThatTwoCommandsHoldIsMarkedAndKeepsTheDialogOpen()
    {
        WithDialog((rig, editor, messages, dialog) =>
        {
            KeyboardLayoutWindowViewModel.HotkeyRow row = dialog.Rows.Single(static row => row.Command.Name == "AddItem");

            Record(dialog, row, Keys.Control | Keys.Z);

            Assert.IsTrue(dialog.HasConflicts);
            Assert.IsTrue(row.IsConflicting);
            Assert.IsTrue(dialog.Rows.Single(static other => other.Command.Name == "Undo").IsConflicting);

            dialog.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.IsNull(dialog.DialogResult, "The dialog stays open.");
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Once());
            Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("AddItem"));
        });
    }

    [TestMethod]
    public void AKeyThatTheKeyBindingsCannotHoldIsRefused_AndTheReservedCameraKeysStayReserved()
    {
        WithDialog((rig, editor, messages, dialog) =>
        {
            KeyboardLayoutWindowViewModel.HotkeyRow row = dialog.Rows.Single(static row => row.Command.Name == "AddItem");

            Record(dialog, row, Keys.CapsLock);
            Record(dialog, row, Keys.Left);

            Assert.AreEqual(string.Empty, row.HotkeysText);
            messages.Verify(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>()), Times.Exactly(2));
        });
    }

    [TestMethod]
    public void RestoreDefaultsAndDeleteChangeTheWorkingCopy_AndOkWritesThem()
    {
        WithDialog((rig, editor, messages, dialog) =>
        {
            KeyboardLayoutWindowViewModel.HotkeyRow save = dialog.Rows.Single(static row => row.Command.Name == "SaveLevel");

            dialog.DeleteHotkeysCommand.Execute(save);

            Assert.AreEqual(string.Empty, save.HotkeysText);

            dialog.RestoreDefaultsCommand.Execute(null);

            Assert.AreEqual("Ctrl+S", save.HotkeysText);

            dialog.DeleteHotkeysCommand.Execute(save);
            dialog.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(string.Empty, rig.Keys.GetDisplayText("SaveLevel"), "The key that the user took away is gone.");
        });
    }

    private static void Record(KeyboardLayoutWindowViewModel dialog, KeyboardLayoutWindowViewModel.HotkeyRow row, Keys keys)
    {
        dialog.StartListeningCommand.Execute(row);
        dialog.OnListenKeyDown(keys);
        dialog.OnListenKeyUp();
    }

    private static void WithDialog(Action<TombEditorKeyRig, Editor, Mock<IMessageService>, KeyboardLayoutWindowViewModel> body)
    {
        Editor? previous = Editor.Instance;

        try
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            using var editor = new Editor(new ImmediateSynchronizationContext(), new Configuration(), Level.CreateSimpleLevel());
            var messages = new Mock<IMessageService>();
            var localization = new Mock<ILocalizationService>();

            messages.Setup(static service => service.ShowConfirmation(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool?>(), It.IsAny<bool>())).Returns(true);
            localization.Setup(static service => service.WithKeysFor(It.IsAny<INotifyPropertyChanged>())).Returns(localization.Object);
            localization.Setup(static service => service[It.IsAny<string>()]).Returns("text");
            localization.Setup(static service => service.Format(It.IsAny<string>(), It.IsAny<object[]>())).Returns("text");

            var dialog = new KeyboardLayoutWindowViewModel(editor, new KeyBindingEditSession(rig.Keys), messages.Object, localization.Object);

            body(rig, editor, messages, dialog);
        }
        finally
        {
            Editor.Instance = previous;
        }
    }
}
