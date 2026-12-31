#nullable enable

using AvalonDock.Core;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using TombEditor.Commands.LevelFiles;
using TombEditor.LevelFiles;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using PopUpInfo = TombLib.WPF.PopUpInfo;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TombEditor.AutoSave;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Controls.Panel3D;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.Extensions;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Features.Panel3D.ToolPalette;
using TombEditor.Features.Updates;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Wpf.Palette;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombEditor;

internal partial class MainWindow : Window, IShellCommands
{
    private readonly ICurrent<ILevelDocument> _document;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ILevelSessionHost _sessions;
    private readonly IModeService _modes;
    private readonly ViewMessages _messages;
    private readonly ISettings _settings;
    private readonly ISettingsAnnouncer _settingsAnnouncer;
    private readonly Panel3D _panel3D;
    private readonly FloatingToolbox _toolPalette;
    private readonly ToolboxView _toolPaletteView;
    private readonly FloatingToolbox _objectBrushToolbox;
    private readonly ObjectBrushToolboxView _objectBrushView;

    // Floating info/warning/error popup that animates in at the bottom-right of the 3D viewport.
    private readonly PopUpInfo _popup = new();

    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;
    private readonly INotificationService _notifications;
    private readonly IMessenger _messenger;
    private readonly LevelFileDialogs _levelFiles;
    private readonly DroppedFiles _droppedFiles;

    // The attachment through which the requests of the editor to the main window reach this window.
    private readonly IDisposable _shellAttachment;

    private readonly WindowCommands _commands;
    private readonly ExtensionDock _extensionDock;

    // XML snapshot of the dock layout as declared in MainWindow.xaml, captured the
    // first time the window finishes loading. Switching to "Default" deserializes
    // this back so the user can always recover the baseline arrangement.
    private string _defaultDockState = string.Empty;

    private bool _sessionEnding;
    private bool _closeConfirmed;

    // The sizes of an auto-hide flyout: the smallest one, and the one of a pane that has none of its own yet.
    private static readonly DockFlyoutSizing.Defaults s_flyoutSizes = new(SideMinimum: 150.0, SidePreferred: 286.0, BottomMinimum: 150.0, BottomPreferred: 226.0);

    private readonly DockFlyoutSizingAttachment _flyoutSizing;

    /// <summary>Initializes a new instance of the <see cref="MainWindow"/> class.</summary>
    /// <param name="document">The document of the open level.</param>
    /// <param name="selection">The selection of the open level.</param>
    /// <param name="sessions">The open level, whose services hear that the window was activated.</param>
    /// <param name="modes">The mode.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="settingsAnnouncer">Announces a layout that the window applied to the settings.</param>
    /// <param name="messages">Hands the messages to the window.</param>
    /// <param name="messenger">The messenger, on which the window says that it was activated.</param>
    /// <param name="messageService">Shows errors and questions.</param>
    /// <param name="localizationService">The texts of the program.</param>
    /// <param name="notifications">Shows messages to the user in the area of the 3D view.</param>
    /// <param name="levelFiles">Opens and saves the level files for the user.</param>
    /// <param name="droppedFiles">Opens files that are dropped on the window.</param>
    /// <param name="commands">The menus and the toolbar, the keys and the command palette of the window.</param>
    /// <param name="shell">Takes the requests of the editor to its main window.</param>
    /// <param name="panels">Gives the panels their services.</param>
    /// <param name="extensionDock">Docks the panels of the extensions.</param>
    /// <param name="initializeViewports">
    /// Set to <see langword="false"/> to construct the window without allocating graphics resources.
    /// </param>
    public MainWindow(
        ICurrent<ILevelDocument> document,
        ICurrent<ISelectionService> selection,
        ILevelSessionHost sessions,
        IModeService modes,
        ISettings settings,
        ISettingsAnnouncer settingsAnnouncer,
        ViewMessages messages,
        IMessenger messenger,
        IMessageService messageService,
        ILocalizationService localizationService,
        INotificationService notifications,
        LevelFileDialogs levelFiles,
        DroppedFiles droppedFiles,
        WindowCommands commands,
        ShellCommands shell,
        DockPanels panels,
        ExtensionDock extensionDock,
        bool initializeViewports = true)
    {
        _document = document;
        _selection = selection;
        _sessions = sessions;
        _modes = modes;
        _settings = settings;
        _settingsAnnouncer = settingsAnnouncer;
        _messages = messages;
        _messenger = messenger;
        _messageService = messageService;
        _localizationService = localizationService;
        _notifications = notifications;
        _levelFiles = levelFiles;
        _droppedFiles = droppedFiles;
        _commands = commands;
        _extensionDock = extensionDock;

        if (initializeViewports)
            ViewportDevice.Configure(settings.Get(ViewportSettings.Backend));

        CommandCenterBox paletteBox = _commands.Start();
        Closed += (_, _) => _commands.Stop();

        InitializeComponent();
        _commands.FillExtensionsMenu(extensionsMenu);
        _commands.AddExtensionPanels(windowMenu);
        _extensionDock.Attach(dockManager, ScheduleFloatingWindowRescue);
        _commands.ShowExtensionStatusItems(statusBarView.Bar, statusBarView.ExtensionItems);

        // The bars and the map hear a message before the panels, which are attached later.
        panels.Attach(statusBarView);
        panels.Attach(statisticsBarView);
        panels.Attach(panel2DMap);
        panels.Attach(toolbarView);

        statusBarView.Translate(_localizationService);

        // The box at the right end of the menu bar opens the palette and shows the key of the command, which follows a rebinding. It docks before the menu, which fills the rest of the row.
        DockPanel.SetDock(paletteBox, Dock.Right);
        menuRow.Children.Insert(0, paletteBox);

        // A floating toolbox saved on a monitor that is gone (or a new layout from another monitor setup) comes back on screen.
        FloatingWindowRescuer.Attach(dockManager);
        FloatingWindowRescuer.Attach(editorDockManager);

        // No panel becomes smaller than the smallest size that its view states, wherever it is docked.
        _ = DockMinimumSizes.Attach(dockManager);
        _ = DockMinimumSizes.Attach(editorDockManager);

        // A pane that is collapsed to the side bar opens at the size it had while docked; one with no size opens at the default, and no smaller than its view states.
        _flyoutSizing = DockFlyoutSizing.Attach(dockManager, s_flyoutSizes, static anchorable => DockMinimumSizes.GetFlyoutMinimum(anchorable, s_flyoutSizes));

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
        panels.AttachTo(this);
        SettingsWindowPlacementStore.Remember(this, _settings, UiStateSettings.MainWindow);

        _panel3D = panels.CreateViewport();

        if (initializeViewports)
            _panel3D.InitializeRendering();

        panel3DHost.Child = _panel3D;

        if (initializeViewports)
        {
            importedGeometryBrowserView.InitializeRendering();
            itemBrowserView.InitializeRendering();
        }

        panels.Attach(contentBrowserView, data => _panel3D.DoDragDrop(data, TransferEffects.Copy));

        _toolPaletteView = new ToolboxView();
        _objectBrushView = new ObjectBrushToolboxView();
        panels.Attach(_toolPaletteView);
        panels.Attach(_objectBrushView);
        _toolPalette = new FloatingToolbox(panel3DHost, _toolPaletteView, allowScrolling: false) { IsShown = true };
        _objectBrushToolbox = new FloatingToolbox(panel3DHost, _objectBrushView, horizontalGrip: false);

        _messages.For(this)
            .On<LevelOpenedMessage>(static (window, _) => window.HandleLevelOpened())
            .On<LevelFileNameChangedMessage>(static (window, _) => window.UpdateWindowTitle())
            .On<UnsavedChangesChangedMessage>(static (window, _) => window.UpdateWindowTitle())
            .On<SettingsAppliedMessage>(static (window, _) => window.ApplySettings())
            .On<ModeChangedMessage>(static (window, _) => window.HandleModeChanged())
            .On<ToolChangedMessage>(static (window, _) => window.UpdateObjectBrushToolbox())
            .On<NotificationPostedMessage>(static (window, message) => window.ShowNotification(message.Text, message.Type, message.ShowWhileInactive))
            .On<NotificationsClearedMessage>(static (window, _) => window.ShowNotification(string.Empty, PopupType.None, showWhileInactive: false))
            .On<AutoSaveCompletedMessage>(static (window, message) => window.HandleAutoSaveCompleted(message));

        _shellAttachment = shell.Attach(this);
        Application.Current.SessionEnding += (_, _) => _sessionEnding = true;

        // Route the hotkeys: the key router takes the key presses of this window and of the floating dock windows, also the ones of the hosted Panel3D, which raises them as WPF key events.
        // The floating toolboxes are popups with no parent, and a key event stops at the root of a popup, so each root is a scope of its own.
        FrameworkElement[] toolboxScopes = [.. new[] { _toolPalette, _objectBrushToolbox }.Select(static toolbox => toolbox.Child).OfType<FrameworkElement>()];

        _ = _commands.StartKeysAsync(this, toolboxScopes, dockManager, editorDockManager);

        // Apply the current configuration to the freshly-created Panel3D so toolbar toggles
        // (DrawAllRooms, DrawPortals, etc.) reflect the persisted state on first paint.
        ApplyConfigurationToPanel3D();

        panels.Attach(flybyTimelineView);
        ApplyFlybyTimelineVisibility();

        // The panels exist and hear the messages, so the window shows its first state.
        UpdateObjectBrushToolbox();
        ApplySettings();
        UpdateWindowTitle();

        // The check marks of the Window menu read the panels, which exist now.
        _commands.ShowState(IsPanelShown);

        // Capture the XAML-declared dock arrangement as the "Default" layout, then
        // restore the user's previously-selected custom layout (if any). Loaded fires
        // once the visual tree is realized, which is when AvalonDock's layout root
        // is in its initial state.
        Loaded += OnLoaded;
        ContentRendered += OnContentRendered;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        // The palette is centered on the window, just below the menu row.
        _commands.AttachPalette(this, () => menuRow.ActualHeight);

        _defaultDockState = SerializeDockState();

        RestoreLastDockState();
        _extensionDock.ShowNew();
    }

    private void RestoreLastDockState()
    {
        var activeName = _settings.Get(UiStateSettings.ActiveLayoutName);
        if (string.IsNullOrEmpty(activeName))
        {
            // No custom layout: restore the dock state the previous session ended with.
            string dockState = _settings.Get(UiStateSettings.CurrentLayout).DockState;

            if (!string.IsNullOrEmpty(dockState))
                LoadDockState(dockState);

            return;
        }

        var active = _settings.Get(UiStateSettings.SavedLayouts).FirstOrDefault(l => l.Name == activeName);
        if (active is not null && !string.IsNullOrEmpty(active.DockState))
            LoadDockState(active.DockState);

        // Toolbox positions are applied in OnContentRendered, once Panel3D actually has its size.
    }

    private void OnContentRendered(object sender, System.EventArgs e)
    {
        ContentRendered -= OnContentRendered;
        ScheduleFloatingWindowRescue();

        ApplyToolboxPositionsFrom(ActiveLayout());

        // Once the window is up and idle: an install of the old installer is offered for removal, once.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => _ = OldInstallActions.OfferRemovalAsync(this.GetWin32Window())));
    }

    private void HandleLevelOpened()
    {
        UpdateWindowTitle();

        // A message about the level before does not concern the new one.
        _popup.Hide();
    }

    // The commands of the toolbar and the options window change the settings and announce them then, and the 3D view draws by the switches that the window hands to it.
    private void ApplySettings()
    {
        ApplyConfigurationToPanel3D();
        ApplyFlybyTimelineVisibility();
    }

    // Shows a message over the 3D viewport, or hides the one that is shown. Unless it is forced, the toast is suppressed while another window is active.
    private void ShowNotification(string text, PopupType type, bool showWhileInactive)
    {
        // The 3D view is hidden while the 2D map is shown; both occupy the same area, so anchor the toast to the visible one.
        void ShowToast()
        {
            FrameworkElement toastAnchor = _modes.Mode == EditorMode.Map2D ? panel2DMap : _panel3D;
            PopUpInfo.Show(_popup, showWhileInactive ? null : this.GetWin32Window(), toastAnchor, text, type);
        }

        // Right after switching to the 2D map it is not laid out yet and the toast is sized from its anchor, so wait for the layout.
        if (_modes.Mode == EditorMode.Map2D && panel2DMap.ActualWidth <= 0.0)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ShowToast));
        else
            ShowToast();
    }

    private void HandleAutoSaveCompleted(AutoSaveCompletedMessage message)
    {
        if (message.Error is { } error)
            _notifications.Notify("Autosave failed. Error: " + error.Message + "\nRestart Tomb Editor and continue from last valid version.", PopupType.Warning);
    }

    // Brings the 3D view or the 2D map forward inside the nested editor dock.
    // They live in their own DockingManager under the shared toolbar, so the user can tab them or
    // split them side by side while the toolbar and statistics bar above stay a single instance.
    private void HandleModeChanged()
    {
        UpdateObjectBrushToolbox();

        // Re-activating an already-active document still costs a full AvalonDock layout pass
        // (~350ms on a mid-size level), so skip it when switching between 3D-based modes
        // (Geometry/FaceEdit/Lighting/ObjectPlacement all share the 3D view document).
        if (_modes.Mode == EditorMode.Map2D)
        {
            if (!view2DDocument.IsActive)
                view2DDocument.IsActive = true;
        }
        else if (!view3DDocument.IsActive)
        {
            view3DDocument.IsActive = true;
        }
    }

    private static readonly string ProductVersion =
        FileVersionInfo.GetVersionInfo(typeof(MainWindow).Assembly.Location).ProductVersion ?? string.Empty;

    // The title bar shows the open level and whether it has unsaved changes ("Tomb Editor <ver> - <level name>[*]").
    private void UpdateWindowTitle()
    {
        ILevelDocument document = _document.Value;
        Level level = document.Level;
        string levelName = string.IsNullOrEmpty(level.Settings.LevelFilePath)
            ? "Untitled"
            : PathC.GetFileNameWithoutExtensionTry(level.Settings.LevelFilePath);

        Title = "Tomb Editor " + ProductVersion + ViewportDevice.TitleSuffix + " - " + levelName + (document.HasUnsavedChanges ? "*" : "");
    }

    // The toolbox of the object brush floats over the 3D view while objects are placed.
    private void UpdateObjectBrushToolbox()
    {
        bool showBrush = _modes.Mode == EditorMode.ObjectPlacement;

        if (showBrush && !_objectBrushToolbox.IsShown)
        {
            var position = ActiveLayout().ObjectBrushToolboxPosition;
            _objectBrushToolbox.Position = new Point(position.X, position.Y);
        }
        else if (!showBrush && _objectBrushToolbox.IsShown)
        {
            var position = new PixelPoint((int)_objectBrushToolbox.Position.X, (int)_objectBrushToolbox.Position.Y);
            UpdateActiveLayout(layout => layout with { ObjectBrushToolboxPosition = position });
        }

        _objectBrushToolbox.IsShown = showBrush;
    }

    private void ApplyConfigurationToPanel3D()
    {
        ISettings settings = _settings;
        ISelectionService selection = _selection.Value;

        // Clear stale selection when the kind of object the user has selected becomes hidden,
        // otherwise the gizmo would float over nothing - same defensive logic MainView uses.
        if (!settings.Get(ViewportSettings.ShowStatics) && _panel3D.ShowStatics && selection.Object is StaticInstance)
            selection.SelectObject(null);
        if (!settings.Get(ViewportSettings.ShowMoveables) && _panel3D.ShowMoveables && selection.Object is MoveableInstance)
            selection.SelectObject(null);
        if ((!settings.Get(ViewportSettings.ShowImportedGeometry) && _panel3D.ShowImportedGeometry)
            || (!settings.Get(ViewportSettings.DisablePickingForImportedGeometry) && _panel3D.DisablePickingForImportedGeometry))
        {
            if (selection.Object is ImportedGeometryInstance)
                selection.SelectObject(null);
        }
        if (!settings.Get(ViewportSettings.ShowGhostBlocks) && _panel3D.ShowGhostBlocks && selection.Object is GhostBlockInstance)
            selection.SelectObject(null);
        if (!settings.Get(ViewportSettings.ShowVolumes) && _panel3D.ShowVolumes && selection.Object is VolumeInstance)
            selection.SelectObject(null);
        if (!settings.Get(ViewportSettings.ShowOtherObjects) && _panel3D.ShowOtherObjects)
        {
            if (selection.Object is LightInstance
                or CameraInstance
                or FlybyCameraInstance
                or SinkInstance
                or SoundSourceInstance)
            {
                selection.SelectObject(null);
            }
        }

        _panel3D.ShowPortals = settings.Get(ViewportSettings.ShowPortals);
        _panel3D.ShowHorizon = settings.Get(ViewportSettings.ShowHorizon);
        _panel3D.ShowAllRooms = settings.Get(ViewportSettings.ShowAllRooms);
        _panel3D.ShowRoomNames = settings.Get(ViewportSettings.ShowRoomNames);
        _panel3D.ShowCardinalDirections = settings.Get(ViewportSettings.ShowCardinalDirections);
        _panel3D.ShowIllegalSlopes = settings.Get(ViewportSettings.ShowIllegalSlopes);
        _panel3D.ShowSeamCracks = settings.Get(ViewportSettings.ShowSeamCracks);
        _panel3D.ShowMoveables = settings.Get(ViewportSettings.ShowMoveables);
        _panel3D.ShowStatics = settings.Get(ViewportSettings.ShowStatics);
        _panel3D.ShowImportedGeometry = settings.Get(ViewportSettings.ShowImportedGeometry);
        _panel3D.ShowGhostBlocks = settings.Get(ViewportSettings.ShowGhostBlocks);
        _panel3D.ShowOtherObjects = settings.Get(ViewportSettings.ShowOtherObjects);
        _panel3D.ShowVolumes = settings.Get(ViewportSettings.ShowVolumes);
        _panel3D.ShowBoundingBoxes = settings.Get(ViewportSettings.ShowBoundingBoxes);
        _panel3D.ShowSlideDirections = settings.Get(ViewportSettings.ShowSlideDirections);
        _panel3D.AnimateTexturesAndEffects = settings.Get(ViewportSettings.AnimateTexturesAndEffects);
        _panel3D.ShowTriggerLinks = settings.Get(ViewportSettings.ShowTriggerLinks);
        _panel3D.ShowDirectionMarks = settings.Get(ViewportSettings.ShowDirectionMarks);
        _panel3D.ShowExtraBlendingModes = settings.Get(ViewportSettings.ShowExtraBlendingModes);
        _panel3D.HideTransparentFaces = settings.Get(ViewportSettings.HideTransparentFaces);
        _panel3D.BilinearFilter = settings.Get(ViewportSettings.BilinearFilter);
        _panel3D.DisablePickingForImportedGeometry = settings.Get(ViewportSettings.DisablePickingForImportedGeometry);
        _panel3D.DisablePickingForHiddenRooms = settings.Get(ViewportSettings.DisablePickingForHiddenRooms);
        _panel3D.ShowLightMeshes = settings.Get(ViewportSettings.ShowLightRadius);
        _panel3D.ShowLightingWhiteTextureOnly = settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly);
        _panel3D.ShowRealTintForObjects = settings.Get(ViewportSettings.ShowRealTintForObjects);
        _panel3D.ShowRoomLightsOnObjects = settings.Get(ViewportSettings.ShowRoomLightsOnObjects);
        _panel3D.ShowFogBulbs = settings.Get(ViewportSettings.ShowFogBulbs);
        _panel3D.ShowDistanceFog = settings.Get(ViewportSettings.ShowDistanceFog);
        _panel3D.ShowParticleEffects = settings.Get(ViewportSettings.ShowParticleEffects);
        _panel3D.ShowFlyModeCrosshair = settings.Get(ViewportSettings.ShowFlyModeCrosshair);

        _panel3D.Invalidate();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);

        // Ask to save unsaved changes before quitting (not when Windows is ending the session).
        // Window state is saved in OnClosed, so a cancelled close saves nothing.
        if (!_sessionEnding && !_closeConfirmed && !_levelFiles.AskToSave(this.GetWin32Window(), "Exit"))
            e.Cancel = true;
    }

    /// <summary>
    /// Asks to save unsaved changes before an update closes Tomb Editor.
    /// </summary>
    /// <returns><see langword="false"/> when the user keeps Tomb Editor open.</returns>
    public bool ConfirmCloseForUpdate()
        => _levelFiles.AskToSave(this.GetWin32Window(), "Update");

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
        _messages.Stop(this);
        _shellAttachment.Dispose();

        // Each view hears messages since it was made or attached; Cleanup() stops that and releases
        // the view models, which would go on receiving messages otherwise.
        roomsView?.Cleanup();
        roomOptionsView?.Cleanup();
        sectorOptionsView?.Cleanup();
        lightingView?.Cleanup();
        paletteView?.Cleanup();
        triggerListView?.Cleanup();
        objectListView?.Cleanup();
        itemPropertiesView?.Cleanup();
        levelProblemsView?.Cleanup();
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
    // XAML consistent with the names that the commands of the Windows family raise (WindowInteractiveCommands).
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
                anchorable.Show();

                // A pane that last floated on a monitor that is gone would show up off screen.
                FloatingWindowRescuer.RescueAll(dockManager);
            }
            else
            {
                anchorable.Hide();
            }

            ScheduleFloatingWindowRescue();
        }
        else
        {
            AddPanelOfNewerBuild(contentId);
        }
    }

    // Layouts saved by builds that predate a panel do not contain its anchorable (OnLayoutSerializationCallback re-attaches by ContentId, so the XAML-declared one is dropped on layout load). Adds it
    // where the default layout has it: as a tab next to another panel.
    private LayoutAnchorable AddPanelOfNewerBuild(string contentId)
    {
        (string title, string icon, FrameworkElement view, string neighbor, AnchorableShowStrategy side) = contentId switch
        {
            "itemProperties" => ("Item Properties", "General/edit", itemPropertiesView, "texturePanel", AnchorableShowStrategy.Right),
            "levelProblems" => ("Level Problems", "General/Warning", (FrameworkElement)levelProblemsView, "contentBrowser", AnchorableShowStrategy.Bottom),
            _ => default
        };

        if (view is null)
            return null;

        var anchorable = new LayoutAnchorable
        {
            ContentId = contentId,
            CanClose = false,
            Title = title,
            IconSource = TombLib.Icons.IconSources.LoadLive(icon),
            Content = view,
        };

        if (FindAnchorable(neighbor)?.Parent is LayoutAnchorablePane pane)
        {
            pane.Children.Add(anchorable);
            anchorable.IsSelected = true;
        }
        else
        {
            anchorable.AddToLayout(dockManager, side | AnchorableShowStrategy.Most);
        }

        ScheduleFloatingWindowRescue();
        return anchorable;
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

    // The floating windows of a layout exist only after it was laid out; one that was saved on a monitor that is gone comes back on screen then.
    private void ScheduleFloatingWindowRescue()
        => Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            FloatingWindowRescuer.RescueAll(dockManager);
            FloatingWindowRescuer.RescueAll(editorDockManager);
        }));

    private void ApplyFlybyTimelineVisibility()
    {
        bool shouldBeVisible = _settings.Get(UiStateSettings.CurrentLayout).ShowFlybyTimeline;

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
            ScheduleFloatingWindowRescue();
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

            ScheduleFloatingWindowRescue();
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
        {
            LayoutState current = _settings.Get(UiStateSettings.CurrentLayout);

            if (current.ShowFlybyTimeline == anchorable.IsHidden)
                _ = _settings.SetAsync(UiStateSettings.CurrentLayout, current with { ShowFlybyTimeline = !anchorable.IsHidden });
        }
    }

    #endregion

    private async void CheckForUpdatesMenu_Click(object sender, RoutedEventArgs e)
        => await UpdateActions.CheckForUpdatesAsync(this.GetWin32Window(), _notifications, ConfirmCloseForUpdate, CloseForUpdate);

    private void AboutMenu_Click(object sender, RoutedEventArgs e)
    {
        var about = new TombLib.WPF.Features.About.AboutWindow(
            new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Resources/misc/misc_AboutScreen_800.png")),
            TombLib.Updates.SuiteApp.TombEditor)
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
            "LevelProblems" => ("levelProblems", levelProblemsView.FocusList),
            _ => (null, null)
        };

        if (contentId is null || focusSearch is null || (FindAnchorable(contentId) ?? AddPanelOfNewerBuild(contentId)) is not { } anchorable)
            return;

        if (anchorable.IsHidden)
        {
            anchorable.Show();
            ScheduleFloatingWindowRescue();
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
            ScheduleFloatingWindowRescue();
        }

        anchorable.IsActive = true;
    }

    private void UpdateTriggerListTitle()
    {
        if (FindAnchorable("triggerList") is { } anchorable)
            anchorable.Title = triggerListView.Title;
    }

    // The paste item depends on what the clipboard holds, which it cannot tell the editor, so the menu asks again when it opens.
    private void EditMenu_SubmenuOpened(object sender, RoutedEventArgs e) => _commands.NotifyClipboardChanged();

    // A panel can be closed with its own button, which raises no event, so the checks of the Window menu are read again when it opens.
    private void WindowMenu_SubmenuOpened(object sender, RoutedEventArgs e) => _commands.NotifyPanelsChanged();

    // Whether the panel that a command of the Window menu shows is shown, or null for a command that is no panel.
    private bool? IsPanelShown(string commandName)
    {
        if (commandName == "ShowToolPalette")
            return _toolPalette.IsShown;

        if (commandName == "ShowFlybyTimeline")
            return _settings.Get(UiStateSettings.CurrentLayout).ShowFlybyTimeline;

        if (commandName == "ShowStatistics")
            return _settings.Get(UiStateSettings.CurrentLayout).ShowStats;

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

        var currentPath = _document.Value.Level.Settings.LevelFilePath;
        openRecentMenu.IsEnabled = _settings.Get(UiStateSettings.RecentLevelFiles).Any(fileName => fileName != currentPath && File.Exists(fileName));
    }

    private void OpenRecentMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menu)
            return;

        menu.Items.Clear();

        var recent = new RecentLevelFiles(_settings);
        var currentPath = _document.Value.Level.Settings.LevelFilePath;
        bool addedAny = false;

        foreach (var fileName in recent.Files)
        {
            if (fileName == currentPath)
                continue;
            if (!File.Exists(fileName))
                continue;

            // MenuItem headers treat "_" as an access-key marker, which would render
            // "Maya1d2_21" as "Maya1d221"; double them so paths display literally.
            var item = new MenuItem { Header = fileName.Replace("_", "__") };
            item.Click += (_, _) => _levelFiles.Open(this.GetWin32Window(), fileName);
            menu.Items.Add(item);
            addedAny = true;
        }

        menu.Items.Add(new Separator());

        var clearItem = new MenuItem { Header = "Clear recent file list" };
        clearItem.Click += (_, _) => recent.Clear();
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
        _extensionDock.BeginLoad();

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
            _extensionDock.EndLoad();
        }

        // Layouts saved by builds that did not (de)serialize the timeline anchorable lack it
        // entirely; re-apply the configured visibility so it is recreated/re-shown right away.
        ApplyFlybyTimelineVisibility();
        ScheduleFloatingWindowRescue();
    }

    private void OnLayoutSerializationCallback(object sender, LayoutSerializationCallbackEventArgs e)
    {
        // Re-attach the existing view instances by ContentId. Any ContentId not listed
        // here, and no panel of an installed extension, is something the XML knows about but the current build no longer ships -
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
            "levelProblems" => levelProblemsView,
            "flybyTimeline" => flybyTimelineView,
            "mainView" => editorAreaHost,
            _ => _extensionDock.GetContent(e.Model.ContentId)
        };

        if (e.Content is null)
            e.Cancel = true;
    }

    private void ApplyLayoutByIndex(int index)
    {
        ISettings settings = _settings;

        if (index < 0)
        {
            // Save tweaks to whatever layout was active before switching.
            SaveCurrentStateToActiveLayout();

            // The current layout holds the panel flags and the toolbox positions; restoring the default resets it wholesale.
            _ = settings.SetValuesAsync(
            [
                new SettingValue(UiStateSettings.ActiveLayoutName, string.Empty),
                new SettingValue(UiStateSettings.CurrentLayout, LayoutState.Default)
            ]);
            LoadDockState(_defaultDockState);
            ApplyToolboxPositionsFrom(LayoutState.Default);

            // Let flag-driven views (statistics bar, timeline checkbox, &) pick up the change.
            _settingsAnnouncer.AnnounceApplied();
            return;
        }

        IReadOnlyList<LayoutState> saved = settings.Get(UiStateSettings.SavedLayouts);

        if (index >= saved.Count)
            return;

        LayoutState target = saved[index];

        // Re-selecting the already-active layout is an explicit "restore what I saved": saving
        // first would overwrite the stored state with the current (possibly messed-up) one and
        // turn the restore into a no-op. Only persist tweaks when actually switching layouts.
        if (settings.Get(UiStateSettings.ActiveLayoutName) != target.Name)
            SaveCurrentStateToActiveLayout();

        // The chosen layout becomes the current state, so its
        // ShowStats/ShowFlybyTimeline flags actually take effect on switch.
        _ = settings.SetValuesAsync(
        [
            new SettingValue(UiStateSettings.ActiveLayoutName, target.Name),
            new SettingValue(UiStateSettings.CurrentLayout, target)
        ]);
        LoadDockState(string.IsNullOrEmpty(target.DockState) ? _defaultDockState : target.DockState);
        ApplyToolboxPositionsFrom(target);
        _settingsAnnouncer.AnnounceApplied();
    }

    private void SaveCurrentStateToActiveLayout()
    {
        LayoutState current = _settings.Get(UiStateSettings.CurrentLayout);
        bool custom = !string.IsNullOrEmpty(_settings.Get(UiStateSettings.ActiveLayoutName));

        // The dock state is saved for the active layout, including the default one, so the next
        // session restores what the user left. The panel flags live on the current layout; a named
        // layout takes them, so they round-trip on the next switch.
        UpdateActiveLayout(active => SaveToolboxPositionsTo(custom
            ? active with { DockState = SerializeDockState(), ShowStats = current.ShowStats, ShowFlybyTimeline = current.ShowFlybyTimeline }
            : active with { DockState = SerializeDockState() }));
    }

    /// <summary>
    /// The layout that is active: the current layout (<see cref="UiStateSettings.CurrentLayout"/>) when no saved layout is selected, otherwise the saved layout
    /// (<see cref="UiStateSettings.SavedLayouts"/>) of the name of <see cref="UiStateSettings.ActiveLayoutName"/>.
    /// </summary>
    private LayoutState ActiveLayout()
    {
        ISettings settings = _settings;
        string activeName = settings.Get(UiStateSettings.ActiveLayoutName);
        LayoutState current = settings.Get(UiStateSettings.CurrentLayout);

        return string.IsNullOrEmpty(activeName)
            ? current
            : settings.Get(UiStateSettings.SavedLayouts).FirstOrDefault(layout => layout.Name == activeName) ?? current;
    }

    // Changes the active layout (see ActiveLayout) in the settings.
    private void UpdateActiveLayout(Func<LayoutState, LayoutState> change)
    {
        ISettings settings = _settings;
        string activeName = settings.Get(UiStateSettings.ActiveLayoutName);
        IReadOnlyList<LayoutState> saved = settings.Get(UiStateSettings.SavedLayouts);
        int index = string.IsNullOrEmpty(activeName) ? -1 : saved.ToList().FindIndex(layout => layout.Name == activeName);

        if (index < 0)
        {
            LayoutState current = settings.Get(UiStateSettings.CurrentLayout);
            LayoutState changed = change(current);

            if (changed != current)
                _ = settings.SetAsync(UiStateSettings.CurrentLayout, changed);

            return;
        }

        LayoutState updated = change(saved[index]);

        if (updated != saved[index])
            _ = settings.SetAsync(UiStateSettings.SavedLayouts, [.. saved.Take(index), updated, .. saved.Skip(index + 1)]);
    }

    private LayoutState SaveToolboxPositionsTo(LayoutState layout)
    {
        layout = layout with { ToolboxPosition = new PixelPoint((int)_toolPalette.Position.X, (int)_toolPalette.Position.Y) };

        // The object-brush toolbox only exists in ObjectPlacement mode; when it is hidden its last
        // position was already written into the active layout when the toolbox was hidden.
        return _objectBrushToolbox.IsShown
            ? layout with { ObjectBrushToolboxPosition = new PixelPoint((int)_objectBrushToolbox.Position.X, (int)_objectBrushToolbox.Position.Y) }
            : layout;
    }

    private void ToggleToolPalette()
    {
        _toolPalette.IsShown = !_toolPalette.IsShown;
        UpdateActiveLayout(layout => layout with { ShowToolbox = _toolPalette.IsShown });
    }

    private void ApplyToolboxPositionsFrom(LayoutState layout)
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

        string activeName = _settings.Get(UiStateSettings.ActiveLayoutName);
        IReadOnlyList<LayoutState> saved = _settings.Get(UiStateSettings.SavedLayouts);

        var defaultItem = new MenuItem
        {
            Header = _localizationService["~TombEditor.MainWindow.Layouts_Default"],
            IsChecked = string.IsNullOrEmpty(activeName)
        };
        defaultItem.Click += (_, _) => SwitchLayout(-1);
        menuItem.Items.Add(defaultItem);

        if (saved.Count > 0)
        {
            menuItem.Items.Add(new Separator());

            for (int i = 0; i < saved.Count; i++)
            {
                var layout = saved[i];
                var item = new MenuItem
                {
                    // "__" so user-given layout names show "_" literally instead of access keys.
                    Header = layout.Name.Replace("_", "__"),
                    IsChecked = layout.Name == activeName
                };

                if (i < UiStateSettings.MaxSavedLayouts)
                {
                    EditorMenu.BindShortcut(item, "SwitchLayout" + (i + 1));
                }

                int layoutIndex = i;
                item.Click += (_, _) => SwitchLayout(layoutIndex);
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
            IsEnabled = !string.IsNullOrEmpty(activeName)
        };
        deleteItem.Click += (_, _) => Layout_Delete();
        menuItem.Items.Add(deleteItem);
    }

    private void Layout_SaveAs()
    {
        IReadOnlyList<LayoutState> saved = _settings.Get(UiStateSettings.SavedLayouts);

        var vm = new InputBoxWindowViewModel(
            title: _localizationService["~TombEditor.MainWindow.Layouts_SaveAsTitle"],
            label: _localizationService["~TombEditor.MainWindow.Layouts_SaveAsLabel"],
            invalidNames: saved.Select(l => l.Name).ToArray());

        // Own this dialog directly because MainWindow is not its own DataContext.
        if (!DialogHost.Show(vm, this))
            return;

        var name = vm.Value.Trim();
        if (string.IsNullOrEmpty(name))
            return;

        // Belt-and-braces - InputBoxWindowViewModel already rejects exact matches,
        // but it's case-sensitive, so dedupe again here to stop "Foo" vs "foo".
        if (saved.Any(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            _messageService.ShowError(_localizationService["~TombEditor.MainWindow.Layouts_NameAlreadyExists"]);
            return;
        }

        // Capture the full current state, not just the dock arrangement - panel flags and toolbox
        // positions are part of a layout too.
        LayoutState current = _settings.Get(UiStateSettings.CurrentLayout);
        LayoutState newLayout = SaveToolboxPositionsTo(LayoutState.Default with
        {
            Name = name,
            DockState = SerializeDockState(),
            ShowStats = current.ShowStats,
            ShowFlybyTimeline = current.ShowFlybyTimeline,
            ShowToolbox = _toolPalette.IsShown
        });

        _ = _settings.SetValuesAsync(
        [
            new SettingValue(UiStateSettings.SavedLayouts, (IReadOnlyList<LayoutState>)[.. saved, newLayout]),
            new SettingValue(UiStateSettings.ActiveLayoutName, name)
        ]);
    }

    private void Layout_Delete()
    {
        string activeName = _settings.Get(UiStateSettings.ActiveLayoutName);
        IReadOnlyList<LayoutState> saved = _settings.Get(UiStateSettings.SavedLayouts);

        if (!saved.Any(layout => layout.Name == activeName))
            return;

        _ = _settings.SetAsync(UiStateSettings.SavedLayouts, [.. saved.Where(layout => layout.Name != activeName)]);
        SwitchLayout(-1);
    }

    #endregion
}
