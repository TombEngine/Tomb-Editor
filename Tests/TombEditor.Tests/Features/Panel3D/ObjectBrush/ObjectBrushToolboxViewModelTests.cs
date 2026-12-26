using TestSupport;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Features.Panel3D.ObjectBrush;

/// <summary>The settings of the object brush in its toolbox: the toolbox writes what the user sets, and follows what the 3D view changes.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectBrushToolboxViewModelTests
{
    [TestMethod]
    public void AValueOfTheUserIsKeptAsItWasEntered_WhileTheOthersHearOfIt()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        var toolbox = editor.MakePanel<ObjectBrushToolboxViewModel>();
        var other = editor.MakePanel<ObjectBrushToolboxViewModel>();
        int raised = 0;

        editor.EditorEventRaised += change => raised += change is Editor.ObjectBrushSettingsChangedEvent ? 1 : 0;

        // The settings hold a smaller number type, so a toolbox that read its own value back would show another one.
        const double density = 1.23456789012;
        toolbox.Density = density;

        Assert.AreEqual(density, toolbox.Density);
        Assert.AreEqual((float)density, editor.Settings.Get(UiStateSettings.ObjectBrushDensity));
        Assert.AreEqual((double)(float)density, other.Density);
        Assert.AreEqual(1, raised, "A toolbox that follows a value does not write it again.");

        toolbox.Cleanup();
        other.Cleanup();
    }

    [TestMethod]
    public void TheToolboxFollowsASettingThatTheViewChanged()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        var toolbox = editor.MakePanel<ObjectBrushToolboxViewModel>();

        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 3.0f * Level.SectorSizeUnit).Result;
        editor.ObjectBrushSettingsChange();

        Assert.AreEqual(3.0, toolbox.Radius);

        toolbox.Cleanup();
    }
}
