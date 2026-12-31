using System;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.Game;

/// <summary>
/// A command of a section that the Command Center runs from anywhere: it brings the page and the section into view first, and only then does its work, so that the result is
/// visible. It can run when the command that it wraps can.
/// </summary>
internal sealed class RevealingCommand : IWrappingCommand
{
	private readonly Func<bool> _reveal;

	/// <summary>
	/// Creates the command.
	/// </summary>
	/// <param name="inner">The command of the section.</param>
	/// <param name="reveal">Goes to the page and brings the section into view; <see langword="false"/> when the page cannot be shown (the page in front cannot be left).</param>
	public RevealingCommand(ICommand inner, Func<bool> reveal)
	{
		Inner = inner;
		_reveal = reveal;
	}

	/// <inheritdoc/>
	public event EventHandler? CanExecuteChanged
	{
		add => Inner.CanExecuteChanged += value;
		remove => Inner.CanExecuteChanged -= value;
	}

	/// <summary>Gets the command of the section.</summary>
	public ICommand Inner { get; }

	/// <inheritdoc/>
	public bool CanExecute(object? parameter)
		=> Inner.CanExecute(parameter);

	/// <inheritdoc/>
	public void Execute(object? parameter)
	{
		if (_reveal())
			Inner.Execute(parameter);
	}

	/// <inheritdoc/>
	public async Task<ShellCommandStop?> RunAsync()
		=> _reveal() ? await ShellCommand.RunAsync(Inner) : ShellCommandStop.CannotRun;
}
