using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The Help entry that the modules do not add: About (parity inventory 1a; the shared dialog of the WinForms studio, with the banner of TombIDE).
/// </summary>
/// <remarks>
/// A startup step of the stage of the modules that is registered after the activation of the languages, so the entry comes last in the Help menu, behind the manuals that the
/// modules add, as it did in WinForms.
/// </remarks>
internal sealed class HelpCommands(CommandHost host, IAboutDialog about) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.help", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.HelpAbout, CommandKind.Interactive, (_, _) =>
			{
				about.Show();

				return Task.CompletedTask;
			})
			.WithMenuPlacement("Help", beginsGroup: true);
	}
}
