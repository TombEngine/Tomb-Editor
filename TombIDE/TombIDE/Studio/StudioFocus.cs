using System;
using System.Windows;
using System.Windows.Input;
using TombIDE.Presentation.Shell.Commands;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.Studio;

/// <summary>
/// Tells whether the keyboard focus is inside a Scripting Studio, and which keys of the shell still work there. The shell routes the keys of the whole window, and the studio
/// binds some of the same chords for itself (Ctrl+P and Ctrl+Shift+P open the Quick Pick of the title bar in the modes of the studio, F3 finds the next match, Ctrl+O opens a file, F4 walks the
/// results of a search): with the focus in the studio, the studio has every key first. A key that the studio lets through reaches the shell commands that work from everywhere (launch the game, the
/// project switcher, Back and Forward, whose history the shell keeps) afterwards (<see cref="StudioKeyFallThrough"/>), as the old IDE let F4 launch the game when the studio had no search result to walk.
/// </summary>
/// <remarks>
/// Nothing is remembered between two keys: the focus is read at each key, so the focus leaving the studio by the mouse, Alt+Tab or a dialog leaves no state behind.
/// </remarks>
public sealed class StudioFocus
{
	private readonly Func<DependencyObject?> _getFocused;

	private bool _isAfterStudio;

	/// <summary>
	/// Creates the probe of the keyboard focus of the application.
	/// </summary>
	public StudioFocus()
		: this(static () => Keyboard.FocusedElement as DependencyObject)
	{ }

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
	/// Tells whether the key of a shell command works in a studio once the studio let the key through.
	/// </summary>
	/// <param name="commandId">The id of the shell command (<see cref="ShellCommandIds"/>).</param>
	/// <returns><see langword="true"/> for Launch Game, the project switcher, Back and Forward.</returns>
	public static bool KeepsKeyInStudio(string commandId)
		=> commandId is ShellCommandIds.LaunchGame or ShellCommandIds.SwitchProject or ShellCommandIds.NavigateBack or ShellCommandIds.NavigateForward;

	/// <summary>
	/// Tells whether the key of a shell command is available now. Outside a studio every key is; inside one, no key is before the studio had it, and only the keys of
	/// <see cref="KeepsKeyInStudio"/> are after the studio let the key through.
	/// </summary>
	/// <param name="commandId">The id of the shell command.</param>
	/// <returns><see langword="true"/> when the key of the command may run.</returns>
	public bool IsKeyAvailable(string commandId)
		=> !IsInStudio || (_isAfterStudio && KeepsKeyInStudio(commandId));

	/// <summary>
	/// Tells whether a key belongs to the panel of an extension that has the focus, so that it is no key of the shell either when the panel makes nothing of it (<see cref="ExtensionContent.TakesKey"/>).
	/// </summary>
	/// <param name="e">The press of the key.</param>
	/// <returns><see langword="true"/> when the key stays in the panel.</returns>
	public bool IsKeyOfPanel(KeyEventArgs e)
		=> ExtensionContent.TakesKey(e, _getFocused());

	/// <summary>
	/// Runs the dispatch of a key that the studio with the focus let through, during which the keys that work from everywhere are available.
	/// </summary>
	/// <typeparam name="T">The result of the dispatch.</typeparam>
	/// <param name="dispatch">The dispatch.</param>
	/// <returns>What the dispatch returned.</returns>
	public T AfterStudio<T>(Func<T> dispatch)
	{
		_isAfterStudio = true;

		try
		{
			return dispatch();
		}
		finally
		{
			_isAfterStudio = false;
		}
	}
}
