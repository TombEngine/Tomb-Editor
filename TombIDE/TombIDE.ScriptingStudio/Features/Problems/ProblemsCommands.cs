using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// The commands of the Problems list (plan T20): Show Errors and Show Warnings open the list limited to that kind (the click on a count of the status bar runs the
/// same), and the choices of the list are written when the studio stops.
/// </summary>
internal sealed class ProblemsCommands(CommandHost host, ProblemsViewModel problems, StudioLayoutService layouts) : IStudioStartupStep, IStudioStopStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.problems", CreateCommands());

		problems.ShowRequested += HandleShowRequested;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task StopAsync(CancellationToken cancellationToken)
		=> problems.SaveStateAsync();

	/// <inheritdoc/>
	public void Dispose()
	{
		problems.ShowRequested -= HandleShowRequested;

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor.CreateWithoutResult(StudioCommandIds.ProblemsShowErrors, CommandKind.Action, (_, _) => Show(DiagnosticSeverity.Error));
		yield return CommandDescriptor.CreateWithoutResult(StudioCommandIds.ProblemsShowWarnings, CommandKind.Action, (_, _) => Show(DiagnosticSeverity.Warning));
	}

	private Task Show(DiagnosticSeverity severity)
	{
		problems.ShowOnly(severity);

		return Task.CompletedTask;
	}

	private void HandleShowRequested(object? sender, EventArgs e)
	{
		if (layouts.Dock is { } dock)
			dock.Presenter.ShowPanel(StudioPaneIds.Problems);
	}
}
