using System;
using System.Windows.Input;

namespace TombIDE.Presentation.Game;

/// <summary>
/// A command of a section that the Command Center runs from anywhere (design U13): it brings the page and the section into view first, and only then does its work, so that the result is
/// visible. It can run when the command that it wraps can.
/// </summary>
internal sealed class RevealingCommand : ICommand
{
	private readonly ICommand _inner;
	private readonly Func<bool> _reveal;

	/// <summary>
	/// Creates the command.
	/// </summary>
	/// <param name="inner">The command of the section.</param>
	/// <param name="reveal">Goes to the page and brings the section into view; <see langword="false"/> when the page cannot be shown (the page in front cannot be left).</param>
	public RevealingCommand(ICommand inner, Func<bool> reveal)
	{
		_inner = inner;
		_reveal = reveal;
	}

	/// <inheritdoc/>
	public event EventHandler? CanExecuteChanged
	{
		add => _inner.CanExecuteChanged += value;
		remove => _inner.CanExecuteChanged -= value;
	}

	/// <inheritdoc/>
	public bool CanExecute(object? parameter)
		=> _inner.CanExecute(parameter);

	/// <inheritdoc/>
	public void Execute(object? parameter)
	{
		if (_reveal())
			_inner.Execute(parameter);
	}
}
