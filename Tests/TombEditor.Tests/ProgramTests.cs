using Moq;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests;

/// <summary>The parts of the start of the editor that must not cost the user a level or the start itself.</summary>
[TestClass]
public class ProgramTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AfterAnUnhandledException_OnlyAYesClosesTheEditor(bool answer)
    {
        var messages = new Mock<IMessageService>();
        messages.Setup(static service => service.ShowConfirmation(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool?>(), It.IsAny<bool>())).Returns(answer);

        // A box that is closed without a choice answers No, so No has to be the answer that keeps the editor and its level.
        Assert.AreEqual(answer, Program.AskToClose(messages.Object, new InvalidOperationException("Test")));
        messages.Verify(static service => service.ShowConfirmation(It.Is<string>(static text => text.Contains("close Tomb Editor?", StringComparison.Ordinal)), It.IsAny<string>(), (bool?)false, It.IsAny<bool>()));
    }
}
