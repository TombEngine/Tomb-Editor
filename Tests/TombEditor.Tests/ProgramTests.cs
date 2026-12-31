using System.Configuration;
using Moq;
using NLog;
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

    [TestMethod]
    public void ADamagedUserConfig_GivesNoRecentFiles_AndALineInTheLog()
    {
        var events = new List<LogEventInfo>();
        IReadOnlyList<string> files = Program.ReadLegacyRecentFiles(static () => throw new ConfigurationErrorsException("Root element is missing."), events);

        Assert.AreEqual(0, files.Count);
        Assert.AreEqual(1, events.Count);
        Assert.AreEqual(LogLevel.Warn, events[0].Level);
    }

    [TestMethod]
    public void TheRecentFilesOfAnEarlierVersion_AreRead()
    {
        var events = new List<LogEventInfo>();

        CollectionAssert.AreEqual(new[] { @"C:\Levels\one.prj2" }, Program.ReadLegacyRecentFiles(static () => [@"C:\Levels\one.prj2", ""], events).ToArray());
        Assert.AreEqual(0, Program.ReadLegacyRecentFiles(static () => null, events).Count);
        Assert.AreEqual(0, events.Count);
    }
}
