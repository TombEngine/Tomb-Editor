using System;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The command of the registry that a page answers (<see cref="Pages.IPageCommandSource"/>): it runs the page's command when the project in front shows a page that has it, and cannot run
/// otherwise. The shell asks it to look again when the page changes.
/// </summary>
internal sealed class PageCommandRelay : IWrappingCommand
{
	private readonly string _commandId;
	private readonly Func<IPageCommandSource?> _findPage;

	private ICommand? _current;

	/// <summary>
	/// Creates the relay.
	/// </summary>
	/// <param name="commandId">The id of the command (<see cref="ShellCommandIds"/>).</param>
	/// <param name="findPage">Finds the page that answers the command now, or <see langword="null"/>.</param>
	public PageCommandRelay(string commandId, Func<IPageCommandSource?> findPage)
	{
		_commandId = commandId;
		_findPage = findPage;
	}

	/// <inheritdoc/>
	public event EventHandler? CanExecuteChanged;

	/// <inheritdoc/>
	public ICommand? Inner => Resolve();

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
	/// Runs the command of the page and waits for the end of its work, also of the work that the command leaves running (<see cref="IPageCommandSource.GetStartedWork"/>).
	/// </summary>
	/// <returns>Why the work was not done, or <see langword="null"/> when it was.</returns>
	public async Task<ShellCommandStop?> RunAsync()
	{
		if (_findPage() is not { } page || page.FindCommand(_commandId) is not { } command)
			return ShellCommandStop.CannotRun;

		return await ShellCommand.RunAsync(command) ?? await page.GetStartedWork(_commandId);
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
		ICommand? command = _findPage()?.FindCommand(_commandId);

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
