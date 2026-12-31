#nullable enable

using DragEventArgs = TombLib.Input.PointerDragEventArgs;
using KeyEventArgs = TombLib.Input.EditorKeyEventArgs;
using Keys = TombLib.Input.EditorKey;
using MouseEventArgs = TombLib.Input.PointerEventArgs;
using PreviewKeyDownEventArgs = TombLib.Input.PreviewEditorKeyEventArgs;
using RenderingPanel = TombLib.WPF.Controls.Rendering.RenderingPanel;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.Features.ContextMenus;
using TombEditor.Features.DockableViews;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.LevelFiles;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Pathfinding;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D : RenderingPanel, ICameraRequests
    {

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Camera Camera { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowPortals { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowRoomNames { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowCardinalDirections { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowHorizon { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowMoveables { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowAllRooms { get; set; } = false;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowStatics { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowImportedGeometry { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowGhostBlocks { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowVolumes { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowLightMeshes { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowBoundingBoxes { get; set; } = false;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowOtherObjects { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool DisablePickingForImportedGeometry { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowExtraBlendingModes { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowLightingWhiteTextureOnly { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowRealTintForObjects { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowRoomLightsOnObjects { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowFogBulbs { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowDistanceFog { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowParticleEffects { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowFlyModeCrosshair { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool HideTransparentFaces { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool BilinearFilter { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool AnimateTexturesAndEffects { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowTriggerLinks { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowDirectionMarks { get; set; } = true;

        // Slide directions and illegal slopes affect the cached sector colors.

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowSlideDirections
        {
            get { return _drawSlideDirections; }
            set
            {
                if (value == _drawSlideDirections)
                    return;

                _drawSlideDirections = value;
                _levelRenderer?.InvalidateSectorColors();
            }
        }
        private bool _drawSlideDirections = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowIllegalSlopes
        {
            get { return _drawIllegalSlopes; }
            set
            {
                if (value == _drawIllegalSlopes)
                    return;

                _drawIllegalSlopes = value;
                _levelRenderer?.InvalidateSectorColors();
            }
        }
        private bool _drawIllegalSlopes = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowSeamCracks
        {
            get { return _drawSeamCracks; }
            set
            {
                if (value == _drawSeamCracks)
                    return;

                _drawSeamCracks = value;
                _levelRenderer?.InvalidateSectorColors();
            }
        }
        private bool _drawSeamCracks = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool DisablePickingForHiddenRooms
        {
            get { return _disablePickingForHiddenRooms; }
            set
            {
                if (value == _disablePickingForHiddenRooms)
                    return;

                _disablePickingForHiddenRooms = value;
                Invalidate();
            }
        }
        private bool _disablePickingForHiddenRooms;

        // The view outlives a level, so what belongs to a level is asked for where a piece of work starts (a frame, a move of the pointer), once, and not kept beyond it.
        private readonly ICurrent<ISelectionService> _selection;
        private readonly ICurrent<IPickService> _picks;
        private readonly ICurrent<ILevelDocument> _document;
        private readonly ICurrent<ILevelFogReading> _levelFog;
        private readonly ICurrent<EditorUndoManager> _undo;
        private readonly ICurrent<RoomNavigation> _navigation;
        private readonly ViewportEdits _edits;
        private readonly ViewportMenus _menus;
        private readonly IModeService _modes;
        // The state of the view that the rest of the editor reads (the fly mode, the camera preview, the hidden selection), the coloring of the sectors that it draws, and the
        // attachment through which the camera requests of the editor reach this view.
        private readonly IViewportService _viewport;
        private readonly ISectorColoring _coloring;
        private readonly ISettings _settings;
        private readonly ISettingsAnnouncer _settingsAnnouncer;
        private readonly INotificationService _notifications;
        private readonly ViewMessages _messages;
        // Opens the window of an object, which belongs to a feature slice.
        private readonly IPanelActions _actions;
        // The keys of the HighlightSplit commands, which end the highlight when one is released; the key bindings give them.
        private readonly SplitHighlightKeys? _splitKeys;
        private readonly ToolStrokes _strokes;
        private readonly LevelIds _ids;
        private readonly LevelMarks _marks;
        private readonly ICurrent<IEnemyReachService> _enemyReach;
        private readonly EnemyReachText _enemyReachText = new();
        private readonly Func<Func<Panel3DSettings>, Gizmo> _createGizmo;
        private readonly DroppedFiles _droppedFiles;
        private readonly LevelDrops _extensionDrops;
        private readonly ILocalizationService _localization;
        private readonly IDisposable? _cameraAttachment;
        private readonly IDisposable? _gestureWatch;
        private readonly IDisposable? _extensionAttachment;
        private Vector3? _currentRoomLastPos;

        // Camera state
        private Vector3 _lastCameraPos;
        private Vector3 _nextCameraPos;
        private Vector2 _lastCameraRot;
        private Vector2 _nextCameraRot;
        private float _lastCameraDist;
        private float _nextCameraDist;
        private readonly DispatcherTimer _flyModeTimer;
        private Camera? _oldCamera;

        // Pointer input may change the live camera before the next frame is drawn.
        private Matrix4x4 _viewProjection;
        private Vector3 _displayedCameraPosition;

        // Flyby preview state
        private FlybyPreview? _flybyPreview;

        // Mouse interaction state
        private Point _lastMousePosition;
        private bool _isPointerOver;
        private Point _startMousePosition;
        private bool _objectPlaced = false;
        private bool _noSelectionConfirm;
        private Gizmo? _gizmo;
        // The settings that the view reads for each frame.
        private readonly SettingsSnapshot<Panel3DSettings> _view;
        private Panel3DSettings View => _view.Value;
        private bool _gizmoEnabled = false;
        // Hold a strong reference to the currently open WPF ContextMenu so
        // the popup isn't GC'd before the user picks an item. All three
        // right-click branches (object / sector / selected geometry) now
        // use the WPF menus under TombEditor.Features.ContextMenus.
        private System.Windows.Controls.ContextMenu? _currentWpfContextMenu;
        private readonly MovementTimer _movementTimer;
        private HighlightedObjects _highlightedObjects = HighlightedObjects.Create(null);

        // Picking bounds for service objects.
        private const float _littleCubeRadius = 128.0f;

        // Render stats
        private readonly Stopwatch _flightClock = new();

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        private const uint GA_ROOT = 2; // Root window obtained by walking the chain of parent windows.
        private IntPtr _lastWindow { get; set; }

        /// <summary>Initializes a new instance of the <see cref="Panel3D"/> class, which hears the messages from now on.</summary>
        /// <param name="selection">The selection of the open level.</param>
        /// <param name="picks">What the user picked in the open level.</param>
        /// <param name="document">The document of the open level.</param>
        /// <param name="levelFog">The fog that the script of the game gives the open level.</param>
        /// <param name="undo">The undo history of the open level.</param>
        /// <param name="navigation">Goes to the rooms of the open level.</param>
        /// <param name="edits">What the pointer changes in the open level.</param>
        /// <param name="menus">The menus of the right button.</param>
        /// <param name="modes">The mode, the tool and the action of the editor.</param>
        /// <param name="viewport">The state of the view that the rest of the editor reads.</param>
        /// <param name="coloring">The colors of the sectors.</param>
        /// <param name="settings">The settings of the editor.</param>
        /// <param name="settingsAnnouncer">Announces the settings of the object brush.</param>
        /// <param name="notifications">Shows messages to the user.</param>
        /// <param name="cameraRequests">Hands the camera requests of the editor to the view.</param>
        /// <param name="messages">The messages of the services.</param>
        /// <param name="actions">Opens the window of an object.</param>
        /// <param name="strokes">Runs the strokes of the tools of extensions.</param>
        /// <param name="ids">Numbers the rooms and the objects for the extensions.</param>
        /// <param name="marks">The texts that extensions show.</param>
        /// <param name="enemyReach">Tells where the selected enemy of the open level can get to.</param>
        /// <param name="levelView">Hands the view to the extensions.</param>
        /// <param name="createGizmo">Makes the gizmo, which reads the settings of the view.</param>
        /// <param name="droppedFiles">Opens files that were dropped on the view.</param>
        /// <param name="localization">The texts of the view.</param>
        /// <param name="splitKeys">The keys that highlight a split, or <see langword="null"/> without key bindings.</param>
        public Panel3D(
            ICurrent<ISelectionService> selection,
            ICurrent<IPickService> picks,
            ICurrent<ILevelDocument> document,
            ICurrent<ILevelFogReading> levelFog,
            ICurrent<EditorUndoManager> undo,
            ICurrent<RoomNavigation> navigation,
            ViewportEdits edits,
            ViewportMenus menus,
            IModeService modes,
            IViewportService viewport,
            ISectorColoring coloring,
            ISettings settings,
            ISettingsAnnouncer settingsAnnouncer,
            INotificationService notifications,
            CameraRequests cameraRequests,
            ViewMessages messages,
            IPanelActions actions,
            ToolStrokes strokes,
            LevelIds ids,
            LevelMarks marks,
            ICurrent<IEnemyReachService> enemyReach,
            LevelView levelView,
            Func<Func<Panel3DSettings>, Gizmo> createGizmo,
            DroppedFiles droppedFiles,
            LevelDrops extensionDrops,
            ILocalizationService localization,
            SplitHighlightKeys? splitKeys = null)
        {
            // The viewport is a drop target for objects dragged from the browsers and for files.
            AllowDrop = true;
            _selection = selection;
            _picks = picks;
            _document = document;
            _levelFog = levelFog;
            _undo = undo;
            _navigation = navigation;
            _edits = edits;
            _menus = menus;
            _modes = modes;
            _viewport = viewport;
            _coloring = coloring;
            _settings = settings;
            _settingsAnnouncer = settingsAnnouncer;
            _notifications = notifications;
            _messages = messages;
            _actions = actions;
            _strokes = strokes;
            _ids = ids;
            _marks = marks;
            _enemyReach = enemyReach;
            _createGizmo = createGizmo;
            _droppedFiles = droppedFiles;
            _extensionDrops = extensionDrops;
            _localization = localization;
            _splitKeys = splitKeys;

            _view = new SettingsSnapshot<Panel3DSettings>(settings, Panel3DSettings.Read);
            RenderingFailed += (_, _) => StoreSafeModeAfterFailure();
            Listen();
            _cameraAttachment = cameraRequests.Attach(this);
            _gestureWatch = viewport.WatchGestures(() => IsGestureRunning);
            _extensionAttachment = levelView.Attach(this);

            _viewAnimation = new ViewAnimationTimer(CanAnimate, RedrawAnimations);

            _viewProjection = Matrix4x4.Identity;

            _movementTimer = new MovementTimer(MoveTimer_Tick);

            _flyModeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1) };
            _flyModeTimer.Tick += FlyModeTimer_Tick;
        }

        // The safe mode needs less graphics memory, so it helps at the next start only when drawing ran out of it.
        private void StoreSafeModeAfterFailure()
        {
            if (RenderingError is OutOfMemoryException)
                _ = _settings.SetAsync(ViewportSettings.SafeMode, true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _messages.Stop(this);
                _view.Dispose();
                _cameraAttachment?.Dispose();
                _gestureWatch?.Dispose();
                _extensionAttachment?.Dispose();

                _viewAnimation.Dispose();
                _levelRenderer?.Dispose();
                _movementTimer?.Dispose();
                ExitFlyMode(centerCursor: false);

                if (_flyModeTimer is not null)
                    _flyModeTimer.Tick -= FlyModeTimer_Tick;
                _flybyPreview?.Dispose();
                if (_currentWpfContextMenu != null)
                    _currentWpfContextMenu.IsOpen = false;
            }
            base.Dispose(disposing);
        }

        // Selects a room alone and leaves the camera where it is. A room that is selected first already stays as it is, with the other selected rooms.
        private void SelectRoom(Room room)
        {
            ISelectionService selection = _selection.Value;

            if (selection.Room != room)
                selection.SelectRooms([room]);
        }

        private bool CanUseGizmo()
        {
            if (_viewport.CameraPreview != CameraPreviewType.None || _selection.Value.Object is not { } selected || Camera is null)
                return false;

            if (selected is FlybyCameraInstance flyby)
            {
                const float minimumDistance = 512.0f;
                return Vector3.DistanceSquared(flyby.WorldPosition, _displayedCameraPosition) >= minimumDistance * minimumDistance;
            }

            return true;
        }

        protected override void OnPreviewKeyDown(PreviewKeyDownEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            // Block keyboard input during camera preview. Escape, which leaves the preview, is the gate of the key router's business: this handler runs before the router sees the key,
            // so leaving the preview here would let the same key run the command of Escape (cancel any action, which clears the selection) as well.
            if (_viewport.CameraPreview != CameraPreviewType.None)
                return;

            if (!_viewport.FlyMode && (ModifierKeys & (Keys.Control | Keys.Alt | Keys.Shift)) == Keys.None)
                _movementTimer.Engage(e.KeyCode);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);

            _movementTimer.Release(e.KeyCode);

            if (e.KeyCode is Keys.ShiftKey or Keys.ControlKey or Keys.Menu
                or Keys.LShiftKey or Keys.RShiftKey or Keys.LControlKey or Keys.RControlKey or Keys.LMenu or Keys.RMenu)
            {
                _brushWheelRemainder = 0;
            }

            if (_viewport.FlyMode && e.KeyCode == Keys.Menu)
                e.Handled = true;

            if (_modes.HighlightedSplit != 0 && _splitKeys is not null && _splitKeys.Current.Any(key => (key & Keys.KeyCode) == e.KeyCode))
                _modes.HighlightSplit(0);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            OnMouseWheelScroll(e.Delta, e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            OnMouseButtonDown(e.Button, e.Location, e.Clicks);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            OnMouseButtonUp(e.Button, e.Location);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            OnMouseDoubleClicked(e.Button, e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            OnMouseMoved(e.Button, e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isPointerOver = false;
            ClearGizmoHover(_gizmo);

            if (MovePointer(null))
                Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            OnMouseEntered();
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            OnMouseDragEntered(e);
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            OnMouseDragAndDrop(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);

            ExitFlyMode(centerCursor: false);
            _movementTimer.Stop();
            _brushWheelRemainder = 0;
            _modes.HighlightSplit(0);
        }
    }
}
