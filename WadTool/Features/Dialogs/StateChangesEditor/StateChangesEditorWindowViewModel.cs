#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Threading;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Types;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Editors;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.StateChangesEditor;

/// <summary>
/// Edits the state changes / anim dispatches of one animation as a flat row list (one row per dispatch),
/// saves every committed cell edit straight back to the animation (with an undo entry, raising
/// <c>AnimationEditorAnimationChanged</c>), and restores the backed-up state changes on Cancel.
/// </summary>
public partial class StateChangesEditorWindowViewModel : DialogViewModel
{
    [ObservableProperty] private StateChangeRow? _selectedRow;
    [ObservableProperty] private string _stateChangeAnnouncement = string.Empty;
    [ObservableProperty] private bool _isStateChangeAnnouncementVisible;

    public ObservableCollection<StateChangeRow> Rows { get; } = new();

    /// <summary>Gets a value indicating whether the columns of the next high frame, the blend frames and the blend curve are shown.</summary>
    public bool HasBlending { get; }

    /// <summary>Set when the ctor received a fresh state change to append; the window selects and reveals it on load.</summary>
    public bool CreatedNew { get; private set; }

    /// <summary>State changes built by the last save.</summary>
    public List<WadStateChange>? StateChanges { get; private set; }

    /// <summary>Gets the configuration, which the window keeps its placement in.</summary>
    public Configuration Configuration => _editor.Configuration;

    /// <summary>Raised when a blend curve cell was clicked; the window opens the BlendCurveEditor dialog.</summary>
    public event Action<StateChangeRow>? BlendCurveEditRequested;

    /// <summary>Raised when a row was added through the add button; the window scrolls it into view.</summary>
    public event Action<StateChangeRow>? RowAdded;

    /// <summary>Raised before another animation is shown or the window closes; the window ends the edit of a cell, which saves its number.</summary>
    public event Action? CommitRequested;

    private readonly AnimationEditor _editor;
    private readonly ILocalizationService _localization;

    private AnimationNode _animation;
    private List<WadStateChange> _backupStates = new();

    // Whether rows were saved into the animation since the backup was taken.
    private bool _hasSaved;
    private bool _initializing;
    private bool _isDeletingFromButton;
    private bool _isDeleteSavePending;

    public StateChangesEditorWindowViewModel(AnimationEditor editor, AnimationNode animation,
        WadStateChange? newStateChange = null, ILocalizationService? localizationService = null)
    {
        _localization = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        _editor = editor;
        _animation = animation;
        HasBlending = EngineSpec.OfOrUnknown(editor.Wad.GameVersion).Wads.HasAnimationBlending;

        Rows.CollectionChanged += OnRowsChanged;
        Initialize(animation, newStateChange);

        _editor.Messenger.Register<StateChangesEditorWindowViewModel, CurrentAnimationChangedMessage>(this, static (vm, message) => vm.OnCurrentAnimationChanged(message));
        _editor.Messenger.Register<StateChangesEditorWindowViewModel, AnimationChangedMessage>(this, static (vm, message) => vm.OnAnimationChanged(message));
        _editor.Messenger.Register<StateChangesEditorWindowViewModel, PlaybackToggledMessage>(this, static (vm, message) => vm.OnPlaybackToggled(message));
    }

    /// <summary>Stops following the messenger of the editor; called by the window on <c>Closed</c>.</summary>
    public void Detach() => _editor.Messenger.UnregisterAll(this);

    /// <summary>Reads the state changes of the animation again, after the editor changed them itself.</summary>
    public void Reload() => Initialize(_animation, null);

    private void Initialize(AnimationNode animation, WadStateChange? newStateChange)
    {
        if (_initializing)
            return;

        _initializing = true;

        _animation = animation;

        _hasSaved = false;
        _backupStates = new List<WadStateChange>();
        foreach (var sc in animation.WadAnimation.StateChanges)
            _backupStates.Add(sc.Clone());

        StateChangeAnnouncement = string.Empty;
        Rows.Clear();

        foreach (var sc in _animation.WadAnimation.StateChanges)
            foreach (var d in sc.Dispatches)
                Rows.Add(new StateChangeRow(this, sc.StateId, d.InFrame, d.OutFrame,
                                            d.NextAnimation, d.NextLowFrame, d.NextHighFrame, d.BlendFrames, d.BlendCurve));

        if (newStateChange is not null && newStateChange.Dispatches.Count == 1)
        {
            var d = newStateChange.Dispatches[0];
            Rows.Add(new StateChangeRow(this, newStateChange.StateId, d.InFrame, d.OutFrame,
                                        d.NextAnimation, d.NextLowFrame, d.NextHighFrame, d.BlendFrames, d.BlendCurve));
            CreatedNew = true;
        }

        SelectedRow = Rows.FirstOrDefault();

        _initializing = false;
    }

    private void OnCurrentAnimationChanged(CurrentAnimationChangedMessage message)
    {
        if (message.Current == _animation)
            return;

        // The number belongs to the animation that is left.
        CommitRequested?.Invoke();
        Initialize(message.Current, null);
    }

    private void OnAnimationChanged(AnimationChangedMessage message)
    {
        if (message.Animation == _animation)
            Initialize(message.Animation, null);
    }

    private void OnPlaybackToggled(PlaybackToggledMessage message)
    {
        StateChangeAnnouncement = string.Empty;
        IsStateChangeAnnouncementVisible = message.Playing && message.Chained;
    }

    /// <summary>Ends the edit of a cell when the user closes the window or the editor. The saved changes stay, only Cancel takes them back.</summary>
    /// <returns>Always <see langword="true"/>.</returns>
    public override bool CanClose()
    {
        if (DialogResult is null)
            CommitRequested?.Invoke();

        return true;
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Only a Del-key deletion saves here; deletions made with the delete button (_isDeletingFromButton) are skipped and do not save.
        // Multi-row deletion is coalesced into a single save.
        if (e.Action != NotifyCollectionChangedAction.Remove || _initializing || _isDeletingFromButton || _isDeleteSavePending)
            return;

        _isDeleteSavePending = true;

        Dispatcher.CurrentDispatcher.BeginInvoke(() =>
        {
            _isDeleteSavePending = false;
            SaveChanges();
        });
    }

    private void SaveChanges()
    {
        // A number that is committed late belongs to no animation when an undo step just replaced the one it was typed for.
        if (_initializing || !_editor.Animations.Contains(_animation))
            return;

        _initializing = true;

        // Update data
        StateChanges = WadStateChangeEdits.Group(Rows.Select(static row => (row.StateId, new WadAnimDispatch(
            (ushort)row.LowFrame, (ushort)row.HighFrame, (ushort)row.NextAnimation, (ushort)row.NextLowFrame)
        {
            NextHighFrame = (ushort)row.NextHighFrame,
            BlendFrames = (ushort)row.BlendFrames,
            BlendCurve = row.BlendCurve
        })));

        // The same rows in the same groups change nothing.
        var before = WadStateChangeEdits.Group(_animation.WadAnimation.StateChanges.SelectMany(static change => change.Dispatches.Select(dispatch => ((int)change.StateId, dispatch))));

        if (WadStateChangeEdits.Same(before, StateChanges, hasBlending: true))
        {
            _initializing = false;
            return;
        }

        // Undo
        _editor.UndoManager.PushAnimationChanged(_editor, _animation);
        _hasSaved = true;

        // Add the new state changes
        _animation.WadAnimation.StateChanges.Clear();
        _animation.WadAnimation.StateChanges.AddRange(StateChanges);

        // Update state in parent window
        _editor.Messenger.Send(new AnimationChangedMessage(_animation, false));
        _initializing = false;
    }

    // The rows reach the animation only when they are saved, so without a save there is nothing to take back and the animation is not changed.
    private void DiscardChanges()
    {
        if (_initializing || !_hasSaved)
            return;

        _initializing = true;

        _animation.WadAnimation.StateChanges.Clear();
        _animation.WadAnimation.StateChanges.AddRange(_backupStates);

        // Update state in parent window
        _editor.Messenger.Send(new AnimationChangedMessage(_animation, false));
        _initializing = false;
    }

    [RelayCommand]
    private void Confirm()
    {
        SaveChanges();
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        DiscardChanges();
        RequestClose(false);
    }

    [RelayCommand]
    private void Apply()
    {
        SaveChanges();
        Initialize(_animation, null);
    }

    /// <summary>Plays the selected state change in chain mode.</summary>
    [RelayCommand]
    private void PlayStateChange()
    {
        if (SelectedRow is not StateChangeRow item)
            return;

        _editor.Messenger.Send(new StateChangePlayedMessage(item.NextAnimation, item.NextLowFrame, new VectorInt2(item.LowFrame, item.HighFrame),
                                                            item.BlendFrames, item.BlendCurve));

        StateChangeAnnouncement = _localization.Format("PendingStateChange", item.NextAnimation);
    }

    [RelayCommand]
    private void AddRow()
    {
        // Zeroed row carrying the catalog name of state 0.
        var row = new StateChangeRow(this, 0, 0, 0, 0, 0, 0, 0, BezierCurve2.Linear);
        Rows.Add(row);
        SelectedRow = row;
        RowAdded?.Invoke(row);
    }

    [RelayCommand]
    private void DeleteRows(IList? selectedItems)
    {
        if (selectedItems is null)
            return;

        // The delete button does not call SaveChanges; the rows are persisted by the next save or OK.
        _isDeletingFromButton = true;

        foreach (var row in selectedItems.OfType<StateChangeRow>().ToList())
            Rows.Remove(row);

        _isDeletingFromButton = false;
    }

    /// <summary>Indices of the selected rows within <see cref="Rows"/>, in ascending order.</summary>
    private List<int> GetSelectedIndices(IList? selectedItems)
    {
        if (selectedItems is null)
            return new List<int>();

        return selectedItems.OfType<StateChangeRow>()
            .Select(row => Rows.IndexOf(row))
            .Where(index => index >= 0)
            .OrderBy(index => index)
            .ToList();
    }

    /// <summary>Moves the selected rows up one place; a block already at the top stays put.</summary>
    [RelayCommand]
    private void MoveRowsUp(IList? selectedItems)
    {
        List<int> indices = GetSelectedIndices(selectedItems);
        if (indices.Count == 0)
            return;

        int lastItemIndex = 0;
        foreach (int index in indices)
        {
            if (index == lastItemIndex++)
                continue;

            Rows.Move(index - 1, index);
        }
    }

    /// <summary>Moves the selected rows down one place; a block already at the bottom stays put.</summary>
    [RelayCommand]
    private void MoveRowsDown(IList? selectedItems)
    {
        List<int> indices = GetSelectedIndices(selectedItems);
        if (indices.Count == 0)
            return;

        indices.Reverse();

        int lastItemIndex = Rows.Count - 1;
        foreach (int index in indices)
        {
            if (index == lastItemIndex--)
                continue;

            Rows.Move(index + 1, index);
        }
    }

    [RelayCommand]
    private void EditBlendCurve(StateChangeRow? row)
    {
        if (row is not null)
            BlendCurveEditRequested?.Invoke(row);
    }

    /// <summary>Called back by the window after the BlendCurveEditor dialog was confirmed.</summary>
    internal void ApplyBlendCurve(StateChangeRow row, BezierCurve2 curve)
    {
        row.BlendCurve = curve;
        SaveChanges();
    }

    internal string GetStateName(int stateId)
        => TrCatalog.GetStateName(_editor.Wad.GameVersion, _editor.Moveable.Id.TypeId, (uint)stateId);

    internal string GetNextAnimationToolTip(int nextAnimation)
    {
        var anim = _editor.Animations.FirstOrDefault(a => a.Index == nextAnimation);
        return anim is not null
            ? anim.WadAnimation.Name
            : TrCatalog.GetAnimationName(_editor.Wad.GameVersion, _editor.Moveable.Id.TypeId, (uint)nextAnimation);
    }

    /// <summary>Every committed cell edit is saved immediately.</summary>
    internal void NotifyRowEdited() => SaveChanges();

    /// <summary>
    /// Clamps a proposed cell value to [0, short.MaxValue], optionally narrowed per column
    /// when <c>AnimationEditor_ClampStateChangeValues</c> is enabled.
    /// </summary>
    internal int ClampRowValue(StateChangeRow row, StateChangeRowField field, int proposedValue)
    {
        int limit = WadStateChangeLimits.Maximum;

        if (_editor.Configuration.AnimationEditor_ClampStateChangeValues)
        {
            limit = field switch
            {
                StateChangeRowField.NextAnimation => WadStateChangeLimits.NextAnimation(_editor.Animations.Count),
                StateChangeRowField.LowFrame => WadStateChangeLimits.LowFrame(row.HighFrame, _editor.GetRealNumberOfFrames),
                StateChangeRowField.HighFrame => WadStateChangeLimits.HighFrame(_editor.GetRealNumberOfFrames()),
                StateChangeRowField.NextLowFrame => WadStateChangeLimits.NextLowFrame(row.NextHighFrame, row.NextAnimation, _editor.GetRealNumberOfFrames),
                StateChangeRowField.NextHighFrame => WadStateChangeLimits.NextHighFrame(row.NextAnimation, _editor.GetRealNumberOfFrames),
                _ => limit
            };
        }

        return Math.Clamp(proposedValue, 0, Math.Max(0, limit));
    }
}
