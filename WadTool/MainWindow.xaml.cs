#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Image = System.Windows.Controls.Image;
using MenuItem = System.Windows.Controls.MenuItem;
using PopUpInfo = TombLib.WPF.PopUpInfo;
using Separator = System.Windows.Controls.Separator;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using TombLib.Extensions;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.CustomControls;
using WadTool.Commands;
using WadTool.Controls;
using WadTool.Documents;
using WadTool.Extensions;
using WadTool.Features.Main;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Selection;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool;

/// <summary>
/// WPF shell with native object trees, SVG commands and a Direct3D preview surface.
/// </summary>
public partial class MainWindow : Window, IWadToolWindow
{
    private readonly MainWindowViewModel _viewModel;
    private readonly IWadWorkspace _workspace;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IMessenger _messenger;
    private readonly WadToolSettingsSession _settings;
    private readonly Configuration _configuration;
    private readonly NotificationService _notifications;
    private readonly WadToolShell _shell;
    private readonly WadFileService _files;
    private bool _closeConfirmed;

    private readonly PopUpInfo _popup = new PopUpInfo();

    private readonly PanelRenderingMainPreview _panel3D;
    private readonly MainObjectView _objectView;
    private readonly WadTreeView _treeDestWad;
    private readonly WadTreeView _treeSourceWad;

    private readonly ContextMenu _contextMenuMoveableItem;
    private readonly ContextMenu _contextMenuStatics;
    private readonly ContextMenu? _contextMenuSpriteSequences;


    public MainWindow(
        IWadWorkspace workspace,
        IReferenceLevelService referenceLevel,
        IMessenger messenger,
        WadToolSettingsSession settings,
        NotificationService notifications,
        WadToolShell shell,
        WadFileService files,
        WadToolWindowSlot slot,
        WadToolCommandBindings commands,
        HostCommandTitles titles,
        ShortcutTexts shortcuts,
        ExtensionsMenu extensions,
        ToolWindowPanels extensionPanels,
        ExtensionStatusBar statusItems,
        IPreviewPanelFactory previewFactory)
    {
        _workspace = workspace;
        _referenceLevel = referenceLevel;
        _messenger = messenger;
        _settings = settings;
        _configuration = settings.Configuration;
        _notifications = notifications;
        ViewportDevice.Configure(_configuration.Rendering3D_Backend);
        _shell = shell;
        _files = files;
        Commands = commands;
        Titles = titles;
        Shortcuts = shortcuts;
        slot.Window = this;

        InitializeComponent();
        _viewModel = new MainWindowViewModel();
        DataContext = _viewModel;
        extensions.Fill(extensionsMenu, id => commands[id]);
        extensions.AddPanels(extensionsMenu, id => commands[id]);
        extensionPanels.Attach(this);
        statusItems.Attach(statusBar, extensionItems, id => commands[id]);

        // Only show debug menu when a debugger is attached.
        debugMenu.Visibility = Debugger.IsAttached ? Visibility.Visible : Visibility.Collapsed;

        _panel3D = previewFactory.Create(_configuration);
        panel3DHost.Child = _panel3D;
        _objectView = new MainObjectView(_panel3D);

        _treeDestWad = treeDestWad;
        _treeDestWad.ReadOnly = false;
        _treeDestWad.ClickOnEmpty += treeDestWad_ClickOnEmpty;
        _treeDestWad.SelectedWadObjectIdsChanged += treeDestWad_SelectedWadObjectIdsChanged;
        _treeDestWad.MetadataChanged += treeDestWad_MetadataChanged;
        _treeDestWad.DoubleClick += treeDestWad_DoubleClick;

        _treeSourceWad = treeSourceWad;
        _treeSourceWad.ReadOnly = false;
        _treeSourceWad.ClickOnEmpty += treeSourceWad_ClickOnEmpty;
        _treeSourceWad.SelectedWadObjectIdsChanged += treeSourceWad_SelectedWadObjectIdsChanged;
        _treeSourceWad.DoubleClick += treeSourceWad_DoubleClick;

        _contextMenuMoveableItem = AddExtensions(BuildMoveableContextMenu(), WadMenus.DestinationMoveable)!;
        _contextMenuStatics = AddExtensions(BuildStaticsContextMenu(), WadMenus.DestinationStatic)!;
        _contextMenuSpriteSequences = AddExtensions(null, WadMenus.DestinationSpriteSequence);
        _treeSourceWad.ContextMenu = AddExtensions(null, WadMenus.Source);

        ContextMenu? AddExtensions(ContextMenu? menu, ContextMenuPlace place)
            => extensions.AddTo(menu, place, id => commands[id]);

        _messenger.Register<MainWindow, WadSessionChangedMessage>(this, static (window, message) => window.OnWadSessionChanged(message));
        _messenger.Register<MainWindow, WadChangedMessage>(this, static (window, message) => window.OnWadChanged(message));
        _messenger.Register<MainWindow, TreeSelectionChangedMessage>(this, static (window, message) => window.ShowTreeSelection(message));
        _messenger.Register<MainWindow, MainSelectionChangedMessage>(this, static (window, _) => window.ShowMainSelection());
        _messenger.Register<MainWindow, ReferenceLevelChangedMessage>(this, static (window, _) => window.ShowReferenceLevel());
        _messenger.Register<MainWindow, UnsavedChangesMarkedMessage>(this, static (window, message) => window.OnUnsavedChangesMarked(message));
        _notifications.Posted += OnNotificationPosted;

        ShowInitialState();
        UpdateSaveUI(_workspace.Destination is { } destination && WadDocumentState.Of(destination).HasUnsavedChanges);

        // The key FormMain is kept so the window placement stored in existing user configs still applies.
        WindowConfiguration.ConfigureWindow(this, _configuration, key: "FormMain");

        // The reference project of the last run is loaded again, once the window can show why it could not be.
        ContentRendered += (_, _) => _shell.LoadRememberedReference();

        // The list of the recent wads follows the settings (a wad is loaded or saved, the list is cleared).
        RefreshRecentWadsList();
        _settings.Store.Changed += OnRecentFilesChanged;

        // Like WinForms, the destination tree starts with the focus (its header shows the active color).
        ContentRendered += (_, _) => Dispatcher.InvokeAsync(() => treeDestWad.FocusTree(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    /// <inheritdoc />
    Window IWadToolWindow.Window => this;

    /// <inheritdoc />
    DependencyObject IWadToolWindow.DestinationTree => _treeDestWad;

    /// <inheritdoc />
    IObjectPreview IWadToolWindow.ObjectPreview => _objectView;

    /// <inheritdoc />
    void IWadToolWindow.SelectDestination(IReadOnlyList<IWadObjectId> ids)
        => _treeDestWad.Select(ids.ToList());

    /// <inheritdoc />
    void IWadToolWindow.ApplyOptions()
    {
        _panel3D.Camera.FieldOfView = float.DegreesToRadians(_panel3D.FieldOfView);
        _panel3D.AnimatePreview = _configuration.RenderingItem_Animate;
        _panel3D.Invalidate();
    }

    /// <summary>Gets the commands that the menus, the toolbars and the context menus bind to.</summary>
    public WadToolCommandBindings Commands { get; }

    /// <summary>Gets the titles that the commands have now, which the menus show as <c>Titles[edit.undo]</c>.</summary>
    public HostCommandTitles Titles { get; }

    /// <summary>Gets the shortcuts that the menus show.</summary>
    public ShortcutTexts Shortcuts { get; }

    private ContextMenu BuildMoveableContextMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditAnimations", "Misc/animations", WadToolCommandIds.ObjectEdit));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditSkeleton", "Misc/skeleton", WadToolCommandIds.ObjectEditSkeleton));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditMeshes", "Misc/wireframe", WadToolCommandIds.ToolsMeshEditor));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditProperties", "Misc/properties_16xLG", WadToolCommandIds.ObjectEditProperties));
        menu.Items.Add(NewContextMenuItem("Main.ExportModel", "General/Export", WadToolCommandIds.ObjectExportModel));
        menu.Items.Add(NewContextMenuItem("Main.ResizeModel", "Misc/resize", WadToolCommandIds.ObjectResizeModel));
        menu.Items.Add(new Separator());
        menu.Items.Add(NewContextMenuItem("ObjectMenu.ChangeSlot", "General/Find-and-replace", WadToolCommandIds.ObjectChangeSlot));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.DeleteObject", "General/trash", WadToolCommandIds.ObjectDelete));
        return menu;
    }

    private ContextMenu BuildStaticsContextMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditObject", "General/edit", WadToolCommandIds.ObjectEdit));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditMesh", "Misc/wireframe", WadToolCommandIds.ToolsMeshEditor));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.EditProperties", "Misc/properties_16xLG", WadToolCommandIds.ObjectEditProperties));
        menu.Items.Add(NewContextMenuItem("Main.ResizeModel", "Misc/resize", WadToolCommandIds.ObjectResizeModel));
        menu.Items.Add(new Separator());
        menu.Items.Add(NewContextMenuItem("ObjectMenu.ChangeSlot", "General/Find-and-replace", WadToolCommandIds.ObjectChangeSlot));
        menu.Items.Add(NewContextMenuItem("ObjectMenu.DeleteObject", "General/trash", WadToolCommandIds.ObjectDelete));
        return menu;
    }

    private MenuItem NewContextMenuItem(string textKey, string iconId, string commandId)
        => new() { Header = AppLocalization.Instance["WadTool." + textKey], Icon = new Image { Source = IconSources.LoadLive(iconId) }, Command = Commands[commandId] };

    // A new empty wad becomes the destination at the start when the options ask for one; it has no file, so it starts unsaved.
    private void ShowInitialState()
    {
        if (_configuration.Tool_MakeEmptyWadAtStartup)
            _files.CreateUntitled(TRVersion.Game.TR4);

        _panel3D.AnimatePreview = _configuration.RenderingItem_Animate;

        ShowDestinationTree();
        ShowSourceTree();
        ShowMainSelection();
    }

    private void OnWadSessionChanged(WadSessionChangedMessage message)
    {
        if (message.Area == WadArea.Destination)
        {
            ShowDestination();
            UpdateSaveUI(message.Current is { } current && WadDocumentState.Of(current).HasUnsavedChanges);
        }
        else
        {
            ShowSource();
        }
    }

    private void OnWadChanged(WadChangedMessage message)
    {
        if (message.Session == _workspace.Destination)
            ShowDestination();
        else if (message.Session == _workspace.Source)
            ShowSource();
    }

    private void OnUnsavedChangesMarked(UnsavedChangesMarkedMessage message)
    {
        if (message.Session == _workspace.Destination)
            UpdateSaveUI(message.HasUnsavedChanges);
    }

    // The wad that is open is not offered in the list of the recent wads.
    private void ShowDestination()
    {
        RefreshRecentWadsList();
        ShowDestinationTree();
        ShowMainSelection();
        _panel3D.GarbageCollect();
    }

    private void ShowSource()
    {
        ShowSourceTree();
        ShowMainSelection();
        _panel3D.GarbageCollect();
    }

    private void ShowDestinationTree()
    {
        var wad = _workspace.Destination?.Wad;

        _treeDestWad.Wad = wad;
        _treeDestWad.UpdateContent();

        _panel3D.Invalidate();

        if (wad is not null)
        {
            _viewModel.Statistics = "Moveables: " + wad.Moveables.Count + " | " +
                                   "Statics: " + wad.Statics.Count + " | " +
                                   "Sprite sequences: " + wad.SpriteSequences.Count + " | " +
                                   "Textures: " + wad.MeshTexturesUnique.Count + " | " +
                                   "Texture infos: " + wad.MeshTexInfosUnique.Count;
        }
        else
        {
            _viewModel.Statistics = "";
        }
    }

    private void ShowSourceTree()
    {
        var wad = _workspace.Source?.Wad;
        var header = "Source";

        if (wad is not null)
            header += (String.IsNullOrEmpty(wad.FileName) ? " (Imported)" : " (" + Path.GetFileName(wad.FileName) + ")");

        _viewModel.SourceHeader = header;

        _treeSourceWad.Wad = wad;
        _treeSourceWad.UpdateContent();

        _panel3D.Invalidate();
    }

    private void ShowMainSelection()
    {
        var mainSelection = _workspace.MainSelection;
        if (mainSelection is null || _workspace.Get(mainSelection.Value.WadArea)?.Wad is not { } wad)
        {
            _objectView.ShowObject(null, null);

            butEditAnimations.Visibility = Visibility.Collapsed;
            butEditSkeleton.Visibility = Visibility.Collapsed;
            butEditStaticModel.Visibility = Visibility.Collapsed;
            butEditSpriteSequence.Visibility = Visibility.Collapsed;
        }
        else
        {
            _objectView.ShowObject(wad, wad.TryGet(mainSelection.Value.Id));

            // Update the toolbar below the rendering area
            butEditAnimations.Visibility = (mainSelection.Value.Id is WadMoveableId) ? Visibility.Visible : Visibility.Collapsed;
            butEditSkeleton.Visibility = (mainSelection.Value.Id is WadMoveableId) ? Visibility.Visible : Visibility.Collapsed;
            butEditStaticModel.Visibility = (mainSelection.Value.Id is WadStaticId) ? Visibility.Visible : Visibility.Collapsed;
            butEditSpriteSequence.Visibility = (mainSelection.Value.Id is WadSpriteSequenceId) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void ShowReferenceLevel()
    {
        if (_referenceLevel.Level is { } level)
        {
            lblRefLevel.IsEnabled = true;
            lblRefLevel.Opacity = 1.0;
            lblRefLevel.Content = Path.GetFileNameWithoutExtension(level.Settings.LevelFilePath);
        }
        else
        {
            lblRefLevel.IsEnabled = false;
            lblRefLevel.Opacity = 0.6;
            lblRefLevel.Content = "(project not loaded)";
        }
    }

    private void OnNotificationPosted(Notification notification)
        => PopUpInfo.Show(_popup, null, _panel3D, notification.Text, notification.Type);

    private void UpdateSaveUI(bool hasUnsavedChanges)
    {
        var title = "WadTool" + ViewportDevice.TitleSuffix;
        if (_workspace.Destination is { } destination)
        {
            var fileName = WadDocumentState.Of(destination).FileName;

            title += " - ";
            title += fileName ?? "Untitled";
            title += hasUnsavedChanges ? "*" : "";

            if (!hasUnsavedChanges)
                _treeDestWad.UpdateMetadata(); // Refresh timestamp
        }
        _viewModel.Title = title;
    }

    private void OnRecentFilesChanged(object? sender, EventArgs e)
        => RefreshRecentWadsList();

    private void RefreshRecentWadsList()
    {
        openRecentMenu.Items.Clear();

        // The loop works on a copy: a click loads a wad, which changes the list.
        foreach (var fileName in _settings.RecentFiles.ToList())
        {
            if (fileName == _workspace.Destination?.Wad.FileName)   // Skip currently loaded wad
                continue;

            if (!File.Exists(fileName)) // Skip nonexistent wads
                continue;

            var open = Commands.Create(WadToolCommandIds.FileOpenDestination, new OpenWadArguments(fileName));

            openRecentMenu.Items.Add(new MenuItem { Header = fileName.Replace("_", "__"), Command = open });
        }

        // Add "Clear recent files" option
        openRecentMenu.Items.Add(new Separator());
        openRecentMenu.Items.Add(new MenuItem { Header = AppLocalization.Instance["WadToolCommands.FileClearRecent"], Command = Commands[WadToolCommandIds.FileClearRecent] });

        // Disable menu item, if list is empty
        openRecentMenu.IsEnabled = openRecentMenu.Items.Count > 2;
    }

    /// <summary>
    /// Asks to save unsaved changes before an update closes WadTool.
    /// </summary>
    /// <returns><see langword="false"/> when the user keeps WadTool open.</returns>
    public bool ConfirmCloseForUpdate()
        => _shell.CanDiscardChanges();

    /// <summary>
    /// Closes the window for an update after <see cref="ConfirmCloseForUpdate"/>, without asking again.
    /// </summary>
    public void CloseForUpdate()
    {
        _closeConfirmed = true;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_closeConfirmed && !_shell.CanDiscardChanges())
        {
            e.Cancel = true;
            return;
        }

        // Raises the Closing event; WindowConfiguration's hook persists the window placement.
        base.OnClosing(e);

        if (!e.Cancel)
            _settings.Save();
    }

    protected override void OnClosed(EventArgs e)
    {
        _messenger.UnregisterAll(this);
        _notifications.Posted -= OnNotificationPosted;
        _settings.Store.Changed -= OnRecentFilesChanged;

        _popup?.Dispose();
        _panel3D?.Dispose();

        base.OnClosed(e);

        // The WPF Application uses ShutdownMode.OnExplicitShutdown (WPFInitializer), so closing
        // the main window does not end Application.Run on its own.
        System.Windows.Application.Current?.Shutdown();
    }
}
