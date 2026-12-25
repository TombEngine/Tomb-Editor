using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using TestSupport;
using TombEditor.Settings;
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
            ("palette", window.paletteView.DataContext), ("texturePanel", window.texturePanelView.DataContext), ("itemProperties", window.itemPropertiesView.propertyGrid.ViewModel)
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

        Golden.Verify(s_goldens, "PanelReactions", log.ToString());

        void Step(string name, Action change)
        {
            log.Begin(name);
            change();
            SurfaceRig.Pump();
        }
    });

    private sealed class ReactionLog
    {
        private readonly StringBuilder _text = new();

        private string? _last;
        private int _count;

        public void Begin(string step)
        {
            Flush();
            _text.Append(_text.Length == 0 ? string.Empty : "\n").Append("== ").Append(step).Append('\n');
        }

        public void Add(string reaction)
        {
            if (_text.Length == 0)
                return;

            if (reaction != _last)
                Flush();

            (_last, _count) = (reaction, _count + 1);
        }

        public void Follow(string panel, object? model)
        {
            Assert.IsNotNull(model, panel);
            ((INotifyPropertyChanged)model).PropertyChanged += (_, e) => Add(panel + "." + e.PropertyName);

            foreach (PropertyInfo property in model.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static property => typeof(IEnumerable).IsAssignableFrom(property.PropertyType)))
            {
                if (property.GetValue(model) is INotifyCollectionChanged list)
                    list.CollectionChanged += (_, e) => Add(panel + "." + property.Name + " " + e.Action);
            }
        }

        public override string ToString()
        {
            Flush();

            return _text.ToString();
        }

        private void Flush()
        {
            if (_last is not null)
                _text.Append(_last).Append(_count > 1 ? " x" + _count : string.Empty).Append('\n');

            (_last, _count) = (null, 0);
        }
    }
}
