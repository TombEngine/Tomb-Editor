#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Controls;
using TombEditor.Controls.Panel3D;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.ContextMenus;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.BumpMaps;
using TombEditor.Features.Dialogs.FootStepSounds;
using TombEditor.Features.DockableViews;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.DockableViews.ImportedGeometryBrowser;
using TombEditor.Features.DockableViews.ItemBrowser;
using TombEditor.Features.DockableViews.ItemPropertiesPanel;
using TombEditor.Features.DockableViews.LightingPanel;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Features.DockableViews.RoomsPanel;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Features.Extensions;
using TombEditor.Features.FlybyTimeline;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.Features.FlybyTimeline.UI;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.LevelProblems;
using TombEditor.Features.Map2D;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Features.Panel3D.ToolPalette;
using TombEditor.Features.StatisticsBar;
using TombEditor.Features.StatusBar;
using TombEditor.Features.Toolbar;
using TombEditor.LevelFiles;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// Gives the panels of the main window their services. XAML makes the panels, with nothing in them; a panel works from its <c>Attach</c> until its <c>Cleanup</c>, also while its tab is not shown or
/// while it moves to another place of the layout.
/// </summary>
/// <remarks>
/// A panel lives as long as the window, and the services of a level only as long as the level. So what is made here takes the services of a level as <see cref="Sessions.ICurrent{T}"/> and asks for them at each use.
/// </remarks>
internal sealed class DockPanels
{
    private readonly PanelServices _services;

    /// <summary>Initializes a new instance of the <see cref="DockPanels"/> class.</summary>
    /// <param name="services">The container of the program.</param>
    public DockPanels(IServiceProvider services) : this(services, ActivatorUtilities.CreateInstance<PanelActions>(services))
    { }

    /// <summary>Initializes a new instance of the <see cref="DockPanels"/> class for a window that opens other windows from its panels in a way of its own.</summary>
    /// <param name="services">The container of the program.</param>
    /// <param name="actions">What the panels ask of the window.</param>
    public DockPanels(IServiceProvider services, IPanelActions actions)
        => _services = new PanelServices(services, actions);

    /// <summary>
    /// Attaches the panels of the main window. The order is the one in which they hear a message, and it decides what the user sees when a panel changes the state again while it hears one.
    /// </summary>
    /// <param name="window">The main window, with its panels made.</param>
    public void AttachTo(MainWindow window)
    {
        Attach(window.sectorOptionsView);
        Attach(window.roomsView);
        Attach(window.roomOptionsView);
        Attach(window.itemBrowserView);
        Attach(window.importedGeometryBrowserView);
        Attach(window.triggerListView);
        Attach(window.objectListView);
        Attach(window.lightingView);
        Attach(window.paletteView);
        Attach(window.texturePanelView);
        Attach(window.itemPropertiesView);
        Attach(window.levelProblemsView);
    }

    /// <summary>Attaches the panel of the sector options.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(SectorOptionsView view)
    {
        Attach(view.Panel2DGridControl);
        view.Attach(Create<SectorOptionsViewModel>());
    }

    /// <summary>Attaches the 2D grid of the sectors.</summary>
    /// <param name="grid">The grid.</param>
    public void Attach(Panel2DGrid grid)
        => grid.Attach(Create<SectorGridActions>(), Get<ISettings>(), Get<ISectorColoring>(), Get<ViewMessages>(), Get<LevelMarks>());

    /// <summary>Attaches the panel of the rooms.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(RoomsView view)
    {
        view.Attach(Create<RoomsViewModel>());
        view.RoomsList.ContextMenu = CreateListMenu(LevelMenus.Room);
    }

    /// <summary>Attaches the panel of the room options.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(RoomOptionsView view)
        => view.Attach(Create<RoomOptionsViewModel>());

    /// <summary>Attaches the item browser.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(ItemBrowserView view)
    {
        // The preview hears a message before the list, which gives it another item then.
        var preview = Create<EditorItemPreview>();

        view.Attach(Create<ItemBrowserViewModel>(Create<ResourcePreviewViewModel>(false)), preview);
    }

    /// <summary>Attaches the browser of the imported geometry.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(ImportedGeometryBrowserView view)
    {
        var preview = Create<EditorItemPreview>();

        view.Attach(Create<ImportedGeometryBrowserViewModel>(Create<ResourcePreviewViewModel>(true)), preview);
    }

    /// <summary>Attaches the content browser.</summary>
    /// <param name="view">The panel.</param>
    /// <param name="startDrag">Starts to drag what the user pulls out of the panel.</param>
    public void Attach(ContentBrowserView view, Action<object> startDrag)
        => view.Attach(Create<ContentBrowserBridge>(view, Create<ContentBrowserViewModel>(), startDrag));

    /// <summary>Attaches the trigger list.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(TriggerListView view)
        => view.Attach(Create<TriggerListViewModel>());

    /// <summary>Attaches the object list.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(ObjectListView view)
    {
        view.Attach(Create<ObjectListViewModel>());
        view.ObjectsList.ContextMenu = CreateListMenu(LevelMenus.Object);
    }

    /// <summary>Attaches the panel of the lights.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(LightingView view)
        => view.Attach(Create<LightingViewModel>());

    /// <summary>Attaches the palette.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(PaletteView view)
    {
        Attach(view.PaletteGridControl);

        // The buttons hear a message before the colors.
        var viewModel = Create<PaletteViewModel>();

        view.Attach(viewModel, Create<PaletteGridFeed>(view.PaletteGridControl));
    }

    /// <summary>Attaches the grid of the palette colors.</summary>
    /// <param name="grid">The grid.</param>
    public void Attach(PaletteGrid grid)
        => grid.Attach(Get<ICurrent<PaletteColorEdits>>(), Get<IViewportService>(), Get<ISettings>(), Get<IColorPickerService>());

    /// <summary>Attaches the texture panel.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(TexturePanelView view)
    {
        // The map hears a message before the panel around it, which gives it another texture then.
        view.MapView.Attach(Get<TextureMapSource>(), Get<ICurrent<IPickService>>(), Get<ICurrent<LevelSettingsChoices>>());
        view.Attach(Create<TexturePanelViewModel>());
    }

    /// <summary>Attaches the panel of the item properties.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(ItemPropertiesView view)
        => view.Attach(Create<ItemPropertiesTracker>(Create<ItemPropertyUndo>()));

    /// <summary>Attaches the panel of the level problems.</summary>
    /// <param name="view">The panel.</param>
    public void Attach(LevelProblemsView view)
        => view.Attach(Create<LevelProblemsViewModel>());

    /// <summary>Attaches the tool palette of the 3D view.</summary>
    /// <param name="view">The palette.</param>
    public void Attach(ToolboxView view)
        => view.Attach(Create<ToolboxViewModel>(), Create<GridPaintWpfContextMenu>(), _services.GetService<ExtensionToolbarButtons>()?.CreateTools() ?? []);

    /// <summary>Attaches the toolbox of the object brush.</summary>
    /// <param name="view">The toolbox.</param>
    public void Attach(ObjectBrushToolboxView view)
        => view.Attach(Create<ObjectBrushToolboxViewModel>());

    /// <summary>Makes the 3D view, which hears the messages from now on.</summary>
    /// <returns>The view. The window owns it.</returns>
    public Panel3D CreateViewport()
    {
        Func<Func<Panel3DSettings>, Gizmo> createGizmo = view => Create<Gizmo>(view);

        return Create<Panel3D>(Create<ViewportEdits>(), CreateMenus(), createGizmo);
    }

    /// <summary>Attaches the status bar.</summary>
    /// <param name="view">The bar.</param>
    public void Attach(StatusBarView view)
        => view.Attach(Create<StatusBarViewModel>());

    /// <summary>Attaches the statistics bar.</summary>
    /// <param name="view">The bar.</param>
    public void Attach(StatisticsBarView view)
        => view.Attach(Create<StatisticsBarViewModel>());

    /// <summary>Attaches the toolbar.</summary>
    /// <param name="view">The toolbar.</param>
    public void Attach(EditorToolbarView view)
        => view.Attach(Get<ISettings>(), Get<ViewMessages>(), Get<ICurrent<LevelWindows>>(), Get<ExtensionToolbarButtons>());

    /// <summary>Attaches the 2D map.</summary>
    /// <param name="map">The map.</param>
    public void Attach(Panel2DMap map)
    {
        var clipboard = Create<RoomClipboard>();
        var menus = new MapMenus(Create<SelectedRoomWpfContextMenu>(clipboard), Create<Space2DMapWpfContextMenu>(clipboard));

        map.Attach(Create<MapRooms>(), Get<ICurrent<LevelClipboard>>(), menus, Get<DroppedFiles>(), Create<MapHint>(), Get<IModeService>(), Get<ISettings>(), Get<ViewMessages>(),
            Get<LevelMarks>());
    }

    /// <summary>Attaches the flyby timeline.</summary>
    /// <param name="view">The timeline.</param>
    public void Attach(FlybyTimelineView view)
        => view.Attach(CreateFlybyTimeline(Create<FlybyPreviewController>(), view.Dispatcher));

    /// <summary>Makes the view model of the flyby timeline.</summary>
    /// <param name="preview">Plays the sequence in the 3D view. The view model ends it.</param>
    /// <param name="dispatcher">The UI thread.</param>
    /// <returns>The view model.</returns>
    public FlybyTimelineViewModel CreateFlybyTimeline(FlybyPreviewController preview, Dispatcher dispatcher)
        => Create<FlybyTimelineViewModel>(Create<FlybyTimelineLevel>(), preview, dispatcher);

    /// <summary>Makes the menus of the 3D view.</summary>
    /// <returns>The menus.</returns>
    public ViewportMenus CreateMenus()
    {
        var clipboard = Create<ObjectClipboard>();

        return Create<ViewportMenus>(
            Create<MaterialObjectWpfContextMenu>(clipboard),
            Create<SelectedGeometryWpfContextMenu>(clipboard),
            Create<SectorWpfContextMenu>(clipboard));
    }

    // The right button selects the row under it, so the selection is what the menu is for. Without a command of an extension there is no menu.
    private ContextMenu? CreateListMenu(ContextMenuPlace place)
        => _services.GetService<ExtensionMenuItems>()?.AddTo(null, place);

    /// <summary>Makes a part of a panel, such as its view model, with the services that its constructor names.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="own">What the constructor takes and no container has.</param>
    /// <returns>The part. The container does not keep it; its panel ends it.</returns>
    public T Create<T>(params object[] own) where T : class
        => ActivatorUtilities.CreateInstance<T>(_services, own);

    private T Get<T>() where T : notnull
        => _services.GetRequiredService<T>();

    // The container, with the services that exist once for a window.
    private sealed class PanelServices(IServiceProvider services, IPanelActions actions) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => serviceType == typeof(IPanelActions) ? actions : services.GetService(serviceType);
    }

    private sealed class PanelActions(ILevelSessionHost sessions, ICurrent<LevelWindows> windows, ICurrent<ObjectWindows> objects) : IPanelActions
    {
        public ICommand GetCommand(string name)
            => HostedCommands.GetCommand(name, sessions);

        public void EditObject(ObjectInstance instance, IWindowOwner? owner)
            => objects.Value.Edit(instance, owner);

        public void EditTextureSounds(LevelTexture texture, IWindowOwner? owner)
            => Show<FootStepSoundsWindowViewModel>(texture, owner);

        public void EditBumpMaps(LevelTexture texture, IWindowOwner? owner)
            => Show<BumpMapsWindowViewModel>(texture, owner);

        private void Show<TViewModel>(LevelTexture texture, IWindowOwner? owner) where TViewModel : DialogViewModel
            => windows.Value.Show(windows.Value.Create<TViewModel>(texture), owner);
    }
}
