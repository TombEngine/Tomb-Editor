using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System;
using System.Windows;
using System.Windows.Input;
using TombLib.Workbench.Keys;

namespace TombIDE.Studio;

/// <summary>
/// Gives the keys that a Scripting Studio lets through to the shell. The shell reads the keys of its window in the preview phase, before any control, and while the focus is in
/// a studio it takes none there (<see cref="StudioFocus"/>), so the studio has every key first. A key that the studio and its editor leave unhandled bubbles back up to the window, where this
/// gives it to the shell's commands that work from everywhere: F4 launches the game unless the studio walks the results of a search with it, and Ctrl+Alt+P opens the project switcher.
/// A key that belongs to the panel of an extension stays there (<see cref="StudioFocus.IsKeyOfPanel"/>).
/// </summary>
public static class StudioKeyFallThrough
{
	/// <summary>
	/// Attaches the fall-through to the window of the shell.
	/// </summary>
	/// <param name="window">The window whose key presses the shell routes.</param>
	/// <param name="keys">The key bindings of the shell.</param>
	/// <param name="focus">The probe of the focus in a studio.</param>
	/// <returns>The handle that detaches it.</returns>
	public static IDisposable Attach(UIElement window, WorkbenchKeyBindings keys, StudioFocus focus)
	{
		void HandleKeyDown(object sender, KeyEventArgs e)
		{
			if (e.Handled || !focus.IsInStudio || focus.IsKeyOfPanel(e))
				return;

			if (focus.AfterStudio(() => keys.Dispatcher.HandleKeyDown(e, context: null)) != KeyStrokeDispatchOutcome.NotHandled)
				e.Handled = true;
		}

		// The buttons of the mouse that go back and forward are keys of the shell as well, and the studio has no history of its own that wants them.
		void HandleMouseDown(object sender, MouseButtonEventArgs e)
		{
			if (e.Handled || !focus.IsInStudio)
				return;

			if (focus.AfterStudio(() => keys.Dispatcher.HandleMouseDown(e, context: null)) != KeyStrokeDispatchOutcome.NotHandled)
				e.Handled = true;
		}

		window.KeyDown += HandleKeyDown;
		window.MouseDown += HandleMouseDown;

		return new Attachment(() =>
		{
			window.KeyDown -= HandleKeyDown;
			window.MouseDown -= HandleMouseDown;
		});
	}

	private sealed class Attachment(Action detach) : IDisposable
	{
		private Action? _detach = detach;

		public void Dispose()
		{
			_detach?.Invoke();
			_detach = null;
		}
	}
}
