using TombEditor.Commands;
using TombEditor.Features.Dialogs.Portal;
using TombEditor.Tests.Infrastructure;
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
        using var workspace = Workspace.Create();
        var portal = UndoTestSupport.CreateSelectedPortal(workspace);
        var viewModel = workspace.MakeWindow<PortalWindowViewModel>(portal);

        viewModel.SelectedEffect = viewModel.Effects.Single(item => item.Effect == PortalEffectType.ClassicMirror);
        // A new portal reflects everything.
        viewModel.ReflectMoveables = false;
        viewModel.ReflectLights = false;
        viewModel.ConfirmCommand.Execute(null);

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(portal.Properties.ReflectMoveables);
        Assert.IsFalse(string.IsNullOrEmpty(viewModel.Title));
        Assert.AreEqual(viewModel.Title, workspace.Undo.Bridge.NextUndoDescription);

        workspace.Undo.Undo();

        Assert.AreEqual(PortalEffectType.None, portal.Effect);
        Assert.IsTrue(portal.Properties.ReflectMoveables);
        Assert.IsTrue(portal.Properties.ReflectLights);
        Assert.IsFalse(workspace.Undo.UndoPossible, "The window made one step.");

        workspace.Undo.Redo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(portal.Properties.ReflectMoveables);
        Assert.IsFalse(portal.Properties.ReflectLights);
    }

    [TestMethod]
    public void TheStepOfTheWindowIsUndoneBeforeAnOlderToggleOfTheOpacity_SoEachUndoTakesBackOnlyItsOwnChange()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var portal = UndoTestSupport.CreateSelectedPortal(workspace);

        workspace.Get<PortalInteractiveCommands>().SetOpacity(PortalOpacity.TraversableFaces);

        var viewModel = workspace.MakeWindow<PortalWindowViewModel>(portal);

        viewModel.ReflectStatics = false;
        viewModel.ConfirmCommand.Execute(null);

        workspace.Undo.Undo();

        Assert.IsTrue(portal.Properties.ReflectStatics, "The newest step is the one of the window.");
        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);

        workspace.Undo.Undo();

        Assert.AreEqual(PortalOpacity.None, portal.Opacity);
        Assert.IsTrue(portal.Properties.ReflectStatics);

        workspace.Undo.Redo();
        workspace.Undo.Redo();

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsFalse(portal.Properties.ReflectStatics);
    }

    [TestMethod]
    public void OkWithoutAChangeAndCancelMakeNoStep()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var portal = UndoTestSupport.CreateSelectedPortal(workspace);

        workspace.MakeWindow<PortalWindowViewModel>(portal).ConfirmCommand.Execute(null);

        var canceled = workspace.MakeWindow<PortalWindowViewModel>(portal);

        canceled.ReflectSprites = false;
        canceled.CancelCommand.Execute(null);

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(portal.Properties.ReflectSprites);
    }
}
