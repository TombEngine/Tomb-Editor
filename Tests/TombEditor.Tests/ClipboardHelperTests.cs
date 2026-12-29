using System.IO;
using System.Windows;
using Moq;
using TestSupport;
using TombEditor.Notifications;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests;

/// <summary>Another program can hold the clipboard for a moment. A copy of text then says so and is no error of the editor.</summary>
[TestClass]
[DoNotParallelize]
public class ClipboardHelperTests
{
    [TestMethod]
    [DataRow(true, 0)]
    [DataRow(false, 1)]
    public void ACopyThatAnotherProgramPrevents_IsAnsweredAndSaid(bool copied, int warnings)
    {
        var notifications = new Mock<INotificationService>();

        Assert.AreEqual(copied, ClipboardHelper.TryCopyText(notifications.Object, "text", _ => copied));
        notifications.Verify(static service => service.Notify(It.IsAny<string>(), PopupType.Warning, false), Times.Exactly(warnings));
        notifications.VerifyNoOtherCalls();
    }

    // Another program has the clipboard open: the data is there, but the system does not give it. After a moment it does, or the program never lets go.
    [TestMethod]
    [DataRow(0, true, true)]
    [DataRow(2, true, true)]
    [DataRow(1000, true, false)]
    [DataRow(1000, false, false)]
    public void DataThatTheClipboardHolds_IsReadAgainForAMoment(int busyReads, bool isPresent, bool isRead)
    {
        Room room = Level.CreateSimpleLevel().Rooms[0];
        byte[] bytes = ClipboardHelper.ToBytes(new SectorsClipboardData(room, new RectangleInt2(1, 1, 3, 2)));
        string format = typeof(SectorsClipboardData).FullName!;
        int reads = 0;
        var clipboard = new Mock<IDataObject>();

        clipboard.Setup(data => data.GetData(format)).Returns(() => ++reads > busyReads ? bytes : null!);
        clipboard.Setup(data => data.GetDataPresent(format)).Returns(isPresent);

        SectorsClipboardData? data = ClipboardHelper.Get<SectorsClipboardData>(() => clipboard.Object);

        Assert.AreEqual(isRead, data is not null);

        if (isRead)
            Assert.AreEqual((3, 2), (data!.Width, data.Height));

        // Nothing to paste is told at once.
        if (!isPresent)
            Assert.AreEqual(1, reads);
    }

    [TestMethod]
    public void NoTextOfTheEditorGoesToTheClipboardWithoutTheHelper()
    {
        string folder = Path.Combine(RepositoryLocator.FindRoot(), "TombEditor");
        string[] files = [.. Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(static file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))];

        Assert.AreNotEqual(0, files.Length);
        CollectionAssert.AreEqual(Array.Empty<string>(), files.Where(static file => File.ReadAllText(file).Contains("Clipboard.SetText(")).ToArray());
    }
}
