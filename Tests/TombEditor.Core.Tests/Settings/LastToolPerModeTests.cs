using TombEditor.Settings;

namespace TombEditor.Tests.Settings;

[TestClass]
public sealed class LastToolPerModeTests
{
    [TestMethod]
    public void EachModeGetsBackItsTool_AndTheTexturingModesShareOne()
    {
        using TombEditorSettingsHost host = TombEditorSettingsHost.CreateInMemory();
        var tools = new LastToolPerMode(host.Settings);

        tools.Remember(EditorMode.Geometry, new EditorTool { Tool = EditorToolType.Shovel });
        tools.Remember(EditorMode.ObjectPlacement, new EditorTool { Tool = EditorToolType.Pencil });
        tools.Remember(EditorMode.FaceEdit, new EditorTool { Tool = EditorToolType.Fill, TextureUVFixer = false });

        Assert.AreEqual(EditorToolType.Shovel, tools.For(EditorMode.Geometry).Tool);
        Assert.AreEqual(EditorToolType.Pencil, tools.For(EditorMode.ObjectPlacement).Tool);
        Assert.AreEqual(EditorToolType.Fill, tools.For(EditorMode.Lighting).Tool);
        Assert.IsFalse(tools.For(EditorMode.FaceEdit).TextureUVFixer);
        Assert.AreEqual(EditorToolType.Shovel, host.Settings.Get(UiStateSettings.LastGeometryTool).Tool, "The tool is kept in the settings.");
    }
}
