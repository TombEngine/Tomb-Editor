using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The list of the keyboard shortcuts of the shell ([SHELL-SHORTCUT-INFRA]): every command with its title, category and shortcut, grouped by category (the commands of a group by title), a filter
/// over all the groups, a field to type another shortcut (a conflict with another command is refused and named), a reset for one command and for all of them. The changes are kept at once in the
/// file of the user, so the dialog only closes.
/// </summary>
public sealed class ShortcutsViewModel : DialogViewModelBase<bool>, IDialogViewModel
{
	private readonly IShortcutBindings _bindings;
	private string _filterText = string.Empty;
	private bool _hasNoMatches;
	private IReadOnlyList<ShortcutGroupViewModel> _groups;

	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="commands">The commands of the shell.</param>
	/// <param name="bindings">The registry of the shortcuts.</param>
	/// <param name="text">The texts.</param>
	public ShortcutsViewModel(ShellCommandCatalog commands, IShortcutBindings bindings, Localizer text)
		: base(dismissedResult: true)
	{
		_bindings = bindings;
		Rows = [.. commands.Commands.Select(command => new ShortcutRowViewModel(command.Id, commands.GetTitle(command), commands.GetCategory(command), ShellCommandCategories.GetOrder(command.Category), bindings, text, id => commands.Commands.FirstOrDefault(other => other.Id == id) is { } other ? commands.GetTitle(other) : id))];
		_groups = BuildGroups();
		ResetAllCommand = new AsyncRelayCommand(ResetAllAsync);
		Hint = text["TombIDE.Shell.Shortcuts.Hint"];
		FilterHint = text["TombIDE.Shell.Shortcuts.Filter"];
		NoMatchesText = text["TombIDE.Shell.Shortcuts.NoMatches"];
		ResetAllText = text["TombIDE.Shell.Shortcuts.ResetAll"];

		Title = text["TombIDE.Shell.Shortcuts.Title"];
		// A change is made and kept at once, so there is nothing to accept or cancel: the frame shows one Close button (Esc and the close button of the window too).
		CancelText = text["TombIDE.Shell.Shortcuts.Close"];
	}

	/// <summary>Gets the commands with their shortcuts, in the order of the Command Center.</summary>
	public IReadOnlyList<ShortcutRowViewModel> Rows { get; }

	/// <summary>Gets the commands in groups by category, in the order of <see cref="ShellCommandCategories.Order"/>, and by title within a group, the ones that match <see cref="FilterText"/>.</summary>
	public IReadOnlyList<ShortcutGroupViewModel> Groups
	{
		get => _groups;
		private set
		{
			if (SetProperty(ref _groups, value))
				HasNoMatches = value.Count == 0;
		}
	}

	/// <summary>Gets or sets the text that narrows the list: a part of a title, a category or a shortcut, in every group.</summary>
	public string FilterText
	{
		get => _filterText;
		set
		{
			if (SetProperty(ref _filterText, value ?? string.Empty))
				Groups = BuildGroups();
		}
	}

	/// <summary>Gets a value indicating whether the filter hides every command.</summary>
	public bool HasNoMatches
	{
		get => _hasNoMatches;
		private set => SetProperty(ref _hasNoMatches, value);
	}

	/// <summary>Gets the hint of the filter box.</summary>
	public string FilterHint { get; }

	/// <summary>Gets the text that tells that the filter matches nothing.</summary>
	public string NoMatchesText { get; }

	/// <summary>Gets the line above the list that says how to change a shortcut.</summary>
	public string Hint { get; }

	/// <summary>Gets the text of the button that restores every default.</summary>
	public string ResetAllText { get; }

	/// <summary>Restores the default shortcut of every command.</summary>
	public ICommand ResetAllCommand { get; }

	/// <summary>Gets no accept command, so that the frame does not draw a second button that does what Close does.</summary>
	ICommand? IDialogViewModel.AcceptCommand => null;

	/// <inheritdoc/>
	protected override bool GetAcceptedResult()
		=> true;

	private ShortcutGroupViewModel[] BuildGroups()
	{
		string filter = _filterText.Trim();

		return [.. Rows
			.Where(row => filter.Length == 0 || Matches(row, filter))
			.GroupBy(static row => (row.CategoryOrder, row.Category))
			.OrderBy(static group => group.Key.CategoryOrder)
			.ThenBy(static group => group.Key.Category, StringComparer.CurrentCultureIgnoreCase)
			.Select(static group => new ShortcutGroupViewModel(group.Key.Category, [.. group.OrderBy(static row => row.Title, StringComparer.CurrentCultureIgnoreCase)]))];
	}

	private static bool Matches(ShortcutRowViewModel row, string filter)
		=> row.Title.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
			|| row.Category.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
			|| row.Shortcut.Contains(filter, StringComparison.CurrentCultureIgnoreCase);

	private async Task ResetAllAsync()
	{
		await _bindings.ResetAllAsync();

		foreach (ShortcutRowViewModel row in Rows)
			row.Refresh();
	}
}

/// <summary>
/// A group of the list of shortcuts: the heading (a category) and the commands under it.
/// </summary>
/// <param name="Title">The heading of the group.</param>
/// <param name="Rows">The commands of the group, by title.</param>
public sealed record ShortcutGroupViewModel(string Title, IReadOnlyList<ShortcutRowViewModel> Rows);

/// <summary>
/// A row of the list of shortcuts: one command, the shortcut that it has, and the field in which the user types another one.
/// </summary>
public sealed class ShortcutRowViewModel : ObservableObject
{
	private readonly IShortcutBindings _bindings;
	private readonly Localizer _text;
	private readonly Func<string, string> _titleOf;

	private string _editText;
	private string _problem = string.Empty;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <param name="title">The title of the command.</param>
	/// <param name="category">The category of the command.</param>
	/// <param name="categoryOrder">The place of the category among the groups of the list (<see cref="ShellCommandCategories.Order"/>); a category that is not in it comes last.</param>
	/// <param name="bindings">The registry of the shortcuts.</param>
	/// <param name="text">The texts.</param>
	/// <param name="titleOf">Gets the title of a command from its id, to name the command that has a shortcut already.</param>
	public ShortcutRowViewModel(string commandId, string title, string category, int categoryOrder, IShortcutBindings bindings, Localizer text, Func<string, string> titleOf)
	{
		CommandId = commandId;
		Title = title;
		Category = category;
		CategoryOrder = categoryOrder < 0 ? int.MaxValue : categoryOrder;
		_bindings = bindings;
		_text = text;
		_titleOf = titleOf;
		_editText = bindings.Get(commandId);

		ApplyCommand = new AsyncRelayCommand(ApplyAsync);
		ResetCommand = new AsyncRelayCommand(ResetAsync);
	}

	/// <summary>Gets the id of the command.</summary>
	public string CommandId { get; }

	/// <summary>Gets the title of the command.</summary>
	public string Title { get; }

	/// <summary>Gets the category of the command.</summary>
	public string Category { get; }

	/// <summary>Gets the place of the category among the groups of the list.</summary>
	public int CategoryOrder { get; }

	/// <summary>Gets the shortcut that the command has now.</summary>
	public string Shortcut => _bindings.Get(CommandId);

	/// <summary>Gets a value indicating whether the user changed the shortcut.</summary>
	public bool IsCustomized => _bindings.IsCustomized(CommandId);

	/// <summary>Gets or sets the shortcut as it is typed in the field.</summary>
	public string EditText
	{
		get => _editText;
		set
		{
			if (SetProperty(ref _editText, value))
				Problem = string.Empty;
		}
	}

	/// <summary>Gets why the typed shortcut was refused, or an empty text.</summary>
	public string Problem
	{
		get => _problem;
		private set
		{
			if (SetProperty(ref _problem, value))
				OnPropertyChanged(nameof(HasProblem));
		}
	}

	/// <summary>Gets a value indicating whether the typed shortcut was refused.</summary>
	public bool HasProblem => _problem.Length > 0;

	/// <summary>Applies the typed shortcut.</summary>
	public ICommand ApplyCommand { get; }

	/// <summary>Restores the default shortcut of the command.</summary>
	public ICommand ResetCommand { get; }

	/// <summary>
	/// Reads the shortcut again, after a change of the registry.
	/// </summary>
	public void Refresh()
	{
		_editText = Shortcut;
		Problem = string.Empty;

		OnPropertyChanged(nameof(EditText));
		OnPropertyChanged(nameof(Shortcut));
		OnPropertyChanged(nameof(IsCustomized));
	}

	private async Task ApplyAsync()
	{
		ShortcutChangeResult result = await _bindings.ChangeAsync(CommandId, _editText);

		if (result.IsApplied)
			Refresh();
		else
			Problem = result.ConflictingCommandId is { } other ? _text.Format("TombIDE.Shell.Shortcuts.Conflict", _titleOf(other)) : result.Problem ?? _text["TombIDE.Shell.Shortcuts.NotAShortcut"];
	}

	private async Task ResetAsync()
	{
		await _bindings.ResetAsync(CommandId);

		Refresh();
	}
}
