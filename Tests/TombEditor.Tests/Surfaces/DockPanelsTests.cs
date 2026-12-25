using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.DockableViews.ImportedGeometryBrowser;
using TombEditor.Features.DockableViews.ItemBrowser;
using TombEditor.Features.DockableViews.ItemPropertiesPanel;
using TombEditor.Features.DockableViews.LightingPanel;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Features.DockableViews.RoomsPanel;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The panels of the main window live as long as the window, and what they show and change is the level that is open: also in the third level, after a panel was moved, closed and opened again, and
/// for a panel whose tab was never shown.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class DockPanelsTests
{
    [TestMethod]
    public void EveryPanelChangesTheLevelThatIsOpen_AlsoTheThirdOne_AndAlsoWhenItWasNeverShown() => StaUiThread.Run(static () =>
    {
        using IDisposable catalog = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);
        using var rig = SurfaceRig.Create();
        var faults = new List<string>();

        for (int level = 1; level <= 3; level++)
        {
            FixtureHandles handles = OpenLevel(rig.Editor);

            faults.AddRange(WorkInEveryPanel(rig, handles).Select(fault => $"level {level}: {fault}"));
        }

        Assert.AreEqual(0, faults.Count, string.Join(Environment.NewLine, faults));
    });

    [TestMethod]
    public void APanelWorks_AfterItWasFloatedDockedAndClosed_AndAfterALayoutWasLoaded() => StaUiThread.Run(static () =>
    {
        using IDisposable catalog = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);
        using var rig = SurfaceRig.Create();
        MainWindow window = rig.Window;
        FrameworkElement[] views = Views(window);
        object[] models = [.. views.Select(Model)];

        // The arrangement that the window reads when it opens, which this test does not open.
        SetField(window, "_defaultDockState", Invoke(window, "SerializeDockState")!);

        using var shown = new ShownContent(window, 1600, 1000);
        string[] panels = [.. Panels(window).Where(panel => views.Contains(View(panel))).Select(static panel => panel.ContentId)];

        Assert.AreEqual(views.Length, panels.Length, string.Join(", ", panels));

        foreach (string id in panels)
        {
            LayoutAnchorable Panel() => Panels(window).First(panel => panel.ContentId == id);

            Panel().Float();
            SurfaceRig.Pump();
            Assert.IsTrue(Panel().IsFloating, id);

            Panel().Dock();
            SurfaceRig.Pump();
            Panel().Hide();
            SurfaceRig.Pump();
            Assert.IsTrue(Panel().IsHidden, id);

            Panel().Show();
            SurfaceRig.Pump();
            Panel().IsSelected = true;
            SurfaceRig.Pump();
        }

        string[] faults = [.. WorkInEveryPanel(rig, OpenLevel(rig.Editor))];

        Assert.AreEqual(0, faults.Length, "After the moves: " + string.Join(Environment.NewLine, faults));

        Invoke(window, "SwitchLayout", 0);
        SurfaceRig.Pump();

        faults = [.. WorkInEveryPanel(rig, OpenLevel(rig.Editor))];

        Assert.AreEqual(0, faults.Length, "After the layout: " + string.Join(Environment.NewLine, faults));
        CollectionAssert.AreEquivalent(views, Panels(window).Select(View).Where(views.Contains).ToArray(), "The layout holds the panels that the window made.");
        CollectionAssert.AreEqual(models, views.Select(Model).ToArray(), "A panel keeps its view model.");
    });

    [TestMethod]
    [DataRow("no panel")]
    [DataRow("sectorOptions")]
    [DataRow("rooms")]
    [DataRow("roomOptions")]
    [DataRow("itemBrowser")]
    [DataRow("importedGeometryBrowser")]
    [DataRow("triggerList")]
    [DataRow("objectList")]
    [DataRow("lighting")]
    [DataRow("contentBrowser")]
    [DataRow("palette")]
    [DataRow("texturePanel")]
    [DataRow("itemProperties")]
    public void NoPanelKeepsAClosedLevelAlive(string panel) => StaUiThread.Run(() =>
    {
        DarkUiTestApplication.Install(Application.Current);
        using IDisposable catalog = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        FrameworkElement? view = panel == "no panel" ? null : MakePanel(editor, panel);

        // The controls of a panel make their rows only in a window.
        var window = new Window { Content = view, Width = 400, Height = 600, Left = -10000, ShowActivated = false, ShowInTaskbar = false };

        window.Show();

        try
        {
            WeakReference closed = UseLevel(editor, view);

            ShowAnotherLevel(editor);

            for (int pass = 0; pass < 10 && closed.IsAlive; pass++)
            {
                SurfaceRig.Pump();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }

            Assert.IsFalse(closed.IsAlive, "The level that was closed is still there.");
        }
        finally
        {
            if (view is not null)
                _ = view.GetType().GetMethod("Cleanup")!.Invoke(view, null);

            window.Close();
        }
    });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseLevel(Editor editor, FrameworkElement? view)
    {
        FixtureHandles handles = OpenLevel(editor);

        if (view is ItemPropertiesView properties)
        {
            editor.SelectedObject = handles.Door;
            properties.propertyGrid.ViewModel!.Properties.Single().IntValue = 7;
        }

        foreach (ObjectInstance instance in new ObjectInstance[] { handles.Door, handles.Light, handles.SwitchTrigger, handles.WallPortal })
        {
            editor.SelectedObject = instance;
            editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(handles.SwitchTrigger.Area) };
            SurfaceRig.Pump();
        }

        editor.SelectRoom(handles.Annex);
        SurfaceRig.Pump();

        return new WeakReference(editor.Level);
    }

    // The controls of the panel show other objects then, and let go of the ones before.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ShowAnotherLevel(Editor editor)
    {
        FixtureHandles handles = OpenLevel(editor);

        editor.SelectedObject = handles.Door;
        SurfaceRig.Pump();
        editor.SelectedObject = null;
        SurfaceRig.Pump();
    }

    private static FrameworkElement MakePanel(Editor editor, string panel)
    {
        DockPanels panels = TestPanels.Of(editor);

        return panel switch
        {
            "sectorOptions" => Attach(new SectorOptionsView(), panels.Attach),
            "rooms" => Attach(new RoomsView(), panels.Attach),
            "roomOptions" => Attach(new RoomOptionsView(), panels.Attach),
            "itemBrowser" => Attach(new ItemBrowserView(), panels.Attach),
            "importedGeometryBrowser" => Attach(new ImportedGeometryBrowserView(), panels.Attach),
            "triggerList" => Attach(new TriggerListView(), panels.Attach),
            "objectList" => Attach(new ObjectListView(), panels.Attach),
            "lighting" => Attach(new LightingView(), panels.Attach),
            "contentBrowser" => Attach(new ContentBrowserView(), view => panels.Attach(view, static _ => { })),
            "palette" => Attach(new PaletteView(), panels.Attach),
            "texturePanel" => Attach(new TexturePanelView(), panels.Attach),
            "itemProperties" => Attach(new ItemPropertiesView(), panels.Attach),
            _ => throw new ArgumentOutOfRangeException(nameof(panel), panel, "No such panel.")
        };

        static FrameworkElement Attach<T>(T view, Action<T> attach) where T : FrameworkElement
        {
            attach(view);

            return view;
        }
    }

    // Every level has objects of its own, so what a panel does to the level before is no change of this one.
    private static FixtureHandles OpenLevel(Editor editor)
    {
        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel();
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };

        foreach (uint id in new uint[] { 3, 4 })
            wad.Statics.Add(new WadStaticId(id), new WadStatic(new WadStaticId(id)));

        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        level.Settings.Palette = [new ColorC(1, 2, 3)];
        LoadModel(level.Settings, handles.Imported!.Model);
        editor.Level = level;
        editor.SelectRoom(handles.Hall);

        return handles;
    }

    // The browser shows only what has a model.
    private static void LoadModel(LevelSettings settings, ImportedGeometry geometry)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();

        try
        {
            ImportedGeometryInfo info = ImportedGeometryInfo.Default;

            info.Name = "Mesh";
            info.Path = Path.Combine(directory.FullName, "mesh.obj");
            ImageC.Red.SaveToFile(Path.Combine(directory.FullName, "red.png"));
            File.WriteAllText(Path.Combine(directory.FullName, "mesh.mtl"), "newmtl Red\nmap_Kd red.png\n");
            File.WriteAllText(info.Path, "mtllib mesh.mtl\no Mesh\nusemtl Red\nv 0 0 0\nv 100 0 0\nv 0 100 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
            settings.ImportedGeometryUpdate(geometry, info);
            Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
        }
        finally
        {
            directory.Delete(true);
        }
    }

    // Changes something through each panel and says where the open level did not get it.
    private static List<string> WorkInEveryPanel(SurfaceRig rig, FixtureHandles handles)
    {
        Editor editor = rig.Editor;
        MainWindow window = rig.Window;
        var faults = new List<string>();

        Check("sector options, the target of the diagonals", () =>
        {
            editor.SelectedObject = handles.Ghost;
            var panel = (SectorOptionsViewModel)window.sectorOptionsView.DataContext;
            panel.UpdateGhostBlockTargetCommand.Execute(null);

            return panel.ActsOnGhostBlock;
        });

        Check("sector options, the grid", () =>
        {
            Panel2DGrid grid = window.sectorOptionsView.Panel2DGridControl;
            editor.SelectedSectors = SectorSelection.None;
            editor.SelectedObject = null;
            LayOut(grid, 300, 300);
            Invoke(grid, "HandleMouseDown", new Point(grid.ActualWidth / 2, grid.ActualHeight / 2), false);

            return grid.Room == handles.Hall && editor.SelectedSectors.Valid;
        });

        Check("rooms", () =>
        {
            ((RoomsViewModel)window.roomsView.DataContext).SelectedRoom = handles.Annex;
            bool isSelected = editor.SelectedRoom == handles.Annex;
            editor.SelectRoom(handles.Hall);

            return isSelected;
        });

        Check("room options", () =>
        {
            var panel = (RoomOptionsViewModel)window.roomOptionsView.DataContext;
            bool before = handles.Hall.Properties.FlagDamage;
            panel.Damage = !before;

            return handles.Hall.Properties.FlagDamage == !before && editor.UndoManager.UndoPossible;
        });

        Check("item browser", () =>
        {
            var panel = (ItemBrowserViewModel)window.itemBrowserView.DataContext;
            ItemBrowserEntry other = panel.Items.First(item => item != panel.SelectedItem);
            panel.SelectedItem = other;

            return editor.ChosenItems.Single() == other.WadObject && editor.Level.Settings.Wads.Any(wad => wad.Wad.Statics.Values.Contains(other.WadObject));
        });

        Check("browser of the imported geometry", () =>
        {
            var panel = (ImportedGeometryBrowserViewModel)window.importedGeometryBrowserView.DataContext;
            panel.SelectedGeometry = null;
            panel.SelectedGeometry = panel.Geometries.Single();

            return editor.ChosenItems.Single() == editor.Level.Settings.ImportedGeometries.Single();
        });

        Check("trigger list", () =>
        {
            editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(handles.SwitchTrigger.Area) };
            var panel = (TriggerListViewModel)window.triggerListView.DataContext;
            panel.SelectedItem = panel.Triggers.Single(entry => entry.Trigger == handles.SwitchTrigger);

            return editor.SelectedObject == handles.SwitchTrigger;
        });

        Check("object list", () =>
        {
            var panel = (ObjectListViewModel)window.objectListView.DataContext;
            panel.SelectRows([panel.Objects.Single(entry => entry.Instance == handles.Door)]);

            return editor.SelectedObject == handles.Door;
        });

        Check("lights", () =>
        {
            editor.SelectedObject = handles.Light;
            var panel = (LightingViewModel)window.lightingView.DataContext;
            float before = handles.Light.Intensity;
            panel.Intensity += 1.0m;
            panel.AddLightCommand.Execute(null);

            bool isPlacing = editor.Action is not null;
            editor.Action = null;

            return Math.Abs(handles.Light.Intensity - before - 1.0f) < 0.01f && isPlacing;
        });

        Check("palette", () =>
        {
            window.paletteView.ResetPalette();

            return editor.Level.Settings.Palette.SequenceEqual(LevelSettings.LoadPalette());
        });

        Check("palette, the grid", () =>
        {
            editor.SelectedObject = handles.Light;
            PaletteGrid grid = window.paletteView.PaletteGridControl;
            System.Numerics.Vector3 before = handles.Light.Color;
            LayOut(grid, 300, 100);
            Invoke(grid, "ChangeColorByMouse", new Point(35, 15));

            return handles.Light.Color != before && editor.LastUsedPaletteColor == grid.SelectedColorC;
        });

        Check("textures", () =>
        {
            var panel = (TexturePanelViewModel)window.texturePanelView.DataContext;

            // The map compares textures by their file, which is the same in every level here.
            window.texturePanelView.MapView.SelectedTexture = TextureArea.None;
            window.texturePanelView.MapView.SelectedTexture = new TextureArea { Texture = handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16) };
            panel.SelectedBlendModeIndex = 1;

            return handles.Texture.Equals(panel.SelectedTexture) && handles.Texture.Equals(editor.SelectedTexture.Texture) && editor.SelectedTexture.BlendMode != BlendMode.Normal;
        });

        Check("item properties", () =>
        {
            editor.SelectedObject = handles.Door;
            window.itemPropertiesView.propertyGrid.ViewModel!.Properties.Single().IntValue = 7;

            return handles.Door.LuaProperties.GetValue("Speed") == "7" && editor.UndoManager.UndoPossible;
        });

        Check("content browser", () =>
        {
            var panel = (ContentBrowserViewModel)window.contentBrowserView.DataContext;
            AssetItemViewModel item = panel.AllItems[0];
            panel.ToggleFavorite(item);

            return editor.Level.Settings.Favorites.Contains(item.FavoriteKey);
        });

        return faults;

        void Check(string name, Func<bool> work)
        {
            try
            {
                if (!work())
                    faults.Add(name);
            }
            catch (Exception exception)
            {
                faults.Add(name + ": " + exception.GetBaseException().Message);
            }
        }
    }

    // A panel whose tab was never shown has no size.
    private static void LayOut(FrameworkElement grid, double width, double height)
    {
        if (grid.ActualWidth > 0.0 && grid.ActualHeight > 0.0)
            return;

        grid.Measure(new Size(width, height));
        grid.Arrange(new Rect(0.0, 0.0, width, height));
    }

    private static FrameworkElement[] Views(MainWindow window) =>
    [
        window.sectorOptionsView, window.roomsView, window.roomOptionsView, window.itemBrowserView, window.importedGeometryBrowserView, window.triggerListView, window.objectListView,
        window.lightingView, window.contentBrowserView, window.paletteView, window.texturePanelView, window.itemPropertiesView
    ];

    private static object Model(FrameworkElement view)
        => view is ItemPropertiesView properties ? properties.propertyGrid.ViewModel! : view.DataContext;

    private static IEnumerable<LayoutAnchorable> Panels(MainWindow window)
        => window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>();

    // A panel can stand in a host that scrolls it.
    private static FrameworkElement? View(LayoutAnchorable panel)
        => (panel.Content is DockPanelScrollHost host ? host.View : panel.Content) as FrameworkElement;

    private static object? Invoke(object target, string method, params object[] arguments)
        => (target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingMethodException(target.GetType().Name, method)).Invoke(target, arguments);

    private static void SetField(object target, string field, object value)
        => (target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(target.GetType().Name, field)).SetValue(target, value);
}
