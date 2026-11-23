using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.MessageBox.Wpf;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Dialogs;

namespace TombLib.Workbench.Tests.Dialogs;

[TestClass]
public class MessageBoxServiceTests
{
    private enum SaveChoice
    {
        Save = 1,
        Discard = 2,
        Keep = 3
    }

    [TestMethod]
    public void ShowAsync_ReturnsTheButtonTheUserClicked()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();

            WhenBoxOpens(box => Click(box, "No"));

            MessageBoxOutcome outcome = WpfTestHost.Await(service.ShowAsync("Save the changes?", "Unsaved changes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1));

            Assert.AreEqual(MessageBoxOutcome.No, outcome);
        });
    }

    [TestMethod]
    public void ConfirmAsync_IsTrueOnlyForYesAndARiskyQuestionDefaultsToNo()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();
            string? defaultButton = null;

            WhenBoxOpens(box =>
            {
                defaultButton = ButtonsOf(box).Single(static button => button.IsDefault).Content?.ToString();
                Click(box, "Yes");
            });

            Assert.IsTrue(WpfTestHost.Await(service.ConfirmAsync("Replace the file?", "Replace")));
            Assert.IsTrue(defaultButton is "Yes" or "_Yes", "A plain question defaults to Yes, was " + defaultButton);

            WhenBoxOpens(box =>
            {
                defaultButton = ButtonsOf(box).Single(static button => button.IsDefault).Content?.ToString();
                Click(box, "No");
            });

            Assert.IsFalse(WpfTestHost.Await(service.ConfirmAsync("Delete the folder?", "Delete", isRisky: true)));
            Assert.IsTrue(defaultButton is "No" or "_No", "A risky question defaults to No, was " + defaultButton);

            WhenBoxOpens(static box => box.Close());

            Assert.IsFalse(WpfTestHost.Await(service.ConfirmAsync("Replace the file?")), "Closing the box answers No.");
        });
    }

    [TestMethod]
    public void ShowAsync_TakesTheHostsOwnButtonsAndTheCancelRoleAnswersAClose()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();
            MessageBoxButton<SaveChoice>[] buttons =
            [
                new("Save", SaveChoice.Save, MessageBoxButtonRoles.Default),
                new("Discard", SaveChoice.Discard),
                new("Keep", SaveChoice.Keep, MessageBoxButtonRoles.Cancel)
            ];

            WhenBoxOpens(box => Click(box, "Discard"));
            Assert.AreEqual(SaveChoice.Discard, WpfTestHost.Await(service.ShowAsync("Close the tab?", "Unsaved", MessageBoxIcon.Warning, buttons)));

            WhenBoxOpens(static box => box.Close());
            Assert.AreEqual(SaveChoice.Keep, WpfTestHost.Await(service.ShowAsync("Close the tab?", "Unsaved", MessageBoxIcon.Warning, buttons)), "Escape and the close button answer the cancel role.");
        });
    }

    [TestMethod]
    public void PromptAsync_ReturnsTheTextOrACancellation()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();
            var prompt = new MessageBoxPromptOptions { InitialValue = "Notes.txt", Validate = static text => text.Contains('*') ? "No stars." : null };

            WhenBoxOpens(box =>
            {
                FindDescendants<TextBox>(box).First().Text = "Plan.txt";
                Click(box, "OK");
            });

            MessageBoxPromptResult accepted = WpfTestHost.Await(service.PromptAsync("Name of the new file:", "New file", prompt));

            Assert.AreEqual(MessageBoxOutcome.OK, accepted.Outcome);
            Assert.AreEqual("Plan.txt", accepted.Text);

            WhenBoxOpens(box => Click(box, "Cancel"));

            MessageBoxPromptResult canceled = WpfTestHost.Await(service.PromptAsync("Name of the new file:", "New file", prompt));

            Assert.AreEqual(MessageBoxOutcome.Cancel, canceled.Outcome);
            Assert.IsNull(canceled.Text);
        });
    }

    [TestMethod]
    public void ACanceledTokenClosesTheBoxAndEndsTheCallAsCanceled()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();
            using var source = new CancellationTokenSource();

            WhenBoxOpens(_ => source.Cancel());

            Task<MessageBoxOutcome> task = service.ShowAsync("Allow the agent to run a command?", "Agent", MessageBoxButtons.YesNo, MessageBoxIcon.Question, cancellationToken: source.Token);

            Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(task));
            Assert.AreEqual(0, OpenBoxes().Count, "The box closed itself.");
        });
    }

    [TestMethod]
    public void ATokenThatIsCanceledBeforeTheCallOpensNothing()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();
            using var source = new CancellationTokenSource();

            source.Cancel();

            Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(service.ShowAsync("Never shown", cancellationToken: source.Token)));
            Assert.AreEqual(0, OpenBoxes().Count);
        });
    }

    [TestMethod]
    public void ACallFromAnotherThreadIsMarshalledToTheUiThread()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService();
            int boxThread = -1;

            WhenBoxOpens(box =>
            {
                boxThread = Environment.CurrentManagedThreadId;
                Click(box, "OK");
            });

            Task<MessageBoxOutcome> task = Task.Run(() => service.ShowAsync("Done."));

            Assert.AreEqual(MessageBoxOutcome.OK, WpfTestHost.Await(task));
            Assert.AreEqual(Environment.CurrentManagedThreadId, boxThread, "The box lives on the UI thread.");
        });
    }

    [TestMethod]
    public void TheBoxIsOwnedByTheWindowTheHostNamesAndTakesTheDarkUiLook()
    {
        WpfTestHost.Run(() =>
        {
            var host = new Window { Width = 400, Height = 300, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

            host.Show();

            try
            {
                var service = new MessageBoxService(new MessageBoxServiceOptions { GetOwner = () => host });
                Window? owner = null;
                object? style = null;
                Brush? background = null;
                Brush? expected = null;
                Style? buttonStyle = null;

                WhenBoxOpens(box =>
                {
                    owner = box.Owner;
                    style = box.Style;
                    background = box.Background;
                    expected = (Brush)Application.Current.FindResource("Brush_Background");
                    buttonStyle = ButtonsOf(box).First(static button => button.Content is string).Style;
                    Click(box, "OK");
                });

                WpfTestHost.Await(service.ShowAsync("Hello"));

                Assert.AreSame(host, owner);
                Assert.AreSame(Application.Current.FindResource(MessageBoxService.WindowStyleKey), style, "The box takes the DarkUI window style, not the system frame.");
                Assert.AreEqual(((SolidColorBrush)expected!).Color, ((SolidColorBrush)background!).Color);
                Assert.AreSame(Application.Current.FindResource(typeof(Button)), buttonStyle, "The buttons of the box take the implicit DarkUI button style.");
            }
            finally
            {
                host.Close();
            }
        });
    }

    [TestMethod]
    public void TheButtonLabelsAreTheOnesTheStudioAssigns()
    {
        WpfTestHost.Run(() =>
        {
            var service = new MessageBoxService { Labels = MessageBoxLabels.Default with { Yes = "_Ja", No = "_Nein" } };
            string[] labels = [];

            WhenBoxOpens(box =>
            {
                labels = [.. ButtonsOf(box).Where(static button => button.Content is string).Select(static button => (string)button.Content)];
                Click(box, "Nein");
            });

            Assert.AreEqual(MessageBoxOutcome.No, WpfTestHost.Await(service.ShowAsync("Speichern?", buttons: MessageBoxButtons.YesNo)));
            CollectionAssert.AreEqual(new[] { "_Ja", "_Nein" }, labels);
        });
    }

    // The box is modal, so the test cannot act after the call: it schedules the action for when the box is on screen.
    private static void WhenBoxOpens(Action<MessageBoxWindow> act)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, WpfTestHost.Dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };

        timer.Tick += (_, _) =>
        {
            if (OpenBoxes().FirstOrDefault(static box => box.IsLoaded && box.IsVisible) is not { } box)
                return;

            timer.Stop();
            act(box);
        };

        timer.Start();
    }

    private static List<MessageBoxWindow> OpenBoxes()
        => [.. Application.Current.Windows.OfType<MessageBoxWindow>()];

    private static IEnumerable<Button> ButtonsOf(DependencyObject root)
        => FindDescendants<Button>(root);

    private static void Click(DependencyObject root, string label)
    {
        Button button = ButtonsOf(root).First(candidate => string.Equals(candidate.Content?.ToString()?.Replace("_", string.Empty), label, StringComparison.Ordinal));

        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                yield return match;

            foreach (T inner in FindDescendants<T>(child))
                yield return inner;
        }
    }
}
