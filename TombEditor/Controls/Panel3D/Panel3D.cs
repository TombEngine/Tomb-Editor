#nullable enable

using Cursors = System.Windows.Input.Cursors;
using DragEventArgs = TombLib.Input.PointerDragEventArgs;
using KeyEventArgs = TombLib.Input.EditorKeyEventArgs;
using Keys = TombLib.Input.EditorKey;
using MouseEventArgs = TombLib.Input.PointerEventArgs;
using PreviewKeyDownEventArgs = TombLib.Input.PreviewEditorKeyEventArgs;
using RenderingPanel = TombLib.WPF.Controls.Rendering.RenderingPanel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using TombEditor.Commands;
using TombEditor.Commands.Navigation;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Settings;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Services;

namespace TombEditor.Controls.Panel3D
{
    public partial class Panel3D : RenderingPanel, ICameraRequests, IViewReader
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
        public bool ShowFlyModeCrosshair { get; set; } = true;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool HideTransparentFaces { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool BilinearFilter { get; set; }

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

        // Overall state
        private readonly Editor _editor;

        // The edits that the mouse makes, held by the view so that a drag makes none of them again.
        private readonly SectorServices _sectors;
        private readonly SectorGestures _sectorGestures;
        private readonly RoomRebuild _roomRebuild;
        private readonly RoomMoves _roomMoves;

        // The level sessions, whose services the view reads where it starts a piece of work (a click), never holding one beyond it.
        private readonly ILevelSessionHost _sessions;
        // The state of the view that the rest of the editor reads (the fly mode, the camera preview, the hidden selection), the coloring of the sectors that it draws, and the
        // attachment through which the camera requests of the editor reach this view.
        private readonly IViewportService _viewport;
        private readonly ISectorColoring _coloring;
        // Opens the window of an object, which belongs to a feature slice.
        private readonly Action<ObjectInstance, IWindowOwner> _editObject;
        private readonly IDisposable? _cameraAttachment;
        private readonly IDisposable? _readerAttachment;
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
        private Point _startMousePosition;
        private bool _objectPlaced = false;
        private bool _doSectorSelection;
        // The Ctrl+Shift drag that adds sectors to the selection or takes them out; null for a drag that selects a new rectangle.
        private SectorRegionDrag? _sectorRegionDrag;
        // The press that began a sector selection, which selects the picked half of a split sector until it turns into a drag.
        private SectorClick? _sectorClick;
        private bool _noSelectionConfirm;
        private Gizmo? _gizmo;
        // The settings that the view reads for each frame.
        private readonly SettingsSnapshot<Panel3DSettings>? _view;
        private Panel3DSettings View => _view!.Value;
        private bool _gizmoEnabled = false;
        // Hold a strong reference to the currently open WPF ContextMenu so
        // the popup isn't GC'd before the user picks an item. All three
        // right-click branches (object / sector / selected geometry) now
        // use the WPF menus under TombEditor.Features.ContextMenus.
        private System.Windows.Controls.ContextMenu? _currentWpfContextMenu;
        private ToolHandler _toolHandler;
        private readonly MovementTimer _movementTimer;
        private bool _dragObjectPicked = false;
        private bool _dragObjectMoved = false;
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

        public Panel3D(ILevelSessionHost sessions, IViewportService viewport, ISectorColoring coloring, CameraRequests cameraRequests, ViewReader viewReader, Action<ObjectInstance, IWindowOwner> editObject)
        {
            // The viewport is a drop target for objects dragged from the browsers and for files.
            AllowDrop = true;
            _sessions = sessions;
            _viewport = viewport;
            _coloring = coloring;
            _editObject = editObject;

            if (Editor.Instance is not null)
            {
                _editor = Editor.Instance;
                _sectors = SectorServices.For(_editor);
                _sectorGestures = new SectorGestures(_editor);
                _roomRebuild = new RoomRebuild(_editor);
                _roomMoves = new RoomMoves(_editor);
                _view = new SettingsSnapshot<Panel3DSettings>(_editor.Settings, Panel3DSettings.Read);
                RenderingFailed += (_, _) => StoreSafeModeAfterFailure();
                _editor.EditorEventRaised += EditorEventRaised;
                _cameraAttachment = cameraRequests.Attach(this);
                _readerAttachment = viewReader.Attach(this);

                _viewProjection = Matrix4x4.Identity;

                _toolHandler = new ToolHandler(this);
                _movementTimer = new MovementTimer(MoveTimer_Tick);

                _flyModeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1) };
                _flyModeTimer.Tick += FlyModeTimer_Tick;
            }
        }

        // The safe mode needs less graphics memory, so it helps at the next start only when drawing ran out of it.
        private void StoreSafeModeAfterFailure()
        {
            if (RenderingError is OutOfMemoryException)
                _ = _editor.Settings.SetAsync(ViewportSettings.SafeMode, true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_editor is not null)
                {
                    _editor.EditorEventRaised -= EditorEventRaised;
                    _view?.Dispose();
                    _cameraAttachment?.Dispose();
                    _readerAttachment?.Dispose();
                }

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

        private bool CanUseGizmo()
        {
            if (_viewport.CameraPreview != CameraPreviewType.None || _editor.SelectedObject is null || Camera is null)
                return false;

            if (_editor.SelectedObject is FlybyCameraInstance flyby)
            {
                const float minimumDistance = 512.0f;
                return Vector3.DistanceSquared(flyby.WorldPosition, _displayedCameraPosition) >= minimumDistance * minimumDistance;
            }

            return true;
        }

        // The keys of the HighlightSplit commands, which end the highlight when one is released; the key bindings give them.
        private static IReadOnlyList<Keys> SplitHighlightHotkeys
            => ServiceLocator.GetService<SplitHighlightKeys>()?.Current ?? [];

        private void EditorEventRaised(IEditorEvent obj)
        {
            // Update FOV
            if (obj is Editor.ConfigurationChangedEvent)
            {
                Camera.FieldOfView = _editor.Settings.Get(ViewportSettings.FieldOfView) * (float)(Math.PI / 180);
            }

            FollowLevelRevision(obj);

            // Move camera position with room movements
            if (obj is Editor.RoomPositionChangedEvent && _editor.Mode == EditorMode.Map2D && _currentRoomLastPos.HasValue)
            {
                Camera.MoveCameraLinear(_editor.SelectedRoom.WorldPos - _currentRoomLastPos.Value);
                _currentRoomLastPos = _editor.SelectedRoom.WorldPos;
            }
            else if (obj is Editor.SelectedRoomChangedEvent || obj is Editor.ModeChangedEvent)
                _currentRoomLastPos = _editor.SelectedRoom.WorldPos;

            if (obj is Editor.ModeChangedEvent or Editor.ToggleFlyModeEvent)
                _brushWheelRemainder = 0;

            // Reset tool handler state
            if (obj is Editor.ModeChangedEvent ||
                obj is Editor.ToolChangedEvent ||
               obj is Editor.SelectedRoomChangedEvent && _editor.Tool.Tool != EditorToolType.PortalDigger)
            {
                _toolHandler?.Disengage();
            }

            if (obj is Editor.RoomSectorPropertiesChangedEvent or Editor.ObjectChangedEvent { Object: PortalInstance })
                _visibility.InvalidatePortals();

            if (obj is Editor.ObjectChangedEvent { Object: MemoInstance, ChangeType: ObjectChangeType.Add or ObjectChangeType.Remove } memoChange)
                _visibility.InvalidateMemos(memoChange.Room);

            if (obj is Editor.ObjectChangedEvent { Object: GhostBlockInstance } ghostChange)
                _levelRenderer?.InvalidateGhostBlocks(ghostChange.Room);

            if (obj is IEditorRoomEvent roomEvent)
            {
                var room = roomEvent.Room;

                // The seam tint of the geometry view reads the textures of the faces, so a repaint rebuilds that view too while it is shown.
                if (obj is Editor.RoomTextureChangedEvent && !_drawSeamCracks)
                    _levelRenderer?.InvalidateRoomTextures(room);
                else if (obj is Editor.RoomLightingChangedEvent)
                    _levelRenderer?.InvalidateRoomLighting(room);
                else
                    InvalidateRoom(room);

                if (obj is Editor.RoomGeometryChangedEvent or Editor.RoomPositionChangedEvent)
                {
                    foreach (var portal in room.Portals)
                        InvalidateRoom(portal.AdjoiningRoom);
                }

                // The seam tint of a room depends on the faces beyond its portals, flip rooms included: hiding a room or retexturing a face changes it too.
                if (_drawSeamCracks && obj is Editor.RoomGeometryChangedEvent or Editor.RoomPositionChangedEvent or Editor.RoomPropertiesChangedEvent or Editor.RoomTextureChangedEvent)
                    InvalidateSeamNeighbours(room);
            }

            if (obj is Editor.ObjectChangedEvent { Object: LightInstance light } change)
                _levelRenderer?.InvalidateRoomLighting(change.ChangeType == ObjectChangeType.Remove ? change.Room : light.Room);

            if (obj is Editor.RoomListChangedEvent ||
                obj is Editor.LoadedWadsChangedEvent ||
                obj is Editor.LoadedTexturesChangedEvent ||
                obj is Editor.LoadedImportedGeometriesChangedEvent ||
                obj is Editor.GameVersionChangedEvent ||
                obj is Editor.LevelChangedEvent)
                InvalidateLevel();

            if (obj is Editor.ConfigurationChangedEvent or SectorColoringManager.ChangeSectorColoringInfoEvent)
                _levelRenderer?.InvalidateSectorColors();

            if (obj is Editor.ObjectBrushSettingsChangedEvent)
                Invalidate();

            // Update drawing
            if (_editor.Mode != EditorMode.Map2D)
                if (obj is Editor.ObjectChangedEvent ||
                    obj is Editor.SelectedObjectChangedEvent ||
                    obj is IEditorRoomEvent ||
                    obj is SectorColoringManager.ChangeSectorColoringInfoEvent ||
                    obj is Editor.ConfigurationChangedEvent ||
                    obj is Editor.SelectedSectorsChangedEvent ||
                    obj is Editor.HighlightedSectorChangedEvent ||
                    obj is Editor.SelectedRoomChangedEvent ||
                    obj is Editor.SelectedRoomsChangedEvent ||
                    obj is Editor.ModeChangedEvent ||
                    obj is Editor.ToolChangedEvent ||
                    obj is Editor.LoadedWadsChangedEvent ||
                    obj is Editor.LoadedTexturesChangedEvent ||
                    obj is Editor.LoadedImportedGeometriesChangedEvent ||
                    obj is Editor.MergedStaticsChangedEvent ||
                    obj is Editor.EventSetsChangedEvent ||
                    obj is Editor.GameVersionChangedEvent ||
                    obj is Editor.HideSelectionEvent ||
                    obj is Editor.EditorFocusedEvent)
                    Invalidate(false);



            // Update cursor
            if (obj is Editor.ActionChangedEvent)
            {
                IEditorAction currentAction = ((Editor.ActionChangedEvent)obj).Current;
                bool hasCrossCursor = currentAction is EditorActionPlace || currentAction is EditorActionRelocateCamera;
                Cursor = hasCrossCursor ? Cursors.Cross : Cursors.Arrow;
            }

            // Update camera preview from dialog or timeline scrub.
            if (obj is Editor.CameraPreviewFrameEvent frameEvent)
            {
                if (frameEvent.FlybyCameraInstance != null)
                    UpdateFlybyFramePreview(frameEvent.FlybyCameraInstance);
                else if (frameEvent.Frame.HasValue && _viewport.CameraPreview == CameraPreviewType.Static && _flybyPreview != null)
                {
                    _flybyPreview.SetStaticFrame(Camera, frameEvent.Frame.Value);
                    Invalidate();
                }
            }

            // Stop camera animation if level is changing
            if (obj is Editor.LevelChangedEvent)
            {
                ExitFlyMode(centerCursor: false);
                _movementTimer.Stop(true);

                if (_viewport.CameraPreview != CameraPreviewType.None)
                    ToggleCameraPreview(false);
            }

            // Move the camera to what an agent shows the user.
            if (obj is FocusViewEvent focusEvent)
                FocusCamera(focusEvent.Focus);

            if (obj is Editor.SelectedObjectChangedEvent selectionChange)
            {
                _highlightedObjects = HighlightedObjects.CreateCombined(_editor.UndoManager.Selection.Objects);
                _gizmo?.ResetInteraction();

                if (_gizmoEnabled)
                {
                    CancelPointer();

                    if (selectionChange.Previous is GhostBlockInstance { Room: { } room })
                        _editor.RoomSectorPropertiesChange(room);
                }
            }

            if (obj is Editor.HighlightedSplitChangedEvent)
                Invalidate(false);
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

            if (_editor.HighlightedSplit != 0 && SplitHighlightHotkeys.Any(key => (key & Keys.KeyCode) == e.KeyCode))
                _editor.HighlightedSplit = 0;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            OnMouseWheelScroll(e.Delta, e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            // The other buttons turn and move the camera.
            RememberPointer(e.Location, pressed: e.Button == TombLib.Input.PointerButtons.Left);
            OnMouseButtonDown(e.Button, e.Location);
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
            RememberPointer(e.Location, pressed: false);
            OnMouseMoved(e.Button, e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _pointerTrail.Leave(DisplayedView);
            ClearGizmoHover(_gizmo);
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

            if (_editor is null)
                return;

            ExitFlyMode(centerCursor: false);
            _movementTimer.Stop();
            _brushWheelRemainder = 0;
            _editor.HighlightedSplit = 0;
        }
    }
}
