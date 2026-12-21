using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class PortalPropertyUndoTests
{
    [TestMethod]
    public void OpacityUndoesAndRedoes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var portal = UndoTestSupport.CreateSelectedPortal(editor);

        EditorActions.SetPortalOpacity(PortalOpacity.TraversableFaces, UndoTestSupport.Owner);

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalOpacity.None, portal.Opacity);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void SettingTheSameOpacityPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();
        UndoTestSupport.CreateSelectedPortal(editor);

        EditorActions.SetPortalOpacity(PortalOpacity.None, UndoTestSupport.Owner);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void ClassicMirrorToggleUndoesAndRedoes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var portal = UndoTestSupport.CreateSelectedPortal(editor);

        EditorActions.ToggleClassicPortalMirror(UndoTestSupport.Owner);

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalEffectType.None, portal.Effect);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void UndoIsIgnoredWhenThePortalLeftItsRoom()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var portal = UndoTestSupport.CreateSelectedPortal(editor);

        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        EditorActions.ToggleClassicPortalMirror(UndoTestSupport.Owner);

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        portal.Room.RemoveObject(editor.Level, portal);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }
}
