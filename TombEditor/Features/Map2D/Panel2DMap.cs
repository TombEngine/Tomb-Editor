using DarkUI.WPF;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Threading;
using TombEditor.Commands.CopyPaste;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.Features.ContextMenus;
using TombEditor.LevelFiles;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Settings;

#nullable disable


namespace TombEditor.Features.Map2D
{
    /// <summary>
    /// The 2D map view. Draws the level layout from the top down, hosts the
    /// <see cref="DepthBar"/> on the right edge, and supports room selection, dragging,
    /// depth probes and copy/paste of rooms.
    /// </summary>
    public partial class Panel2DMap : FrameworkElement, IDisposable
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        public Vector2 ViewPosition { get; set; } = new Vector2(60.0f, 60.0f);

        public float ViewScale
        {
            get { return _viewScale; }
            set
            {
                if (_settings is not null)
                {
                    value = Math.Min(value, _settings.Get(Map2DSettings.NavigationMaxZoom));
                    value = Math.Max(value, _settings.Get(Map2DSettings.NavigationMinZoom));
                }

                _viewScale = value;
            }
        }
        private float _viewScale = 6.0f;

        // What the map works with, from Attach on.
        private MapRooms _rooms;
        private ICurrent<LevelClipboard> _clipboard;
        private MapMenus _menus;
        private DroppedFiles _droppedFiles;
        private MapHint _hint;
        private IModeService _modes;
        private ISettings _settings;
        private ViewMessages _messages;
        private LevelMarks _marks;

        private DepthBar _depthBar;
        private IReadOnlyList<Room> _drawnSelection; // The selected rooms while the map draws itself
        private Room _roomMouseClicked;
        private HashSet<Room> _roomsToMove; // Set to a valid list only if room dragging is active
        private Vector2 _roomMouseOffset; // Relative vector to the position of the room for where it was clicked.
        private Vector2? _viewMoveMouseWorldCoord;
        private int? _currentlyEditedDepthProbeIndex;
        private Point _lastMousePosition;
        private IReadOnlyList<RoomClipboardData.ContourLine> _insertionContourLineData;
        private Vector2 _insertionDropPosition;
        private VectorInt2 _insertionCurrentOffset;
        private Point _startMousePosition;
        private VectorInt3 _overallDelta;
        private VectorInt3 _movedDelta; // How far the rooms really moved: a drag with Ctrl moves no room, it copies them.
        private bool _viewInitialized;

        // Keyboard navigation (replicates the previous MovementTimer acceleration).
        private readonly DispatcherTimer _movementTimer;
        private const float _moveAcceleration = 0.02f;
        private System.Windows.Input.Key _moveKey = System.Windows.Input.Key.None;
        private float _moveMultiplier;

        private int _mapSize = 100;

        private class SelectionArea
        {
            public Rectangle2 _area;
            public HashSet<Room> _roomSelectionCache;
            public HashSet<Room> GetRoomSelection(Panel2DMap parent)
            {
                if (_roomSelectionCache == null && _area.Size.Length() > 0.5f)
                    _roomSelectionCache = new HashSet<Room>(
                        parent.BoolCombine(parent._rooms.Selected,
                        parent._rooms.Level.ExistingRooms
                        .Where(room => parent._depthBar.CheckRoom(room))
                        .Where(room =>
                            room.Position.X + room.NumXSectors > Math.Min(_area.Start.X, _area.End.X) &&
                            room.Position.Z + room.NumZSectors > Math.Min(_area.Start.Y, _area.End.Y) &&
                            room.Position.X < Math.Max(_area.Start.X, _area.End.X) &&
                            room.Position.Z < Math.Max(_area.Start.Y, _area.End.Y))));
                return _roomSelectionCache;
            }
        }
        private SelectionArea _selectionArea;

        private Map2DPalette _palette;
        private const double _lineThickness = 1.0;
        private const double _nearestGridLines = 2.0; // Grid lines this close are gone; twice as far apart they have their full color
        private const double _probeRadius = 18;

        private System.Windows.Controls.ContextMenu _currentContextMenu;
        private IDisposable _themeSubscription;
        private bool _disposed;

        public Panel2DMap()
        {
            ClipToBounds = true;
            Focusable = true;
            FocusVisualStyle = null;
            SnapsToDevicePixels = true;
            AllowDrop = true;

            _movementTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _movementTimer.Tick += MoveTimerTick;

            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        /// <summary>Gives the map its services. It shows the open level and hears the messages from now on, until it is disposed.</summary>
        /// <param name="rooms">The rooms of the open level.</param>
        /// <param name="clipboard">Copies the rooms of the open level and adds copies to it.</param>
        /// <param name="menus">The menus of the right button.</param>
        /// <param name="droppedFiles">Opens files that are dropped on the map.</param>
        /// <param name="hint">Tells a new user how the map is used.</param>
        /// <param name="modes">Tells whether the map is shown.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="messages">Hands the messages to the map.</param>
        /// <param name="marks">What extensions show on the map.</param>
        internal void Attach(
            MapRooms rooms,
            ICurrent<LevelClipboard> clipboard,
            MapMenus menus,
            DroppedFiles droppedFiles,
            MapHint hint,
            IModeService modes,
            ISettings settings,
            ViewMessages messages,
            LevelMarks marks)
        {
            _rooms = rooms;
            _clipboard = clipboard;
            _menus = menus;
            _droppedFiles = droppedFiles;
            _hint = hint;
            _modes = modes;
            _settings = settings;
            _messages = messages;
            _marks = marks;

            _depthBar = new DepthBar(rooms);
            _depthBar.InvalidateParent += InvalidateVisual;
            _depthBar.SelectedRoom += selected => _rooms.Select(BoolCombine(_rooms.Selected, selected));

            messages.For(this)
                .On<LevelOpenedMessage>(static (map, _) => map.ShowLevel())
                .On<GameVersionChangedMessage>(static (map, _) => map.ShowLevel())
                .On<RoomSelectionChangedMessage>(static (map, _) => map.ShowRooms())
                .On<RoomGeometryChangedMessage>(static (map, _) => map.ShowRooms())
                .On<RoomPositionChangedMessage>(static (map, _) => map.ShowRooms())
                .On<RoomSectorPropertiesChangedMessage>(static (map, _) => map.ShowRooms())
                .On<RoomPropertiesChangedMessage>(static (map, _) => map.ShowRooms())
                .On<RoomListChangedMessage>(static (map, _) => map.ShowRooms())
                .On<LevelMarksChangedMessage>(static (map, _) => map.InvalidateVisual())
                .On<SettingsAppliedMessage>(static (map, _) => map.ShowSettings())
                .On<ModeChangedMessage>(static (map, _) => map.ShowHint());

            UpdatePalette();
            _themeSubscription = ThemeTokens.WhenChanged(this, OnThemeChanged);
            ShowLevel();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!_viewInitialized && ActualWidth > 0 && ActualHeight > 0)
            {
                ResetView();
                _viewInitialized = true;
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
            => _movementTimer.Stop();

        public void Dispose()
        {
            if (_disposed)
                return;

            _messages?.Stop(this);
            _themeSubscription?.Dispose();
            _movementTimer.Stop();
            _movementTimer.Tick -= MoveTimerTick;
            _insertionContourLineData = null;
            if (_currentContextMenu != null)
                _currentContextMenu.IsOpen = false;

            _disposed = true;
            GC.SuppressFinalize(this);
        }

        private void ShowLevel()
        {
            if (_disposed)
                return;

            ForgetAreaSelection();

            var engine = _rooms.Level.Settings.Engine;
            var newSize = engine.LimitOf(Limit.WorldDimensions);
            _mapSize = newSize > 0 ? newSize : 100;

            var floorHeight = engine.LimitOf(Limit.FloorHeight);
            _depthBar.MinDepth = -floorHeight;
            _depthBar.MaxDepth = floorHeight;

            InvalidateVisual();
        }

        private void ShowRooms()
        {
            if (_disposed)
                return;

            ForgetAreaSelection();
            UpdatePalette();

            if (_modes.Mode == EditorMode.Map2D)
                InvalidateVisual();
        }

        // The settings can change while the map is hidden, and it has to show them when it comes back.
        private void ShowSettings()
        {
            if (_disposed)
                return;

            ForgetAreaSelection();
            UpdatePalette();
            InvalidateVisual();
        }

        private void ShowHint()
        {
            if (!_disposed && _modes.Mode == EditorMode.Map2D)
                _hint.Show();
        }

        // The rooms in the area that is being drawn are looked up again.
        private void ForgetAreaSelection()
        {
            if (_selectionArea != null)
                _selectionArea._roomSelectionCache = null;
        }

        private void OnThemeChanged()
        {
            UpdatePalette();
            InvalidateVisual();
        }

        private void UpdatePalette()
        {
            _palette = Map2DPalette.Create(_settings.Get(ThemeSettings.Map2D), ViewColorScheme.Read(_settings), Map2DThemeColors.Read(this));
            _depthBar.Palette = _palette;
        }

        /// <summary>
        /// WPF replacement for modifier-key selection that reads the live keyboard modifier state.
        /// </summary>
        private IEnumerable<Room> BoolCombine(IEnumerable<Room> oldObjects, IEnumerable<Room> newObjects)
        {
            bool control = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control);
            bool shift = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift);

            if (control && shift)
                return oldObjects.Except(newObjects).ToList(); // Difference
            else if (control)
                return oldObjects.Union(newObjects).Except(oldObjects.Intersect(newObjects)).ToList(); // Either-or
            else if (shift)
                return oldObjects.Union(newObjects); // Union
            else
                return newObjects;
        }
    }
}
