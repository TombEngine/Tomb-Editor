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
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Building;

/// <summary>
/// The Build menu (plan T24): Build, and nothing else (no Build and Play).
/// </summary>
/// <remarks>
/// <para>
/// <c>build.run</c> (F9, as in WinForms) saves the modified documents and runs every builder of the engine profile; it is unavailable, with the reason,
/// while the profile has none (TEN and TRX have no build). When a build fails the Compiler Output pane is shown without taking the focus. A project-scoped
/// slice: a startup step that registers its command and disposes the handle with the scope.
/// </para>
/// </remarks>
internal sealed class BuildCommands(CommandHost host, BuildService build, StudioLayoutService layouts, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.build", CreateCommands());

		build.StateChanged += HandleStateChanged;
		build.Finished += HandleFinished;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		build.StateChanged -= HandleStateChanged;
		build.Finished -= HandleFinished;
		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.BuildRun, CommandKind.Interactive, async (context, cancellationToken) => await build.BuildAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement("Build")
			.WithToolbarPlacement("Main", beginsGroup: true)
			.WithIcon("Actions/play")
			.WithAvailability(() => build.HasBuilders ? null : localization["~TombIDE.Build.NoBuilder"]);
	}

	private void HandleStateChanged(object? sender, EventArgs e)
		=> host.RaiseStateChanged(StudioCommandIds.BuildRun);

	private void HandleFinished(object? sender, BuildFinishedEventArgs e)
	{
		// The output is shown, never activated: the editor keeps the focus.
		if (!e.Outcome.Succeeded && layouts.Dock is { } dock)
			dock.Presenter.ShowPanel(StudioPaneIds.Output);
	}
}
