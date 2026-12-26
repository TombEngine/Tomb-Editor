using System.Numerics;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

[TestClass]
[DoNotParallelize]
public class NodeViewModelPlacementTests
{
    private static readonly NodeEditorOptions Options = new(256, 8.0, 400, false, false);

    [TestMethod]
    public void ANodeStoredOffTheCanvasIsShownOnIt_WithoutChangingTheLevel()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var node = new TriggerNodeAction { Size = 400, ScreenPosition = new Vector2(256.0f, 0.0f) };
        var viewModel = new NodeViewModel(node, Options, null, new ArgumentDataProvider(editor.Service<EventSetEditorLevel>(), []), EventType.OnVolumeEnter) { Height = 64.0 };

        Assert.AreEqual(Options.CanvasExtent - 400.0, viewModel.CanvasLeft);
        Assert.AreEqual(Options.CanvasExtent - 64.0, viewModel.CanvasTop);
        Assert.AreEqual(new Vector2(256.0f, 0.0f), node.ScreenPosition);
    }

    [TestMethod]
    public void ADraggedNodeStopsWithItsWholeBodyOnTheCanvas()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var node = new TriggerNodeAction { Size = 400, ScreenPosition = new Vector2(100.0f, 100.0f) };
        var viewModel = new NodeViewModel(node, Options, null, new ArgumentDataProvider(editor.Service<EventSetEditorLevel>(), []), EventType.OnVolumeEnter) { Height = 64.0 };

        viewModel.CanvasLeft = Options.CanvasExtent + 500.0;
        viewModel.CanvasTop = Options.CanvasExtent + 500.0;

        Assert.AreEqual(Options.CanvasExtent - 400.0, viewModel.CanvasLeft);
        Assert.AreEqual(Options.CanvasExtent - 64.0, viewModel.CanvasTop);
        Assert.AreEqual(new Vector2(206.0f, 8.0f), node.ScreenPosition);
    }
}
