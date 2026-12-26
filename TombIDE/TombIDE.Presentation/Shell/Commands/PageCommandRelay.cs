using System;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The command of the registry that a page answers (<see cref="Pages.IPageCommandSource"/>): it runs the page's command when the project in front shows a page that has it, and cannot run
/// otherwise. The shell asks it to look again when the page changes.
/// </summary>
internal sealed class PageCommandRelay : ICommand
{
	private readonly Func<ICommand?> _resolve;

	private ICommand? _current;

	/// <summary>
	/// Creates the relay.
	/// </summary>
	/// <param name="resolve">Finds the command that the page in front has, or <see langword="null"/>.</param>
	public PageCommandRelay(Func<ICommand?> resolve)
		=> _resolve = resolve;

	/// <inheritdoc/>
	public event EventHandler? CanExecuteChanged;

	/// <inheritdoc/>
	public bool CanExecute(object? parameter)
		=> Resolve()?.CanExecute(parameter) == true;

	/// <inheritdoc/>
	public void Execute(object? parameter)
	{
		if (Resolve() is { } command && command.CanExecute(parameter))
			command.Execute(parameter);
	}

	/// <summary>
	/// Looks for the command of the page again and tells the registry that it may have changed.
	/// </summary>
	public void Refresh()
	{
		_ = Resolve();

		CanExecuteChanged?.Invoke(this, EventArgs.Empty);
	}

	// The command of the page changes its own state; the registry follows it.
	private ICommand? Resolve()
	{
		ICommand? command = _resolve();

		if (ReferenceEquals(command, _current))
			return command;

		if (_current is not null)
			_current.CanExecuteChanged -= OnCurrentChanged;

		_current = command;

		if (command is not null)
			command.CanExecuteChanged += OnCurrentChanged;

		return command;
	}

	private void OnCurrentChanged(object? sender, EventArgs e)
		=> CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
