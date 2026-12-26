using System.IO;
using Moq;
using TestSupport;
using TombEditor.Notifications;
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
