#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.WPF;

namespace TombEditor.Features.Dialogs.EventSetEditor
{
    /// <summary>
    /// View-model for a single node on the WPF node canvas, wrapping a <see cref="TriggerNode"/>.
    /// Position is stored on the model as a 0-256 grid coordinate where Y grows upwards (the script export orders orphaned chains by it); the canvas maps it to pixels via
    /// <see cref="_gridStep"/> and flips Y.
    /// </summary>
    public partial class NodeViewModel : ObservableObject
    {
        public const double GripWidth = 200.0;
        public const double GripHeight = 6.0;
        public const double ShownGripInset = 8.0;

        private const double ConditionGripWidth = GripWidth / 2.0;

        private static readonly Vector3 GrayBackground = new(60.0f / 255.0f, 63.0f / 255.0f, 65.0f / 255.0f);
        private static readonly Vector3 ConditionTint = new(0.8f, 1.0f, 0.8f);
        private static readonly Vector3 ActionTint = new(0.8f, 0.8f, 1.0f);

        private readonly NodeEditorOptions _options;
        private readonly double _gridStep;
        private NodeFunction? _function;

        private static int _topZIndex;

        /// <summary>Stacking order on the canvas; the last clicked or moved node is raised above the others.</summary>
        [ObservableProperty]
        private int _zIndex;

        public void BringToFront() => ZIndex = ++_topZIndex;

        public TriggerNode Node { get; }
        public ObservableCollection<ArgumentViewModel> Arguments { get; } = new();

        /// <summary>Gets what the node panel lays out: this node (standing for its function selector) followed by its arguments.</summary>
        public IReadOnlyList<object> LayoutItems { get; }
        public event Action? Moved;

        /// <summary>Raised after the user changed the node or an argument of it.</summary>
        public event Action? Edited;

        public NodeViewModel(TriggerNode node, NodeEditorOptions options, NodeFunction? function, ArgumentDataProvider provider, EventType eventType)
        {
            Node = node;
            _options = options;
            _gridStep = options.GridStep;
            _function = function;
            IsUnsupported = function?.IsUnsupported(eventType) ?? false;

            if (function != null)
            {
                node.FixArguments(function);
                foreach (var layout in function.Arguments)
                {
                    int index = node.Arguments.FindIndex(a => a.Name == layout.Name);
                    if (index >= 0)
                        Arguments.Add(new ArgumentViewModel(node.Arguments, index, layout, provider));
                }
            }

            foreach (ArgumentViewModel argument in Arguments)
                argument.Edited += () => Edited?.Invoke();

            LayoutItems = [this, .. Arguments];
        }

        /// <summary>Gets the color a new node starts with: the gray background tinted green for conditions and blue for actions.</summary>
        public static Vector3 GetDefaultColor(bool condition) => GrayBackground * (condition ? ConditionTint : ActionTint);

        public bool IsCondition => Node is TriggerNodeCondition;

        /// <summary>Functions that can be chosen for this node (same kind as the node), shown in the node's function combo.</summary>
        public System.Collections.Generic.IReadOnlyList<NodeFunction> AvailableFunctions { get; set; } = System.Array.Empty<NodeFunction>();

        /// <summary>Raised when the user picks another function in the node's combo.</summary>
        public event Action<NodeViewModel, NodeFunction>? FunctionChangeRequested;

        /// <summary>Gets or sets whether the function list of the node is open, where a search can go on to the next function.</summary>
        [ObservableProperty]
        private bool _isFunctionListOpen;

        public NodeFunction? SelectedFunction
        {
            get => _function;
            set
            {
                if (value is null || ReferenceEquals(value, _function))
                    return;

                _function = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FunctionDescription));
                OnPropertyChanged(nameof(FunctionName));
                FunctionChangeRequested?.Invoke(this, value);
            }
        }

        public bool HasArguments => Arguments.Count > 0;

        /// <summary>The node's function is not usable with the event type being edited (#1156).</summary>
        public bool IsUnsupported { get; }

        // Without any catalog the node shows another notice.
        private bool IsMissing => _function is null && HasNodeFunctions && Node.Function.Length > 0;

        /// <summary>Gets the text drawn above the node: its name, or a warning when its function is not supported by the event type or no catalog has it.</summary>
        public string LabelText => IsUnsupported
            ? AppLocalization.Instance["TombEditor.NodeEditor.NotSupported"]
            : IsMissing ? string.Format(AppLocalization.Instance["TombEditor.NodeEditor.MissingFunction"], Node.Function) : Node.Name;

        /// <summary>Gets the tooltip of the function combo: the function description with line breaks.</summary>
        public string FunctionDescription => TombLib.Utils.TextExtensions.SingleLineToMultiLine(_function?.Description ?? string.Empty);

        public bool ShowGrips => _options.ShowGrips;

        /// <summary>Gets or sets whether any node function exists at all; without one the node shows a notice instead of the combo.</summary>
        public bool HasNodeFunctions { get; set; } = true;

        /// <summary>Gets the margin of the node content, leaving room for the side grip strip when shown.</summary>
        public Thickness ContentMargin => new(8.0 + (_options.ShowGrips ? ShownGripInset : 0.0), 8.0, 8.0, 8.0);

        public bool IsLocked
        {
            get => Node.Locked;
            set
            {
                if (Node.Locked == value) return;
                Node.Locked = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsEditable));
                Edited?.Invoke();
            }
        }

        public bool IsEditable => !Node.Locked;

        public Brush BodyBrush
        {
            get
            {
                var c = Node.Color == Vector3.Zero ? GetDefaultColor(IsCondition) : Node.Color;
                var brush = new SolidColorBrush(ColorConversion.ToColor(c));
                brush.Freeze();
                return brush;
            }
        }

        public void SetColor(Color color)
        {
            var value = new Vector3(color.R / 255.0f, color.G / 255.0f, color.B / 255.0f);

            if (Node.Color == value)
                return;

            Node.Color = value;
            OnPropertyChanged(nameof(BodyBrush));
            Moved?.Invoke();
            Edited?.Invoke();
        }

        public string Title
        {
            get => Node.Name;
            set
            {
                if (Node.Name == value)
                    return;

                Node.Name = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LabelText));
                Edited?.Invoke();
            }
        }

        public string FunctionName => (_function?.Name ?? Node.Function) is { Length: > 0 } name ? name : AppLocalization.Instance["TombEditor.NodeEditor.NoFunction"];
        public double Width => Node.Size;

        [ObservableProperty] private double _height = 64;
        [ObservableProperty] private bool _isSelected;

        partial void OnHeightChanged(double value)
        {
            OnPropertyChanged(nameof(CanvasTop));
            RaisePorts();
        }

        // A stored position off the canvas is shown on it but only written back when the node is moved, so opening an event changes nothing.
        private Vector2 GridPosition => NodeCanvasBounds.Clamp(Node.ScreenPosition, Width / _gridStep, Height / _gridStep, _options.GridSize);

        public double CanvasLeft
        {
            get => GridPosition.X * _gridStep;
            set => SetGridPosition(Math.Round(value) / _gridStep, GridPosition.Y);
        }

        public double CanvasTop
        {
            get => (_options.GridSize - GridPosition.Y) * _gridStep;
            set => SetGridPosition(GridPosition.X, _options.GridSize - Math.Round(value) / _gridStep);
        }

        private void SetGridPosition(double gx, double gy)
        {
            Vector2 previous = Node.ScreenPosition;

            Node.ScreenPosition = NodeCanvasBounds.Clamp(new Vector2((float)gx, (float)gy), Width / _gridStep, Height / _gridStep, _options.GridSize);
            OnPropertyChanged(nameof(CanvasLeft));
            OnPropertyChanged(nameof(CanvasTop));
            RaisePorts();

            if (Node.ScreenPosition != previous)
                Edited?.Invoke();
        }

        /// <summary>Gets the grip bar of a connection, relative to the node's top-left corner.</summary>
        public Rect GetGrip(NodeConnection connection)
        {
            double width = Width;
            double bottom = Height - GripHeight;

            return connection switch
            {
                NodeConnection.Previous => new Rect(width / 2.0 - GripWidth / 2.0, 0.0, GripWidth, GripHeight),
                NodeConnection.Next when IsCondition => new Rect(Math.Floor(width / 3.0) - ConditionGripWidth / 2.0, bottom, ConditionGripWidth, GripHeight),
                NodeConnection.Next => new Rect(width / 2.0 - GripWidth / 2.0, bottom, GripWidth, GripHeight),
                _ => new Rect(width - Math.Floor(width / 3.0) - ConditionGripWidth / 2.0, bottom, ConditionGripWidth, GripHeight)
            };
        }

        /// <summary>Gets the horizontal span through the middle of a grip bar, in canvas pixels.</summary>
        public NodeLinkRenderer.Span GetGripSpan(NodeConnection connection)
        {
            var grip = GetGrip(connection);
            return new NodeLinkRenderer.Span(CanvasLeft + grip.Left, CanvasLeft + grip.Right, CanvasTop + grip.Top + grip.Height / 2.0);
        }

        private void RaisePorts()
        {
            OnPropertyChanged(nameof(PreviousGrip));
            OnPropertyChanged(nameof(NextGrip));
            OnPropertyChanged(nameof(ElseGrip));
            Moved?.Invoke();
        }

        // Grip bars drawn over the node (relative to the node).

        public Rect PreviousGrip => GetGrip(NodeConnection.Previous);
        public Rect NextGrip => GetGrip(NodeConnection.Next);
        public Rect ElseGrip => GetGrip(NodeConnection.Else);
    }

    /// <summary>A rendered connection (<c>Next</c> or <c>Else</c>) between two nodes.</summary>
    public partial class LinkViewModel : ObservableObject
    {
        public NodeViewModel From { get; }
        public NodeViewModel To { get; }
        public bool IsElse { get; }
        private readonly bool _asRope;

        public LinkViewModel(NodeViewModel from, NodeViewModel to, bool isElse, bool asRope = true)
        {
            _asRope = asRope;
            From = from;
            To = to;
            IsElse = isElse;
            From.Moved += RaiseEndpoints;
            To.Moved += RaiseEndpoints;
        }

        public void Detach()
        {
            From.Moved -= RaiseEndpoints;
            To.Moved -= RaiseEndpoints;
        }

        public Geometry Geometry => NodeLinkRenderer.CreateGeometry(
            From.GetGripSpan(IsElse ? NodeConnection.Else : NodeConnection.Next), To.GetGripSpan(NodeConnection.Previous), _asRope);

        private Brush LinkBrush => NodeLinkRenderer.CreateBrush(GetColor(), IsElse, _asRope, NodeLinkRenderer.ConnectedOpacity);

        public Brush? Stroke => _asRope ? LinkBrush : null;
        public Brush? Fill => _asRope ? null : LinkBrush;
        public double StrokeThickness => NodeLinkRenderer.GetThickness(_asRope);

        private Vector3 GetColor() => From.Node.Color == Vector3.Zero ? NodeViewModel.GetDefaultColor(From.IsCondition) : From.Node.Color;

        private void RaiseEndpoints()
        {
            OnPropertyChanged(nameof(Geometry));
            OnPropertyChanged(nameof(Stroke));
            OnPropertyChanged(nameof(Fill));
        }
    }
}
