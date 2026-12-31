using TombEditor.Commands;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class PortalPropertyUndoTests
{
    [TestMethod]
    public void OpacityUndoesAndRedoes()
    {
        using var workspace = Workspace.Create();
        var portal = UndoTestSupport.CreateSelectedPortal(workspace);

        workspace.Get<PortalInteractiveCommands>().SetOpacity(PortalOpacity.TraversableFaces);

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(PortalOpacity.None, portal.Opacity);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void SettingTheSameOpacityPushesNothing()
    {
        using var workspace = Workspace.Create();
        UndoTestSupport.CreateSelectedPortal(workspace);

        workspace.Get<PortalInteractiveCommands>().SetOpacity(PortalOpacity.None);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ClassicMirrorToggleUndoesAndRedoes()
    {
        using var workspace = Workspace.Create();
        var portal = UndoTestSupport.CreateSelectedPortal(workspace);

        workspace.Get<PortalInteractiveCommands>().ToggleClassicMirror();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(PortalEffectType.None, portal.Effect);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void UndoIsIgnoredWhenThePortalLeftItsRoom()
    {
        using var workspace = Workspace.Create();
        var portal = UndoTestSupport.CreateSelectedPortal(workspace);

        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        workspace.Get<PortalInteractiveCommands>().ToggleClassicMirror();

        Assert.IsTrue(workspace.Undo.UndoPossible);

        portal.Room.RemoveObject(workspace.Level, portal);

        workspace.Undo.Undo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }
}
