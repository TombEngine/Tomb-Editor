using TombEditor.Commands;
using TombEditor.Features.Dialogs.Portal;
using TombEditor.Tests.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.Portal;

/// <summary>
/// The portal window makes one undo step on OK when it changed the effect or the reflections of the portal, the step of the Toggle opacity commands, and none
/// otherwise.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PortalWindowViewModelTests
{
    [TestMethod]
    public void OkIsOneStepNamedAfterTheWindow_ThatRestoresTheEffectAndTheReflections_AndRedoesThem()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var portal = UndoTestSupport.CreateSelectedPortal(editor);
        var viewModel = new PortalWindowViewModel(portal, editor.UndoManager);

        viewModel.SelectedEffect = viewModel.Effects.Single(item => item.Effect == PortalEffectType.ClassicMirror);
        // A new portal reflects everything.
        viewModel.ReflectMoveables = false;
        viewModel.ReflectLights = false;
        viewModel.ConfirmCommand.Execute(null);

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(portal.Properties.ReflectMoveables);
        Assert.IsFalse(string.IsNullOrEmpty(viewModel.Title));
        Assert.AreEqual(viewModel.Title, editor.UndoManager.Bridge.NextUndoDescription);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalEffectType.None, portal.Effect);
        Assert.IsTrue(portal.Properties.ReflectMoveables);
        Assert.IsTrue(portal.Properties.ReflectLights);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The window made one step.");

        editor.UndoManager.Redo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(portal.Properties.ReflectMoveables);
        Assert.IsFalse(portal.Properties.ReflectLights);
    }

    [TestMethod]
    public void TheStepOfTheWindowIsUndoneBeforeAnOlderToggleOfTheOpacity_SoEachUndoTakesBackOnlyItsOwnChange()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var portal = UndoTestSupport.CreateSelectedPortal(editor);

        PortalInteractiveCommands.SetOpacity(editor, PortalOpacity.TraversableFaces);

        var viewModel = new PortalWindowViewModel(portal, editor.UndoManager);

        viewModel.ReflectStatics = false;
        viewModel.ConfirmCommand.Execute(null);

        editor.UndoManager.Undo();

        Assert.IsTrue(portal.Properties.ReflectStatics, "The newest step is the one of the window.");
        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalOpacity.None, portal.Opacity);
        Assert.IsTrue(portal.Properties.ReflectStatics);

        editor.UndoManager.Redo();
        editor.UndoManager.Redo();

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsFalse(portal.Properties.ReflectStatics);
    }

    [TestMethod]
    public void OkWithoutAChangeAndCancelMakeNoStep()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var portal = UndoTestSupport.CreateSelectedPortal(editor);

        new PortalWindowViewModel(portal, editor.UndoManager).ConfirmCommand.Execute(null);

        var canceled = new PortalWindowViewModel(portal, editor.UndoManager) { ReflectSprites = false };

        canceled.CancelCommand.Execute(null);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(portal.Properties.ReflectSprites);
    }
}
