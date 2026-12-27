#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.KeyboardLayout;

/// <summary>
/// The keyboard dialog. It edits the keys of the key bindings through a <see cref="KeyBindingEditSession"/>, and OK writes the commands that changed through the key binding service.
/// </summary>
public partial class KeyboardLayoutWindowViewModel : DialogViewModel
{
    public partial class HotkeyRow : ObservableObject
    {
        /// <summary>Gets the id of the command.</summary>
        public required string Name { get; init; }

        /// <summary>Gets the title of the command.</summary>
        public required string FriendlyName { get; init; }

        /// <summary>Gets the group of the command.</summary>
        public required string TypeName { get; init; }

        [ObservableProperty] private string _hotkeysText = string.Empty;
        [ObservableProperty] private bool _isConflicting;
    }

    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    private readonly KeyBindingEditSession _session;

    private HotkeyRow? _listeningTarget;
    private bool _listeningClearAfterwards;
    private Keys _listeningKeys = Keys.None;

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private bool _isListening;
    [ObservableProperty] private string _listeningText = string.Empty;
    [ObservableProperty] private string _conflictsText = string.Empty;
    [ObservableProperty] private bool _hasConflicts;

    public ObservableCollection<HotkeyRow> Rows { get; } = new();

    /// <summary>Gets the commands that the search shows and the selected one of them, for the list.</summary>
    public FilteredSelection<HotkeyRow> ShownRows { get; }

    /// <summary>Gets the selected command, which stays selected while the search hides it.</summary>
    public HotkeyRow? SelectedRow { get; private set; }

    public KeyboardLayoutWindowViewModel(
        KeyBindingEditSession session,
        IEnumerable<ExtensionCommandEntry> extensionCommands,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null)
    {
        _session = session;
        ShownRows = new FilteredSelection<HotkeyRow>(Rows, MatchesSearch, () => SelectedRow, row => SelectedRow = row);
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        foreach (var cmd in CommandHandler.Commands)
            Rows.Add(new HotkeyRow { Name = cmd.Name, FriendlyName = cmd.FriendlyName, TypeName = cmd.Type.ToString() });

        foreach (ExtensionCommandEntry entry in extensionCommands)
            Rows.Add(new HotkeyRow { Name = entry.Id, FriendlyName = entry.Command.Title, TypeName = entry.Extension.Manifest.Name });

        RefreshAllRows();
    }

    private void RefreshAllRows()
    {
        foreach (var row in Rows)
            row.HotkeysText = _session.GetText(row.Name);

        ShowConflicts([.. _session.FindConflicts().Select(static conflict => (conflict.First, conflict.Second))]);
    }

    private void ShowConflicts(List<(string, string)> conflictPairs)
    {
        var conflictingNames = new HashSet<string>(conflictPairs.SelectMany(p => new[] { p.Item1, p.Item2 }), StringComparer.OrdinalIgnoreCase);
        foreach (var row in Rows)
            row.IsConflicting = conflictingNames.Contains(row.Name);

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

    // Double-click on a row: replace all hotkeys of the command with the new one.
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

        // The key bindings cannot hold every key of the old table (the lock keys, the Windows key).
        if (!EditorKeyMap.TryCreateStroke(_listeningKeys, out KeyStroke stroke))
        {
            _messageService.ShowError(_localizationService["KeyNotSupported"]);
            StopListening();
            return;
        }

        if (_listeningClearAfterwards)
            _session.Replace(_listeningTarget.Name, new KeyChord(stroke));
        else
            _session.Add(_listeningTarget.Name, new KeyChord(stroke));

        RefreshAllRows();
        StopListening();
    }

    [RelayCommand]
    private void DeleteHotkeys(HotkeyRow? row)
    {
        if (row is null)
            return;

        _session.Clear(row.Name);
        RefreshAllRows();
    }

    partial void OnSearchTextChanged(string value) => ShownRows.Refresh();

    private bool MatchesSearch(HotkeyRow row)
        => row.FriendlyName.IndexOf(SearchText, StringComparison.InvariantCultureIgnoreCase) >= 0
        || row.Name.IndexOf(SearchText, StringComparison.InvariantCultureIgnoreCase) >= 0;

    [RelayCommand]
    private void RestoreDefaults()
    {
        if (!_messageService.ShowConfirmation(_localizationService["RestoreDefaultsConfirm"]))
            return;

        _session.RestoreDefaults();
        RefreshAllRows();
    }

    [RelayCommand]
    private async Task OkAsync()
    {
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

        _messageService.ShowError(_localizationService.Format("SaveFailed", DescribeFailure(result)));
    }

    // The reason that the key file was refused is the message of the key service; the words of an outcome come from the language file.
    private string DescribeFailure(KeyBindingEditResult result)
    {
        if (result.Reason is not null)
            return result.Reason;

        string words = _localizationService[result.FailureKey];

        return result.FailedCommand is null ? words : _localizationService.Format("SaveFailedCommand", words, GetFriendlyName(result.FailedCommand));
    }

    private string GetFriendlyName(string commandName)
        => Rows.FirstOrDefault(row => row.Name == commandName)?.FriendlyName ?? commandName;

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
