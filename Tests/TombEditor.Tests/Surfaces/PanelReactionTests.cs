using System.IO;
using System.Reflection;
using System.Windows;
using TestSupport;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// Which panels of the main window react to a change of the state, in which order and how often: every property that a view model announces, every change of a list, and the events that the change
/// ends in. A panel that listens twice, or later than before, changes the golden.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class PanelReactionTests
{
    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization", "Goldens");

    [TestMethod]
    public void ThePanelsReactInTheirOrder_AndEachOnce() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        Editor editor = rig.Editor;
        MainWindow window = rig.Window;
        FixtureHandles handles = rig.Handles;
        var log = new ReactionLog();

        foreach ((string name, object? model) in new (string, object?)[]
        {
            ("sectorOptions", window.sectorOptionsView.DataContext), ("rooms", window.roomsView.DataContext), ("roomOptions", window.roomOptionsView.DataContext),
            ("itemBrowser", window.itemBrowserView.DataContext), ("importedGeometryBrowser", window.importedGeometryBrowserView.DataContext), ("triggerList", window.triggerListView.DataContext),
            ("objectList", window.objectListView.DataContext), ("lighting", window.lightingView.DataContext), ("contentBrowser", window.contentBrowserView.DataContext),
            ("palette", window.paletteView.DataContext), ("texturePanel", window.texturePanelView.DataContext), ("itemProperties", window.itemPropertiesView.propertyGrid.ViewModel),
            ("toolPalette", ToolboxOf(window, "_toolPaletteView")), ("objectBrush", ToolboxOf(window, "_objectBrushView"))
        })
        {
            log.Follow(name, model);
        }

        editor.EditorEventRaised += change => log.Add("event " + change.GetType().Name);

        editor.SelectedObject = null;
        SurfaceRig.Pump();

        Step("another room is selected", () => editor.SelectRoom(handles.Annex));
        Step("a second room is selected with it", () => editor.SelectRooms([handles.Annex, handles.Upper]));
        Step("the first room is selected again", () => editor.SelectRoom(handles.Hall));
        Step("sectors are selected", () => editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(3, 3) });
        Step("a moveable is selected", () => editor.SelectedObject = handles.Door);
        Step("a light is selected", () => editor.SelectedObject = handles.Light);
        Step("a trigger is selected", () => editor.SelectedObject = handles.SwitchTrigger);
        Step("a portal is selected", () => editor.SelectedObject = handles.WallPortal);
        Step("nothing is selected", () => editor.SelectedObject = null);
        Step("a light changes", () =>
        {
            editor.SelectedObject = handles.Light;
            editor.ObjectChange(handles.Light, ObjectChangeType.Change);
        });
        Step("the properties of a room change", () => editor.RoomPropertiesChange(handles.Hall));
        Step("the geometry of a room changes", () => editor.RoomGeometryChange(handles.Hall));
        Step("the sectors of a room change", () => editor.RoomSectorPropertiesChange(handles.Hall));
        Step("the list of rooms changes", editor.RoomListChange);
        Step("a texture is picked", () => editor.SelectedTexture = new TextureArea { Texture = handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16), DoubleSided = true });
        Step("the settings are applied", () => editor.ConfigurationChange());
        Step("the wads are loaded again", () => editor.LoadedWadsChange(false));
        Step("the textures are loaded again", () => editor.LoadedTexturesChange(null, false));
        Step("the imported geometry is loaded again", () => editor.LoadedImportedGeometriesChange(false));
        Step("the engine changes", editor.GameVersionChange);
        Step("a second level opens", () => editor.Level = FixtureLevel.CreateLevel().Level);
        Step("a third level opens, which is almost empty", () => editor.Level = Level.CreateSimpleLevel(TRVersion.Game.TR4));

        Step("the mode of the objects starts", () => editor.Mode = EditorMode.ObjectPlacement);
        Step("the eraser of the objects is taken", () => editor.Tool = new EditorTool { Tool = EditorToolType.Eraser, GridSize = PaintGridSize.Grid3x3 });
        Step("the brush changes", () =>
        {
            _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 2.0f * Level.SectorSizeUnit).Result;
            _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushShape, ObjectBrushShape.Square).Result;
            editor.ObjectBrushSettingsChange();
        });
        Step("the user changes the brush", () => ((ObjectBrushToolboxViewModel)ToolboxOf(window, "_objectBrushView")).IsRandomRotation ^= true);
        Step("the texture is erased", () => editor.SelectedTexture = TextureArea.None);

        Golden.Verify(s_goldens, "PanelReactions", log.ToString());

        void Step(string name, Action change)
        {
            log.Begin(name);
            change();
            SurfaceRig.Pump();
        }
    });

    private static object ToolboxOf(MainWindow window, string field)
        => ((FrameworkElement)typeof(MainWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!).DataContext;
}
