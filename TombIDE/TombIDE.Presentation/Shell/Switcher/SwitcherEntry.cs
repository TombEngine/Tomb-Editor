using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Switcher;

/// <summary>
/// One row of the list of the logo button. The list is one flat sequence of rows, so that the arrow keys and Enter walk the whole of it, and each kind of row has its own template.
/// </summary>
public abstract class SwitcherEntry : ObservableObject
{
	/// <summary>Gets a value indicating whether the row can be chosen: a heading, a separator and the hint cannot.</summary>
	public virtual bool IsSelectable => false;

	/// <summary>Gets the command that choosing the row runs, or <see langword="null"/> for a row that cannot be chosen.</summary>
	public virtual ICommand? Command => null;
}

/// <summary>
/// The line that divides two groups of rows.
/// </summary>
public sealed class SwitcherSeparatorEntry : SwitcherEntry
{ }

/// <summary>
/// The muted title of a group of rows ("Open projects (3)").
/// </summary>
/// <param name="Text">The text.</param>
public sealed class SwitcherHeadingEntry(string Text) : SwitcherEntry
{
	/// <summary>Gets the text.</summary>
	public string Text { get; } = Text;
}

/// <summary>
/// The muted line at the foot of the list that names the keys.
/// </summary>
/// <param name="Text">The text.</param>
public sealed class SwitcherHintEntry(string Text) : SwitcherEntry
{
	/// <summary>Gets the text.</summary>
	public string Text { get; } = Text;
}

/// <summary>
/// A command of the list: Start Page, Create a New Project, Close Project, Exit.
/// </summary>
public sealed class SwitcherCommandEntry : SwitcherEntry
{
	private readonly ICommand _command;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="title">The title of the command.</param>
	/// <param name="iconKey">The key of its icon.</param>
	/// <param name="command">The command that the row runs.</param>
	/// <param name="shortcut">The shortcut that is shown at the right edge, or an empty string.</param>
	/// <param name="detail">A muted text after the title (the name of the project that Close Project closes), or <see langword="null"/>.</param>
	public SwitcherCommandEntry(string title, string iconKey, ICommand command, string shortcut = "", string? detail = null)
	{
		Title = title;
		IconKey = iconKey;
		_command = command;
		Shortcut = shortcut;
		Detail = detail;
	}

	/// <summary>Gets the title of the command.</summary>
	public string Title { get; }

	/// <summary>Gets the key of its icon.</summary>
	public string IconKey { get; }

	/// <summary>Gets the shortcut that is shown at the right edge, or an empty string.</summary>
	public string Shortcut { get; }

	/// <summary>Gets a muted text after the title, or <see langword="null"/>.</summary>
	public string? Detail { get; }

	/// <inheritdoc/>
	public override bool IsSelectable => _command.CanExecute(null);

	/// <inheritdoc/>
	public override ICommand? Command => _command;
}
