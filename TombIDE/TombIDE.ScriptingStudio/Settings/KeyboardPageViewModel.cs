using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// One command in the list of keyboard shortcuts.
/// </summary>
internal sealed partial class KeyboardRow : ObservableObject
{
	[ObservableProperty]
	private string _shortcut = string.Empty;

	[ObservableProperty]
	private bool _isChanged;

	internal KeyboardRow(string commandId, string title, string category, string scope)
	{
		CommandId = commandId;
		Title = title;
		Category = category;
		Scope = scope;
	}

	/// <summary>Gets the id of the command.</summary>
	public string CommandId { get; }

	/// <summary>Gets the title of the command.</summary>
	public string Title { get; }

	/// <summary>Gets the group of the command (its menu).</summary>
	public string Category { get; }

	/// <summary>Gets where the shortcut works: in the editor or everywhere.</summary>
	public string Scope { get; }
}

/// <summary>
/// The model of the page of keyboard shortcuts (plan phase 8): the list of the commands with their keys, the keys that are being recorded, assign, remove and reset, and the notes
/// about the command that already has the keys.
/// </summary>
/// <remarks>
/// <para>
/// A change is staged, as the settings of the other pages are: it shows in the list at once and the file is written when the window applies. The check against the other commands
/// reads the staged keys and the rules of the library (a chord that is a prefix of another, a key that the host keeps). A key that another command has is refused with that command
/// named, with its scope; <see cref="Assign"/> can take it over, which removes it from the other command in the same step.
/// </para>
/// </remarks>
internal sealed partial class KeyboardPageViewModel : ObservableObject
{
	private readonly WorkbenchKeyBindings _keys;
	private readonly ILocalizationService _localization;
	private readonly ILogger<KeyboardPageViewModel> _logger;
	private readonly Dictionary<string, IReadOnlyList<KeyChord>> _staged = new(StringComparer.Ordinal);
	private readonly Dictionary<string, KeyboardRow> _rowsById = new(StringComparer.Ordinal);
	private readonly IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> _classic;

	[ObservableProperty]
	private KeyboardRow? _selectedRow;

	[ObservableProperty]
	private string _searchText = string.Empty;

	[ObservableProperty]
	private string _recordedText = string.Empty;

	[ObservableProperty]
	private string _note = string.Empty;

	private KeyChord _recorded;

	/// <summary>
	/// Initializes a new instance of the <see cref="KeyboardPageViewModel"/> class.
	/// </summary>
	/// <param name="keys">The key bindings of the workbench.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="classic">The keys of the classic TombIDE preset, by command, for the commands whose default differs.</param>
	/// <param name="logger">The log that receives the outcome of a key that was refused or not saved.</param>
	public KeyboardPageViewModel(WorkbenchKeyBindings keys, ILocalizationService localization, IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> classic, ILogger<KeyboardPageViewModel> logger)
	{
		_keys = keys;
		_localization = localization;
		_logger = logger;
		_classic = classic;

		foreach (KeyBindingDescriptor descriptor in keys.Descriptors.OrderBy(descriptor => CategoryOf(descriptor.CommandId), StringComparer.CurrentCultureIgnoreCase).ThenBy(descriptor => TitleOf(descriptor.CommandId), StringComparer.CurrentCultureIgnoreCase))
		{
			string scope = keys.GetScope(descriptor.CommandId) == KeyScope.Editor ? _localization["~TombIDE.Settings.Keys.ScopeEditor"] : _localization["~TombIDE.Settings.Keys.ScopeGlobal"];
			var row = new KeyboardRow(descriptor.CommandId, TitleOf(descriptor.CommandId), CategoryOf(descriptor.CommandId), scope);

			_rowsById[descriptor.CommandId] = row;
			AllRows.Add(row);
			Refresh(row);
		}

		Rows = new ObservableCollection<KeyboardRow>(AllRows);
	}

	/// <summary>
	/// Gets every command, searched or not.
	/// </summary>
	public List<KeyboardRow> AllRows { get; } = [];

	/// <summary>
	/// Gets the commands that the search keeps.
	/// </summary>
	public ObservableCollection<KeyboardRow> Rows { get; }

	/// <summary>
	/// Gets a value indicating whether a key was changed and not applied.
	/// </summary>
	public bool HasChanges => _staged.Count > 0;

	/// <summary>
	/// Gets the texts of the page.
	/// </summary>
	public ILocalizationService Localization => _localization;

	/// <summary>
	/// Gets a value indicating whether the note under the recording box has a text.
	/// </summary>
	public bool HasNote => Note.Length > 0;

	/// <summary>
	/// Gets a value indicating whether keys were recorded and can be assigned.
	/// </summary>
	public bool HasRecorded => _recorded.IsInitialized;

	/// <summary>
	/// Takes the keys that the user pressed in the recording box.
	/// </summary>
	/// <param name="chord">The chord so far.</param>
	public void Record(KeyChord chord)
	{
		_recorded = chord;
		RecordedText = chord.IsInitialized ? DisplayOf([chord]) : string.Empty;
		Note = chord.IsInitialized && SelectedRow is { } row ? DescribeProblem(row.CommandId, chord) ?? string.Empty : string.Empty;

		OnPropertyChanged(nameof(HasRecorded));
	}

	/// <summary>
	/// Gives the selected command the keys that were recorded.
	/// </summary>
	/// <param name="takeOver">Whether a command that has these keys loses them.</param>
	/// <returns><see langword="true"/> when the keys were staged; otherwise <see cref="Note"/> says why not.</returns>
	public bool Assign(bool takeOver)
	{
		if (SelectedRow is not { } row || !_recorded.IsInitialized)
			return false;

		KeyChord chord = _recorded;

		if (FindOwner(row.CommandId, chord) is { } owner)
		{
			if (!takeOver)
			{
				Note = DescribeProblem(row.CommandId, chord) ?? string.Empty;

				return false;
			}

			Stage(owner, [.. Effective(owner).Where(existing => existing != chord)]);
		}
		else if (DescribeProblem(row.CommandId, chord) is { } problem)
		{
			Note = problem;

			return false;
		}

		Stage(row.CommandId, [chord]);
		Record(default);

		return true;
	}

	/// <summary>
	/// Removes the keys of the selected command.
	/// </summary>
	public void Remove()
	{
		if (SelectedRow is { } row)
			Stage(row.CommandId, []);
	}

	/// <summary>
	/// Puts the default keys of the selected command back.
	/// </summary>
	public void Reset()
	{
		if (SelectedRow is { } row)
			StageDefault(row.CommandId);
	}

	/// <summary>
	/// Puts the default keys of every command back.
	/// </summary>
	public void ResetAll()
	{
		foreach (KeyboardRow row in AllRows)
			StageDefault(row.CommandId);
	}

	/// <summary>
	/// Gives the commands the keys that the classic TombIDE had where they differ from the standard ones.
	/// </summary>
	public void UseClassicPreset()
	{
		ResetAll();

		foreach ((string commandId, IReadOnlyList<KeyChord> chords) in _classic)
		{
			foreach (KeyChord chord in chords)
			{
				if (FindOwner(commandId, chord) is { } owner)
					Stage(owner, [.. Effective(owner).Where(existing => existing != chord)]);
			}

			Stage(commandId, chords);
		}
	}

	/// <summary>
	/// Writes the staged keys.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns>The reason that a key was refused, or <see langword="null"/>.</returns>
	public async Task<string?> ApplyAsync(CancellationToken cancellationToken)
	{
		// The keys that were taken away from a command are written first, so no chord has two owners at any step.
		foreach ((string commandId, IReadOnlyList<KeyChord> chords) in _staged.OrderBy(static pair => pair.Value.Count).ToArray())
		{
			IReadOnlyList<KeyChord> defaults = _keys.Descriptors.First(descriptor => descriptor.CommandId == commandId).DefaultBindings;

			// A command whose keys are the default again leaves the file: only what the user chose is written.
			KeyBindingOutcome outcome = chords.SequenceEqual(defaults)
				? await _keys.Service.ResetAsync(commandId, cancellationToken).ConfigureAwait(true)
				: await _keys.Service.ApplyAsync(commandId, chords, KeyBindingConflictPolicy.Replace, cancellationToken).ConfigureAwait(true);

			if (outcome != KeyBindingOutcome.Succeeded)
			{
				_logger.LogWarning("The shortcut of {Command} was not saved: {Outcome}", commandId, outcome);

				return _localization.Format("~TombIDE.Settings.Keys.NotApplied", TitleOf(commandId));
			}

			_ = _staged.Remove(commandId);
		}

		OnPropertyChanged(nameof(HasChanges));

		return null;
	}

	/// <summary>
	/// Drops the staged keys.
	/// </summary>
	public void Cancel()
	{
		_staged.Clear();

		foreach (KeyboardRow row in AllRows)
			Refresh(row);

		Note = string.Empty;
		OnPropertyChanged(nameof(HasChanges));
	}

	/// <summary>
	/// Applies the search of the window to the list.
	/// </summary>
	/// <param name="text">The words of the search box.</param>
	public void Search(string text)
	{
		string[] words = text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

		Rows.Clear();

		foreach (KeyboardRow row in AllRows.Where(row => words.All(word => row.Title.Contains(word, StringComparison.CurrentCultureIgnoreCase) || row.CommandId.Contains(word, StringComparison.OrdinalIgnoreCase) || row.Shortcut.Contains(word, StringComparison.CurrentCultureIgnoreCase) || row.Category.Contains(word, StringComparison.CurrentCultureIgnoreCase))))
			Rows.Add(row);
	}

	partial void OnNoteChanged(string value)
		=> OnPropertyChanged(nameof(HasNote));

	partial void OnSearchTextChanged(string value)
		=> Search(value);

	partial void OnSelectedRowChanged(KeyboardRow? value)
		=> Record(default);

	// The commands that show a pane carry the title of the pane (the same text as the View menu).
	private string TitleOf(string commandId)
	{
		if (_localization.TryGet("~TombIDE.Commands." + commandId, out string? title))
			return title;

		if (commandId.StartsWith(StudioCommandIds.ViewPanePrefix, StringComparison.Ordinal) && _localization.TryGet("~TombIDE.Panes." + commandId[StudioCommandIds.ViewPanePrefix.Length..] + ".Title", out string? paneTitle))
			return paneTitle;

		return commandId;
	}

	private string CategoryOf(string commandId)
		=> commandId.IndexOf('.', StringComparison.Ordinal) is > 0 and int dot && _localization.TryGet("~TombIDE.Categories." + commandId[..dot], out string? category) ? category : string.Empty;

	private IReadOnlyList<KeyChord> Effective(string commandId)
		=> _staged.TryGetValue(commandId, out IReadOnlyList<KeyChord>? staged) ? staged : _keys.Service.GetBindings(commandId);

	private string DisplayOf(IReadOnlyList<KeyChord> chords)
		=> string.Join(" / ", chords.Select(chord => string.Join(", ", chord.Strokes.ToArray().Select(stroke => _keys.GetDisplayText(stroke)))));

	private void Stage(string commandId, IReadOnlyList<KeyChord> chords)
	{
		IReadOnlyList<KeyChord> saved = _keys.Service.GetBindings(commandId);

		if (chords.SequenceEqual(saved))
			_ = _staged.Remove(commandId);
		else
			_staged[commandId] = chords;

		Refresh(_rowsById[commandId]);
		OnPropertyChanged(nameof(HasChanges));
	}

	private void StageDefault(string commandId)
		=> Stage(commandId, _keys.Descriptors.First(descriptor => descriptor.CommandId == commandId).DefaultBindings);

	private void Refresh(KeyboardRow row)
	{
		IReadOnlyList<KeyChord> chords = Effective(row.CommandId);
		IReadOnlyList<KeyChord> defaults = _keys.Descriptors.First(descriptor => descriptor.CommandId == row.CommandId).DefaultBindings;

		row.Shortcut = DisplayOf(chords);
		row.IsChanged = !chords.SequenceEqual(defaults);
	}

	// The command that has a chord already (staged keys included), other than the one that is being set.
	private string? FindOwner(string commandId, KeyChord chord)
		=> AllRows.FirstOrDefault(row => row.CommandId != commandId && Effective(row.CommandId).Contains(chord))?.CommandId;

	private string? DescribeProblem(string commandId, KeyChord chord)
	{
		if (FindOwner(commandId, chord) is { } owner)
			return _localization.Format("~TombIDE.Settings.Keys.InUse", TitleOf(owner), _rowsById[owner].Scope);

		KeyBindingValidationResult result = _keys.Service.ValidateDetailed(commandId, [chord], KeyBindingConflictPolicy.Replace);

		return result.Outcome switch
		{
			KeyBindingOutcome.Succeeded => null,
			KeyBindingOutcome.HostReservedCommand or KeyBindingOutcome.HostManagedCommand => _localization["~TombIDE.Settings.Keys.ReservedCommand"],
			KeyBindingOutcome.PrefixConflict => result.ConflictingCommandId is { } other ? _localization.Format("~TombIDE.Settings.Keys.Prefix", TitleOf(other)) : _localization["~TombIDE.Settings.Keys.Reserved"],
			_ => Refuse(commandId, result.Outcome)
		};
	}

	private string Refuse(string commandId, KeyBindingOutcome outcome)
	{
		_logger.LogWarning("The shortcut of {Command} was refused: {Outcome}", commandId, outcome);

		return _localization["~TombIDE.Settings.Keys.Refused"];
	}
}
