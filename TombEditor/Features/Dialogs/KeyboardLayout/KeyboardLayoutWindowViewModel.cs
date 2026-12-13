#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Keys = TombLib.Input.EditorKey;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Nickelony.Toolkit.KeyBindings;
using TombEditor.Commands;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.KeyboardLayout;

/// <summary>
/// The keyboard dialog. It edits either the hotkey table of the configuration (the old store, <see cref="HotkeySets"/>) or, when it is given a <see cref="KeyBindingEditSession"/>, the keys of the
/// key bindings, and OK then writes them through the key binding service. The session is the path of the router; the table is the path of the old key filter, which goes away with it.
/// </summary>
public partial class KeyboardLayoutWindowViewModel : DialogViewModel
{
    public partial class HotkeyRow : ObservableObject
    {
        public CommandObj Command { get; init; } = null!;
        public string FriendlyName => Command.FriendlyName;
        public string TypeName => Command.Type.ToString();
        [ObservableProperty] private string _hotkeysText = string.Empty;
        [ObservableProperty] private bool _isConflicting;
    }

    private readonly Editor _editor;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    private readonly KeyBindingEditSession? _session;

    private HotkeySets _currConfig;
    private HotkeyRow? _listeningTarget;
    private bool _listeningClearAfterwards;
    private Keys _listeningKeys = Keys.None;

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private HotkeyRow? _selectedRow;
    [ObservableProperty] private bool _isListening;
    [ObservableProperty] private string _listeningText = string.Empty;
    [ObservableProperty] private string _conflictsText = string.Empty;
    [ObservableProperty] private bool _hasConflicts;

    public ObservableCollection<HotkeyRow> Rows { get; } = new();

    public KeyboardLayoutWindowViewModel(
        Editor editor,
        KeyBindingEditSession? session = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null)
    {
        _editor = editor;
        _session = session;
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        _currConfig = session is null ? _editor.Configuration.UI_Hotkeys.Clone() : new HotkeySets();

        foreach (var cmd in CommandHandler.Commands)
            Rows.Add(new HotkeyRow { Command = cmd });

        RefreshAllRows();
    }

    private void RefreshAllRows()
    {
        if (_session is not null)
        {
            RefreshAllRows(_session);
            return;
        }

        foreach (var row in Rows)
            row.HotkeysText = string.Join(", ", _currConfig[row.Command].Select(h => h.ToString()));

        // Conflict detection mirrors the previous FormKeyboardLayout: any two commands
        // sharing at least one hotkey are flagged.
        var conflictPairs = new List<(string, string)>();
        var entries = _currConfig.ToList();
        for (int i = 0; i < entries.Count; i++)
            for (int j = i + 1; j < entries.Count; j++)
                if (entries[i].Value.Intersect(entries[j].Value).Any())
                    conflictPairs.Add((entries[i].Key, entries[j].Key));

        ShowConflicts(conflictPairs);
    }

    private void RefreshAllRows(KeyBindingEditSession session)
    {
        foreach (var row in Rows)
            row.HotkeysText = session.GetText(row.Command.Name);

        ShowConflicts([.. session.FindConflicts().Select(static conflict => (conflict.First, conflict.Second))]);
    }

    private void ShowConflicts(List<(string, string)> conflictPairs)
    {
        var conflictingNames = new HashSet<string>(conflictPairs.SelectMany(p => new[] { p.Item1, p.Item2 }), StringComparer.OrdinalIgnoreCase);
        foreach (var row in Rows)
            row.IsConflicting = conflictingNames.Contains(row.Command.Name);

        HasConflicts = conflictPairs.Count > 0;
        if (HasConflicts)
        {
            var first = conflictPairs[0];
            ConflictsText = _localizationService.Format("PossibleConflicts", first.Item1, first.Item2);
        }
    }

    [RelayCommand]
    private void StartListening(HotkeyRow? row)
    {
        if (row is null || IsListening)
            return;

        _listeningTarget = row;
        _listeningClearAfterwards = false;
        _listeningKeys = Keys.None;
        ListeningText = _localizationService["~TombEditor.KeyboardLayout.CancelPush"];
        IsListening = true;
    }

    // Legacy double-click-on-row behavior: replace all hotkeys of the command with the new one.
    [RelayCommand]
    private void StartListeningReplace(HotkeyRow? row)
    {
        if (row is null || IsListening)
            return;

        _listeningTarget = row;
        _listeningClearAfterwards = true;
        _listeningKeys = Keys.None;
        ListeningText = _localizationService["~TombEditor.KeyboardLayout.CancelPush"];
        IsListening = true;
    }

    [RelayCommand]
    private void StopListening()
    {
        IsListening = false;
        _listeningTarget = null;
        _listeningKeys = Keys.None;
    }

    /// <summary>Called by the View on key-down while listening; aggregates modifiers and the key.</summary>
    public void OnListenKeyDown(Keys keyData)
    {
        if (!IsListening)
            return;

        _listeningKeys |= keyData & ~Keys.KeyCode;
        switch (keyData & Keys.KeyCode)
        {
            case Keys.ControlKey: _listeningKeys |= Keys.Control; break;
            case Keys.ShiftKey: _listeningKeys |= Keys.Shift; break;
            case Keys.Menu: _listeningKeys |= Keys.Alt; break;
            default: _listeningKeys = (_listeningKeys & ~Keys.KeyCode) | (keyData & Keys.KeyCode); break;
        }

        ListeningText = ((Hotkey)_listeningKeys).ToString();
    }

    /// <summary>Called by the View on key-up to commit if a non-modifier was pressed.</summary>
    public void OnListenKeyUp()
    {
        if (!IsListening || _listeningTarget is null)
            return;
        if ((_listeningKeys & Keys.KeyCode) == Keys.None)
            return;

        if (KeyboardInput.DirectionalCameraKeys.Contains(_listeningKeys))
        {
            _messageService.ShowError(_localizationService["ReservedCameraKey"]);
            StopListening();
            return;
        }

        if (_session is not null)
        {
            // The key bindings cannot hold every key of the old table (the lock keys, the Windows key).
            if (!EditorKeyMap.TryCreateStroke(_listeningKeys, out KeyStroke stroke))
            {
                _messageService.ShowError(_localizationService["KeyNotSupported"]);
                StopListening();
                return;
            }

            if (_listeningClearAfterwards)
                _session.Replace(_listeningTarget.Command.Name, new KeyChord(stroke));
            else
                _session.Add(_listeningTarget.Command.Name, new KeyChord(stroke));
        }
        else
        {
            if (_listeningClearAfterwards)
                _currConfig[_listeningTarget.Command.Name]?.Clear();
            _currConfig[_listeningTarget.Command.Name].Add(_listeningKeys);
        }

        RefreshAllRows();
        StopListening();
    }

    [RelayCommand]
    private void DeleteHotkeys(HotkeyRow? row)
    {
        if (row is null)
            return;

        if (_session is not null)
            _session.Clear(row.Command.Name);
        else
            _currConfig[row.Command].Clear();

        RefreshAllRows();
    }

    [RelayCommand]
    private void Search()
    {
        if (string.IsNullOrEmpty(SearchText))
            return;

        // The search starts after the current row and restarts once after the first row (the first row itself is never a match), like the previous dialog.
        int currentRow = SelectedRow is null ? -1 : Rows.IndexOf(SelectedRow);
        if (currentRow == -1 || currentRow == Rows.Count - 1)
            currentRow = 0;

        if (TrySelectMatch(currentRow + 1))
            return;

        if (currentRow > 0)
            TrySelectMatch(1);
    }

    private bool TrySelectMatch(int startIndex)
    {
        for (int i = startIndex; i < Rows.Count; i++)
        {
            if (!MatchesSearch(Rows[i]))
                continue;

            SelectedRow = Rows[i];
            return true;
        }

        return false;
    }

    private bool MatchesSearch(HotkeyRow row)
        => row.FriendlyName.IndexOf(SearchText, StringComparison.InvariantCultureIgnoreCase) >= 0
        || row.Command.Name.IndexOf(SearchText, StringComparison.InvariantCultureIgnoreCase) >= 0;

    [RelayCommand]
    private void RestoreDefaults()
    {
        if (!_messageService.ShowConfirmation(_localizationService["RestoreDefaultsConfirm"]))
            return;

        if (_session is not null)
            _session.RestoreDefaults();
        else
            _currConfig = new HotkeySets();

        RefreshAllRows();
    }

    [RelayCommand]
    private async Task OkAsync()
    {
        if (_session is null)
        {
            _editor.Configuration.UI_Hotkeys = _currConfig;
            _editor.ConfigurationChange(true);
            RequestClose(true);
            return;
        }

        // The key bindings hold one command for a key, so a key that two commands share keeps the dialog open: the user takes it from one of them.
        KeyBindingEditResult result = await _session.ApplyAsync();

        if (result.Succeeded)
        {
            RequestClose(true);
            return;
        }

        if (result.Conflicts.Count > 0)
        {
            KeyBindingConflict conflict = result.Conflicts[0];

            _messageService.ShowError(_localizationService.Format("ConflictBlocked", GetFriendlyName(conflict.First), GetFriendlyName(conflict.Second)));
            return;
        }

        _messageService.ShowError(_localizationService.Format("SaveFailed", result.Outcome, result.FailedCommand ?? string.Empty));
    }

    private static string GetFriendlyName(string commandName)
        => CommandHandler.Commands.FirstOrDefault(command => command.Name == commandName)?.FriendlyName ?? commandName;

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
