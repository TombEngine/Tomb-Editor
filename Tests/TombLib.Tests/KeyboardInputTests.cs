using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.WPF.Input;

namespace TombLib.Test;

[TestClass]
public class KeyboardInputTests
{
    [TestMethod]
    public void EditableControlsOwnTheirTypingAndUndoShortcuts()
    {
        StaTest.Run(() => {
            DependencyObject[] controls = [new TextBox(), new RichTextBox(), new PasswordBox(), new NumericUpDown(), new ComboBox { IsEditable = true }];
            foreach (var control in controls)
                Assert.IsTrue(KeyboardInput.IsEditingText(control), control.GetType().Name);
        });
    }

    [TestMethod]
    public void ViewportsAndReadOnlySelectionControlsAllowEditorShortcuts()
    {
        StaTest.Run(() => {
            Assert.IsFalse(KeyboardInput.IsEditingText(null));
            Assert.IsFalse(KeyboardInput.IsEditingText(new Border()));
            Assert.IsFalse(KeyboardInput.IsEditingText(new ComboBox { IsEditable = false }));
        });
    }

    [TestMethod]
    public void ADropDownListOwnsItsPlainKeys()
    {
        StaTest.Run(() => {
            var entry = new ComboBoxItem();
            var list = new ComboBox { Items = { entry } };

            foreach (DependencyObject source in new DependencyObject[] { list, entry, new SearchableComboBox() })
            {
                foreach (Key key in new[] { Key.A, Key.Delete, Key.Back, Key.OemPlus })
                {
                    Assert.IsTrue(KeyboardInput.IsListKey(source, key, ModifierKeys.None), key.ToString());
                    Assert.IsTrue(KeyboardInput.IsListKey(source, key, ModifierKeys.Shift), key.ToString());
                    Assert.IsFalse(KeyboardInput.IsListKey(source, key, ModifierKeys.Control), key.ToString());
                    Assert.IsFalse(KeyboardInput.IsListKey(source, key, ModifierKeys.Alt), key.ToString());
                }

                Assert.IsFalse(KeyboardInput.IsListKey(source, Key.Escape, ModifierKeys.None), "Escape on a closed list is left to the window.");
            }

            Assert.IsFalse(KeyboardInput.IsListKey(null, Key.A, ModifierKeys.None));
            Assert.IsFalse(KeyboardInput.IsListKey(new Border(), Key.A, ModifierKeys.None));
        });
    }
}
