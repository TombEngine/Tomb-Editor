#nullable enable

using System;
using System.Windows.Forms;
using System.Windows.Forms.Integration;

namespace TombIDE.Hosting
{
	/// <summary>
	/// The keys that the main window of TombIDE handles for the whole application: Shift+Alt+R reveals the project folder (the key of VS Code for "reveal in the file explorer",
	/// owner rule of 2026-11-23), and F4 launches the game.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A key typed in the Scripting Studio goes to the WPF editor inside an <see cref="System.Windows.Forms.Integration.ElementHost"/>. WinForms raises <c>KeyDown</c> on a form (key
	/// preview) only for a key that a WinForms control received, so a handler in <c>OnKeyDown</c> never sees what is typed in the studio. A key that the WPF tree leaves unhandled
	/// reaches <c>ProcessCmdKey</c> of the form instead (the host asks WPF first), so the main form calls <see cref="TryRunFromHost"/> from there when the focus is in a host, and
	/// <see cref="TryRun"/> from <c>OnKeyDown</c> when it is in a WinForms control. The two paths never see the same key.
	/// </para>
	/// <para>
	/// What is proven in the real executable (the phase 9 smoke): F4 from the focus in the editor of the studio reaches the form through <c>ProcessCmdKey</c>. A key with Alt does not:
	/// the studio binds Shift+Alt+R itself (<c>explorer.openProjectFolder</c>, a command of the studio), so the entry here serves the WinForms tabs (Level Manager, Project Master)
	/// and any key that WPF leaves unhandled.
	/// </para>
	/// </remarks>
	internal sealed class HostKeyMap
	{
		private readonly Action _openProjectFolder;
		private readonly Action _launchGame;

		/// <summary>
		/// Initializes a new instance of the <see cref="HostKeyMap"/> class.
		/// </summary>
		/// <param name="openProjectFolder">Reveals the project folder in the file explorer.</param>
		/// <param name="launchGame">Launches the game of the project.</param>
		public HostKeyMap(Action openProjectFolder, Action launchGame)
		{
			_openProjectFolder = openProjectFolder;
			_launchGame = launchGame;
		}

		/// <summary>
		/// Runs the action of a key that reached <c>ProcessCmdKey</c> of the main form, when the control that has the focus is a host of WPF. A WinForms control gets the key through
		/// <c>OnKeyDown</c> instead, so it is left alone here.
		/// </summary>
		/// <param name="target">The control that the message of the key is for: <c>Control.FromChildHandle(msg.HWnd)</c>.</param>
		/// <param name="keyData">The key with its modifiers.</param>
		/// <returns><see langword="true"/> when the target is a host and the key is one of the host keys, so the form handled it.</returns>
		public bool TryRunFromHost(Control? target, Keys keyData)
			=> target is ElementHost && TryRun(keyData);

		/// <summary>
		/// Runs the action of a key.
		/// </summary>
		/// <param name="keyData">The key with its modifiers, as <c>ProcessCmdKey</c> and <c>KeyEventArgs.KeyData</c> report it.</param>
		/// <returns><see langword="true"/> when the key is one of the host keys and its action ran.</returns>
		public bool TryRun(Keys keyData)
		{
			switch (keyData)
			{
				case Keys.Shift | Keys.Alt | Keys.R:
					_openProjectFolder();
					return true;

				case Keys.F4:
					_launchGame();
					return true;

				default:
					return false;
			}
		}
	}
}
