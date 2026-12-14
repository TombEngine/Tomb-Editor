using System.Windows;
using DarkUI.WPF.Behaviors;
using DarkUI.WPF.Tests.Infrastructure;
using Microsoft.Xaml.Behaviors;

namespace DarkUI.WPF.Tests.Behaviors;

/// <summary>
/// <see cref="CloseOnRequestBehavior"/>: the window closes when its view model asks, follows a view model that is replaced, and lets go of the view model when it is closed.
/// </summary>
[TestClass]
public class CloseOnRequestBehaviorTests
{
    private sealed class Dialog : ICloseRequestSource
    {
        public event EventHandler? CloseRequested;

        public int Listeners => CloseRequested?.GetInvocationList().Length ?? 0;

        public void Ask()
            => CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private static Window Open(object? dataContext, out Func<int> closed)
    {
        var window = new Window
        {
            Width = 200,
            Height = 100,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };
        int count = 0;

        window.Closed += (_, _) => count++;

        Interaction.GetBehaviors(window).Add(new CloseOnRequestBehavior());

        window.DataContext = dataContext;
        window.Show();

        closed = () => count;

        return window;
    }

    [TestMethod]
    public void TheWindowClosesWhenItsViewModelAsks()
    {
        DarkUiTestHost.Run(() =>
        {
            var dialog = new Dialog();
            Window window = Open(dialog, out Func<int> closed);

            Assert.IsTrue(window.IsVisible);

            dialog.Ask();

            Assert.IsFalse(window.IsVisible);
            Assert.AreEqual(1, closed());
            Assert.AreEqual(0, dialog.Listeners, "The view model does not hold on to a window that is closed.");
        });
    }

    [TestMethod]
    public void AViewModelThatComesAfterTheWindowIsFollowedAndTheOldOneIsLetGo()
    {
        DarkUiTestHost.Run(() =>
        {
            var first = new Dialog();
            var second = new Dialog();
            Window window = Open(null, out Func<int> closed);

            try
            {
                window.DataContext = first;

                Assert.AreEqual(1, first.Listeners);

                window.DataContext = second;

                Assert.AreEqual(0, first.Listeners);
                Assert.AreEqual(1, second.Listeners);

                first.Ask();

                Assert.IsTrue(window.IsVisible, "The old view model has no say any more.");

                second.Ask();

                Assert.IsFalse(window.IsVisible);
                Assert.AreEqual(1, closed());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AViewModelThatAsksForNothingLeavesTheWindowOpen()
    {
        DarkUiTestHost.Run(() =>
        {
            Window window = Open("not a dialog", out Func<int> closed);

            try
            {
                Assert.IsTrue(window.IsVisible);
                Assert.AreEqual(0, closed());
            }
            finally
            {
                window.Close();
            }
        });
    }
}
