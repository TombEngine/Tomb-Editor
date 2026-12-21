#nullable enable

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
using TombLib.Graphics;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF;
using TombLib.WPF.CustomControls;
using WadTool.Commands;
using WadTool.Controls;
using WadTool.Features.Main;
using WadTool.Notifications;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool;

/// <summary>
/// WPF shell with native object trees, SVG commands and a Direct3D preview surface.
/// </summary>
public partial class MainWindow : Window, IWadToolWindow
{
    private readonly MainWindowViewModel _viewModel;
    private readonly WadToolClass _tool;
    private readonly WadToolSettingsSession _settings;
    private readonly Configuration _configuration;
    private readonly NotificationService _notifications;
    private readonly WadToolShell _shell;
    private bool _closeConfirmed;

    private readonly PopUpInfo _popup = new PopUpInfo();

    private readonly PanelRenderingMainPreview _panel3D;
    private readonly WadTreeView _treeDestWad;
    private readonly WadTreeView _treeSourceWad;

    private readonly ContextMenu _contextMenuMoveableItem;
    private readonly ContextMenu _contextMenuStatics;


    public MainWindow(
        WadToolClass tool,
        WadToolSettingsSession settings,
        NotificationService notifications,
        WadToolShell shell,
        WadToolWindowSlot slot,
        WadToolCommandBindings commands,
        HostCommandTitles titles,
        ShortcutTexts shortcuts,
        IPreviewPanelFactory previewFactory,
        AgentSwitchViewModel agentSwitch,
        AgentStatusViewModel agentStatus)
    {
        _tool = tool;
        _settings = settings;
        _configuration = settings.Configuration;
        _notifications = notifications;
        _shell = shell;
        Commands = commands;
        Titles = titles;
        Shortcuts = shortcuts;
        AgentSwitch = agentSwitch;
        AgentStatus = agentStatus;
        slot.Window = this;

        InitializeComponent();
        _viewModel = new MainWindowViewModel();
        DataContext = _viewModel;

        // Only show debug menu when a debugger is attached.
        debugMenu.Visibility = Debugger.IsAttached ? Visibility.Visible : Visibility.Collapsed;

        _panel3D = previewFactory.Create(_configuration);
        panel3DHost.Child = _panel3D;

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

        _contextMenuMoveableItem = BuildMoveableContextMenu();
        _contextMenuStatics = BuildStaticsContextMenu();

        _tool.EditorEventRaised += Tool_EditorEventRaised;
        _notifications.Posted += OnNotificationPosted;

        Tool_EditorEventRaised(new InitEvent());

        // The key FormMain is kept so the window placement stored in existing user configs still applies.
        WindowConfiguration.ConfigureWindow(this, _configuration, key: "FormMain");

        // Try to load reference project on start-up, if specified in config
        if (!string.IsNullOrEmpty(_configuration.Tool_ReferenceProject) &&
            File.Exists(_configuration.Tool_ReferenceProject))
            WadActions.LoadReferenceLevel(tool, _configuration, this.GetWin32Window(), _configuration.Tool_ReferenceProject);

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
    void IWadToolWindow.SelectDestination(IReadOnlyList<IWadObjectId> ids)
        => _treeDestWad.Select(ids.ToList());

    /// <inheritdoc />
    void IWadToolWindow.ApplyOptions()
    {
        _panel3D.AnimatePreview = _configuration.RenderingItem_Animate;
        _panel3D.Invalidate();
    }

    /// <summary>Gets the commands that the menus, the toolbars and the context menus bind to.</summary>
    public WadToolCommandBindings Commands { get; }

    /// <summary>Gets the titles that the commands have now, which the menus show as <c>Titles[edit.undo]</c>.</summary>
    public HostCommandTitles Titles { get; }

    /// <summary>Gets the shortcuts that the menus show.</summary>
    public ShortcutTexts Shortcuts { get; }

    /// <summary>Gets the master switch of the agents of WadTool for the Tools menu.</summary>
    public AgentSwitchViewModel AgentSwitch { get; }

    /// <summary>Gets the indicator that shows a connected agent and stops it.</summary>
    public AgentStatusViewModel AgentStatus { get; }

    private class InitEvent : IEditorEvent { };

    private ContextMenu BuildMoveableContextMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(NewContextMenuItem("Edit animations...", "Misc/animations", WadToolCommandIds.ObjectEdit));
        menu.Items.Add(NewContextMenuItem("Edit skeleton...", "Misc/skeleton", WadToolCommandIds.ObjectEditSkeleton));
        menu.Items.Add(NewContextMenuItem("Edit meshes...", "Misc/wireframe", WadToolCommandIds.ToolsMeshEditor));
        menu.Items.Add(NewContextMenuItem("Edit properties...", "Misc/properties_16xLG", WadToolCommandIds.ObjectEditProperties));
        menu.Items.Add(new Separator());
        menu.Items.Add(NewContextMenuItem("Change slot...", "General/Find-and-replace", WadToolCommandIds.ObjectChangeSlot));
        menu.Items.Add(NewContextMenuItem("Delete object", "General/trash", WadToolCommandIds.ObjectDelete));
        return menu;
    }

    private ContextMenu BuildStaticsContextMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(NewContextMenuItem("Edit object...", "General/edit", WadToolCommandIds.ObjectEdit));
        menu.Items.Add(NewContextMenuItem("Edit mesh...", "Misc/wireframe", WadToolCommandIds.ToolsMeshEditor));
        menu.Items.Add(NewContextMenuItem("Edit properties...", "Misc/properties_16xLG", WadToolCommandIds.ObjectEditProperties));
        menu.Items.Add(new Separator());
        menu.Items.Add(NewContextMenuItem("Change slot...", "General/Find-and-replace", WadToolCommandIds.ObjectChangeSlot));
        menu.Items.Add(NewContextMenuItem("Delete object", "General/trash", WadToolCommandIds.ObjectDelete));
        return menu;
    }

    private MenuItem NewContextMenuItem(string text, string iconId, string commandId)
        => new() { Header = text, Icon = new Image { Source = IconSources.LoadLive(iconId) }, Command = Commands[commandId] };

    private void Tool_EditorEventRaised(IEditorEvent obj)
    {
        if (obj is InitEvent)
        {
            // At startup initialize a new Wad2
            if (_configuration.Tool_MakeEmptyWadAtStartup)
            {
                _tool.DestinationWad = new Wad2 { GameVersion = TRVersion.Game.TR4 };
                _tool.RaiseEvent(new WadToolClass.DestinationWadChangedEvent());
            }

            _panel3D.AnimatePreview = _configuration.RenderingItem_Animate;
        }

        // The wad that is open is not offered in the list of the recent wads.
        if (obj is WadToolClass.DestinationWadChangedEvent)
            RefreshRecentWadsList();

        if (obj is WadToolClass.DestinationWadChangedEvent || obj is InitEvent)
        {
            _treeDestWad.Wad = _tool.DestinationWad;
            _treeDestWad.UpdateContent();

            _panel3D.Invalidate();

            bool isWadLoaded = _tool.DestinationWad is not null;
            if (isWadLoaded)
            {
                _viewModel.Statistics = "Moveables: " + _tool.DestinationWad.Moveables.Count + " | " +
                                       "Statics: " + _tool.DestinationWad.Statics.Count + " | " +
                                       "Sprite sequences: " + _tool.DestinationWad.SpriteSequences.Count + " | " +
                                       "Textures: " + _tool.DestinationWad.MeshTexturesUnique.Count + " | " +
                                       "Texture infos: " + _tool.DestinationWad.MeshTexInfosUnique.Count;
            }
            else
            {
                _viewModel.Statistics = "";
            }

        }

        if (obj is WadToolClass.SourceWadChangedEvent || obj is InitEvent)
        {
            var header = "Source";
            if (_tool?.SourceWad is not null)
                header += (String.IsNullOrEmpty(_tool.SourceWad.FileName) ? " (Imported)" : " (" + Path.GetFileName(_tool.SourceWad.FileName) + ")");
            _viewModel.SourceHeader = header;

            _treeSourceWad.Wad = _tool.SourceWad;
            _treeSourceWad.UpdateContent();

            _panel3D.Invalidate();
        }

        if (obj is WadToolClass.MainSelectionChangedEvent ||
            obj is WadToolClass.DestinationWadChangedEvent ||
            obj is WadToolClass.SourceWadChangedEvent ||
            obj is InitEvent)
        {
            var mainSelection = _tool.MainSelection;
            if (mainSelection is null)
            {
                _panel3D.CurrentObject = null;

                butEditAnimations.Visibility = Visibility.Collapsed;
                butEditSkeleton.Visibility = Visibility.Collapsed;
                butEditStaticModel.Visibility = Visibility.Collapsed;
                butEditSpriteSequence.Visibility = Visibility.Collapsed;
            }
            else
            {
                Wad2 wad = _tool.GetWad(mainSelection.Value.WadArea);

                // Display the object (or set it to Lara's skin instead if it's Lara)
                if (mainSelection.Value.Id is WadMoveableId)
                {
                    var skin = wad.TryGet(new WadMoveableId(TrCatalog.GetMoveableSkin(wad.GameVersion, ((WadMoveableId)mainSelection.Value.Id).TypeId)));
                    var msh = wad.TryGet(mainSelection.Value.Id);
                    if (skin is not null && skin != msh)
                        _panel3D.CurrentObject = (msh as WadMoveable)?.ReplaceDummyMeshes((WadMoveable)skin);
                    else
                        _panel3D.CurrentObject = msh;
                }
                else
                    _panel3D.CurrentObject = wad.TryGet(mainSelection.Value.Id);

                // Update the toolbar below the rendering area
                butEditAnimations.Visibility = (mainSelection.Value.Id is WadMoveableId) ? Visibility.Visible : Visibility.Collapsed;
                butEditSkeleton.Visibility = (mainSelection.Value.Id is WadMoveableId) ? Visibility.Visible : Visibility.Collapsed;
                butEditStaticModel.Visibility = (mainSelection.Value.Id is WadStaticId) ? Visibility.Visible : Visibility.Collapsed;
                butEditSpriteSequence.Visibility = (mainSelection.Value.Id is WadSpriteSequenceId) ? Visibility.Visible : Visibility.Collapsed;

                _panel3D.ResetCamera();
                _panel3D.Invalidate();
            }

            _panel3D.Invalidate();
        }

        if (obj is WadToolClass.ReferenceLevelChangedEvent)
        {
            if (_tool.ReferenceLevel is not null)
            {
                lblRefLevel.IsEnabled = true;
                lblRefLevel.Opacity = 1.0;
                lblRefLevel.Content = Path.GetFileNameWithoutExtension(_tool.ReferenceLevel.Settings.LevelFilePath);
            }
            else
            {
                lblRefLevel.IsEnabled = false;
                lblRefLevel.Opacity = 0.6;
                lblRefLevel.Content = "(project not loaded)";
            }
        }

        if (obj is WadToolClass.UnsavedChangesEvent)
            UpdateSaveUI(((WadToolClass.UnsavedChangesEvent)obj).UnsavedChanges);

        if (obj is WadToolClass.SourceWadChangedEvent ||
            obj is WadToolClass.DestinationWadChangedEvent)
            _panel3D.GarbageCollect();
    }

    private void OnNotificationPosted(Notification notification)
        => PopUpInfo.Show(_popup, null, _panel3D, notification.Text, notification.Type);

    private void UpdateSaveUI(bool hasUnsavedChanges)
    {
        var title = "WadTool";
        if (_tool?.DestinationWad is not null)
        {
            var newOrImported = String.IsNullOrEmpty(_tool.DestinationWad.FileName);

            title += " - ";
            title += newOrImported ? "Untitled" : _tool.DestinationWad.FileName;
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
            if (fileName == _tool.DestinationWad?.FileName)   // Skip currently loaded wad
                continue;

            if (!File.Exists(fileName)) // Skip nonexistent wads
                continue;

            var open = Commands.Create(WadToolCommandIds.FileOpenDestination, new OpenWadArguments(fileName));

            openRecentMenu.Items.Add(new MenuItem { Header = fileName.Replace("_", "__"), Command = open });
        }

        // Add "Clear recent files" option
        openRecentMenu.Items.Add(new Separator());
        openRecentMenu.Items.Add(new MenuItem { Header = "Clear recent file list", Command = Commands[WadToolCommandIds.FileClearRecent] });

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
        _tool.EditorEventRaised -= Tool_EditorEventRaised;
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
