using System.Runtime.InteropServices;
using TombLib.WPF;

namespace TombLib.Test;

[TestClass]
public class ClipboardTextTests
{
    [TestMethod]
    public void AClipboardThatIsHeldForAMoment_IsAskedAgainUntilTheCopyWorks()
    {
        int calls = 0;

        ClipboardText.Retry(() =>
        {
            if (++calls < 3)
                throw new COMException("The clipboard is held by another program.");
        }, waitMilliseconds: 0);

        Assert.AreEqual(3, calls);
    }

    [TestMethod]
    public void AClipboardThatStaysHeld_ReportsTheFailureAfterSeveralTries()
    {
        int calls = 0;

        _ = Assert.ThrowsException<COMException>(() => ClipboardText.Retry(() =>
        {
            calls++;

            throw new COMException("The clipboard is held by another program.");
        }, waitMilliseconds: 0));

        Assert.IsTrue(calls > 1, "A held clipboard is asked again before the failure is reported.");
    }

    [TestMethod]
    public void AFailureThatIsNotAHeldClipboard_IsNotRepeated()
    {
        int calls = 0;

        _ = Assert.ThrowsException<InvalidOperationException>(() => ClipboardText.Retry(() =>
        {
            calls++;

            throw new InvalidOperationException();
        }, waitMilliseconds: 0));

        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void ACopyThatTheUserCanAskForAgain_AnswersWhetherItWorked()
    {
        Assert.IsTrue(ClipboardText.TryCopy(static () => { }, waitMilliseconds: 0));
        Assert.IsFalse(ClipboardText.TryCopy(static () => throw new COMException("The clipboard is held by another program."), waitMilliseconds: 0));
    }
}
