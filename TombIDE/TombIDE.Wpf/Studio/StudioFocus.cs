using System;
using System.Windows;
using System.Windows.Input;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Wpf.Studio;

/// <summary>
/// Tells whether the keyboard focus is inside a Scripting Studio, and which keys of the shell still work there (plan step 8.1). The shell routes the keys of the whole window, and the studio
/// binds some of the same chords for itself (Ctrl+P and Ctrl+Shift+P open its palettes, F3 finds the next match, Ctrl+O opens a file, Alt+Left goes back in its history): with the focus in
/// the studio, those chords are the studio's; the keys that only the shell has (launch the game, the project switcher) work from everywhere.
/// </summary>
public sealed class StudioFocus
{
	private readonly Func<DependencyObject?> _getFocused;

	/// <summary>
	/// Creates the probe of the keyboard focus of the application.
	/// </summary>
	public StudioFocus()
		: this(static () => Keyboard.FocusedElement as DependencyObject)
	{
	}

	private StudioFocus(Func<DependencyObject?> getFocused)
		=> _getFocused = getFocused;

	/// <summary>
	/// Gets a value indicating whether the keyboard focus is inside a studio.
	/// </summary>
	public bool IsInStudio
		=> StudioSurface.FindAbove(_getFocused()) is not null;

	/// <summary>
	/// Makes a probe over a function that tells which element has the focus, for a test that has no active window.
	/// </summary>
	/// <param name="getFocused">Gives the element that has the keyboard focus, or <see langword="null"/>.</param>
	/// <returns>The probe.</returns>
	public static StudioFocus Over(Func<DependencyObject?> getFocused)
		=> new(getFocused);

	/// <summary>
	/// Tells whether the key of a shell command works while the focus is in a studio.
	/// </summary>
	/// <param name="commandId">The id of the shell command (<see cref="ShellCommandIds"/>).</param>
	/// <returns><see langword="true"/> for a command whose key the studio does not bind.</returns>
	public static bool KeepsKeyInStudio(string commandId)
		=> commandId is ShellCommandIds.LaunchGame or ShellCommandIds.SwitchProject;

	/// <summary>
	/// Tells whether the key of a shell command is available now: it is, unless the focus is in a studio that has the same chord for itself.
	/// </summary>
	/// <param name="commandId">The id of the shell command.</param>
	/// <returns><see langword="true"/> when the key of the command may run.</returns>
	public bool IsKeyAvailable(string commandId)
		=> KeepsKeyInStudio(commandId) || !IsInStudio;
}
