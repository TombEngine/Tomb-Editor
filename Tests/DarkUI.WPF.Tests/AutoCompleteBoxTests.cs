using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary><see cref="AutoCompleteBox"/>: the text follows every change, and a binding that waits gets it when the text is committed.</summary>
[TestClass]
public class AutoCompleteBoxTests
{
    [TestMethod]
    public void TheSource_FollowsEveryChangeOfTheText()
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new Model();
            TextBox input = Show(model, UpdateSourceTrigger.Default);

            input.Text = "c";
            Assert.AreEqual("c", model.Text);

            input.Text = "ca";
            Assert.AreEqual("ca", model.Text);

            model.Text = "other";
            Assert.AreEqual("other", input.Text);
        });
    }

    [TestMethod]
    public void AnExplicitBinding_GetsTheTextWhenItIsCommitted()
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new Model();
            TextBox input = Show(model, UpdateSourceTrigger.Explicit);

            input.Text = "12";
            Assert.AreEqual(string.Empty, model.Text, "while typing");

            ((AutoCompleteBox)input.TemplatedParent).CommitText();
            Assert.AreEqual("12", model.Text);
        });
    }

    [TestMethod]
    public void ATextThatWasThereBeforeTheTemplate_IsShown()
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new Model { Text = "cave" };

            Assert.AreEqual("cave", Show(model, UpdateSourceTrigger.Default).Text);
            Assert.AreEqual("cave", model.Text);
        });
    }

    private static TextBox Show(Model model, UpdateSourceTrigger trigger)
    {
        var box = new AutoCompleteBox { DataContext = model };

        box.SetBinding(AutoCompleteBox.TextProperty, new Binding(nameof(Model.Text)) { UpdateSourceTrigger = trigger });

        var surface = new Border { Width = 220, Height = 40, Child = box };

        surface.Measure(new Size(220, 40));
        surface.Arrange(new Rect(0, 0, 220, 40));
        surface.UpdateLayout();
        ElementKit.Settle();

        return ElementKit.FindRequiredPart<TextBox>(box, "PART_InputTextBox");
    }

    private sealed class Model : INotifyPropertyChanged
    {
        private string _text = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Text
        {
            get => _text;
            set
            {
                _text = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
            }
        }
    }
}
