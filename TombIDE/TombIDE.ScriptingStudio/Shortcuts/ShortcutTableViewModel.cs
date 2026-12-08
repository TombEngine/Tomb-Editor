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
/// The model of the shortcut table (F47): the commands of every source with their keys, the keys that are being recorded, assign, add, remove and reset, and the notes about the command that
/// already has the keys.
/// </summary>
/// <remarks>
/// <para>
/// A change is staged, as the settings of the Options window are: it shows in the table at once and the file of its source is written on Apply. The check against the other commands reads the
/// staged keys and the rules of the library (a chord that is a prefix of another, a key that the host keeps). A key that another command of the same source has, or that starts a chord of it, is
/// refused with that command named; Take over removes it from that command in the same step.
/// </para>
/// <para>
/// Across the sources only the same keys can be shared, where the places of the two commands meet in the Scripting Studio: the Studio has them first and the command that works everywhere gets
/// them when the Studio's cannot run. A chord that starts a chord of the other source is refused there, because the dispatcher that holds the started chord never lets the other one run.
/// </para>
/// </remarks>
public sealed partial class ShortcutTableViewModel : ObservableObject
{
	private readonly ILocalizationService _localization;
	private readonly ILogger<ShortcutTableViewModel> _logger;
	private readonly Dictionary<string, IReadOnlyList<KeyChord>> _staged = new(StringComparer.Ordinal);
	private readonly Dictionary<string, ShortcutRow> _rowsById = new(StringComparer.Ordinal);
	private readonly List<ShortcutRow> _allRows = [];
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
	public ShortcutTableViewModel(
		IReadOnlyList<IShortcutSource> sources,
		ILocalizationService localization,
		IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> classic,
		ILogger<ShortcutTableViewModel> logger)
	{
		_localization = localization;
		_logger = logger;
		_classic = classic;
		_sources = sources;

		(ShortcutCommand Command, IShortcutSource Source)[] commands =
			[.. sources.SelectMany(static source => source.Commands.Select(command => (command, source)))];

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
			_allRows.Add(row);
			Refresh(row);
		}

		Rows = new ObservableCollection<ShortcutRow>(_allRows);
	}

	/// <summary>
	/// Gets the localization key of the line above the table that says why the keys have no project scope, or <see langword="null"/> where the table has no scope to explain, as in the dialog of
	/// the Help menu.
	/// </summary>
	public string? ScopeNoteKey { get; init; }

	/// <summary>
	/// Gets the line above the table that says why the keys have no project scope, in the current language, or an empty text where there is none.
	/// </summary>
	public string ScopeNote => ScopeNoteKey is { Length: > 0 } key ? _localization[key] : string.Empty;

	/// <summary>
	/// Gets a value indicating whether the line above the table has a text.
	/// </summary>
	public bool HasScopeNote => ScopeNote.Length > 0;

	/// <summary>
	/// Gets every command, searched or not.
	/// </summary>
	public IReadOnlyList<ShortcutRow> AllRows => _allRows;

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
		Note = chord.IsInitialized && SelectedRow is { } row ? DescribeRecorded(row, chord) : string.Empty;

		OnPropertyChanged(nameof(HasRecorded));
	}

	/// <summary>
	/// Gives the selected command the keys that were recorded in place of the keys it has.
	/// </summary>
	/// <param name="takeOver">Whether the commands whose keys meet these lose them.</param>
	/// <returns><see langword="true"/> when the keys were staged; otherwise <see cref="Note"/> says why not.</returns>
	public bool Assign(bool takeOver)
		=> Change(keepOthers: false, takeOver);

	/// <summary>
	/// Gives the selected command the keys that were recorded next to the keys it has.
	/// </summary>
	/// <returns><see langword="true"/> when the keys were staged; otherwise <see cref="Note"/> says why not.</returns>
	public bool Add()
		=> Change(keepOthers: true, takeOver: false);

	/// <summary>
	/// Gives the selected command the recorded keys, unless another command has them.
	/// </summary>
	[RelayCommand]
	private void AssignRecorded()
		=> _ = Assign(takeOver: false);

	/// <summary>
	/// Adds the recorded keys to the keys of the selected command, unless another command has them.
	/// </summary>
	[RelayCommand]
	private void AddRecorded()
		=> _ = Add();

	/// <summary>
	/// Gives the selected command the recorded keys and removes them from the commands that have them.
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
		foreach (ShortcutRow row in _allRows)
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
				StripColliding(row, chord, otherSources: false);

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
		// Every staged key is checked before the first write, so a key that would be refused leaves both files as they are.
		foreach ((string commandId, IReadOnlyList<KeyChord> chords) in _staged)
		{
			ShortcutRow row = _rowsById[commandId];

			if (DescribeStagedProblem(row, chords) is { } problem)
			{
				_logger.LogWarning("The shortcuts were not saved, because the shortcut of {Command} was refused: {Problem}", commandId, problem);

				return _localization.Format("~TombIDE.Settings.Keys.NotAppliedBecause", row.Title, problem);
			}
		}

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
			// What was written reaches the other users of the file, the open studios, even when a later key was refused or the write was canceled.
			foreach (IShortcutSource source in written)
				await source.NotifyAppliedAsync(CancellationToken.None).ConfigureAwait(true);

			OnPropertyChanged(nameof(HasChanges));
		}
	}

	/// <summary>
	/// Drops the staged keys.
	/// </summary>
	public void Cancel()
	{
		_staged.Clear();

		foreach (ShortcutRow row in _allRows)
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

		foreach (ShortcutRow row in _allRows.Where(row => words.All(word => Matches(row, word))))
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

	// The text of the keys under the keyboard layout in use; the sources share the profile of the desktop, so any of them names a recorded stroke.
	private static string DisplayOf(IShortcutSource? source, IReadOnlyList<KeyChord> chords)
	{
		IEnumerable<string> texts = chords.Select(chord => string.Join(", ", chord.Strokes.ToArray().Select(stroke => source?.GetDisplayText(stroke) ?? stroke.ToString())));

		return string.Join(" / ", texts);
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

	private bool Change(bool keepOthers, bool takeOver)
	{
		if (SelectedRow is not { } row || !_recorded.IsInitialized)
			return false;

		KeyChord chord = _recorded;
		IReadOnlyList<KeyChord> current = Effective(row);

		// The command has these keys already: there is nothing to add.
		if (keepOthers && current.Contains(chord))
		{
			Record(default);

			return true;
		}

		IReadOnlyList<KeyChord> chords = keepOthers ? [.. current, chord] : [chord];

		if (DescribeProblem(row, chords, chord, takeOver) is { } problem)
		{
			_logger.LogWarning("The shortcut {Keys} of {Command} was refused: {Problem}", DisplayOf(row.Source, [chord]), row.CommandId, problem);
			Note = problem;

			return false;
		}

		if (takeOver)
			StripColliding(row, chord, otherSources: true);

		Stage(row, chords);
		Record(default);

		return true;
	}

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
		row.ChangeNote = row.IsChanged ? _localization["~TombIDE.Settings.Keys.Changed"] : null;
	}

	// The commands whose keys meet the chord (staged keys included): every other command of the same source, and the commands of another source where the places of the two meet.
	private IEnumerable<ShortcutRow> FindColliding(ShortcutRow row, KeyChord chord, bool otherSources)
	{
		return _allRows.Where(other => other != row
			&& (other.Source == row.Source || (otherSources && ShortcutPlaces.Overlap(other.Command.Place, row.Command.Place)))
			&& Effective(other).Any(existing => Collide(existing, chord)));
	}

	private void StripColliding(ShortcutRow row, KeyChord chord, bool otherSources)
	{
		foreach (ShortcutRow other in FindColliding(row, chord, otherSources).ToArray())
			Stage(other, [.. Effective(other).Where(existing => !Collide(existing, chord))]);
	}

	// The note of keys that were just recorded: why Assign refuses them, or else that a command of the other source shares them and which keys Assign replaces.
	private string DescribeRecorded(ShortcutRow row, KeyChord chord)
	{
		if (DescribeProblem(row, [chord], chord, takeOver: false) is { } problem)
			return problem;

		IReadOnlyList<KeyChord> current = Effective(row);
		string? replaced = current.Count == 0 || current.SequenceEqual([chord])
			? null
			: _localization.Format("~TombIDE.Settings.Keys.Replaces", DisplayOf(row.Source, current));

		return string.Join(" ", new[] { DescribeShared(row, chord), replaced }.OfType<string>());
	}

	// Keys that a command of the other source also has are no conflict: the Scripting Studio has them first and the command that works everywhere gets them when the Studio's cannot run.
	private string? DescribeShared(ShortcutRow row, KeyChord chord)
	{
		if (FindColliding(row, chord, otherSources: true).FirstOrDefault(other => other.Source != row.Source) is not { } other)
			return null;

		(ShortcutRow first, ShortcutRow second) = ShortcutPlaces.IsInStudio(row.Command.Place) ? (row, other) : (other, row);

		return _localization.Format("~TombIDE.Settings.Keys.Shared", first.Title, second.Title);
	}

	// Why the command cannot have the keys (chords, of which chord is the new one), or null. Take over removes the keys from the commands that meet them, so it is refused only by the rules of the source.
	private string? DescribeProblem(ShortcutRow row, IReadOnlyList<KeyChord> chords, KeyChord chord, bool takeOver)
	{
		if (chords.Any(other => other != chord && Collide(other, chord)))
			return _localization.Format("~TombIDE.Settings.Keys.Prefix", row.Title);

		if (!takeOver)
		{
			ShortcutRow[] colliding = [.. FindColliding(row, chord, otherSources: true)];

			if (colliding.FirstOrDefault(other => other.Source == row.Source && Effective(other).Contains(chord)) is { } owner)
				return _localization.Format("~TombIDE.Settings.Keys.InUse", owner.Title, owner.Where);

			if (colliding.FirstOrDefault(other => other.Source == row.Source) is { } starts)
				return _localization.Format("~TombIDE.Settings.Keys.Prefix", starts.Title);

			if (colliding.FirstOrDefault(other => Effective(other).Any(existing => existing != chord && Collide(existing, chord))) is { } crossing)
				return _localization.Format("~TombIDE.Settings.Keys.PrefixOther", crossing.Title, crossing.Where);
		}

		return DescribeRule(row, chords, takeOver ? chord : null);
	}

	// The rules of the library for the keys of a command, against the keys of the other commands as they are staged: a conflict with a command whose staged keys (less the ones that Take over
	// removes) no longer meet these is gone.
	private string? DescribeRule(ShortcutRow row, IReadOnlyList<KeyChord> chords, KeyChord? takenOver)
	{
		KeyBindingValidationResult result = row.Source.Validate(row.CommandId, chords);
		ShortcutRow[] meeting = [.. FindConflicting(result, row, chords)];

		if (result.Outcome is KeyBindingOutcome.Conflict or KeyBindingOutcome.PrefixConflict && meeting.Length > 0)
		{
			if (meeting.FirstOrDefault(other => StillCollides(other, chords, takenOver)) is not { } other)
				return null;

			return result.Outcome == KeyBindingOutcome.Conflict
				? _localization.Format("~TombIDE.Settings.Keys.InUse", other.Title, other.Where)
				: _localization.Format("~TombIDE.Settings.Keys.Prefix", other.Title);
		}

		return result.Outcome switch
		{
			KeyBindingOutcome.Succeeded => null,
			KeyBindingOutcome.HostReservedCommand or KeyBindingOutcome.HostManagedCommand => _localization["~TombIDE.Settings.Keys.ReservedCommand"],
			KeyBindingOutcome.PrefixConflict => _localization["~TombIDE.Settings.Keys.Reserved"],
			_ => _localization["~TombIDE.Settings.Keys.Refused"]
		};
	}

	// The commands of the table that a conflict of the library is with. The library names the owner of a chord but no command for a prefix: for a prefix they are the commands of the source
	// whose saved keys meet these, which are the keys that the library reads.
	private IEnumerable<ShortcutRow> FindConflicting(KeyBindingValidationResult result, ShortcutRow row, IReadOnlyList<KeyChord> chords)
	{
		if (result.ConflictingCommandId is { } commandId)
			return commandId != row.CommandId && _rowsById.TryGetValue(commandId, out ShortcutRow? owner) ? [owner] : [];

		if (result.Outcome != KeyBindingOutcome.PrefixConflict)
			return [];

		return _allRows.Where(other => other != row
			&& other.Source == row.Source
			&& other.Source.GetBindings(other.CommandId).Any(saved => chords.Any(chord => saved != chord && Collide(saved, chord))));
	}

	private bool StillCollides(ShortcutRow other, IReadOnlyList<KeyChord> chords, KeyChord? takenOver)
	{
		IEnumerable<KeyChord> kept = Effective(other).Where(existing => takenOver is not { } taken || !Collide(existing, taken));

		return kept.Any(existing => chords.Any(chord => Collide(existing, chord)));
	}

	// The check before a write: the rules of the library against the staged keys, and the new keys of a command that another command of its source has as well (a reset can bring a default
	// back to keys that another command was given). Keys that are the defaults of both commands were accepted with the declarations.
	private string? DescribeStagedProblem(ShortcutRow row, IReadOnlyList<KeyChord> chords)
	{
		IReadOnlyList<KeyChord> defaults = row.Source.GetDefaults(row.CommandId);

		foreach (KeyChord chord in chords.Except(row.Source.GetBindings(row.CommandId)))
		{
			ShortcutRow? other = _allRows.FirstOrDefault(candidate => candidate != row
				&& candidate.Source == row.Source
				&& Effective(candidate).Any(existing => Collide(existing, chord) && !BothDefaults(candidate, existing, defaults, chord)));

			if (other is not null)
			{
				return Effective(other).Contains(chord)
					? _localization.Format("~TombIDE.Settings.Keys.InUse", other.Title, other.Where)
					: _localization.Format("~TombIDE.Settings.Keys.Prefix", other.Title);
			}
		}

		return DescribeRule(row, chords, takenOver: null);
	}

	private static bool BothDefaults(ShortcutRow other, KeyChord existing, IReadOnlyList<KeyChord> defaults, KeyChord chord)
		=> defaults.Contains(chord) && other.Source.GetDefaults(other.CommandId).Contains(existing);
}
