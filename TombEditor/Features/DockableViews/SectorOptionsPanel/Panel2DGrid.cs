#nullable enable

using NLog;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Workbench.Settings;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

/// <summary>
/// Displays the selected room as a compact 2D sector grid.
/// </summary>
public partial class Panel2DGrid : FrameworkElement, IDisposable
{
    private static readonly Logger logger = LogManager.GetCurrentClassLogger();

    private const double BorderThickness = 1.0;
    private const double MinZoom = 1.0;
    private const double MaxZoom = 12.0;
    private const double MouseWheelZoomBase = 1.15;
    private const double KeyboardZoomBase = 1.2;
    private const double KeyboardPanStep = 48.0;
    private const double DragPanEdgeMargin = 8.0;
    private const double DragPanMaxStep = 4.0;
    private const float SelectionFillOpacity = 0.3f;
    private static readonly TimeSpan DragPanInterval = TimeSpan.FromMilliseconds(16.0);

    private static readonly Pen GridPen = BrushHelpers.CreateFrozenPen(Color.FromArgb(140, 0, 0, 0), BorderThickness);
    private static readonly Pen BorderPen = BrushHelpers.CreateFrozenPen(Colors.Black, BorderThickness);
    private static readonly Pen SelectedPortalPen = BrushHelpers.CreateFrozenPen(Colors.YellowGreen, 2.0);
    private static readonly Pen SelectedTriggerPen = BrushHelpers.CreateFrozenPen(Colors.White, 2.0);
    private static readonly Brush DetachedFloorHalfBrush = BrushHelpers.CreateFrozenBrush(Color.FromArgb(90, 0, 96, 255));
    private static readonly Pen DetachedCeilingHalfPen = BrushHelpers.CreateFrozenPen(Color.FromRgb(0, 96, 255), 1.5);
    private static readonly Brush DesignPlaceholderBrush = BrushHelpers.CreateFrozenBrush(Color.FromRgb(50, 50, 50));

    private SectorGridActions? _actions;
    private ISettings? _settings;
    private ISectorColoring? _coloring;
    private ViewMessages? _messages;
    private LevelMarks? _marks;
    // The colors that the grid draws with.
    private SettingsSnapshot<ColorScheme>? _colors;
    private readonly DispatcherTimer _dragPanTimer;
    private Room? _room;
    private bool _doSectorSelection;
    // The Ctrl or Ctrl+Shift drag that adds sectors to the selection or takes them out; null for a drag that selects a new rectangle.
    private SectorRegionDrag? _sectorRegionDrag;
    private bool _disposed;
    private double _viewOffsetX;
    private double _viewOffsetY;
    private double _viewScale = 1.0;
    private MouseButton? _panButton;
    private bool _panThresholdPending;
    private bool _panWarpPending;
    private CursorWarpResult _panWarpTarget;
    private Point _lastDragPosition;
    private Point _lastPanPosition;
    private ToolTip? _selectionToolTip;

    /// <summary>
    /// Gets or sets the room displayed by the grid.
    /// </summary>
    public Room? Room
    {
        get => _room;
        set
        {
            if (_room == value)
                return;

            _room = value;
            CoerceViewOffset();
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Panel2DGrid"/> class.
    /// </summary>
    public Panel2DGrid()
    {
        ClipToBounds = true;
        Focusable = true;
        FocusVisualStyle = null;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;

        _dragPanTimer = new DispatcherTimer { Interval = DragPanInterval };
        _dragPanTimer.Tick += DragPanTimerTick;
    }

    /// <summary>Shows the selected room from now on, and lets the user select its sectors. Before that, the grid draws a placeholder.</summary>
    /// <param name="actions">What the user does in the grid.</param>
    /// <param name="settings">The settings, with the colors.</param>
    /// <param name="coloring">The colors and the order of the kinds of sector.</param>
    /// <param name="messages">The messages that change what the grid shows.</param>
    /// <param name="marks">What extensions show in the grid.</param>
    internal void Attach(SectorGridActions actions, ISettings settings, ISectorColoring coloring, ViewMessages messages, LevelMarks marks)
    {
        _actions = actions;
        _settings = settings;
        _coloring = coloring;
        _messages = messages;
        _marks = marks;
        _colors = new SettingsSnapshot<ColorScheme>(settings, ViewColorScheme.Read);

        messages.For(this)
            .On<SectorColoringChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<LevelMarksChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<GameVersionChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<SectorSelectionChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<RoomSectorPropertiesChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<ObjectChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<RoomGeometryChangedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<SettingsAppliedMessage>(static (grid, _) => grid.InvalidateVisual())
            .On<ObjectSelectionChangedMessage>(static (grid, change) =>
            {
                if (change.Previous is SectorBasedObjectInstance || change.Current is SectorBasedObjectInstance)
                    grid.InvalidateVisual();
            })
            .On<ActionChangedMessage>(static (grid, change) => grid.UpdateCursor(change.Current is EditorActionRelocateCamera))
            .On<RoomSelectionChangedMessage>(static (grid, change) =>
            {
                if (change.IsOtherRoom)
                    grid.Room = change.Current[0];
            });

        Room = actions.SelectedRoom;
        InvalidateVisual();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        _messages?.Stop(this);
        _colors?.Dispose();

        _dragPanTimer.Stop();
        _dragPanTimer.Tick -= DragPanTimerTick;
        CloseSelectionToolTip();

        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
