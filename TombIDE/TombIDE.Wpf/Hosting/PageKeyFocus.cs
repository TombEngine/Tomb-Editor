using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Tells whether the key of a page command works now (<see cref="PageKeyScope"/>): outside the commands of a page every key is available; the key of a page command is available while the keyboard
/// focus is inside the part of the page that carries the command's scope. Nothing is remembered between two keys: the focus is read at each key.
/// </summary>
public sealed class PageKeyFocus
{
	private readonly Func<DependencyObject?> _getFocused;

	/// <summary>
	/// Creates the probe of the keyboard focus of the application.
	/// </summary>
	public PageKeyFocus()
		: this(static () => Keyboard.FocusedElement as DependencyObject)
	{ }

	private PageKeyFocus(Func<DependencyObject?> getFocused)
		=> _getFocused = getFocused;

	/// <summary>
	/// Makes a probe over a function that tells which element has the focus, for a test that has no active window.
	/// </summary>
	/// <param name="getFocused">Gives the element that has the keyboard focus, or <see langword="null"/>.</param>
	/// <returns>The probe.</returns>
	public static PageKeyFocus Over(Func<DependencyObject?> getFocused)
		=> new(getFocused);

	/// <summary>
	/// Tells whether the key of a shell command is available now.
	/// </summary>
	/// <param name="commandId">The id of the shell command.</param>
	/// <returns><see langword="true"/> for a command that is not a page command, and for a page command while the focus is in one of its parts of a page.</returns>
	public bool IsKeyAvailable(string commandId)
	{
		IReadOnlyList<string> scopes = ShellPageCommands.GetKeyScopes(commandId);

		if (scopes.Count == 0)
			return true;

		DependencyObject? focused = _getFocused();

		return scopes.Any(scope => PageKeyScope.IsInScope(focused, scope));
	}
}
