using System.IO;
using TestSupport;
using TombEditor.Tests.Undo;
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
        using Editor editor = UndoTestSupport.CreateEditor();
        var messages = new List<Editor.MessageEvent>();

        editor.EditorEventRaised += raised =>
        {
            if (raised is Editor.MessageEvent message)
                messages.Add(message);
        };

        Assert.AreEqual(copied, ClipboardHelper.TryCopyText(editor, "text", _ => copied));
        Assert.AreEqual(warnings, messages.Count);
        Assert.IsTrue(messages.TrueForAll(static message => message.Type is PopupType.Warning));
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
