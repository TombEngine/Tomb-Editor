using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The mode and the tool that extensions read and hear of.
/// </summary>
[TestClass]
public sealed class LevelModesTests
{
    [TestMethod]
    public void AnExtensionHearsOfTheMode_TheToolAndItsBrush()
    {
        using TombEditorSettingsHost settings = TombEditorSettingsHost.CreateInMemory();
        using ServiceProvider services = new ServiceCollection().AddSingleton(settings.Settings).AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().BuildServiceProvider();
        var modes = services.GetRequiredService<IModeService>();
        var heard = new List<LevelMode>();
        using var extension = new LevelModes(modes, settings.Settings, services.GetRequiredService<IMessenger>(), new ExtensionNotices(new SilentMessages()));

        extension.Changed += mode =>
        {
            heard.Add(mode);

            return Task.CompletedTask;
        };

        Assert.AreEqual(new LevelMode(LevelModeKind.Geometry, "Selection"), extension.Current);

        modes.SwitchMode(EditorMode.FaceEdit);
        modes.SelectTool(new EditorTool { Tool = EditorToolType.GridPaint, GridSize = PaintGridSize.Grid3x3 });
        Assert.AreEqual(new LevelMode(LevelModeKind.FaceTexturing, "GridPaint") { Shape = new SectorPatch(3, 3) }, extension.Current);
        Assert.AreEqual(extension.Current, heard[^1]);

        settings.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 700.0f).GetAwaiter().GetResult();
        settings.Settings.SetAsync(UiStateSettings.ObjectBrushShape, ObjectBrushShape.Square).GetAwaiter().GetResult();
        modes.SwitchMode(EditorMode.ObjectPlacement);
        modes.SelectTool(new EditorTool { Tool = EditorToolType.Eraser });
        Assert.AreEqual(new LevelMode(LevelModeKind.ObjectPlacement, "Eraser") { Shape = new FloorBrush(700.0f) { IsSquare = true } }, heard[^1]);

        int before = heard.Count;

        settings.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 800.0f).GetAwaiter().GetResult();
        services.GetRequiredService<IMessenger>().Send<ObjectBrushSettingsChangedMessage>();
        Assert.AreEqual(before + 1, heard.Count);
        Assert.AreEqual(new FloorBrush(800.0f) { IsSquare = true }, heard[^1].Shape);

        var tool = new LevelTool("Paint", "Paint", static _ => Task.CompletedTask) { Shape = new SectorPatch(1, 2) };

        modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection, ExtensionTool = new ExtensionTool("Someone.Painter", "Painter", tool) });
        Assert.AreEqual(new LevelMode(LevelModeKind.ObjectPlacement, "Paint") { Extension = "Painter", Shape = new SectorPatch(1, 2) }, heard[^1]);

        modes.SwitchMode(EditorMode.Map2D);
        Assert.AreEqual(LevelModeKind.Map, heard[^1].Kind);
        Assert.IsNull(heard[^1].Extension);
    }

    [TestMethod]
    public void EveryModeHasAName()
    {
        using TombEditorSettingsHost settings = TombEditorSettingsHost.CreateInMemory();
        using ServiceProvider services = new ServiceCollection().AddSingleton(settings.Settings).AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().BuildServiceProvider();
        var modes = services.GetRequiredService<IModeService>();
        using var extension = new LevelModes(modes, settings.Settings, services.GetRequiredService<IMessenger>(), new ExtensionNotices(new SilentMessages()));
        var kinds = new HashSet<LevelModeKind>();

        foreach (EditorMode mode in Enum.GetValues<EditorMode>())
        {
            modes.SwitchMode(mode);
            Assert.IsTrue(kinds.Add(extension.Current.Kind));
        }

        Assert.AreEqual(Enum.GetValues<LevelModeKind>().Length, kinds.Count);
    }

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
