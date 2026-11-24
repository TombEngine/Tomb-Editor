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
/// The commands that move the keyboard focus from one part of the window to the next (F6 and Shift+F6, as in Visual Studio Code, Windows Explorer and the browsers).
/// </summary>
/// <remarks>
/// A startup step of the stage of the window: the parts exist once the dock is built.
/// </remarks>
internal sealed class PartCommands(CommandHost host, StudioParts parts) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Window;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.parts", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewFocusNextPart, CommandKind.Action, (_, _) => Run(parts.FocusNext))
			.WithMenuPlacement("View", beginsGroup: true);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewFocusPreviousPart, CommandKind.Action, (_, _) => Run(parts.FocusPrevious))
			.WithMenuPlacement("View");
	}

	private static Task Run(Func<bool> move)
	{
		_ = move();

		return Task.CompletedTask;
	}
}
