using System.IO;
using System.Reflection;
using System.Windows;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Navigation;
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
        Workspace workspace = rig.Workspace;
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

        workspace.Hear(message => log.AddRange(MessageNames.Split(message).Select(static part => "event " + MessageNames.Of(part))));

        workspace.Selection.SelectObject(null);
        SurfaceRig.Pump();

        Step("another room is selected", () => workspace.Get<RoomNavigation>().SelectRoom(handles.Annex));
        Step("a second room is selected with it", () => workspace.Get<RoomNavigation>().SelectRooms([handles.Annex, handles.Upper]));
        Step("the first room is selected again", () => workspace.Get<RoomNavigation>().SelectRoom(handles.Hall));
        Step("sectors are selected", () => workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(3, 3) }));
        Step("a moveable is selected", () => workspace.Selection.SelectObject(handles.Door));
        Step("a light is selected", () => workspace.Selection.SelectObject(handles.Light));
        Step("a trigger is selected", () => workspace.Selection.SelectObject(handles.SwitchTrigger));
        Step("a portal is selected", () => workspace.Selection.SelectObject(handles.WallPortal));
        Step("nothing is selected", () => workspace.Selection.SelectObject(null));
        Step("a light changes", () =>
        {
            workspace.Selection.SelectObject(handles.Light);
            workspace.Document.AnnounceObjectChange(handles.Light, ObjectChangeType.Change);
        });
        Step("the properties of a room change", () => workspace.Document.AnnounceRoomPropertiesChange(handles.Hall));
        Step("the geometry of a room changes", () => workspace.Document.AnnounceRoomGeometryChange(handles.Hall));
        Step("the sectors of a room change", () => workspace.Document.AnnounceRoomSectorPropertiesChange(handles.Hall));
        Step("the list of rooms changes", workspace.Document.AnnounceRoomListChange);
        Step("a texture is picked", () => workspace.Picks.SelectTexture(new TextureArea { Texture = handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16), DoubleSided = true }));
        Step("the settings are applied", () => workspace.Get<ISettingsAnnouncer>().AnnounceApplied());
        Step("the wads are loaded again", () => workspace.Document.AnnounceLoadedWadsChange(false));
        Step("the textures are loaded again", () => workspace.Document.AnnounceLoadedTexturesChange(null, false));
        Step("the imported geometry is loaded again", () => workspace.Document.AnnounceLoadedImportedGeometriesChange(false));
        Step("the engine changes", workspace.Document.AnnounceGameVersionChange);
        Step("a second level opens", () => workspace.Open(FixtureLevel.CreateLevel().Level));
        Step("a third level opens, which is almost empty", () => workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4)));

        Step("the mode of the objects starts", () => workspace.Modes.SwitchMode(EditorMode.ObjectPlacement));
        Step("the eraser of the objects is taken", () => workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Eraser, GridSize = PaintGridSize.Grid3x3 }));
        Step("the brush changes", () =>
        {
            _ = workspace.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 2.0f * Level.SectorSizeUnit).Result;
            _ = workspace.Settings.SetAsync(UiStateSettings.ObjectBrushShape, ObjectBrushShape.Square).Result;
            workspace.Get<ISettingsAnnouncer>().AnnounceObjectBrush();
        });
        Step("the user changes the brush", () => ((ObjectBrushToolboxViewModel)ToolboxOf(window, "_objectBrushView")).IsRandomRotation ^= true);
        Step("the texture is erased", () => workspace.Picks.SelectTexture(TextureArea.None));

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
