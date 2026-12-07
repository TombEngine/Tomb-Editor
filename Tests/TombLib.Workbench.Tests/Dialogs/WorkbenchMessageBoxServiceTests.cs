using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Dialogs;

namespace TombLib.Workbench.Tests.Dialogs;

[TestClass]
public class WorkbenchMessageBoxServiceTests
{
    private enum SaveChoice
    {
        Save = 1,
        Discard = 2,
        Keep = 3
    }

    [TestMethod]
    public void ABoxWithNoWpfOwnerGetsTheNativeOwnerOfTheHostOnlyWhenThereIsOne()
    {
        WpfTestHost.Run(() =>
        {
            var none = new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { GetOwnerHandle = static () => 0 });
            var registered = new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { GetOwnerHandle = static () => 0x1234 });

            Assert.IsNull(none.GetNativeOwner(owner: null), "A zero handle names no window, so the modal looks for a window of the application.");
            Assert.IsNotNull(registered.GetNativeOwner(owner: null));
            Assert.IsNull(registered.GetNativeOwner(new Window()), "A WPF owner is used as it is.");
        });
    }

    [TestMethod]
    public void ShowAsync_ReturnsTheButtonTheUserClicked()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService();

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, "No"));

            MessageBoxOutcome outcome = WpfTestHost.Await(service.ShowAsync("Save the changes?", "Unsaved changes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1));

            Assert.AreEqual(MessageBoxOutcome.No, outcome);
        });
    }

    [TestMethod]
    public void ConfirmAsync_IsTrueOnlyForYesAndARiskyQuestionDefaultsToNo()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService();
            string? defaultButton = null;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                defaultButton = MessageBoxTestKit.ButtonsOf(box).Single(static button => button.IsDefault).Content?.ToString();
                MessageBoxTestKit.Click(box, "Yes");
            });

            Assert.IsTrue(WpfTestHost.Await(service.ConfirmAsync("Replace the file?", "Replace")));
            Assert.IsTrue(defaultButton is "Yes" or "_Yes", "A plain question defaults to Yes, was " + defaultButton);

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                defaultButton = MessageBoxTestKit.ButtonsOf(box).Single(static button => button.IsDefault).Content?.ToString();
                MessageBoxTestKit.Click(box, "No");
            });

            Assert.IsFalse(WpfTestHost.Await(service.ConfirmAsync("Delete the folder?", "Delete", isRisky: true)));
            Assert.IsTrue(defaultButton is "No" or "_No", "A risky question defaults to No, was " + defaultButton);

            MessageBoxTestKit.WhenBoxOpens(static box => box.Close());

            Assert.IsFalse(WpfTestHost.Await(service.ConfirmAsync("Replace the file?")), "Closing the box answers No.");
        });
    }

    [TestMethod]
    public void ShowAsync_TakesTheHostsOwnButtonsAndTheCancelRoleAnswersAClose()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService();
            MessageBoxButton<SaveChoice>[] buttons =
            [
                new("Save", SaveChoice.Save, ModalButtonRoles.Default),
                new("Discard", SaveChoice.Discard),
                new("Keep", SaveChoice.Keep, ModalButtonRoles.Cancel)
            ];

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, "Discard"));
            Assert.AreEqual(SaveChoice.Discard, WpfTestHost.Await(service.ShowAsync("Close the tab?", "Unsaved", MessageBoxIcon.Warning, buttons)));

            MessageBoxTestKit.WhenBoxOpens(static box => box.Close());
            Assert.AreEqual(SaveChoice.Keep, WpfTestHost.Await(service.ShowAsync("Close the tab?", "Unsaved", MessageBoxIcon.Warning, buttons)), "Escape and the close button answer the cancel role.");
        });
    }

    [TestMethod]
    public void PromptAsync_ReturnsTheTextOrACancellation()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService();
            var prompt = new MessageBoxPromptOptions { InitialValue = "Notes.txt", Validate = static text => text.Contains('*') ? "No stars." : null };

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                MessageBoxTestKit.FindDescendants<TextBox>(box).First().Text = "Plan.txt";
                MessageBoxTestKit.Click(box, "OK");
            });

            MessageBoxPromptResult accepted = WpfTestHost.Await(service.PromptAsync("Name of the new file:", "New file", prompt));

            Assert.AreEqual(MessageBoxOutcome.OK, accepted.Outcome);
            Assert.AreEqual("Plan.txt", accepted.Text);

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, "Cancel"));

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
            var service = new WorkbenchMessageBoxService();
            using var source = new CancellationTokenSource();

            MessageBoxTestKit.WhenBoxOpens(_ => source.Cancel());

            Task<MessageBoxOutcome> task = service.ShowAsync("Allow the agent to run a command?", "Agent", MessageBoxButtons.YesNo, MessageBoxIcon.Question, cancellationToken: source.Token);

            Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(task));
            Assert.AreEqual(0, MessageBoxTestKit.OpenBoxes().Count, "The box closed itself.");
        });
    }

    [TestMethod]
    public void ATokenThatIsCanceledBeforeTheCallOpensNothing()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService();
            using var source = new CancellationTokenSource();

            source.Cancel();

            Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(service.ShowAsync("Never shown", cancellationToken: source.Token)));
            Assert.AreEqual(0, MessageBoxTestKit.OpenBoxes().Count);
        });
    }

    [TestMethod]
    public void ACallFromAnotherThreadIsMarshalledToTheUiThread()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService();
            int boxThread = -1;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                boxThread = Environment.CurrentManagedThreadId;
                MessageBoxTestKit.Click(box, "OK");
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
                var service = new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { GetOwner = () => host });
                Window? owner = null;
                object? style = null;
                Brush? background = null;
                Brush? expected = null;
                Style? buttonStyle = null;

                MessageBoxTestKit.WhenBoxOpens(box =>
                {
                    owner = box.Owner;
                    style = box.Style;
                    background = box.Background;
                    expected = (Brush)Application.Current.FindResource("Brush_Background");
                    buttonStyle = MessageBoxTestKit.ButtonsOf(box).First(static button => button.Content is string).Style;
                    MessageBoxTestKit.Click(box, "OK");
                });

                WpfTestHost.Await(service.ShowAsync("Hello"));

                Assert.AreSame(host, owner);
                Assert.AreSame(Application.Current.FindResource(WorkbenchMessageBoxService.WindowStyleResourceKey), style, "The box takes the DarkUI window style, not the system frame.");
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
    public void ShowAsync_FromAPoolThread_ShowsTheBoxOnTheUiThread()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { Dispatcher = WpfTestHost.Dispatcher });
            int? boxThread = null;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                boxThread = box.Dispatcher.Thread.ManagedThreadId;
                MessageBoxTestKit.Click(box, "OK");
            });

            Task<MessageBoxOutcome> call = Task.Run(() => service.ShowAsync("From the pool"));

            Assert.AreEqual(MessageBoxOutcome.OK, WpfTestHost.Await(call));
            Assert.AreEqual(WpfTestHost.Dispatcher.Thread.ManagedThreadId, boxThread, "The window belongs to the UI thread, whichever thread asked.");
        });
    }

    [TestMethod]
    public void TheButtonLabelsAreTheOnesTheStudioAssigns()
    {
        WpfTestHost.Run(() =>
        {
            var service = new WorkbenchMessageBoxService { Labels = MessageBoxLabels.Default with { Yes = "_Ja", No = "_Nein" } };
            string[] labels = [];

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                labels = [.. MessageBoxTestKit.ButtonsOf(box).Where(static button => button.Content is string).Select(static button => (string)button.Content)];
                MessageBoxTestKit.Click(box, "Nein");
            });

            Assert.AreEqual(MessageBoxOutcome.No, WpfTestHost.Await(service.ShowAsync("Speichern?", buttons: MessageBoxButtons.YesNo)));
            CollectionAssert.AreEqual(new[] { "_Ja", "_Nein" }, labels);
        });
    }
}
