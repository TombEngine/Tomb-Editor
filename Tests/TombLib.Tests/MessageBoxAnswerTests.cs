using System.Windows;
using System.Windows.Threading;
using CustomMessageBox.WPF;
using Nickelony.Toolkit.MessageBox;
using TombLib.Test;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombLib.Tests;

/// <summary>
/// The answer of a message box that closes without one of its buttons, as the X of its title bar and Alt+F4 do: the button that changes nothing, never "go on" and never an exception.
/// </summary>
[TestClass]
[DoNotParallelize]
public class MessageBoxAnswerTests
{
    [TestMethod]
    [DataRow(MessageBoxButtons.OK, MessageBoxOutcome.OK)]
    [DataRow(MessageBoxButtons.OKCancel, MessageBoxOutcome.Cancel)]
    [DataRow(MessageBoxButtons.YesNoCancel, MessageBoxOutcome.Cancel)]
    [DataRow(MessageBoxButtons.RetryCancel, MessageBoxOutcome.Cancel)]
    [DataRow(MessageBoxButtons.YesNo, MessageBoxOutcome.No)]
    [DataRow(MessageBoxButtons.AbortRetryIgnore, MessageBoxOutcome.Abort)]
    public void ABoxWithoutAChoiceGivesTheButtonThatChangesNothing(MessageBoxButtons buttons, MessageBoxOutcome expected)
        => Assert.AreEqual(expected, UserDialogs.GetAnswer(CMessageBoxResult.None, buttons));

    [TestMethod]
    public void AChosenButtonIsTheAnswer()
    {
        Assert.AreEqual(MessageBoxOutcome.Yes, UserDialogs.GetAnswer(CMessageBoxResult.Yes, MessageBoxButtons.YesNoCancel));
        Assert.AreEqual(MessageBoxOutcome.Ignore, UserDialogs.GetAnswer(CMessageBoxResult.Ignore, MessageBoxButtons.AbortRetryIgnore));
    }

    [TestMethod]
    public void AConfirmationWithoutAChoiceIsCanceledOrDenied()
    {
        Assert.AreEqual(-1, MessageBoxService.GetAnswer(CMessageBoxResult.None, 1, 0, -1), "A question with Cancel is canceled.");
        Assert.IsFalse(MessageBoxService.GetAnswer(CMessageBoxResult.None, true, false, null), "A question without Cancel is denied.");
        Assert.IsTrue(MessageBoxService.GetAnswer(CMessageBoxResult.Yes, true, false, null));
    }

    [TestMethod]
    [DataRow(MessageBoxButtons.YesNo, MessageBoxOutcome.No)]
    [DataRow(MessageBoxButtons.YesNoCancel, MessageBoxOutcome.Cancel)]
    public void AShownBoxThatIsClosedByItsWindowChangesNothing(MessageBoxButtons buttons, MessageBoxOutcome expected)
        => StaTest.Run(() =>
        {
            var owner = new Window { Left = -10000, Top = -10000, Width = 100, Height = 100, ShowInTaskbar = false, ShowActivated = false };

            try
            {
                owner.Show();
                owner.Dispatcher.BeginInvoke(() => owner.OwnedWindows[0].Close(), DispatcherPriority.ApplicationIdle);

                Assert.AreEqual(expected, UserDialogs.Show(owner.GetWin32Window(), "Go on?", "Question", buttons));
            }
            finally
            {
                owner.Close();
            }
        });
}
