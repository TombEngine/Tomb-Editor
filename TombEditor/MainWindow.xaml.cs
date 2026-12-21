#nullable enable

using AvalonDock.Core;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using TombLib.WPF.Dialogs;
using PopUpInfo = TombLib.WPF.PopUpInfo;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TombEditor.Commands;
using TombEditor.Controls.Panel3D;
using TombEditor.Features.CommandPalette;
using TombEditor.Features.DockableViews;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Features.Panel3D.ToolPalette;
using TombEditor.Features.Updates;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombEditor;

public partial class MainWindow : Window
{

    private readonly Editor _editor;
    private readonly Panel3D _panel3D;
    private readonly FloatingToolbox _toolPalette;
    private readonly ToolboxView _toolPaletteView;
    private readonly CommandStateRelay _stateRelay;
    private readonly LegacyCommandStates _commandStates;
    private readonly FloatingToolbox _objectBrushToolbox;
    private readonly ObjectBrushToolboxView _objectBrushView;

    // Floating info/warning/error popup that animates in at the bottom-right of the 3D viewport.
    private readonly PopUpInfo _popup = new();

    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;
    private readonly INotificationService _notifications;

    private readonly CommandPaletteLauncher _commandPalette;
    private readonly CommandPaletteBar _commandPaletteBar;

    // XML snapshot of the dock layout as declared in MainWindow.xaml, captured the
    // first time the window finishes loading. Switching to "Default" deserializes
    // this back so the user can always recover the baseline arrangement.
    private string _defaultDockState = string.Empty;

    private bool _sessionEnding;
    private bool _closeConfirmed;

    // Height of an anchorable caption, and the sizes of an auto-hide flyout that has none of its own yet.
    private const double DockCaptionHeight = 25.0;
    private const double DefaultFlyoutWidth = 286.0;
    private const double DefaultFlyoutHeight = 226.0;
    private const double MinFlyoutMinimum = 150.0;
    private const double MaxFlyoutMinimum = 480.0;

    // Smallest size each pane asked for while it was docked, by ContentId.
    private readonly Dictionary<string, Size> _flyoutMinimums = [];
    private readonly DockFlyoutSizingAttachment _flyoutSizing;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class, with the rendering device of the editor.
    /// </summary>
    /// <param name="editor">The editor that the window shows.</param>
    public MainWindow(Editor editor)
        : this(editor, initializeViewports: true) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    /// <param name="editor">The editor that the window shows.</param>
    /// <param name="initializeViewports">
    /// Set to <see langword="false"/> to construct the window without allocating graphics resources.
    /// </param>
    internal MainWindow(Editor editor, bool initializeViewports)
    {
        _editor = editor;
        _messageService = ServiceLocator.ResolveService<IMessageService>();
        _localizationService = ServiceLocator.ResolveService<ILocalizationService>();
        _notifications = ServiceLocator.ResolveService<INotificationService>();

        // The menu and the buttons run commands through the host, so a failure of one reaches the user from the first click, not only once the keys are loaded.
        _ = ServiceLocator.ResolveService<CommandFailureReporter>();

        _commandPalette = ServiceLocator.ResolveService<CommandPaletteLauncher>();
        _commandPaletteBar = new CommandPaletteBar(ServiceLocator.ResolveService<ShortcutTexts>(), HostedCommands.GetCommand(CommandPaletteCommand.Name, editor), _localizationService);

        _commandStates = ServiceLocator.ResolveService<LegacyCommandStates>();
        _stateRelay = ServiceLocator.ResolveService<CommandStateRelay>();
        _stateRelay.Attach(editor);
        Closed += (_, _) =>
        {
            _stateRelay.Detach();
            _commandStates.PanelShown = null;
            _commandPalette.Detach();
            _commandPaletteBar.Dispose();
        };

        InitializeComponent();
        AttachAgents();

        // The box at the right end of the menu bar opens the palette and shows the key of the command, which follows a rebinding. It docks before the menu, which fills the rest of the row.
        DockPanel.SetDock(_commandPaletteBar.Box, Dock.Right);
        menuRow.Children.Insert(0, _commandPaletteBar.Box);

        // A floating toolbox saved on a monitor that is gone (or a new layout from another monitor setup) comes back on screen.
        FloatingWindowRescuer.Attach(dockManager);
        FloatingWindowRescuer.Attach(editorDockManager);

        // A pane that is collapsed to the side bar opens at the size it had while docked; one with no size opens at the default, and no smaller than its content asks for.
        _flyoutSizing = DockFlyoutSizing.Attach(
            dockManager,
            new DockFlyoutSizing.Defaults(MinFlyoutMinimum, DefaultFlyoutWidth, MinFlyoutMinimum, DefaultFlyoutHeight),
            anchorable => _flyoutMinimums.TryGetValue(anchorable.ContentId, out var known) ? new DockFlyoutSizing.Override(MinimumWidth: known.Width, MinimumHeight: known.Height) : null);

        // After a docking splitter drag, stale pixels can remain around the hosted 3D view; repaint once the layout settles.
        var redrawTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        redrawTimer.Tick += (_, _) =>
        {
            redrawTimer.Stop();
            this.RedrawSurface();
        };
        editorAreaHost.SizeChanged += (_, _) =>
        {
            redrawTimer.Stop();
            redrawTimer.Start();
        };
        InitializeShell();
        triggerListView.TitleChanged += (_, _) => UpdateTriggerListTitle();
        texturePanelView.ActivationRequested += (_, _) => ActivatePanel("texturePanel");
        itemBrowserView.ActivationRequested += (_, _) => ActivatePanel("itemBrowser");
        importedGeometryBrowserView.ActivationRequested += (_, _) => ActivatePanel("importedGeometryBrowser");
        SettingsWindowPlacementStore.Remember(this, _editor.Settings, UiStateSettings.MainWindow);

        _panel3D = new Panel3D(ServiceLocator.ResolveService<ILevelSessionHost>());

        if (initializeViewports)
            _panel3D.InitializeRendering();

        panel3DHost.Child = _panel3D;

        if (initializeViewports)
        {
            importedGeometryBrowserView.InitializeRendering();
            itemBrowserView.InitializeRendering();
        }

        contentBrowserView.AttachToEditor(_editor, data => _panel3D.DoDragDrop(data, TransferEffects.Copy));

        _toolPaletteView = new ToolboxView();
        _objectBrushView = new ObjectBrushToolboxView();
        _toolPalette = new FloatingToolbox(panel3DHost, _toolPaletteView, allowScrolling: false) { IsShown = true };
        _objectBrushToolbox = new FloatingToolbox(panel3DHost, _objectBrushView, horizontalGrip: false);

        _editor.EditorEventRaised += OnEditorEventRaised;
        Application.Current.SessionEnding += (_, _) => _sessionEnding = true;

        // Route the hotkeys: the key router takes the key presses of this window and of the floating dock windows, also the ones of the hosted Panel3D, which raises them as WPF key events.
        // The floating toolboxes are popups with no parent, and a key event stops at the root of a popup, so each root is a scope of its own.
        FrameworkElement[] toolboxScopes = [.. new[] { _toolPalette, _objectBrushToolbox }.Select(static toolbox => toolbox.Child).OfType<FrameworkElement>()];

        if (ServiceLocator.Current is { } services)
            _ = TombEditorKeys.StartAsync(services, this, toolboxScopes, dockManager, editorDockManager);

        // Apply the current configuration to the freshly-created Panel3D so toolbar toggles
        // (DrawAllRooms, DrawPortals, etc.) reflect the persisted state on first paint.
        ApplyConfigurationToPanel3D(_editor.Configuration);

        flybyTimelineView.Initialize();
        ApplyFlybyTimelineVisibility();

        // Raise InitEvent now that all child views/panels have
        // subscribed, so they can pull initial state (depth bar bounds, toolbar checked
        // states, browser content, etc.). Without this the WPF shell skips InitEvent
        // entirely and several views never finish wiring up.
        _editor.RaiseEvent(new Editor.InitEvent());

        // The check marks of the Window menu read the panels, which exist now.
        _commandStates.PanelShown = IsPanelShown;
        _stateRelay.NotifyPanelsChanged();

        // Capture the XAML-declared dock arrangement as the "Default" layout, then
        // restore the user's previously-selected custom layout (if any). Loaded fires
        // once the visual tree is realized, which is when AvalonDock's layout root
        // is in its initial state.
        Loaded += OnLoaded;
        ContentRendered += OnContentRendered;
    }

    // The switch of the agents in the Tools menu and the indicator of a connected agent follow the agent settings of the suite. A window that is made without the services of the
    // program has neither.
    private void AttachAgents()
    {
        if (ServiceLocator.GetService<AgentSwitchViewModel>() is { } agentSwitch)
        {
            agentSwitchMenu.DataContext = agentSwitch;
            agentSetupMenu.DataContext = agentSwitch;
        }
        else
        {
            agentMenuSeparator.Visibility = Visibility.Collapsed;
            agentSwitchMenu.Visibility = Visibility.Collapsed;
            agentSetupMenu.Visibility = Visibility.Collapsed;
        }

        if (ServiceLocator.GetService<AgentStatusViewModel>() is { } agentStatus)
            agentStatusIndicator.DataContext = agentStatus;
        else
            agentStatusIndicator.Visibility = Visibility.Collapsed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        // The palette is centered on the window, just below the menu row.
        _commandPalette.Attach(this, () => menuRow.ActualHeight);

        _defaultDockState = SerializeDockState();

        var activeName = _editor.Configuration.Window_ActiveLayoutName;
        if (string.IsNullOrEmpty(activeName))
        {
            // No custom layout: restore the dock state the previous session ended with.
            if (!string.IsNullOrEmpty(_editor.Configuration.Window_Layout.AvalonDockState))
                LoadDockState(_editor.Configuration.Window_Layout.AvalonDockState);

            return;
        }

        var active = _editor.Configuration.Window_CustomLayouts.FirstOrDefault(l => l.Name == activeName);
        if (active is not null && !string.IsNullOrEmpty(active.AvalonDockState))
            LoadDockState(active.AvalonDockState);

        // Toolbox positions are applied in OnContentRendered, once Panel3D actually has its size.
    }

    private void OnContentRendered(object sender, System.EventArgs e)
    {
        ContentRendered -= OnContentRendered;
        ScheduleDockMinimums();

        ApplyToolboxPositionsFrom(ActiveLayout());

        // Once the window is up and idle: an install of the old installer is offered for removal, once.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => _ = OldInstallActions.OfferRemovalAsync(this.GetWin32Window())));
    }

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        OnEditorEventForFloatingToolboxes(obj);

        if (obj is Editor.DefaultControlActivationEvent activation)
            ActivateSearch(activation.ContainerName);

        if (obj is Editor.CommandPaletteRequestedEvent)
            _commandPalette.Show();

        // Suspend/resume Panel3D painting around geometry rebuilds (e.g. SmartBuildGeometry while
        // dragging geometry, and geometry undo). Mirrors MainView's Suspend/ResumeRenderingEvent
        // handling - without it the panel keeps painting half-rebuilt geometry on the shared D3D
        // immediate context, which shows up as the 3D view fragmenting into horizontal stripes.
        if (obj is Editor.SuspendRenderingEvent)
            _panel3D.AllowRendering = false;
        else if (obj is Editor.ResumeRenderingEvent)
            _panel3D.AllowRendering = true;

        // Toolbar toggle commands flip a flag on Editor.Configuration and then raise
        // ConfigurationChangedEvent (see CommandHandler entries like "DrawAllRooms"). Mirror
        // MainView.RefreshControls(...) so the hosted Panel3D actually picks up the change.
        if (obj is Editor.ConfigurationChangedEvent || obj is Editor.InitEvent)
        {
            ApplyConfigurationToPanel3D(_editor.Configuration);
            ApplyFlybyTimelineVisibility();
        }

        // Keep the window title in sync with the open level + dirty state
        // ("Tomb Editor <ver> - <level name>[*]"). The custom window chrome's
        // title bar TextBlock binds to Window.Title, so updating it is enough.
        if (obj is Editor.LevelFileNameChangedEvent
            or Editor.HasUnsavedChangesChangedEvent
            or Editor.LevelChangedEvent
            or Editor.InitEvent)
        {
            UpdateWindowTitle();
        }

        // Floating info/warning/error popup over the 3D viewport. Unless forced,
        // the toast is suppressed while another window is active; messages are dismissed when the level changes.
        if (obj is Editor.MessageEvent message)
        {
            // The 3D view is hidden while the 2D map is shown; both occupy the same area, so anchor the toast to the visible one.
            void ShowToast()
            {
                FrameworkElement toastAnchor = _editor.Mode == EditorMode.Map2D ? panel2DMap : _panel3D;
                PopUpInfo.Show(_popup, message.ForceInMainWindow ? null : this.GetWin32Window(), toastAnchor, message.Message, message.Type);
            }

            // Right after switching to the 2D map it is not laid out yet and the toast is sized from its anchor, so wait for the layout.
            if (_editor.Mode == EditorMode.Map2D && panel2DMap.ActualWidth <= 0.0)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ShowToast));
            else
                ShowToast();
        }

        if (obj is Editor.AutosaveEvent { Exception: not null } autosave)
        {
            _notifications.Notify("Autosave failed. Error: " + autosave.Exception.Message +
                                  "\nRestart Tomb Editor and continue from last valid version.", PopupType.Warning);
        }

        if (obj is Editor.LevelChangedEvent)
            _popup.Hide();

        if (obj is Editor.ToolWindowToggleEvent { Name: "ToolPalette" })
            ToggleToolPalette();
        else if (obj is Editor.ToolWindowToggleEvent toggle)
            ToggleAnchorable(ContentIdForPanelName(toggle.Name));

        // Bring the 3D view or the 2D map forward inside the nested editor dock when the mode switches.
        // They live in their own DockingManager under the shared toolbar, so the user can tab them or
        // split them side by side while the toolbar and statistics bar above stay a single instance.
        if (obj is Editor.ModeChangedEvent)
        {
            // Re-activating an already-active document still costs a full AvalonDock layout pass
            // (~350ms on a mid-size level), so skip it when switching between 3D-based modes
            // (Geometry/FaceEdit/Lighting/ObjectPlacement all share the 3D view document).
            if (_editor.Mode == EditorMode.Map2D)
            {
                if (!view2DDocument.IsActive)
                    view2DDocument.IsActive = true;
            }
            else if (!view3DDocument.IsActive)
            {
                view3DDocument.IsActive = true;
            }
        }

        if (obj is Editor.SwitchLayoutEvent layoutEvent)
            ApplyLayoutByIndex(layoutEvent.LayoutIndex);

        // Quit editor (File > Quit, Alt+F4 command).
        if (obj is Editor.EditorQuitEvent)
            Close();
    }

    private static readonly string ProductVersion =
        FileVersionInfo.GetVersionInfo(typeof(MainWindow).Assembly.Location).ProductVersion ?? string.Empty;

    private void UpdateWindowTitle()
    {
        var level = _editor.Level;
        string levelName = level is null || string.IsNullOrEmpty(level.Settings.LevelFilePath)
            ? "Untitled"
            : PathC.GetFileNameWithoutExtensionTry(level.Settings.LevelFilePath);

        Title = "Tomb Editor " + ProductVersion + " - " + levelName + (_editor.HasUnsavedChanges ? "*" : "");
    }

    private void OnEditorEventForFloatingToolboxes(IEditorEvent obj)
    {
        if (obj is not (Editor.ToolChangedEvent or Editor.ModeChangedEvent or Editor.InitEvent))
            return;

        bool showBrush = _editor.Mode == EditorMode.ObjectPlacement;

        if (showBrush && !_objectBrushToolbox.IsShown)
        {
            var position = ActiveLayout().ObjectBrushToolboxPosition;
            _objectBrushToolbox.Position = new Point(position.X, position.Y);
        }
        else if (!showBrush && _objectBrushToolbox.IsShown)
        {
            ActiveLayout().ObjectBrushToolboxPosition = new System.Drawing.Point((int)_objectBrushToolbox.Position.X, (int)_objectBrushToolbox.Position.Y);
        }

        _objectBrushToolbox.IsShown = showBrush;
    }

    private void ApplyConfigurationToPanel3D(Configuration settings)
    {
        // Clear stale selection when the kind of object the user has selected becomes hidden,
        // otherwise the gizmo would float over nothing - same defensive logic MainView uses.
        if (!settings.Rendering3D_ShowStatics && _panel3D.ShowStatics && _editor.SelectedObject is StaticInstance)
            _editor.SelectedObject = null;
        if (!settings.Rendering3D_ShowMoveables && _panel3D.ShowMoveables && _editor.SelectedObject is MoveableInstance)
            _editor.SelectedObject = null;
        if ((!settings.Rendering3D_ShowImportedGeometry && _panel3D.ShowImportedGeometry)
            || (!settings.Rendering3D_DisablePickingForImportedGeometry && _panel3D.DisablePickingForImportedGeometry))
        {
            if (_editor.SelectedObject is ImportedGeometryInstance)
                _editor.SelectedObject = null;
        }
        if (!settings.Rendering3D_ShowGhostBlocks && _panel3D.ShowGhostBlocks && _editor.SelectedObject is GhostBlockInstance)
            _editor.SelectedObject = null;
        if (!settings.Rendering3D_ShowVolumes && _panel3D.ShowVolumes && _editor.SelectedObject is VolumeInstance)
            _editor.SelectedObject = null;
        if (!settings.Rendering3D_ShowOtherObjects && _panel3D.ShowOtherObjects)
        {
            if (_editor.SelectedObject is LightInstance
                or CameraInstance
                or FlybyCameraInstance
                or SinkInstance
                or SoundSourceInstance)
            {
                _editor.SelectedObject = null;
            }
        }

        _panel3D.ShowPortals = settings.Rendering3D_ShowPortals;
        _panel3D.ShowHorizon = settings.Rendering3D_ShowHorizon;
        _panel3D.ShowAllRooms = settings.Rendering3D_ShowAllRooms;
        _panel3D.ShowRoomNames = settings.Rendering3D_ShowRoomNames;
        _panel3D.ShowCardinalDirections = settings.Rendering3D_ShowCardinalDirections;
        _panel3D.ShowIllegalSlopes = settings.Rendering3D_ShowIllegalSlopes;
        _panel3D.ShowSeamCracks = settings.Rendering3D_ShowSeamCracks;
        _panel3D.ShowMoveables = settings.Rendering3D_ShowMoveables;
        _panel3D.ShowStatics = settings.Rendering3D_ShowStatics;
        _panel3D.ShowImportedGeometry = settings.Rendering3D_ShowImportedGeometry;
        _panel3D.ShowGhostBlocks = settings.Rendering3D_ShowGhostBlocks;
        _panel3D.ShowOtherObjects = settings.Rendering3D_ShowOtherObjects;
        _panel3D.ShowVolumes = settings.Rendering3D_ShowVolumes;
        _panel3D.ShowBoundingBoxes = settings.Rendering3D_ShowBoundingBoxes;
        _panel3D.ShowSlideDirections = settings.Rendering3D_ShowSlideDirections;
        _panel3D.ShowExtraBlendingModes = settings.Rendering3D_ShowExtraBlendingModes;
        _panel3D.HideTransparentFaces = settings.Rendering3D_HideTransparentFaces;
        _panel3D.BilinearFilter = settings.Rendering3D_BilinearFilter;
        _panel3D.DisablePickingForImportedGeometry = settings.Rendering3D_DisablePickingForImportedGeometry;
        _panel3D.DisablePickingForHiddenRooms = settings.Rendering3D_DisablePickingForHiddenRooms;
        _panel3D.ShowLightMeshes = settings.Rendering3D_ShowLightRadius;
        _panel3D.ShowLightingWhiteTextureOnly = settings.Rendering3D_ShowLightingWhiteTextureOnly;
        _panel3D.ShowRealTintForObjects = settings.Rendering3D_ShowRealTintForObjects;

        _panel3D.Invalidate();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);

        // Ask to save unsaved changes before quitting (not when Windows is ending the session).
        // Window state is saved in OnClosed, so a cancelled close saves nothing.
        if (!_sessionEnding && !_closeConfirmed && !EditorActions.ContinueOnFileDrop(this.GetWin32Window(), "Exit"))
            e.Cancel = true;
    }

    /// <summary>
    /// Asks to save unsaved changes before an update closes Tomb Editor.
    /// </summary>
    /// <returns><see langword="false"/> when the user keeps Tomb Editor open.</returns>
    public bool ConfirmCloseForUpdate()
        => EditorActions.ContinueOnFileDrop(this.GetWin32Window(), "Update");

    /// <summary>
    /// Closes the window for an update after <see cref="ConfirmCloseForUpdate"/>, without asking again.
    /// </summary>
    public void CloseForUpdate()
    {
        _closeConfirmed = true;
        Close();
    }

    protected override void OnClosed(System.EventArgs e)
    {
        // Snapshot the user's tweaks (dock layout + floating toolbox positions) into the active
        // layout before disposing the toolboxes, so they survive restart.
        SaveCurrentStateToActiveLayout();

        _flyoutSizing.Dispose();
        _editor.EditorEventRaised -= OnEditorEventRaised;

        // Each migrated WPF view subscribes to Editor.EditorEventRaised in its constructor;
        // Cleanup() unsubscribes and releases ViewModels. Without this the Editor leaks event
        // handlers across MainWindow lifetimes (and ViewModels go on receiving events).
        roomsView?.Cleanup();
        roomOptionsView?.Cleanup();
        sectorOptionsView?.Cleanup();
        lightingView?.Cleanup();
        paletteView?.Cleanup();
        triggerListView?.Cleanup();
        objectListView?.Cleanup();
        itemPropertiesView?.Cleanup();
        importedGeometryBrowserView?.Cleanup();
        itemBrowserView?.Cleanup();
        texturePanelView?.Cleanup();
        contentBrowserView?.Cleanup();
        flybyTimelineView?.Cleanup();
        statisticsBarView?.Cleanup();
        statusBarView?.Cleanup();
        panel2DMap?.Dispose();
        _popup?.Dispose();
        _toolPaletteView.Cleanup();
        _objectBrushView.Cleanup();
        _toolPalette.Dispose();
        _objectBrushToolbox.Dispose();
        _panel3D?.Dispose();

        base.OnClosed(e);

        // The WPF Application is created with ShutdownMode.OnExplicitShutdown (WPFInitializer), so
        // closing the main window does NOT end Application.Run on its own. Shut the app down explicitly;
        // Program.Main then saves the settings and force-terminates to kill the native rendering thread.
        System.Windows.Application.Current?.Shutdown();
    }

    #region Tool window toggle

    // ToggleToolWindow(name) -> the AvalonDock ContentId is the panel name with a lowercased
    // first letter ("TexturePanel" -> "texturePanel"). Keep the LayoutAnchorable ContentIds in
    // XAML consistent with the names raised in Command.cs.
    private static string ContentIdForPanelName(string panelName)
    {
        if (string.IsNullOrEmpty(panelName))
            return string.Empty;
        return char.ToLowerInvariant(panelName[0]) + panelName.Substring(1);
    }

    private void ToggleAnchorable(string contentId)
    {
        if (string.IsNullOrEmpty(contentId))
            return;
        if (FindAnchorable(contentId) is { } anchorable)
        {
            if (anchorable.IsHidden)
            {
                DockMinimums.Clear(dockManager);
                anchorable.Show();

                // A pane that last floated on a monitor that is gone would show up off screen.
                FloatingWindowRescuer.RescueAll(dockManager);
            }
            else
            {
                anchorable.Hide();
            }

            ScheduleDockMinimums();
        }
        else if (contentId == "itemProperties")
        {
            // Layouts saved by builds that predate this panel do not contain the anchorable
            // (OnLayoutSerializationCallback re-attaches by ContentId, so the XAML-declared one
            // is dropped on layout load). Recreate it docked left, like ApplyFlybyTimelineVisibility.
            new LayoutAnchorable
            {
                ContentId = "itemProperties",
                CanClose = false,
                Title = "Item properties",
                IconSource = TombLib.Icons.IconSources.LoadLive("General/edit"),
                Content = itemPropertiesView,
            }.AddToLayout(dockManager, AnchorableShowStrategy.Left | AnchorableShowStrategy.Most);
            ScheduleDockMinimums();
        }
    }

    /// <summary>
    /// Floats the 3D or 2D editor document into its own window. Docked, the document has no tab, so this
    /// command is how it is pulled out. Drag the tab in the floating window to dock it again.
    /// </summary>
    public void PopOutEditorDocument(string contentId)
    {
        var document = editorDockManager.Layout.Descendents().OfType<LayoutDocument>().FirstOrDefault(d => d.ContentId == contentId);
        if (document is null || document.IsFloating || !document.CanFloat)
            return;

        editorDockManager.CreateFloatingWindow(document, false)?.Show();
    }

    private LayoutAnchorable FindAnchorable(string contentId)
        => dockManager.Layout.Descendents().OfType<LayoutAnchorable>().FirstOrDefault(a => a.ContentId == contentId);

    /// <summary>
    /// Sets each pane's minimum size from the size its content asks for, so splitters cannot shrink a dock
    /// below its content. AvalonDock does not write minimum sizes into saved layouts, so this runs after every load.
    /// </summary>
    private void ScheduleDockMinimums() => Dispatcher.BeginInvoke(new Action(ApplyDockMinimums), DispatcherPriority.ContextIdle);

    private void ApplyDockMinimums()
    {
        DockMinimums.Apply(dockManager);

        // Remember what each pane asks for: once it is auto-hidden its content is not measured any more.
        foreach (var anchorable in dockManager.Layout.Descendents().OfType<LayoutAnchorablePane>().SelectMany(pane => pane.Children.OfType<LayoutAnchorable>()))
        {
            if (anchorable.Content is FrameworkElement view && HasDesiredSize(view))
                _flyoutMinimums[anchorable.ContentId] = GetFlyoutMinimum(view);
        }

        _flyoutSizing.Refresh();

        // Floating windows of a restored layout exist by now.
        FloatingWindowRescuer.RescueAll(dockManager);
        FloatingWindowRescuer.RescueAll(editorDockManager);
    }

    private static bool HasDesiredSize(FrameworkElement view)
        => view.DesiredSize.Width > 0 || view.DesiredSize.Height > 0;

    // A content that asks for a lot (a list with auto-sized columns) must not make the flyout unusable, and one
    // that asks for almost nothing must not make it a sliver.
    private static Size GetFlyoutMinimum(FrameworkElement view)
        => new(
            Math.Clamp(Math.Ceiling(view.DesiredSize.Width), MinFlyoutMinimum, MaxFlyoutMinimum),
            Math.Clamp(Math.Ceiling(view.DesiredSize.Height) + DockCaptionHeight, MinFlyoutMinimum, MaxFlyoutMinimum));

    private void ApplyFlybyTimelineVisibility()
    {
        bool shouldBeVisible = _editor.Configuration.Window_Layout.ShowFlybyTimeline;

        // Resolve by ContentId instead of the flybyTimelineAnchorable field: LoadDockState
        // replaces the whole layout tree, so after a layout switch/reset the XAML field points
        // at a detached instance whose Show()/Hide() no longer affect the visible layout.
        var anchorable = FindAnchorable("flybyTimeline");

        // Layouts serialized by builds where the timeline did not exist (or got dropped during
        // deserialization) do not contain the anchorable at all - recreate it docked at the
        // bottom so the Window-menu toggle always works.
        if (anchorable is null)
        {
            if (!shouldBeVisible)
                return;

            anchorable = new LayoutAnchorable
            {
                ContentId = "flybyTimeline",
                CanClose = false,
                Title = "Flyby timeline",
                IconSource = TombLib.Icons.IconSources.LoadLive("Objects/movie_projector"),
                Content = flybyTimelineView,
            };
            anchorable.AddToLayout(dockManager, AnchorableShowStrategy.Bottom | AnchorableShowStrategy.Most);
            HookFlybyTimelineAnchorable(anchorable);
            ScheduleDockMinimums();
            return;
        }

        HookFlybyTimelineAnchorable(anchorable);

        if (shouldBeVisible && anchorable.IsHidden)
        {
            anchorable.Show();

            // AvalonDock silently ignores Show() when the hidden anchorable's previous container
            // no longer exists (it was replaced by a layout switch/reset). Re-dock it instead.
            if (anchorable.IsHidden)
            {
                dockManager.Layout.Hidden.Remove(anchorable);
                anchorable.AddToLayout(dockManager, AnchorableShowStrategy.Bottom | AnchorableShowStrategy.Most);
            }

            ScheduleDockMinimums();
        }
        else if (!shouldBeVisible && !anchorable.IsHidden)
        {
            anchorable.Hide();
        }
    }

    // Keep Window_Layout.ShowFlybyTimeline in sync when the user hides the panel with its own
    // title-bar button (not via the Window menu), so the menu checkbox stays truthful and the
    // next toggle works on the first click.
    private void HookFlybyTimelineAnchorable(LayoutAnchorable anchorable)
    {
        anchorable.PropertyChanged -= OnFlybyTimelineAnchorableChanged;
        anchorable.PropertyChanged += OnFlybyTimelineAnchorableChanged;
    }

    private bool _suppressTimelineSync;

    private void OnFlybyTimelineAnchorableChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_suppressTimelineSync)
            return;

        if (e.PropertyName == nameof(LayoutAnchorable.IsHidden) && sender is LayoutAnchorable anchorable)
            _editor.Configuration.Window_Layout.ShowFlybyTimeline = !anchorable.IsHidden;
    }

    #endregion

    private async void CheckForUpdatesMenu_Click(object sender, RoutedEventArgs e)
        => await UpdateActions.CheckForUpdatesAsync(this.GetWin32Window(), _notifications, CloseForUpdate);

    private void AboutMenu_Click(object sender, RoutedEventArgs e)
    {
        var about = new TombLib.WPF.Features.About.AboutWindow(
            new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Resources/misc/misc_AboutScreen_800.png")))
        {
            Owner = this
        };
        about.ShowDialog();
    }

    private void ActivateSearch(string containerName)
    {
        var (contentId, focusSearch) = containerName switch
        {
            "RoomOptions" => ("roomOptions", (Action)roomOptionsView.FocusRoomSearch),
            "ItemBrowser" => ("itemBrowser", itemBrowserView.FocusSearch),
            "ImportedGeometryBrowser" => ("importedGeometryBrowser", importedGeometryBrowserView.FocusSearch),
            "TexturePanel" => ("texturePanel", texturePanelView.FocusSearch),
            "ContentBrowser" => ("contentBrowser", contentBrowserView.FocusSearch),
            _ => (null, null)
        };

        if (contentId is null || focusSearch is null || FindAnchorable(contentId) is not { } anchorable)
            return;

        if (anchorable.IsHidden)
        {
            anchorable.Show();
            ScheduleDockMinimums();
        }

        anchorable.IsActive = true;
        focusSearch();
    }

    private void ActivatePanel(string contentId)
    {
        if (FindAnchorable(contentId) is not { } anchorable)
            return;

        if (anchorable.IsHidden)
        {
            anchorable.Show();
            ScheduleDockMinimums();
        }

        anchorable.IsActive = true;
    }

    private void UpdateTriggerListTitle()
    {
        if (FindAnchorable("triggerList") is { } anchorable)
            anchorable.Title = triggerListView.Title;
    }

    // The paste item depends on what the clipboard holds, which it cannot tell the editor, so the menu asks again when it opens.
    private void EditMenu_SubmenuOpened(object sender, RoutedEventArgs e) => _stateRelay.NotifyClipboardChanged();

    // A panel can be closed with its own button, which raises no event, so the checks of the Window menu are read again when it opens.
    private void WindowMenu_SubmenuOpened(object sender, RoutedEventArgs e) => _stateRelay.NotifyPanelsChanged();

    // Whether the panel that a command of the Window menu shows is shown, or null for a command that is no panel.
    private bool? IsPanelShown(string commandName)
    {
        if (commandName == "ShowToolPalette")
            return _toolPalette.IsShown;

        if (commandName == "ShowFlybyTimeline")
            return _editor.Configuration.Window_Layout.ShowFlybyTimeline;

        if (commandName == "ShowStatistics")
            return _editor.Configuration.Window_Layout.ShowStats;

        return FindAnchorable(NormalizedContentIdFor(commandName)) is { } anchorable ? !anchorable.IsHidden : null;
    }

    private static string NormalizedContentIdFor(string showCommandName)
    {
        // "ShowItemBrowser" -> "itemBrowser" - first letter lowercased after stripping "Show".
        var name = showCommandName.StartsWith("Show") ? showCommandName.Substring(4) : showCommandName;
        return ContentIdForPanelName(name);
    }

    // Open recent is disabled when no existing recent file is left.
    private void FileMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, sender))
            return;

        var currentPath = _editor.Level?.Settings.LevelFilePath;
        openRecentMenu.IsEnabled = Properties.Settings.Default.RecentProjects?.Cast<string>().Any(fileName => fileName != currentPath && File.Exists(fileName)) == true;
    }

    private void OpenRecentMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menu)
            return;

        menu.Items.Clear();

        var recent = Properties.Settings.Default.RecentProjects;
        var currentPath = _editor.Level?.Settings.LevelFilePath;
        bool addedAny = false;

        if (recent is not null)
        {
            foreach (var fileName in recent)
            {
                if (fileName == currentPath)
                    continue;
                if (!File.Exists(fileName))
                    continue;

                // MenuItem headers treat "_" as an access-key marker, which would render
                // "Maya1d2_21" as "Maya1d221"; double them so paths display literally.
                var item = new MenuItem { Header = fileName.Replace("_", "__") };
                item.Click += (_, _) => EditorActions.OpenLevel(this.GetWin32Window(), fileName);
                menu.Items.Add(item);
                addedAny = true;
            }
        }

        menu.Items.Add(new Separator());

        var clearItem = new MenuItem { Header = "Clear recent file list" };
        clearItem.Click += (_, _) =>
        {
            Properties.Settings.Default.RecentProjects?.Clear();
            Properties.Settings.Default.Save();
        };
        menu.Items.Add(clearItem);
    }

    #region Layout management

    private string SerializeDockState()
    {
        var serializer = new XmlLayoutSerializer(dockManager);
        using var sw = new StringWriter();
        serializer.Serialize(sw);
        return sw.ToString();
    }

    private void LoadDockState(string xml)
    {
        if (string.IsNullOrEmpty(xml))
            return;

        var serializer = new XmlLayoutSerializer(dockManager);
        serializer.LayoutSerializationCallback += OnLayoutSerializationCallback;

        // Tearing down the old tree raises visibility changes on discarded anchorables; they
        // must not be mistaken for the user hiding the timeline (see HookFlybyTimelineAnchorable).
        _suppressTimelineSync = true;
        try
        {
            using var sr = new StringReader(xml);
            serializer.Deserialize(sr);
        }
        finally
        {
            serializer.LayoutSerializationCallback -= OnLayoutSerializationCallback;
            _suppressTimelineSync = false;
        }

        // Layouts saved by builds that did not (de)serialize the timeline anchorable lack it
        // entirely; re-apply the configured visibility so it is recreated/re-shown right away.
        ApplyFlybyTimelineVisibility();
        ScheduleDockMinimums();
    }

    private void OnLayoutSerializationCallback(object sender, LayoutSerializationCallbackEventArgs e)
    {
        // Re-attach the existing view instances by ContentId. Any ContentId not listed
        // here is something the XML knows about but the current build no longer ships -
        // cancel so AvalonDock drops it instead of creating a phantom dock entry.
        e.Content = e.Model.ContentId switch
        {
            "rooms" => roomsView,
            "objectList" => objectListView,
            "sectorOptions" => sectorOptionsView,
            "roomOptions" => roomOptionsView,
            "triggerList" => triggerListView,
            "texturePanel" => texturePanelView,
            "itemBrowser" => itemBrowserView,
            "importedGeometryBrowser" => importedGeometryBrowserView,
            "contentBrowser" => contentBrowserView,
            "lighting" => lightingView,
            "palette" => paletteView,
            "itemProperties" => itemPropertiesView,
            "flybyTimeline" => flybyTimelineView,
            "mainView" => editorAreaHost,
            _ => null
        };

        if (e.Content is null)
            e.Cancel = true;
    }

    private void ApplyLayoutByIndex(int index)
    {
        var config = _editor.Configuration;

        if (index < 0)
        {
            // Save tweaks to whatever layout was active before switching.
            SaveCurrentStateToActiveLayout();
            config.Window_ActiveLayoutName = string.Empty;

            // Window_Layout is the *current* layout state
            // (panel flags, toolbox positions); restoring the default resets it wholesale.
            config.Window_Layout = new NamedLayout();
            LoadDockState(_defaultDockState);
            ApplyToolboxPositionsFrom(config.Window_Layout);

            // Let flag-driven views (statistics bar, timeline checkbox, &) pick up the change.
            _editor.ConfigurationChange();
            return;
        }

        if (index >= config.Window_CustomLayouts.Count)
            return;

        var target = config.Window_CustomLayouts[index];

        // Re-selecting the already-active layout is an explicit "restore what I saved": saving
        // first would overwrite the stored state with the current (possibly messed-up) one and
        // turn the restore into a no-op. Only persist tweaks when actually switching layouts.
        if (config.Window_ActiveLayoutName != target.Name)
            SaveCurrentStateToActiveLayout();

        config.Window_ActiveLayoutName = target.Name;

        // The chosen layout becomes the current state, so its
        // ShowStats/ShowFlybyTimeline flags actually take effect on switch.
        config.Window_Layout = target.Clone();
        LoadDockState(string.IsNullOrEmpty(target.AvalonDockState) ? _defaultDockState : target.AvalonDockState);
        ApplyToolboxPositionsFrom(target);
        _editor.ConfigurationChange();
    }

    private void SaveCurrentStateToActiveLayout()
    {
        var active = ActiveLayout();

        // The dock state is saved for the active layout, including the default one, so the next
        // session restores what the user left.
        active.AvalonDockState = SerializeDockState();

        if (!string.IsNullOrEmpty(_editor.Configuration.Window_ActiveLayoutName))
        {
            // Panel flags live on Window_Layout (the current-state layout); snapshot them into
            // the named layout so they round-trip on the next switch.
            active.ShowStats = _editor.Configuration.Window_Layout.ShowStats;
            active.ShowFlybyTimeline = _editor.Configuration.Window_Layout.ShowFlybyTimeline;
        }

        SaveToolboxPositionsTo(active);
    }

    /// <summary>
    /// The <see cref="NamedLayout"/> backing the currently active layout - the default
    /// <see cref="Configuration.Window_Layout"/> when no custom layout is selected, otherwise the
    /// matching entry in <see cref="Configuration.Window_CustomLayouts"/>.
    /// </summary>
    private NamedLayout ActiveLayout()
    {
        var config = _editor.Configuration;
        if (string.IsNullOrEmpty(config.Window_ActiveLayoutName))
            return config.Window_Layout;

        return config.Window_CustomLayouts.FirstOrDefault(l => l.Name == config.Window_ActiveLayoutName)
            ?? config.Window_Layout;
    }

    private void SaveToolboxPositionsTo(NamedLayout layout)
    {
        layout.ToolboxPosition = new System.Drawing.Point((int)_toolPalette.Position.X, (int)_toolPalette.Position.Y);

        // The object-brush toolbox only exists in ObjectPlacement mode; when it is hidden its last
        // position was already written into the active layout by OnEditorEventForFloatingToolboxes.
        if (_objectBrushToolbox.IsShown)
            layout.ObjectBrushToolboxPosition = new System.Drawing.Point((int)_objectBrushToolbox.Position.X, (int)_objectBrushToolbox.Position.Y);
    }

    private void ToggleToolPalette()
    {
        _toolPalette.IsShown = !_toolPalette.IsShown;
        ActiveLayout().ShowToolbox = _toolPalette.IsShown;
    }

    private void ApplyToolboxPositionsFrom(NamedLayout layout)
    {
        _toolPalette.IsShown = layout.ShowToolbox;
        _toolPalette.Position = new Point(layout.ToolboxPosition.X, layout.ToolboxPosition.Y);

        if (_objectBrushToolbox.IsShown)
            _objectBrushToolbox.Position = new Point(layout.ObjectBrushToolboxPosition.X, layout.ObjectBrushToolboxPosition.Y);
    }

    private void LayoutsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem)
            return;

        menuItem.Items.Clear();

        var config = _editor.Configuration;

        var defaultItem = new MenuItem
        {
            Header = _localizationService["~TombEditor.MainWindow.Layouts_Default"],
            IsChecked = string.IsNullOrEmpty(config.Window_ActiveLayoutName)
        };
        defaultItem.Click += (_, _) => _editor.SwitchLayout(-1);
        menuItem.Items.Add(defaultItem);

        if (config.Window_CustomLayouts.Count > 0)
        {
            menuItem.Items.Add(new Separator());

            for (int i = 0; i < config.Window_CustomLayouts.Count; i++)
            {
                var layout = config.Window_CustomLayouts[i];
                var item = new MenuItem
                {
                    // "__" so user-given layout names show "_" literally instead of access keys.
                    Header = layout.Name?.Replace("_", "__"),
                    IsChecked = layout.Name == config.Window_ActiveLayoutName
                };

                if (i < Configuration.MaxWindowLayouts)
                {
                    EditorMenu.BindShortcut(item, "SwitchLayout" + (i + 1));
                }

                int layoutIndex = i;
                item.Click += (_, _) => _editor.SwitchLayout(layoutIndex);
                menuItem.Items.Add(item);
            }
        }

        menuItem.Items.Add(new Separator());

        var saveAsItem = new MenuItem { Header = _localizationService["~TombEditor.MainWindow.Layouts_SaveAs"] };
        saveAsItem.Click += (_, _) => Layout_SaveAs();
        menuItem.Items.Add(saveAsItem);

        var deleteItem = new MenuItem
        {
            Header = _localizationService["~TombEditor.MainWindow.Layouts_Delete"],
            IsEnabled = !string.IsNullOrEmpty(config.Window_ActiveLayoutName)
        };
        deleteItem.Click += (_, _) => Layout_Delete();
        menuItem.Items.Add(deleteItem);
    }

    private void Layout_SaveAs()
    {
        var config = _editor.Configuration;

        var vm = new InputBoxWindowViewModel(
            title: _localizationService["~TombEditor.MainWindow.Layouts_SaveAsTitle"],
            label: _localizationService["~TombEditor.MainWindow.Layouts_SaveAsLabel"],
            invalidNames: config.Window_CustomLayouts.Select(l => l.Name).ToArray());

        // Own this dialog directly because MainWindow is not its own DataContext.
        if (!DialogHost.Show(vm, this))
            return;

        var name = vm.Value.Trim();
        if (string.IsNullOrEmpty(name))
            return;

        // Belt-and-braces - InputBoxWindowViewModel already rejects exact matches,
        // but it's case-sensitive, so dedupe again here to stop "Foo" vs "foo".
        if (config.Window_CustomLayouts.Any(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            _messageService.ShowError(_localizationService["~TombEditor.MainWindow.Layouts_NameAlreadyExists"]);
            return;
        }

        // Capture the full current state, not just the dock arrangement - panel flags and toolbox
        // positions are part of a layout too.
        var newLayout = new NamedLayout
        {
            Name = name,
            AvalonDockState = SerializeDockState(),
            ShowStats = config.Window_Layout.ShowStats,
            ShowFlybyTimeline = config.Window_Layout.ShowFlybyTimeline,
            ShowToolbox = _toolPalette.IsShown,
        };
        SaveToolboxPositionsTo(newLayout);

        config.Window_CustomLayouts.Add(newLayout);
        config.Window_ActiveLayoutName = name;
    }

    private void Layout_Delete()
    {
        var config = _editor.Configuration;
        var layout = config.Window_CustomLayouts.FirstOrDefault(l => l.Name == config.Window_ActiveLayoutName);
        if (layout is null)
            return;

        config.Window_CustomLayouts.Remove(layout);
        _editor.SwitchLayout(-1);
    }

    #endregion
}
