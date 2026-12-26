using Keys = TombLib.Input.EditorKey;
using Moq;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.Dialogs.KeyboardLayout;
using TombEditor.Tests.Infrastructure;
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
        WithDialog((rig, messages, dialog) =>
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
        WithDialog((rig, messages, dialog) =>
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
        WithDialog((rig, messages, dialog) =>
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
        WithDialog((rig, messages, dialog) =>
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

    [TestMethod]
    public void TheSearchKeepsTheSelectedCommand_AndTheDeleteKeyLeavesTheKeysOfAHiddenOne()
        => StaUiThread.Run(() => WithDialog((_, _, dialog) =>
        {
            KeyboardLayoutWindowViewModel.HotkeyRow save = dialog.Rows.Single(static row => row.Command.Name == "SaveLevel");
            var view = new KeyboardLayoutWindow();

            using (new ShownView(view, dialog))
            {
                var grid = (DataGrid)view.FindName("hotkeysGrid");
                var search = (SearchBox)view.FindName("searchBox");

                grid.SelectedItem = save;
                Assert.AreSame(save, dialog.SelectedRow);

                search.Text = "AddItem";
                Assert.AreEqual(dialog.Rows.Count, grid.Items.Count, "The search waits for the end of the typing.");
                Assert.IsTrue(ShownView.Press(search, Key.Enter));
                Assert.AreEqual("AddItem", grid.Items.Cast<KeyboardLayoutWindowViewModel.HotkeyRow>().First().Command.Name);
                Assert.IsNull(grid.SelectedItem);
                Assert.AreSame(save, dialog.SelectedRow);
                Assert.IsNull(dialog.DialogResult);

                _ = ShownView.Press(grid, Key.Delete);
                Assert.AreEqual("Ctrl+S", save.HotkeysText, "The command is hidden.");

                Assert.IsTrue(ShownView.Press(search, Key.Escape));
                Assert.AreSame(save, grid.SelectedItem);

                _ = ShownView.Press(search, Key.Delete);
                Assert.AreEqual("Ctrl+S", save.HotkeysText, "The key belongs to the search text.");

                _ = ShownView.Press(grid, Key.Delete);
                Assert.AreEqual(string.Empty, save.HotkeysText);
            }
        }));

    private static void Record(KeyboardLayoutWindowViewModel dialog, KeyboardLayoutWindowViewModel.HotkeyRow row, Keys keys)
    {
        dialog.StartListeningCommand.Execute(row);
        dialog.OnListenKeyDown(keys);
        dialog.OnListenKeyUp();
    }

    private static void WithDialog(Action<TombEditorKeyRig, Mock<IMessageService>, KeyboardLayoutWindowViewModel> body)
    {
        using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
        var messages = new Mock<IMessageService>();
        var localization = new Mock<ILocalizationService>();

        messages.Setup(static service => service.ShowConfirmation(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool?>(), It.IsAny<bool>())).Returns(true);
        localization.Setup(static service => service.WithKeysFor(It.IsAny<INotifyPropertyChanged>())).Returns(localization.Object);
        localization.Setup(static service => service[It.IsAny<string>()]).Returns("text");
        localization.Setup(static service => service.Format(It.IsAny<string>(), It.IsAny<object[]>())).Returns("text");

        var dialog = new KeyboardLayoutWindowViewModel(new KeyBindingEditSession(rig.Keys), messages.Object, localization.Object);

        body(rig, messages, dialog);
    }
}
