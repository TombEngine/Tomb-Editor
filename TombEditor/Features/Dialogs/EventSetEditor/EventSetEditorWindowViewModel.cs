#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Naming;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Triggers;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombEditor.Features.Dialogs.EventSetEditor
{
    /// <summary>
    /// Edits the level's live global and volume <see cref="EventSet"/> lists; Cancel restores the state at open.
    /// The node graph of each event is edited in <c>NodeEditorView</c>.
    /// </summary>
    internal partial class EventSetEditorWindowViewModel : DialogViewModel
    {
        private readonly ViewMessages _messages;
        private readonly EventSetEditorLevel _level;
        private readonly ICurrent<ISelectionService> _selection;
        private readonly ISettings _settings;
        private readonly List<EventSet> _usedList;
        private VolumeInstance? _instance;

        // The state at open, restored by a Cancel and by the one undo step that an OK close pushes.
        private readonly EventSetsSnapshot _undoSnapshot;
        private readonly bool _wasSavedAtOpen;

        // The change number of the level for as long as only this window changed it.
        private int _ownChangeNumber;

        // The editor is modeless and works on copies of the event sets, so undo and redo wait until it is closed.
        private IDisposable? _undoBlock;

        private readonly IMessageService _messageService;
        private readonly IDialogService _dialogService;
        private readonly ILocalizationService _localizationService;

        private bool _lockUi;
        private bool _levelChanged;
        public bool Cancelled { get; private set; }

        public bool GlobalMode { get; }
        public bool GenericMode => GlobalMode || _instance == null;
        public bool ShowVolumeOptions => !GenericMode;

        /// <summary>Activators belong to a volume event set, whether or not a volume is selected.</summary>
        public bool ShowActivators => !GlobalMode;

        public List<NodeFunction> NodeFunctions => ScriptingUtils.NodeFunctions;
        public List<string> ScriptFunctions { get; }

        private readonly ArgumentDataProvider _argumentProvider;
        private bool _argumentRefreshPending;
        private bool _isClosed;

        /// <summary>Root rows of the event-set tree (folders + sets outside any folder).</summary>
        public ObservableCollection<SetTreeNode> TreeRoots { get; } = new();
        public IReadOnlyList<EventType> EventTypes { get; }

        private HashSet<string> _collapsedFolders => GlobalMode
            ? _level.Level.Settings.CollapsedGlobalEventSetFolders
            : _level.Level.Settings.CollapsedVolumeEventSetFolders;

        /// <summary>Suppresses tree-event feedback (expansion sync, selection echo) while rebuilding.</summary>
        private bool _lockTree;

        public EventSetEditorWindowViewModel(
            ViewMessages messages,
            EventSetEditorLevel level,
            ICurrent<ISelectionService> selection,
            ISettings settings,
            INotificationService notifications,
            bool global,
            VolumeInstance? instance = null,
            IMessageService? messageService = null,
            IDialogService? dialogService = null,
            ILocalizationService? localizationService = null)
        {
            _messages = messages;
            _level = level;
            _selection = selection;
            _settings = settings;
            _messageService = ServiceLocator.ResolveService(messageService);
            _dialogService = ServiceLocator.ResolveService(dialogService);
            _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

            _usedList = global ? level.Level.Settings.GlobalEventSets : level.Level.Settings.VolumeEventSets;
            _instance = instance;
            GlobalMode = global;
            UpdateTitle();

            EventTypes = global ? Event.GlobalEventTypes : Event.VolumeEventTypes;
            ScriptFunctions = ScriptingUtils.GetAllFunctionNames(level.Level.Settings.MakeAbsolute(level.Level.Settings.TenLuaScriptFile));
            _argumentProvider = new ArgumentDataProvider(level, ScriptFunctions);
            LevelScript = new LevelScriptViewModel(level);
            LevelScript.Edited += MarkEdited;
            TreeRoots.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasTreeNodes));

            _undoSnapshot = EventSetsSnapshot.Capture(level.Level);
            _wasSavedAtOpen = !level.HasUnsavedChanges;
            _ownChangeNumber = level.ChangeNumber;

            BuildTree();

            // Generic mode does not preselect a set.
            if (!GenericMode)
                SelectedSet = _instance!.EventSet;

            if (ScriptingUtils.NodeCatalogProblems.Count > 0)
                notifications.Notify(string.Join("\n", ScriptingUtils.NodeCatalogProblems), PopupType.Warning);

            messages.For(this)
                .On<LevelOpenedMessage>(static (window, _) => window.CloseWithLevel())
                .On<ObjectSelectionChangedMessage>(static (window, _) => window.FollowVolume(window._selection.Value.Object as VolumeInstance))
                .On<EventSetsChangedMessage>(static (window, _) =>
                {
                    window.RefreshArgumentLists();
                    window.RepopulateSets();
                })
                .On<LoadedScriptsChangedMessage>(static (window, _) =>
                {
                    window.RefreshArgumentLists();
                    window.ReloadScriptFunctions();
                })
                .On<ObjectChangedMessage>(static (window, change) => window.RefreshArgumentLists(change.ChangeType == ObjectChangeType.Change))
                .On<RoomListChangedMessage>(static (window, _) => window.RefreshArgumentLists())
                .On<LoadedWadsChangedMessage>(static (window, _) => window.RefreshArgumentLists())
                .On<LoadedSoundCatalogsChangedMessage>(static (window, _) => window.RefreshArgumentLists());

            // Last, so that a failing constructor does not leave undo blocked.
            _undoBlock = level.BlockUndo(_localizationService["UndoBlocked"]);
        }

        // The snapshot we hold belongs to the old level, so a level switch must close without restoring.
        private void CloseWithLevel()
        {
            _levelChanged = true;
            ReleaseUndoBlock();
            RequestClose(true);
        }

        /// <summary>Keeps the lists in the nodes up to date with the objects, rooms, wads, sounds and event sets of the level.</summary>
        private void RefreshArgumentLists(bool isListKept = false)
        {
            _argumentProvider.Invalidate();

            // An object that is moved changes with every step, and stays in the lists.
            if (isListKept || _argumentRefreshPending)
                return;

            // Many changes at once, such as a paste, are read once.
            _argumentRefreshPending = true;

            Dispatcher.CurrentDispatcher.BeginInvoke(() =>
            {
                _argumentRefreshPending = false;

                if (!_isClosed)
                    NodeEditor?.RefreshArgumentLists();
            });
        }

        /// <summary>Re-reads the level script after it was changed or replaced, keeping the shared function list instance.</summary>
        private void ReloadScriptFunctions()
        {
            var settings = _level.Level.Settings;
            var functions = ScriptingUtils.GetAllFunctionNames(settings.MakeAbsolute(settings.TenLuaScriptFile));

            ScriptFunctions.Clear();
            ScriptFunctions.AddRange(functions);
            LevelScript.Reload();
        }

        /// <summary>Gets or sets the width of the list of the event sets, which the settings keep.</summary>
        public int ListWidth
        {
            get => _settings.Get(UiStateSettings.EventSetEditorSplitterDistance);
            set => _ = _settings.SetAsync(UiStateSettings.EventSetEditorSplitterDistance, value);
        }

        /// <summary>Raised to show a transient warning next to the editor (invalid event set names).</summary>
        public event Action<string>? WarningRequested;

        /// <summary>Gets whether the event set list has anything to search in.</summary>
        public bool HasTreeNodes => TreeRoots.Count > 0;

        public bool HasSelectedSet => SelectedSet != null;

        private void UpdateTitle()
            => Title = GenericMode
                ? _localizationService[GlobalMode ? "TitleGlobal" : "TitleVolume"]
                : _localizationService.Format("TitleVolumeSpecific", _instance!.ToShortString());

        /// <summary>Follows the editor's 3D selection to another volume.</summary>
        private void FollowVolume(VolumeInstance? instance)
        {
            if (GlobalMode)
            {
                if (instance is not null)
                    InfoRequested?.Invoke(_localizationService["VolumeRealtimeEditInfo"]);

                return;
            }

            _instance = instance;
            OnPropertyChanged(nameof(GenericMode));
            OnPropertyChanged(nameof(ShowVolumeOptions));
            UpdateTitle();
            OnPropertyChanged(nameof(EnableVolume));
            OnPropertyChanged(nameof(DetectInAdjacentRooms));

            if (!GenericMode)
                SelectedSet = _instance!.EventSet;
        }

        /// <summary>Rebuilds the set list after an external change (<see cref="EventSetsChangedMessage"/>).</summary>
        private void RepopulateSets()
        {
            if (_repopulating)
                return;

            _repopulating = true;
            var current = SelectedSet;

            BuildTree();

            if (!GenericMode)
                SelectedSet = _instance?.EventSet;
            else
                SelectedSet = current != null && _usedList.Contains(current) ? current : FirstAvailableSet();

            _repopulating = false;
        }

        private bool _repopulating;

        // Event-set folder tree (#1156).

        /// <summary>Rebuilds the whole tree from <see cref="_usedList"/> + the sets' Folder paths.</summary>
        private void BuildTree()
        {
            _lockTree = true;

            var collapsed = new HashSet<string>(_collapsedFolders);
            TreeRoots.Clear();

            foreach (var set in _usedList)
                GetOrCreateFolderChildren(set.Folder, out var parent).Add(Attach(SetTreeNode.Leaf(set), parent));

            foreach (var node in AllNodes().Where(n => n.IsFolder))
                node.IsExpanded = !collapsed.Contains(node.FolderPath);

            _lockTree = false;
        }

        private IEnumerable<SetTreeNode> AllNodes() => TreeRoots.SelectMany(r => r.SelfAndDescendants());

        private SetTreeNode? FindNodeBySet(EventSet set) => AllNodes().FirstOrDefault(n => n.Set == set);

        private EventSet? FirstAvailableSet() => AllNodes().FirstOrDefault(n => !n.IsFolder)?.Set;

        private SetTreeNode Attach(SetTreeNode node, SetTreeNode? parent)
        {
            node.Parent = parent;
            node.ExpansionChanged += OnNodeExpansionChanged;
            return node;
        }

        /// <summary>Returns the child collection for the given "/"-separated folder path, creating folder nodes as needed.</summary>
        private ObservableCollection<SetTreeNode> GetOrCreateFolderChildren(string? path, out SetTreeNode? parent)
        {
            parent = null;
            var collection = TreeRoots;

            if (string.IsNullOrEmpty(path))
                return collection;

            foreach (var part in path.Split(new[] { SetTreeNode.FolderSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                var existing = collection.FirstOrDefault(n => n.IsFolder && n.DisplayName == part);
                if (existing == null)
                {
                    existing = Attach(SetTreeNode.Folder(part), parent);
                    collection.Add(existing);
                }
                parent = existing;
                collection = existing.Children;
            }

            return collection;
        }

        private void OnNodeExpansionChanged()
        {
            if (_lockTree)
                return;

            _collapsedFolders.Clear();
            foreach (var node in AllNodes())
                if (node.IsFolder && !node.IsExpanded)
                    _collapsedFolders.Add(node.FolderPath);
        }

        /// <summary>Writes the tree structure back to the sets' Folder paths and rebuilds the level list in tree order.</summary>
        private void SyncFoldersFromTree()
        {
            var rows = AllNodes().Where(node => node.Set is not null).ToList();

            if (rows.Select(node => node.Set).SequenceEqual(_usedList, ReferenceEqualityComparer.Instance) && rows.All(node => node.Set!.Folder == FolderOf(node)))
                return;

            _usedList.Clear();

            foreach (var node in rows)
            {
                node.Set!.Folder = FolderOf(node);
                _usedList.Add(node.Set);
            }

            MarkEdited();
        }

        private static string FolderOf(SetTreeNode node) => node.Parent?.FolderPath ?? string.Empty;

        /// <summary>Selection echo from the view's TreeView. Folder rows clear the set editor.</summary>
        [ObservableProperty] private SetTreeNode? _selectedNode;

        partial void OnSelectedNodeChanged(SetTreeNode? value)
        {
            if (_lockTree)
                return;

            _syncingTreeSelection = true;
            SelectedSet = value?.Set;
            _syncingTreeSelection = false;

            // Folder rows do not change SelectedSet, so refresh delete availability explicitly.
            RefreshCommandStates();
        }

        private bool _syncingTreeSelection;

        private void SelectNodeFor(EventSet? set)
        {
            if (_syncingTreeSelection)
                return;

            var node = set != null ? FindNodeBySet(set) : null;

            _lockTree = true;
            foreach (var n in AllNodes())
                n.IsSelected = n == node;
            for (var p = node?.Parent; p != null; p = p.Parent)
                p.IsExpanded = true;
            SelectedNode = node;
            _lockTree = false;

            OnNodeExpansionChanged();
        }

        /// <summary>Folder for newly created/cloned sets, derived from the current tree selection.</summary>
        private string TargetFolder()
        {
            if (SelectedNode == null)
                return string.Empty;
            if (SelectedNode.IsFolder)
                return SelectedNode.FolderPath;
            return SelectedNode.Parent?.FolderPath ?? string.Empty;
        }

        /// <summary>Selects the next row after the selected one that matches the search text (search popup).</summary>
        [RelayCommand]
        private void FindNextSet(string text)
        {
            var match = SetTreeSearch.FindNext(AllNodes().ToList(), SelectedNode, text, true);
            if (match is null)
                return;

            if (match.IsFolder)
                SelectFolderNode(match);
            else
                SelectedSet = match.Set;
        }

        private bool FolderNameExists(IEnumerable<SetTreeNode> siblings, string name, SetTreeNode? exclude = null)
            => siblings.Any(n => n.IsFolder && n != exclude && string.Equals(n.DisplayName, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Prompts until a unique sibling folder name is given; null on cancel/empty.</summary>
        private async Task<string?> PromptUniqueFolderNameAsync(string title, string prompt, string initialValue, IEnumerable<SetTreeNode> siblings, SetTreeNode? exclude = null)
        {
            string current = initialValue;
            while (true)
            {
                var inputVm = new InputBoxWindowViewModel(title, prompt, current);
                if (!await _dialogService.ShowDialogAsync(this, inputVm))
                    return null;

                string name = inputVm.Value.Trim();
                if (string.IsNullOrEmpty(name))
                    return null;

                if (!FolderNameExists(siblings, name, exclude))
                    return name;

                _messageService.ShowError(_localizationService["FolderExists"]);
                current = name;
            }
        }

        [RelayCommand]
        private async Task NewFolderAsync()
        {
            string parentFolder = TargetFolder();
            var siblings = GetOrCreateFolderChildren(parentFolder, out _);

            string? name = await PromptUniqueFolderNameAsync(
                _localizationService["NewFolderTitle"], _localizationService["NewFolderPrompt"],
                _localizationService["NewFolderDefaultName"], siblings);
            if (name == null)
                return;

            string fullPath = string.IsNullOrEmpty(parentFolder) ? name : parentFolder + SetTreeNode.FolderSeparator + name;
            GetOrCreateFolderChildren(fullPath, out var folder);
            if (folder != null)
                SelectFolderNode(folder);
        }

        private void SelectFolderNode(SetTreeNode folder)
        {
            _lockTree = true;
            foreach (var n in AllNodes())
                n.IsSelected = n == folder;
            for (var p = folder.Parent; p != null; p = p.Parent)
                p.IsExpanded = true;
            SelectedNode = folder;
            _lockTree = false;

            _syncingTreeSelection = true;
            SelectedSet = null;
            _syncingTreeSelection = false;
        }

        /// <summary>Renames a folder node (double-click in the view), keeping sibling names unique.</summary>
        public async Task RenameFolderAsync(SetTreeNode node)
        {
            if (!node.IsFolder)
                return;

            var siblings = node.Parent?.Children ?? TreeRoots;
            string? name = await PromptUniqueFolderNameAsync(
                _localizationService["RenameFolderTitle"], _localizationService["RenameFolderPrompt"],
                node.DisplayName, siblings, node);
            if (name == null || name == node.DisplayName)
                return;

            node.DisplayName = name;
            SyncFoldersFromTree();
            OnNodeExpansionChanged();
        }

        /// <summary>Gets whether <see cref="MoveNode"/> would change something: a node cannot go into or beside itself or what it holds.</summary>
        public bool CanMoveNode(SetTreeNode node, SetTreeNode? target, SetDropPlace place)
        {
            if (target == node || (target?.IsDescendantOf(node) ?? false))
                return false;

            if (target is null || place == SetDropPlace.Into)
                return target is null ? TreeRoots.LastOrDefault() != node : target.IsFolder && node.Parent != target;

            if (node.Parent != target.Parent)
                return true;

            var siblings = target.Parent?.Children ?? TreeRoots;
            int distance = siblings.IndexOf(node) - siblings.IndexOf(target);

            return distance != (place == SetDropPlace.Before ? -1 : 1);
        }

        /// <summary>
        /// Moves a node (set or folder) into a folder or beside another node, or to the end of the top level when there is no target. Used by drag-drop.
        /// </summary>
        public void MoveNode(SetTreeNode node, SetTreeNode? target, SetDropPlace place = SetDropPlace.Into)
        {
            if (!CanMoveNode(node, target, place))
                return;

            var targetFolder = place == SetDropPlace.Into ? target : target?.Parent;
            var targetCollection = targetFolder?.Children ?? TreeRoots;

            if (node.IsFolder && FolderNameExists(targetCollection, node.DisplayName, node))
            {
                _messageService.ShowError(_localizationService["FolderExists"]);
                return;
            }

            var sourceCollection = node.Parent?.Children ?? TreeRoots;
            var selected = SelectedNode;

            // The tree view selects its first row when the selected one goes, and a selected set is given to the volume.
            _lockTree = true;
            sourceCollection.Remove(node);
            node.Parent = targetFolder;

            int index = target is null || place == SetDropPlace.Into
                ? targetCollection.Count
                : targetCollection.IndexOf(target) + (place == SetDropPlace.After ? 1 : 0);

            targetCollection.Insert(index, node);

            if (targetFolder != null)
                targetFolder.IsExpanded = true;

            _lockTree = false;

            if (selected is { IsFolder: true })
                SelectFolderNode(selected);
            else
                SelectNodeFor(selected?.Set);

            SyncFoldersFromTree();
            OnNodeExpansionChanged();
        }

        // Selection.

        [ObservableProperty] private EventSet? _selectedSet;
        [ObservableProperty] private EventType _selectedEventType;
        [ObservableProperty] private Event? _currentEvent;

        partial void OnSelectedSetChanged(EventSet? value)
        {
            // The volume takes the set that is picked. It keeps its set when none is selected, as on a folder row.
            if (!GenericMode && value != null && !ReferenceEquals(_instance!.EventSet, value))
            {
                _instance.EventSet = value;
                MarkEdited();
            }

            SelectNodeFor(value);

            _lockUi = true;

            if (value != null)
            {
                _name = value.Name;
                OnPropertyChanged(nameof(Name));
                LoadActivators(value);
                SelectedEventType = value.LastUsedEvent;
                CurrentEvent = value.Events.TryGetValue(value.LastUsedEvent, out var evt) ? evt : null;
            }
            else
            {
                _name = string.Empty;
                OnPropertyChanged(nameof(Name));
                CurrentEvent = null;
            }

            _lockUi = false;
            OnPropertyChanged(nameof(HasSelectedSet));
            RefreshCommandStates();
        }

        /// <summary>Gets the tooltip describing when the selected event occurs.</summary>
        public string SelectedEventTooltip => _localizationService["EventTooltip_" + SelectedEventType];

        partial void OnSelectedEventTypeChanged(EventType value)
        {
            OnPropertyChanged(nameof(SelectedEventTooltip));

            if (_lockUi || SelectedSet == null)
                return;
            SelectedSet.LastUsedEvent = value;
            CurrentEvent = SelectedSet.Events.TryGetValue(value, out var evt) ? evt : null;
        }

        // Per-event editor (node graph + level-script modes).

        [ObservableProperty] private NodeEditorViewModel? _nodeEditor;

        /// <summary>Level-script mode panel (function list, argument, call count).</summary>
        public LevelScriptViewModel LevelScript { get; }

        public bool HasCurrentEvent => CurrentEvent != null;

        /// <summary>Gets or sets whether the selected event is enabled by default.</summary>
        public bool CurrentEventEnabled
        {
            get => CurrentEvent?.Enabled ?? false;
            set
            {
                if (CurrentEvent == null || CurrentEvent.Enabled == value)
                    return;

                CurrentEvent.Enabled = value;
                OnPropertyChanged();
                MarkEdited();
            }
        }

        partial void OnCurrentEventChanged(Event? value)
        {
            WadSoundPlayer.StopSample();

            if (NodeEditor is { } previous)
            {
                previous.MessageRequested -= OnNodeEditorMessage;
                previous.Edited -= MarkEdited;
            }

            NodeEditor = value != null
                ? new NodeEditorViewModel(value, SelectedEventType, NodeFunctions, _argumentProvider, NodeEditorOptions.FromSettings(_settings))
                : null;

            if (NodeEditor is { } current)
            {
                current.MessageRequested += OnNodeEditorMessage;
                current.Edited += MarkEdited;
            }

            LevelScript.SetEvent(value);

            OnPropertyChanged(nameof(HasCurrentEvent));
            OnPropertyChanged(nameof(CurrentEventEnabled));
            OnPropertyChanged(nameof(IsNodeEditorMode));
            OnPropertyChanged(nameof(IsLevelScriptMode));
            OnPropertyChanged(nameof(IsNodeEditorShown));
        }

        /// <summary>Raised to show a transient information toast next to the editor (copied nodes, exported graph).</summary>
        public event Action<string>? InfoRequested;

        private void OnNodeEditorMessage(string message) => InfoRequested?.Invoke(message);

        public bool IsNodeEditorMode
        {
            get => CurrentEvent != null && CurrentEvent.Mode == EventSetMode.NodeEditor;
            set => SwitchMode(value, EventSetMode.NodeEditor);
        }

        /// <summary>The node editor is shown (disabled) even before a set is selected.</summary>
        public bool IsNodeEditorShown => !IsLevelScriptMode;

        public bool IsLevelScriptMode
        {
            get => CurrentEvent != null && CurrentEvent.Mode == EventSetMode.LevelScript;
            set => SwitchMode(value, EventSetMode.LevelScript);
        }

        private void SwitchMode(bool selected, EventSetMode mode)
        {
            if (CurrentEvent is null || !selected || CurrentEvent.Mode == mode)
                return;

            CurrentEvent.Mode = mode;
            OnPropertyChanged(nameof(IsNodeEditorMode));
            OnPropertyChanged(nameof(IsLevelScriptMode));
            OnPropertyChanged(nameof(IsNodeEditorShown));

            // The call counter is editable in both modes, so the one that was hidden may be stale.
            NodeEditor?.RefreshCallCounter();
            LevelScript.RefreshFromEvent();
            MarkEdited();
        }

        // Name (with validation).

        private string _name = string.Empty;
        public string Name
        {
            get => _name;
            set
            {
                if (_lockUi || SelectedSet == null || value == SelectedSet.Name)
                {
                    SetProperty(ref _name, value);
                    return;
                }

                if (string.IsNullOrEmpty(value))
                {
                    RejectName("NameEmpty");
                    return;
                }

                if (IsNameTaken(value))
                {
                    RejectName("NameExists");
                    return;
                }

                EventSetNames.Replace(_usedList, SelectedSet.Name, value);
                SelectedSet.Name = value;
                SetProperty(ref _name, value);

                if (FindNodeBySet(SelectedSet) is { } node)
                    node.DisplayName = value;

                MarkEdited();
            }
        }

        /// <summary>Shows a warning toast and restores the previous name in the text box.</summary>
        private void RejectName(string messageKey)
        {
            WarningRequested?.Invoke(_localizationService[messageKey]);

            // Deferred: WPF ignores a PropertyChanged raised from inside the setter that is being applied.
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                _name = SelectedSet?.Name ?? string.Empty;
                OnPropertyChanged(nameof(Name));
            });
        }

        // Volume options.

        [ObservableProperty] private bool _activatorLara;
        [ObservableProperty] private bool _activatorNpc;
        [ObservableProperty] private bool _activatorOtherMoveables;
        [ObservableProperty] private bool _activatorStatics;
        [ObservableProperty] private bool _activatorFlyBy;

        private void LoadActivators(EventSet set)
        {
            if (set is not VolumeEventSet volumeSet)
                return;
            ActivatorLara = (volumeSet.Activators & VolumeActivators.Player) != 0;
            ActivatorNpc = (volumeSet.Activators & VolumeActivators.NPCs) != 0;
            ActivatorOtherMoveables = (volumeSet.Activators & VolumeActivators.OtherMoveables) != 0;
            ActivatorStatics = (volumeSet.Activators & VolumeActivators.Statics) != 0;
            ActivatorFlyBy = (volumeSet.Activators & VolumeActivators.Flybys) != 0;
        }

        partial void OnActivatorLaraChanged(bool value) => ModifyActivators();
        partial void OnActivatorNpcChanged(bool value) => ModifyActivators();
        partial void OnActivatorOtherMoveablesChanged(bool value) => ModifyActivators();
        partial void OnActivatorStaticsChanged(bool value) => ModifyActivators();
        partial void OnActivatorFlyByChanged(bool value) => ModifyActivators();

        private void ModifyActivators()
        {
            if (GlobalMode || _lockUi || SelectedSet is not VolumeEventSet volumeSet)
                return;

            volumeSet.Activators =
                (ActivatorLara ? VolumeActivators.Player : 0) |
                (ActivatorNpc ? VolumeActivators.NPCs : 0) |
                (ActivatorOtherMoveables ? VolumeActivators.OtherMoveables : 0) |
                (ActivatorStatics ? VolumeActivators.Statics : 0) |
                (ActivatorFlyBy ? VolumeActivators.Flybys : 0);
            MarkEdited();
            UpdateVolume();
        }

        public bool EnableVolume
        {
            get => _instance?.Enabled ?? false;
            set { if (_instance != null) { _instance.Enabled = value; OnPropertyChanged(); UpdateVolume(); } }
        }
        public bool DetectInAdjacentRooms
        {
            get => _instance?.DetectInAdjacentRooms ?? false;
            set { if (_instance != null) { _instance.DetectInAdjacentRooms = value; OnPropertyChanged(); UpdateVolume(); } }
        }

        private void UpdateVolume()
        {
            if (_instance?.Room != null)
                ChangeLevel(() => _level.AnnounceVolumeChange(_instance));
        }

        // The window writes into the event sets of the level, so each edit is a change of the level at once, also when Cancel takes it back later. It is told without a message of the event sets, which would build the lists of this window again.
        private void MarkEdited()
        {
            if (!_isClosed && !_levelChanged)
                ChangeLevel(_level.MarkChanged);
        }

        private void ChangeLevel(Action change)
        {
            bool isOnlyOwn = _level.ChangeNumber == _ownChangeNumber;

            change();

            if (isOnlyOwn)
                _ownChangeNumber = _level.ChangeNumber;
        }

        // Commands.

        [RelayCommand]
        private void NewSet()
        {
            string name = FreeNameForNewSet();
            string folder = TargetFolder();
            EventSet newSet = GlobalMode
                ? new GlobalEventSet { Name = name, Folder = folder, LastUsedEvent = Event.GlobalEventTypes[_settings.Get(NodeEditorSettings.DefaultGlobalEventToEdit)] }
                : new VolumeEventSet { Name = name, Folder = folder, LastUsedEvent = Event.VolumeEventTypes[_settings.Get(NodeEditorSettings.DefaultEventToEdit)] };

            foreach (var evt in newSet.Events)
                evt.Value.Mode = (EventSetMode)_settings.Get(NodeEditorSettings.DefaultEventMode);

            _usedList.Add(newSet);
            BuildTree();
            SelectedSet = newSet;
            MarkEdited();
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSet))]
        private void CloneSet()
        {
            if (SelectedSet == null)
                return;
            var clone = SelectedSet.Clone();
            clone.Name = CopyName.Of(SelectedSet.Name, IsNameTaken);
            clone.Folder = SelectedSet.Folder;
            _usedList.Add(clone);
            BuildTree();
            SelectedSet = clone;
            MarkEdited();
        }

        // The nodes and the engine find an event set by its name, so each one needs a name of its own.
        private bool IsNameTaken(string name) => _usedList.Any(set => set.Name == name);

        private string FreeNameForNewSet()
        {
            string key = GlobalMode ? "NewGlobalSetName" : "NewVolumeSetName";
            int first = _usedList.Count + 1;

            // The sets can take as many of the numbers as there are sets. A text without a number is never free twice.
            return Enumerable.Range(first, first).Select(number => _localizationService.Format(key, number)).FirstOrDefault(name => !IsNameTaken(name))
                ?? CopyName.Of(_localizationService.Format(key, first), IsNameTaken);
        }

        /// <summary>Allows deleting a selected folder row too, so the toolbar button covers both cases.</summary>
        public bool HasDeletableSelection => SelectedNode != null;

        [RelayCommand(CanExecute = nameof(HasDeletableSelection))]
        private void DeleteSet()
        {
            var node = SelectedNode;
            if (node == null)
                return;

            if (node.IsFolder)
            {
                var setsInFolder = node.SelfAndDescendants().Where(n => n.Set != null).Select(n => n.Set!).ToList();

                if (setsInFolder.Count > 0)
                {
                    bool proceed = _messageService.ShowConfirmation(
                        _localizationService.Format("DeleteFolderConfirm", setsInFolder.Count, node.DisplayName),
                        _localizationService["DeleteFolderTitle"],
                        defaultValue: false,
                        isRisky: true);
                    if (!proceed)
                        return;

                    foreach (var set in setsInFolder)
                        Delete(set);
                }

                // The tree view selects its first row when the selected one goes, and a selected set is given to the volume.
                _lockTree = true;
                (node.Parent?.Children ?? TreeRoots).Remove(node);
                _lockTree = false;

                SyncFoldersFromTree();

                // Selecting a set gives it to the volume, so the volume stays with its own.
                SelectedSet = GenericMode ? FirstAvailableSet() : _instance!.EventSet;
                SelectNodeFor(SelectedSet);
                RefreshCommandStates();
                return;
            }

            var toDelete = node.Set!;
            var nextSet = FindAdjacentSet(node);

            Delete(toDelete);
            BuildTree();

            SelectedSet = nextSet != null && _usedList.Contains(nextSet) ? nextSet : FirstAvailableSet();
        }

        // The deletion tells only of the volumes that had the set.
        private void Delete(EventSet set)
        {
            ChangeLevel(() => _level.Delete(set));
            MarkEdited();
        }

        private EventSet? FindAdjacentSet(SetTreeNode current)
        {
            var all = AllNodes().ToList();
            int index = all.IndexOf(current);

            for (int i = index + 1; i < all.Count; i++)
                if (all[i].Set is { } set)
                    return set;
            for (int i = index - 1; i >= 0; i--)
                if (all[i].Set is { } set)
                    return set;
            return null;
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSet))]
        private void UnassignSet()
        {
            if (GenericMode)
                return;

            if (_instance!.EventSet != null)
            {
                _instance.EventSet = null;
                MarkEdited();
            }

            SelectedSet = null;
        }

        [RelayCommand]
        private void Ok() => RequestClose(true);

        [RelayCommand]
        private void Cancel() => RequestClose(false);

        /// <summary>
        /// Called by the view after the window has closed (any close path). Only OK keeps the changes;
        /// Cancel, the title-bar X and an external <c>Close()</c> restore the state at open.
        /// </summary>
        public void OnWindowClosed()
        {
            WadSoundPlayer.StopSample();

            try
            {
                CloseSession();
            }
            finally
            {
                ReleaseUndoBlock();
            }
        }

        /// <summary>
        /// Lets undo and redo work again. Calling it again does nothing. The window calls it when it closes, and
        /// <see cref="EventSetEditorTool"/> when the window cannot be shown.
        /// </summary>
        public void ReleaseUndoBlock()
        {
            _undoBlock?.Dispose();
            _undoBlock = null;
        }

        private void CloseSession()
        {
            _messages.Stop(this);
            _isClosed = true;

            if (_levelChanged)
                return;

            bool isUnchanged = _undoSnapshot.IsSameAs(EventSetsSnapshot.Capture(_level.Level));

            // Anything but OK (Cancel, the window X, Escape) restores the state at open.
            if (DialogResult != true)
            {
                Cancelled = true;

                RestoreState();

                // Announced only when there was something to take back.
                if (!isUnchanged)
                    ChangeLevel(_level.AnnounceEventSetsChange);

                TakeMarkBack();
                return;
            }

            // Edits that took each other back are none.
            if (isUnchanged)
            {
                TakeMarkBack();
                return;
            }

            // The tree shows the sets of a folder together, which can be another order than the one of the level. That alone is no change.
            SyncFoldersFromTree();

            // One undo step per session.
            _level.PushChanges(_undoSnapshot);
            _level.AnnounceEventSetsChange();
        }

        // All is as it was when the window opened, so a level without other changes is still the saved one.
        private void TakeMarkBack()
        {
            if (_wasSavedAtOpen && _level.HasUnsavedChanges && _level.ChangeNumber == _ownChangeNumber)
                _level.MarkSaved();
        }

        private void RestoreState()
        {
            if (GlobalMode)
            {
                _undoSnapshot.RestoreGlobal(_level.Level);
                return;
            }

            foreach (var volume in _undoSnapshot.RestoreVolumes(_level.Level).Where(static volume => volume.Room is not null))
                ChangeLevel(() => _level.AnnounceVolumeChange(volume));
        }

        private void RefreshCommandStates()
        {
            OnPropertyChanged(nameof(HasDeletableSelection));
            CloneSetCommand.NotifyCanExecuteChanged();
            DeleteSetCommand.NotifyCanExecuteChanged();
            UnassignSetCommand.NotifyCanExecuteChanged();
        }
    }
}
