using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Presentation.Localization;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The list of the keyboard shortcuts of the shell ([SHELL-SHORTCUT-INFRA]): every command with its title, category and shortcut, a field to type another shortcut (a conflict with another command
/// is refused and named), a reset for one command and for all of them. The changes are kept at once in the file of the user, so the dialog only closes.
/// </summary>
public sealed class ShortcutsViewModel : DialogViewModelBase<bool>, IDialogViewModel
{
	private readonly IShortcutBindings _bindings;

	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="commands">The commands of the shell.</param>
	/// <param name="bindings">The registry of the shortcuts.</param>
	/// <param name="text">The texts.</param>
	public ShortcutsViewModel(ShellCommandCatalog commands, IShortcutBindings bindings, ILocalizer text)
		: base(dismissedResult: true)
	{
		_bindings = bindings;

		Rows = [.. commands.Commands.Select(command => new ShortcutRowViewModel(command.Id, commands.GetTitle(command), commands.GetCategory(), bindings, text, id => commands.Commands.FirstOrDefault(other => other.Id == id) is { } other ? commands.GetTitle(other) : id))];
		ResetAllCommand = new AsyncRelayCommand(ResetAllAsync);
		Hint = text["Shell.Shortcuts.Hint"];
		ResetAllText = text["Shell.Shortcuts.ResetAll"];

		Title = text["Shell.Shortcuts.Title"];
		// A change is made and kept at once, so there is nothing to accept or cancel: the frame shows one Close button (Esc and the close button of the window too).
		CancelText = text["Shell.Shortcuts.Close"];
	}

	/// <summary>Gets the commands with their shortcuts, in the order of the Command Center.</summary>
	public IReadOnlyList<ShortcutRowViewModel> Rows { get; }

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

	private async Task ResetAllAsync()
	{
		await _bindings.ResetAllAsync();

		foreach (ShortcutRowViewModel row in Rows)
			row.Refresh();
	}
}

/// <summary>
/// A row of the list of shortcuts: one command, the shortcut that it has, and the field in which the user types another one.
/// </summary>
public sealed class ShortcutRowViewModel : ObservableObject
{
	private readonly IShortcutBindings _bindings;
	private readonly ILocalizer _text;
	private readonly Func<string, string> _titleOf;

	private string _editText;
	private string _problem = string.Empty;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <param name="title">The title of the command.</param>
	/// <param name="category">The category of the command.</param>
	/// <param name="bindings">The registry of the shortcuts.</param>
	/// <param name="text">The texts.</param>
	/// <param name="titleOf">Gets the title of a command from its id, to name the command that has a shortcut already.</param>
	public ShortcutRowViewModel(string commandId, string title, string category, IShortcutBindings bindings, ILocalizer text, Func<string, string> titleOf)
	{
		CommandId = commandId;
		Title = title;
		Category = category;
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
			Problem = result.ConflictingCommandId is { } other ? _text.Format("Shell.Shortcuts.Conflict", _titleOf(other)) : result.Problem ?? _text["Shell.Shortcuts.NotAShortcut"];
	}

	private async Task ResetAsync()
	{
		await _bindings.ResetAsync(CommandId);

		Refresh();
	}
}
