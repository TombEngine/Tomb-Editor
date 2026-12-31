using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DarkUI.WPF.Behaviors;
using DarkUI.WPF.Tests.Infrastructure;
using Microsoft.Xaml.Behaviors;

namespace DarkUI.WPF.Tests.Behaviors;

/// <summary>
/// <see cref="FocusOnLoadBehavior"/>: the element takes the focus when it is loaded, a text box has its text selected, and an element that cannot take the focus is left alone. The windows are off
/// the screen and not activated: the keyboard focus of the system does not move, the logical focus of the window does.
/// </summary>
[TestClass]
public class FocusOnLoadBehaviorTests
{
    private static Window Show(FrameworkElement content, double width = 300, double height = 200)
    {
        var window = new Window
        {
            Content = content,
            Width = width,
            Height = height,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        window.Show();

        return window;
    }

    private static TextBox NameBox(FocusOnLoadBehavior? behavior)
    {
        var box = new TextBox { Text = "Salt Cellar" };

        if (behavior is not null)
            Interaction.GetBehaviors(box).Add(behavior);

        return box;
    }

    [TestMethod]
    public void AnElementThatLoadsTakesTheFocusAndTheTextOfABoxIsSelected()
    {
        DarkUiTestHost.Run(() =>
        {
            TextBox box = NameBox(new FocusOnLoadBehavior());
            var other = new TextBox();
            Window window = Show(new StackPanel { Children = { other, box } });

            try
            {
                ElementKit.Settle();

                Assert.AreSame(box, FocusManager.GetFocusedElement(window), "The box has the focus of its window.");
                Assert.AreEqual("Salt Cellar", box.SelectedText, "The text is selected, so that typing replaces it.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void WithSelectAllOffTheTextIsNotSelected()
    {
        DarkUiTestHost.Run(() =>
        {
            TextBox box = NameBox(new FocusOnLoadBehavior { SelectAll = false });
            Window window = Show(box);

            try
            {
                ElementKit.Settle();

                Assert.AreSame(box, FocusManager.GetFocusedElement(window));
                Assert.AreEqual(string.Empty, box.SelectedText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ADisabledElementTakesNoFocus()
    {
        DarkUiTestHost.Run(() =>
        {
            TextBox box = NameBox(new FocusOnLoadBehavior());

            box.IsEnabled = false;

            Window window = Show(box);

            try
            {
                ElementKit.Settle();

                Assert.IsNull(FocusManager.GetFocusedElement(window));
                Assert.AreEqual(string.Empty, box.SelectedText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AnElementThatIsAnythingButATextBoxIsFocusedAndNothingIsSelected()
    {
        DarkUiTestHost.Run(() =>
        {
            var button = new Button { Content = "Name" };

            Interaction.GetBehaviors(button).Add(new FocusOnLoadBehavior());

            Window window = Show(button);

            try
            {
                ElementKit.Settle();

                Assert.AreSame(button, FocusManager.GetFocusedElement(window));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void APageThatLoadsAgainTakesTheFocusAgain()
    {
        DarkUiTestHost.Run(() =>
        {
            TextBox box = NameBox(new FocusOnLoadBehavior());
            var other = new TextBox();
            var panel = new StackPanel { Children = { other, box } };
            var host = new ContentControl { Content = panel };
            Window window = Show(host);

            try
            {
                ElementKit.Settle();

                _ = other.Focus();

                Assert.AreSame(other, FocusManager.GetFocusedElement(window));

                // The page goes away and comes back, as a tab does.
                host.Content = null;
                ElementKit.Settle();
                host.Content = panel;
                ElementKit.Settle();

                Assert.AreSame(box, FocusManager.GetFocusedElement(window));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ABehaviorThatIsAttachedAfterTheLoadActsAtOnce()
    {
        DarkUiTestHost.Run(() =>
        {
            TextBox box = NameBox(null);
            Window window = Show(box);

            try
            {
                ElementKit.Settle();

                Assert.IsNull(FocusManager.GetFocusedElement(window));

                Interaction.GetBehaviors(box).Add(new FocusOnLoadBehavior());
                ElementKit.Settle();

                Assert.AreSame(box, FocusManager.GetFocusedElement(window));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ABehaviorThatIsDetachedBeforeItsTurnDoesNothing()
    {
        DarkUiTestHost.Run(() =>
        {
            TextBox box = NameBox(null);
            var behavior = new FocusOnLoadBehavior();

            Interaction.GetBehaviors(box).Add(behavior);

            Window window = Show(box);

            try
            {
                // The load queued the focus; the detach comes before the dispatcher runs it.
                Interaction.GetBehaviors(box).Remove(behavior);
                ElementKit.Settle();

                Assert.IsNull(FocusManager.GetFocusedElement(window));
            }
            finally
            {
                window.Close();
            }
        });
    }
}
