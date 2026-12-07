using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// The model of the shortcut table (F47): the commands of every source with their keys, the keys that are being recorded, assign, remove and reset, and the notes about the command that
/// already has the keys.
/// </summary>
/// <remarks>
/// <para>
/// A change is staged, as the settings of the Options window are: it shows in the table at once and the file of its source is written on Apply. The check against the other commands reads the
/// staged keys and the rules of the library (a chord that is a prefix of another, a key that the host keeps). A key that another command has is refused with that command named, with where it
/// works; <see cref="Assign"/> can take it over, which removes it from the other command in the same step.
/// </para>
/// </remarks>
public sealed partial class ShortcutTableViewModel : ObservableObject
{
	private readonly ILocalizationService _localization;
	private readonly ILogger<ShortcutTableViewModel> _logger;
	private readonly Dictionary<string, IReadOnlyList<KeyChord>> _staged = new(StringComparer.Ordinal);
	private readonly Dictionary<string, ShortcutRow> _rowsById = new(StringComparer.Ordinal);
	private readonly IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> _classic;
	private readonly IReadOnlyList<IShortcutSource> _sources;

	[ObservableProperty]
	private ShortcutRow? _selectedRow;

	[ObservableProperty]
	private string _searchText = string.Empty;

	[ObservableProperty]
	private string _recordedText = string.Empty;

	[ObservableProperty]
	private string _note = string.Empty;

	private KeyChord _recorded;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShortcutTableViewModel"/> class.
	/// </summary>
	/// <param name="sources">The key bindings that the table edits.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="classic">The keys of the classic TombIDE preset, by command, for the commands whose default differs.</param>
	/// <param name="logger">The log that receives the outcome of a key that was refused or not saved.</param>
	public ShortcutTableViewModel(IReadOnlyList<IShortcutSource> sources, ILocalizationService localization, IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> classic, ILogger<ShortcutTableViewModel> logger)
	{
		_localization = localization;
		_logger = logger;
		_classic = classic;
		_sources = sources;

		(ShortcutCommand Command, IShortcutSource Source)[] commands = [.. sources.SelectMany(static source => source.Commands.Select(command => (command, source)))];

		// A group sits where its first command says, so a group that two sources share (Navigation) is one group, in the place of the host's.
		Dictionary<string, int> groupOrder = commands
			.GroupBy(static pair => pair.Command.Category, StringComparer.CurrentCultureIgnoreCase)
			.ToDictionary(static group => group.Key, static group => group.Min(static pair => pair.Command.CategoryOrder), StringComparer.CurrentCultureIgnoreCase);

		IEnumerable<(ShortcutCommand Command, IShortcutSource Source)> ordered = commands
			.OrderBy(pair => groupOrder[pair.Command.Category])
			.ThenBy(static pair => pair.Command.Category, StringComparer.CurrentCultureIgnoreCase)
			.ThenBy(static pair => pair.Command.Title, StringComparer.CurrentCultureIgnoreCase);

		foreach ((ShortcutCommand command, IShortcutSource source) in ordered)
		{
			var row = new ShortcutRow(command, source, WhereOf(command.Place));

			_rowsById[command.CommandId] = row;
			AllRows.Add(row);
			Refresh(row);
		}

		Rows = new ObservableCollection<ShortcutRow>(AllRows);
	}

	/// <summary>
	/// Gets every command, searched or not.
	/// </summary>
	public List<ShortcutRow> AllRows { get; } = [];

	/// <summary>
	/// Gets the commands that the search keeps.
	/// </summary>
	public ObservableCollection<ShortcutRow> Rows { get; }

	/// <summary>
	/// Gets a value indicating whether a key was changed and not applied.
	/// </summary>
	public bool HasChanges => _staged.Count > 0;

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
		RecordedText = chord.IsInitialized ? DisplayOf(SelectedRow?.Source ?? _sources.FirstOrDefault(), [chord]) : string.Empty;
		Note = chord.IsInitialized && SelectedRow is { } row ? DescribeProblem(row, chord) ?? DescribeShared(row, chord) ?? string.Empty : string.Empty;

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

		if (FindOwner(row, chord) is { } owner)
		{
			if (!takeOver)
			{
				Note = DescribeProblem(row, chord) ?? string.Empty;

				return false;
			}

			Stage(owner, [.. Effective(owner).Where(existing => existing != chord)]);
		}
		else if (DescribeProblem(row, chord) is { } problem)
		{
			Note = problem;

			return false;
		}

		// A command of the other source whose keys meet these in the Scripting Studio keeps them, as the default F4 of Launch Game and Next Result does, unless the user takes them over.
		if (takeOver && FindShared(row, chord) is { } shared)
			Stage(shared, [.. Effective(shared).Where(existing => !Collide(existing, chord))]);

		Stage(row, [chord]);
		Record(default);

		return true;
	}

	/// <summary>
	/// Gives the selected command the recorded keys, unless another command has them.
	/// </summary>
	[RelayCommand]
	private void AssignRecorded()
		=> _ = Assign(takeOver: false);

	/// <summary>
	/// Gives the selected command the recorded keys and removes them from the command that has them.
	/// </summary>
	[RelayCommand]
	private void TakeOver()
		=> _ = Assign(takeOver: true);

	/// <summary>
	/// Removes the keys of the selected command.
	/// </summary>
	[RelayCommand]
	public void Remove()
	{
		if (SelectedRow is { } row)
			Stage(row, []);
	}

	/// <summary>
	/// Puts the default keys of the selected command back.
	/// </summary>
	[RelayCommand]
	public void Reset()
	{
		if (SelectedRow is { } row)
			StageDefault(row);
	}

	/// <summary>
	/// Puts the default keys of every command back.
	/// </summary>
	[RelayCommand]
	public void ResetAll()
	{
		foreach (ShortcutRow row in AllRows)
			StageDefault(row);
	}

	/// <summary>
	/// Gives the commands the keys that the classic TombIDE had where they differ from the standard ones.
	/// </summary>
	[RelayCommand]
	public void UseClassicPreset()
	{
		ResetAll();

		foreach ((string commandId, IReadOnlyList<KeyChord> chords) in _classic)
		{
			if (!_rowsById.TryGetValue(commandId, out ShortcutRow? row))
				continue;

			foreach (KeyChord chord in chords)
			{
				if (FindOwner(row, chord) is { } owner)
					Stage(owner, [.. Effective(owner).Where(existing => existing != chord)]);
			}

			Stage(row, chords);
		}
	}

	/// <summary>
	/// Writes the staged keys.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns>The reason that a key was refused, or <see langword="null"/>.</returns>
	public async Task<string?> ApplyAsync(CancellationToken cancellationToken)
	{
		var written = new HashSet<IShortcutSource>();

		try
		{
			// The keys that were taken away from a command are written first, so no chord has two owners at any step.
			foreach ((string commandId, IReadOnlyList<KeyChord> chords) in _staged.OrderBy(static pair => pair.Value.Count).ToArray())
			{
				ShortcutRow row = _rowsById[commandId];

				// A command whose keys are the default again leaves the file: only what the user chose is written.
				KeyBindingOutcome outcome = chords.SequenceEqual(row.Source.GetDefaults(commandId))
					? await row.Source.ResetAsync(commandId, cancellationToken).ConfigureAwait(true)
					: await row.Source.ApplyAsync(commandId, chords, cancellationToken).ConfigureAwait(true);

				if (outcome != KeyBindingOutcome.Succeeded)
				{
					_logger.LogWarning("The shortcut of {Command} was not saved: {Outcome}", commandId, outcome);

					return _localization.Format("~TombIDE.Settings.Keys.NotApplied", row.Title);
				}

				_ = written.Add(row.Source);
				_ = _staged.Remove(commandId);
			}

			return null;
		}
		finally
		{
			// What was written reaches the other users of the file, the open studios, even when a later key was refused.
			foreach (IShortcutSource source in written)
				await source.NotifyAppliedAsync(cancellationToken).ConfigureAwait(true);

			OnPropertyChanged(nameof(HasChanges));
		}
	}

	/// <summary>
	/// Drops the staged keys.
	/// </summary>
	public void Cancel()
	{
		_staged.Clear();

		foreach (ShortcutRow row in AllRows)
			Refresh(row);

		Note = string.Empty;
		OnPropertyChanged(nameof(HasChanges));
	}

	/// <summary>
	/// Applies the search of the window to the table.
	/// </summary>
	/// <param name="text">The words of the search box.</param>
	public void Search(string text)
	{
		string[] words = text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

		Rows.Clear();

		foreach (ShortcutRow row in AllRows.Where(row => words.All(word => Matches(row, word))))
			Rows.Add(row);
	}

	partial void OnNoteChanged(string value)
		=> OnPropertyChanged(nameof(HasNote));

	partial void OnSearchTextChanged(string value)
		=> Search(value);

	partial void OnSelectedRowChanged(ShortcutRow? value)
		=> Record(default);

	private static bool Matches(ShortcutRow row, string word)
	{
		return row.Title.Contains(word, StringComparison.CurrentCultureIgnoreCase)
			|| row.CommandId.Contains(word, StringComparison.OrdinalIgnoreCase)
			|| row.Shortcut.Contains(word, StringComparison.CurrentCultureIgnoreCase)
			|| row.Category.Contains(word, StringComparison.CurrentCultureIgnoreCase);
	}

	// Two chords meet when they are the same or one starts the other: the dispatcher that has the shorter one takes the stroke before the longer one can go on.
	private static bool Collide(KeyChord first, KeyChord second)
	{
		KeyStroke[] firstStrokes = first.Strokes.ToArray();
		KeyStroke[] secondStrokes = second.Strokes.ToArray();
		int common = Math.Min(firstStrokes.Length, secondStrokes.Length);

		return firstStrokes.AsSpan(0, common).SequenceEqual(secondStrokes.AsSpan(0, common));
	}

	private string WhereOf(ShortcutPlace place) => place switch
	{
		ShortcutPlace.Everywhere => _localization["~TombIDE.Settings.Keys.ScopeGlobal"],
		ShortcutPlace.Shell => _localization["~TombIDE.Settings.Keys.WhereShell"],
		ShortcutPlace.Studio => _localization["~TombIDE.Settings.Keys.WhereStudio"],
		_ => _localization["~TombIDE.Settings.Keys.WhereEditor"]
	};

	private IReadOnlyList<KeyChord> Effective(ShortcutRow row)
		=> _staged.TryGetValue(row.CommandId, out IReadOnlyList<KeyChord>? staged) ? staged : row.Source.GetBindings(row.CommandId);

	// The text of the keys under the keyboard layout in use; the sources share the profile of the desktop, so any of them names a recorded stroke.
	private static string DisplayOf(IShortcutSource? source, IReadOnlyList<KeyChord> chords)
		=> string.Join(" / ", chords.Select(chord => string.Join(", ", chord.Strokes.ToArray().Select(stroke => source?.GetDisplayText(stroke) ?? stroke.ToString()))));

	private void Stage(ShortcutRow row, IReadOnlyList<KeyChord> chords)
	{
		if (chords.SequenceEqual(row.Source.GetBindings(row.CommandId)))
			_ = _staged.Remove(row.CommandId);
		else
			_staged[row.CommandId] = chords;

		Refresh(row);
		OnPropertyChanged(nameof(HasChanges));
	}

	private void StageDefault(ShortcutRow row)
		=> Stage(row, row.Source.GetDefaults(row.CommandId));

	private void Refresh(ShortcutRow row)
	{
		IReadOnlyList<KeyChord> chords = Effective(row);

		row.Shortcut = DisplayOf(row.Source, chords);
		row.IsChanged = !chords.SequenceEqual(row.Source.GetDefaults(row.CommandId));
	}

	// The command of the same source that has a chord already (staged keys included), other than the one that is being set. The file of a source holds one owner for a chord.
	private ShortcutRow? FindOwner(ShortcutRow row, KeyChord chord)
		=> AllRows.FirstOrDefault(other => other != row && other.Source == row.Source && Effective(other).Contains(chord));

	// The command of another source whose keys meet the chord in an area of the window that both reach (staged keys included).
	private ShortcutRow? FindShared(ShortcutRow row, KeyChord chord)
	{
		return AllRows.FirstOrDefault(other => other.Source != row.Source
			&& ShortcutPlaces.Overlap(other.Command.Place, row.Command.Place)
			&& Effective(other).Any(existing => Collide(existing, chord)));
	}

	// Keys that a command of the other source also has are no conflict: the Scripting Studio has them first and the command that works everywhere gets them when the Studio's cannot run.
	private string? DescribeShared(ShortcutRow row, KeyChord chord)
	{
		if (FindShared(row, chord) is not { } other)
			return null;

		(ShortcutRow first, ShortcutRow second) = ShortcutPlaces.IsInStudio(row.Command.Place) ? (row, other) : (other, row);

		return _localization.Format("~TombIDE.Settings.Keys.Shared", first.Title, second.Title);
	}

	private string? DescribeProblem(ShortcutRow row, KeyChord chord)
	{
		if (FindOwner(row, chord) is { } owner)
			return _localization.Format("~TombIDE.Settings.Keys.InUse", owner.Title, owner.Where);

		KeyBindingValidationResult result = row.Source.Validate(row.CommandId, [chord]);

		return result.Outcome switch
		{
			KeyBindingOutcome.Succeeded => null,
			KeyBindingOutcome.HostReservedCommand or KeyBindingOutcome.HostManagedCommand => _localization["~TombIDE.Settings.Keys.ReservedCommand"],
			KeyBindingOutcome.PrefixConflict => result.ConflictingCommandId is { } other ? _localization.Format("~TombIDE.Settings.Keys.Prefix", TitleOf(other)) : _localization["~TombIDE.Settings.Keys.Reserved"],
			_ => Refuse(row.CommandId, result.Outcome)
		};
	}

	private string TitleOf(string commandId)
		=> _rowsById.TryGetValue(commandId, out ShortcutRow? row) ? row.Title : commandId;

	private string Refuse(string commandId, KeyBindingOutcome outcome)
	{
		_logger.LogWarning("The shortcut of {Command} was refused: {Outcome}", commandId, outcome);

		return _localization["~TombIDE.Settings.Keys.Refused"];
	}
}
