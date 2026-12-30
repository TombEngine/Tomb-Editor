#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombEditor.Features.Dialogs.EventSetEditor
{
    /// <summary>
    /// Drives the pure-WPF node canvas for one <see cref="Event"/>: builds node/link view-models from
    /// the event's <see cref="TriggerNode"/> graph, and supports creating (from the function catalog),
    /// dragging, deleting and connecting (Next/Else) nodes. Selection handling lives in the
    /// <c>Selection</c> part of this class.
    /// </summary>
    public partial class NodeEditorViewModel : ObservableObject
    {
        private readonly Event _event;
        private readonly EventType _eventType;
        private readonly NodeEditorOptions _options;
        private readonly ArgumentDataProvider _provider;
        private readonly IDialogService _dialogService;
        private readonly IMessageService _messageService;
        private readonly IColorPickerService _colorPickerService;
        private readonly ILocalizationService _localizationService;

        public IReadOnlyList<NodeFunction> Functions { get; }
        public ObservableCollection<NodeViewModel> Nodes { get; } = new();
        public ObservableCollection<LinkViewModel> Links { get; } = new();

        /// <summary>Asks the view to scroll the given node into view (a purely visual concern).</summary>
        public event Action<NodeViewModel>? BringNodeIntoViewRequested;

        /// <summary>Raised after the user changed the event: its nodes, their links or arguments, or the call counter.</summary>
        public event Action? Edited;

        /// <summary>Raised to show a transient information toast next to the editor.</summary>
        public event Action<string>? MessageRequested;

        /// <summary>Supplied by the view: the visible part of the canvas, in canvas pixels (used to place new nodes).</summary>
        public Func<Rect>? ViewportProvider { get; set; }

        /// <summary>How many times the event may fire (0 = unlimited), edited via the call-count box.</summary>
        public int CallCounter
        {
            get => _event.CallCounter;
            set
            {
                if (_event.CallCounter == value)
                    return;

                _event.CallCounter = value;
                OnPropertyChanged();
                Edited?.Invoke();
            }
        }

        public double CanvasWidth => _options.CanvasExtent;
        public double CanvasHeight => _options.CanvasExtent;
        public double GridStep => _options.GridStep;
        public int GridSize => _options.GridSize;
        public bool LinksAsRopes => _options.LinksAsRopes;

        /// <summary>Gets or sets the world point at the center of the view (Y grows upwards), or null when the event never had one saved.</summary>
        public Vector2? SavedViewPosition
        {
            get => _event.NodePosition.X == float.MaxValue ? null : _event.NodePosition;
            set => _event.NodePosition = value ?? new Vector2(float.MaxValue);
        }

        public NodeEditorViewModel(Event evt, EventType eventType, IReadOnlyList<NodeFunction> functions, ArgumentDataProvider provider, NodeEditorOptions options,
            IDialogService? dialogService = null, IMessageService? messageService = null, IColorPickerService? colorPickerService = null,
            ILocalizationService? localizationService = null)
        {
            _event = evt;
            _eventType = eventType;
            Functions = functions;
            _provider = provider;
            _options = options;
            _dialogService = ServiceLocator.ResolveService(dialogService);
            _messageService = ServiceLocator.ResolveService(messageService);
            _colorPickerService = ServiceLocator.ResolveService(colorPickerService);
            _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

            // Group the function picker by Section (the default view is shared, so add only once).
            var functionsView = System.Windows.Data.CollectionViewSource.GetDefaultView(Functions);
            if (functionsView is not null && functionsView.GroupDescriptions.Count == 0)
                functionsView.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(NodeFunction.Section)));

            Rebuild();
        }

        /// <summary>Re-reads the call counter after the other event-editor mode changed it.</summary>
        public void RefreshCallCounter() => OnPropertyChanged(nameof(CallCounter));

        /// <summary>Reads the lists of the arguments of every node again after the level changed.</summary>
        public void RefreshArgumentLists()
        {
            // A node that got another function in its open list still shows the arguments of the old one until it is rebuilt.
            foreach (var argument in Nodes.Where(node => !_changedInOpenList.Contains(node)).SelectMany(static node => node.Arguments))
                argument.RefreshItems();
        }

        private void Rebuild()
        {
            // The view-models are recreated, so the selection is carried over by model node.
            // TriggerNode.GetHashCode depends on its mutable content (arguments, next node), so nodes are compared by reference.
            var previouslySelected = _selectedNodes.Select(n => n.Node).ToHashSet<TriggerNode>(ReferenceEqualityComparer.Instance);

            foreach (var link in Links)
                link.Detach();
            Links.Clear();
            Nodes.Clear();
            _changedInOpenList.Clear();

            var map = new Dictionary<TriggerNode, NodeViewModel>(ReferenceEqualityComparer.Instance);
            foreach (var node in TriggerNode.LinearizeNodes(_event.Nodes))
            {
                var function = Functions.FirstOrDefault(f => f.Signature == node.Function);
                var vm = new NodeViewModel(node, _options, function, _provider, _eventType)
                {
                    AvailableFunctions = Functions.Where(f => f.Conditional == (node is TriggerNodeCondition)).ToList(),
                    HasNodeFunctions = Functions.Count > 0
                };
                vm.FunctionChangeRequested += OnNodeFunctionChangeRequested;
                vm.Edited += () => Edited?.Invoke();
                map[node] = vm;
                Nodes.Add(vm);
            }

            foreach (var vm in Nodes)
            {
                if (vm.Node.Next is not null && map.TryGetValue(vm.Node.Next, out var next))
                    Links.Add(new LinkViewModel(vm, next, false, _options.LinksAsRopes));

                if (vm.Node is TriggerNodeCondition condition && condition.Else is not null && map.TryGetValue(condition.Else, out var elseVm))
                    Links.Add(new LinkViewModel(vm, elseVm, true, _options.LinksAsRopes));
            }

            SetSelection(Nodes.Where(n => previouslySelected.Contains(n.Node)));
        }

        // The nodes that got another function while their function list is open.
        private readonly HashSet<NodeViewModel> _changedInOpenList = [];

        /// <summary>Replaces the function of a node (chosen in the node's combo) and resets its arguments to the defaults.</summary>
        private void OnNodeFunctionChangeRequested(NodeViewModel nodeViewModel, NodeFunction function)
        {
            nodeViewModel.Node.Function = function.Signature;
            nodeViewModel.Node.Arguments.Clear();
            nodeViewModel.Node.FixArguments(function);
            Edited?.Invoke();

            // Rebuilding makes a new combo. Its list stays open while a search goes through the functions, so the new arguments show when it closes.
            if (!nodeViewModel.IsFunctionListOpen)
                RebuildLater();
            else if (_changedInOpenList.Add(nodeViewModel))
                nodeViewModel.PropertyChanged += OnFunctionListClosed;
        }

        private void OnFunctionListClosed(object? sender, PropertyChangedEventArgs e)
        {
            if (sender is not NodeViewModel nodeViewModel || e.PropertyName != nameof(NodeViewModel.IsFunctionListOpen))
                return;

            nodeViewModel.PropertyChanged -= OnFunctionListClosed;
            RebuildLater();
        }

        // Rebuilding inside the combo's own selection change would dispose the combo, so it is deferred.
        private void RebuildLater()
            => System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(Rebuild));

        private void SyncRootsAndRebuild(IEnumerable<TriggerNode>? knownNodes = null, bool isEdited = true)
        {
            var all = knownNodes ?? TriggerNode.LinearizeNodes(_event.Nodes);
            _event.Nodes = all.Where(n => n.Previous is null).ToList();
            Rebuild();

            if (isEdited)
                Edited?.Invoke();
        }

        // Node creation.

        [RelayCommand]
        private void AddActionNode() => AddNodeFromToolbar(false);

        [RelayCommand]
        private void AddConditionNode() => AddNodeFromToolbar(true);

        /// <summary>Toolbar Action / Condition buttons: Ctrl skips linking to the selected node, Alt links through Else.</summary>
        private void AddNodeFromToolbar(bool condition)
        {
            var modifiers = Keyboard.Modifiers;
            AddNodeOfKind(condition, modifiers != ModifierKeys.Control, modifiers == ModifierKeys.Alt);
        }

        /// <summary>Adds an action or condition node with the first function of its kind (a blank node when there is none).</summary>
        public void AddNodeOfKind(bool condition, bool linkToPrevious, bool linkToElse)
            => CreateNode(condition, Functions.FirstOrDefault(f => f.Conditional == condition), linkToPrevious, linkToElse, null);

        /// <summary>Parameter of <see cref="AddNodeAtPositionCommand"/>: a function plus the canvas position to drop it at.</summary>
        public sealed record AddNodeRequest(NodeFunction Function, double CanvasX, double CanvasY);

        /// <summary>Creates a node for a function at a specific canvas position (right-click or double-click add); Alt links through Else.</summary>
        [RelayCommand]
        private void AddNodeAtPosition(AddNodeRequest? request)
        {
            if (request is null)
                return;

            CreateNode(request.Function.Conditional, request.Function, true, Keyboard.Modifiers == ModifierKeys.Alt, new Point(request.CanvasX, request.CanvasY));
        }

        /// <summary>
        /// Creates an action node at the drop point for a scene object with a Lua name: the first action function taking
        /// that kind of object gets its name as the argument.
        /// </summary>
        public void CreateNodeForObject(PositionAndScriptBasedObjectInstance item, Point canvasPosition)
        {
            if (string.IsNullOrEmpty(item.LuaName))
                return;

            ArgumentType? needed = item switch
            {
                MoveableInstance => ArgumentType.Moveables,
                StaticInstance => ArgumentType.Statics,
                CameraInstance => ArgumentType.Cameras,
                FlybyCameraInstance => ArgumentType.FlybyCameras,
                SinkInstance => ArgumentType.Sinks,
                VolumeInstance => ArgumentType.Volumes,
                _ => null
            };

            if (needed is not { } neededType)
                return;

            var function = Functions.FirstOrDefault(f => !f.Conditional && f.Arguments.Any(a => a.Type == neededType));
            if (function is null)
                return;

            int argumentIndex = function.Arguments.FindIndex(a => a.Type == neededType);

            // The object may be newer than the lists, or have got another name since; the node would take the first entry instead of it.
            _provider.Invalidate();

            CreateNode(false, function, false, false, canvasPosition, node =>
            {
                if (argumentIndex < node.Arguments.Count)
                {
                    var argument = node.Arguments[argumentIndex];
                    argument.Value = TextExtensions.Quote(item.LuaName);
                    node.Arguments[argumentIndex] = argument;
                }
            });
        }
        private void CreateNode(bool condition, NodeFunction? function, bool linkToPrevious, bool linkToElse, Point? canvasPosition, Action<TriggerNode>? configure = null)
        {
            TriggerNode node = condition
                ? new TriggerNodeCondition { Name = _localizationService.Format("IfNodeName", Nodes.Count(n => n.IsCondition) + 1) }
                : new TriggerNodeAction { Name = _localizationService.Format("ActionNodeName", Nodes.Count(n => !n.IsCondition) + 1) };

            node.Color = NodeViewModel.GetDefaultColor(condition);
            node.Size = _options.DefaultNodeWidth;

            if (function is not null)
            {
                node.Function = function.Signature;
                node.FixArguments(function);
            }

            configure?.Invoke(node);

            if (canvasPosition is { } position)
                node.ScreenPosition = ToGridPosition(node, position.X, position.Y);
            else
                PlaceNode(node);

            if (linkToPrevious)
                LinkToSelectedNode(node, linkToElse);

            _event.Nodes.Add(node);
            SyncRootsAndRebuild();
            SelectSingle(Nodes.FirstOrDefault(n => n.Node == node));

            if (canvasPosition is null && SelectedNode is { } created)
                BringNodeIntoViewRequested?.Invoke(created);
        }

        /// <summary>Connects a new node below the selected one (Else first for conditions when requested or when Next is taken).</summary>
        private void LinkToSelectedNode(TriggerNode node, bool elseIfPossible)
        {
            if (SelectedNode?.Node is not { } selected || node.Previous is not null)
                return;

            if (selected is TriggerNodeCondition condition && (elseIfPossible || condition.Next is not null) && condition.Else is null)
                condition.Else = node;
            else if (selected.Next is null)
                selected.Next = node;
            else
                return;

            node.Previous = selected;
        }

        // Canvas Y grows downwards while the stored Y grows upwards. A new node is stored with its whole body on the canvas, where it is shown.
        private Vector2 ToGridPosition(TriggerNode node, double canvasX, double canvasY)
        {
            double step = _options.GridStep;
            var position = new Vector2((float)(canvasX / step), (float)(_options.GridSize - canvasY / step));

            return NodeCanvasBounds.Clamp(position, node.Size / step, EstimateHeight(node) / step, _options.GridSize);
        }

        // The real control height is not known before the node is shown; typical heights of a fresh condition and action node (96 DPI) stand in for it.
        private static double EstimateHeight(TriggerNode node) => node is TriggerNodeCondition ? 72.0 : 108.0;

        /// <summary>Picks a position for a new node below the selected node, or from the view when none is selected, stepping down until no node overlaps.</summary>
        private void PlaceNode(TriggerNode node)
        {
            double estimatedHeight = EstimateHeight(node);
            double width = node.Size;
            double step = _options.GridStep;

            double x, y;
            if (SelectedNode is { } selected)
            {
                x = selected.CanvasLeft + selected.Width / 2.0 - width / 2.0;
                y = selected.CanvasTop + selected.Height;
            }
            else
            {
                // View coordinates are mixed with pixels here, which places a new node near the view's top-left corner; that placement is kept so new nodes appear where users expect them.
                var viewport = ViewportProvider?.Invoke() ?? new Rect(0.0, 0.0, 0.0, 0.0);
                double viewX = (viewport.Left + viewport.Width / 2.0) / step;
                double viewY = _options.GridSize - (viewport.Top + viewport.Height / 2.0) / step;
                x = viewport.Left + viewX - width / (2.0 * step);
                y = viewport.Top + viewY;
            }

            double limit = _options.CanvasExtent;
            double marginX = Math.Floor(step / 2.0);
            double marginY = Math.Floor(step) * 2.0;
            bool colliding = true;
            while (colliding)
            {
                y += Math.Floor(step * 4.0);
                colliding = false;

                var rect = new Rect(x, y, width, estimatedHeight);
                rect.Inflate(marginX, marginY);

                foreach (var other in Nodes)
                {
                    var otherRect = new Rect(other.CanvasLeft, other.CanvasTop, other.Width, other.Height);
                    otherRect.Inflate(marginX, marginY);

                    // Touching edges do not collide (System.Drawing.Rectangle semantics), unlike Rect.IntersectsWith.
                    if (rect.Left < otherRect.Right && rect.Right > otherRect.Left && rect.Top < otherRect.Bottom && rect.Bottom > otherRect.Top)
                    {
                        colliding = true;
                        break;
                    }
                }

                if (y > limit)
                    break;
            }

            node.ScreenPosition = ToGridPosition(node, x, y);
        }

        // Clipboard (shared across events/instances within the session).

        private static List<TriggerNode>? _clipboard;

        public void CopySelected(bool cut)
        {
            // Only chain roots are cloned: Clone() already copies everything linked below a node.
            var selectedModels = _selectedNodes.Select(n => n.Node).ToHashSet<TriggerNode>(ReferenceEqualityComparer.Instance);
            var copied = selectedModels
                .Where(n => n.Previous is null || !selectedModels.Contains(n.Previous))
                .Select(n =>
                {
                    var clone = n.Clone();
                    clone.Previous = null;
                    return clone;
                })
                .ToList();

            if (cut)
            {
                _clipboard = copied;
                DeleteSelectedNode();
            }
            else if (copied.Count > 0)
            {
                _clipboard = copied;
                MessageRequested?.Invoke(_localizationService["NodesCopied"]);
            }
        }

        public void Paste()
        {
            if (_clipboard is null || _clipboard.Count == 0)
                return;

            // A pasted copy that would land exactly on an existing chain is nudged right and down.
            var offset = new Vector2(_options.GridSize / 64.0f, -_options.GridSize / 64.0f);

            foreach (var source in _clipboard)
            {
                if (_event.Nodes.Any(n => n.ScreenPosition == source.ScreenPosition))
                    source.ScreenPosition += offset;

                var clone = source.Clone();
                clone.Previous = null;
                _event.Nodes.Add(clone);
            }

            SyncRootsAndRebuild();

            if (Nodes.FirstOrDefault(n => n.Node == _event.Nodes.FirstOrDefault()) is { } first)
                BringNodeIntoViewRequested?.Invoke(first);
        }

        // Deleting.

        [RelayCommand(CanExecute = nameof(HasSelectedNode))]
        private void DeleteSelectedNode()
        {
            if (!HasSelectedNode)
                return;

            foreach (var node in _selectedNodes.Select(n => n.Node).ToList())
                RemoveFromGraph(node);

            ClearSelection();
            SyncRootsAndRebuild();
        }

        /// <summary>Detaches a node from its neighbors (children become roots) and removes it from the event.</summary>
        private void RemoveFromGraph(TriggerNode node)
        {
            if (node.Previous is not null)
            {
                if (node.Previous.Next == node)
                    node.Previous.Next = null;
                if (node.Previous is TriggerNodeCondition previousCondition && previousCondition.Else == node)
                    previousCondition.Else = null;

                node.Previous = null;
            }

            if (node.Next is not null)
            {
                node.Next.Previous = null;
                _event.Nodes.Add(node.Next);
                node.Next = null;
            }

            if (node is TriggerNodeCondition condition && condition.Else is not null)
            {
                condition.Else.Previous = null;
                _event.Nodes.Add(condition.Else);
                condition.Else = null;
            }

            _event.Nodes.Remove(node);
        }

        /// <summary>Deletes a specific node (context-menu action), selecting it first.</summary>
        [RelayCommand]
        private void DeleteNode(NodeViewModel? node)
        {
            if (node is null)
                return;

            SelectSingle(node);
            DeleteSelectedNode();
        }

        // Node-action toolbar commands (operate on the last selected node unless stated otherwise).

        [RelayCommand(CanExecute = nameof(HasSelectedNode))]
        private async Task RenameSelectedAsync()
        {
            if (SelectedNode is not { } node)
                return;

            var inputBox = new InputBoxWindowViewModel(title: _localizationService["RenameNodeTitle"], label: _localizationService["RenameNodeLabel"], initialValue: node.Title);
            if (await _dialogService.ShowDialogAsync(this, inputBox))
                node.Title = inputBox.Value;
        }

        [RelayCommand(CanExecute = nameof(HasSelectedNode))]
        private void ColorSelected()
        {
            if (SelectedNode is { } node)
                PickNodeColor(node);
        }

        /// <summary>Picks a color for a specific node (context-menu action).</summary>
        [RelayCommand]
        private void SetColor(NodeViewModel? node)
        {
            if (node is not null)
                PickNodeColor(node);
        }

        private void PickNodeColor(NodeViewModel node)
        {
            var current = (node.BodyBrush as SolidColorBrush)?.Color ?? Colors.Gray;
            var oldColor = new Vector3(current.R, current.G, current.B) / 255.0f;

            // Live-preview while picking; restore the old color on cancel.
            Vector3? picked = _colorPickerService.PickColor(oldColor, c => node.SetColor(ColorConversion.ToColor(c)));
            node.SetColor(ColorConversion.ToColor(picked ?? oldColor));
        }

        /// <summary>Toggles the lock of every selected node.</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedNode))]
        private void LockSelected()
        {
            foreach (var node in _selectedNodes)
                node.IsLocked = !node.IsLocked;
        }

        /// <summary>Gets whether the event has any node (enables Clear and Export).</summary>
        public bool HasNodes => Nodes.Count > 0;

        /// <summary>Exports the whole node graph as a Lua function to the clipboard.</summary>
        [RelayCommand(CanExecute = nameof(HasNodes))]
        private void Export()
        {
            var script = ScriptingUtils.ParseNodes(_event.Nodes, "ExportedNodeFunction");
            if (string.IsNullOrEmpty(script))
                return;

            if (!ClipboardText.TrySetText(script))
                return;

            MessageRequested?.Invoke(_localizationService["ExportDone"]);
        }

        /// <summary>Removes every node in the event after asking for confirmation (the "Clear" toolbar action).</summary>
        [RelayCommand(CanExecute = nameof(HasNodes))]
        private void ClearNodes()
        {
            if (_messageService.ShowConfirmation(_localizationService["ClearNodesMessage"], _localizationService["ClearNodesTitle"], isRisky: true))
                ClearAllNodes();
        }

        /// <summary>Removes every node in the event without asking (the Shift+Delete shortcut).</summary>
        public void ClearAllNodes()
        {
            if (!HasNodes)
                return;

            _event.Nodes = new List<TriggerNode>();
            ClearSelection();
            SyncRootsAndRebuild();
        }

        /// <summary>Finds a node by its (case-insensitive) name (the "Find" toolbar action) and brings it into view.</summary>
        [RelayCommand]
        private async Task FindNodeAsync()
        {
            var inputBox = new InputBoxWindowViewModel(title: _localizationService["FindNodeTitle"], label: _localizationService["FindNodeLabel"], initialValue: SelectedNode?.Title ?? string.Empty);
            if (!await _dialogService.ShowDialogAsync(this, inputBox))
                return;

            // Nothing happens when no node matches.
            var node = Nodes.FirstOrDefault(n => n.Title.Contains(inputBox.Value, StringComparison.OrdinalIgnoreCase));
            if (node is null)
                return;

            SelectSingle(node);
            BringNodeIntoViewRequested?.Invoke(node);
        }

        // Connections. A link is dragged from a grip: picking up a grip detaches its current link, and
        // dropping on an invalid target leaves the node detached.

        /// <summary>Detaches whatever is linked at the given grip of a node when a link drag starts from it.</summary>
        public void BeginLinkDrag(TriggerNode node, NodeConnection connection)
        {
            // Collected before detaching: the node that loses its link is no longer reachable from the roots and must stay in the event.
            var allNodes = TriggerNode.LinearizeNodes(_event.Nodes).ToList();
            bool isLinked = GetLinked(node, connection) is not null;

            switch (connection)
            {
                case NodeConnection.Previous:
                    DetachFromParent(node);
                    break;

                case NodeConnection.Next when node.Next is not null:
                    node.Next.Previous = null;
                    node.Next = null;
                    break;

                case NodeConnection.Else when node is TriggerNodeCondition { Else: not null } condition:
                    condition.Else.Previous = null;
                    condition.Else = null;
                    break;
            }

            SyncRootsAndRebuild(allNodes, isLinked);
        }

        private static TriggerNode? GetLinked(TriggerNode node, NodeConnection connection) => connection switch
        {
            NodeConnection.Previous => node.Previous,
            NodeConnection.Next => node.Next,
            _ => (node as TriggerNodeCondition)?.Else
        };

        /// <summary>Gets whether a link dragged from <paramref name="dragMode"/> of a node may end on the given grip of the target.</summary>
        private static bool CanConnect(TriggerNode dragged, NodeConnection dragMode, TriggerNode target, NodeConnection targetMode)
        {
            if (dragged == target || targetMode == dragMode)
                return false;

            // Next and Else grips never connect to each other.
            if (targetMode != NodeConnection.Previous && dragMode != NodeConnection.Previous)
                return false;

            if (WouldCycle(dragged, target, targetMode != NodeConnection.Previous))
                return false;

            return targetMode switch
            {
                NodeConnection.Next => target.Next is null,
                NodeConnection.Previous => target.Previous is null,
                _ => target is TriggerNodeCondition { Else: null }
            };
        }

        /// <summary>Finds the grip of the target node under the given point that accepts a link dragged from <paramref name="dragMode"/>.</summary>
        public bool TryFindSnapGrip(TriggerNode dragged, NodeConnection dragMode, NodeViewModel? target, Point position, out NodeConnection targetMode)
        {
            targetMode = default;

            if (target is null || !target.IsEditable)
                return false;

            IEnumerable<NodeConnection> candidates = dragMode == NodeConnection.Previous
                ? new[] { NodeConnection.Next, NodeConnection.Else }.OrderBy(m => Math.Abs(position.X - target.GetGripSpan(m).Left - target.GetGrip(m).Width / 2.0))
                : [NodeConnection.Previous];

            foreach (var mode in candidates)
            {
                // A link connects only when the cursor is over the target grip (forgiving near misses by 4 px).
                var grip = target.GetGrip(mode);
                var gripArea = new Rect(target.CanvasLeft + grip.Left, target.CanvasTop + grip.Top, grip.Width, grip.Height);
                gripArea.Inflate(4.0, 4.0);

                if (!gripArea.Contains(position) || !CanConnect(dragged, dragMode, target.Node, mode))
                    continue;

                targetMode = mode;
                return true;
            }

            return false;
        }

        /// <summary>Ends a link drag on another node: connects to the grip under the drop point when it accepts the link.</summary>
        public void CompleteLinkDrag(TriggerNode dragged, NodeConnection dragMode, NodeViewModel? target, Point dropPosition)
        {
            if (target is not null && TryFindSnapGrip(dragged, dragMode, target, dropPosition, out var targetMode))
                Connect(dragged, dragMode, target.Node, targetMode);
        }
        private void Connect(TriggerNode dragged, NodeConnection dragMode, TriggerNode target, NodeConnection targetMode)
        {
            switch (targetMode)
            {
                case NodeConnection.Previous:
                    if (dragged is TriggerNodeCondition condition && dragMode == NodeConnection.Else)
                        condition.Else = target;
                    else
                        dragged.Next = target;

                    target.Previous = dragged;
                    break;

                case NodeConnection.Next:
                    dragged.Previous = target;
                    target.Next = dragged;
                    break;

                case NodeConnection.Else when target is TriggerNodeCondition targetCondition:
                    dragged.Previous = target;
                    targetCondition.Else = dragged;
                    break;
            }

            SyncRootsAndRebuild();
        }

        private static void DetachFromParent(TriggerNode node)
        {
            if (node.Previous is not { } parent)
                return;

            if (parent.Next == node)
                parent.Next = null;
            if (parent is TriggerNodeCondition parentCondition && parentCondition.Else == node)
                parentCondition.Else = null;

            node.Previous = null;
        }

        /// <summary>Walks the chain from <paramref name="target"/> (backwards, or forwards through Next and Else) looking for <paramref name="incoming"/>.</summary>
        private static bool WouldCycle(TriggerNode incoming, TriggerNode target, bool backwards)
        {
            if (incoming == target)
                return true;

            if (backwards)
                return target.Previous is not null && WouldCycle(incoming, target.Previous, backwards);

            return (target.Next is not null && WouldCycle(incoming, target.Next, backwards)) ||
                   (target is TriggerNodeCondition { Else: not null } condition && WouldCycle(incoming, condition.Else, backwards));
        }
    }
}
