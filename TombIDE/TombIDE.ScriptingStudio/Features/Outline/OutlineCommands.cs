using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Features.Outline;

/// <summary>
/// The commands of the Outline (plan T21): expand all and collapse all, the buttons of its toolbar and entries of the palette.
/// </summary>
internal sealed class OutlineCommands(CommandHost host, OutlineViewModel outline) : IStudioStartupStep, IDisposable
{
	/// <summary>
	/// The name of the toolbar of the pane.
	/// </summary>
	public const string ToolbarName = "Outline";

	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.outline", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.OutlineExpandAll, CommandKind.Action, (_, _) => outline.Tree.ExpandAllAsync())
			.WithToolbarPlacement(ToolbarName)
			.WithIcon("General/expand-all");

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.OutlineCollapseAll, CommandKind.Action, (_, _) =>
			{
				outline.Tree.CollapseAll();

				return Task.CompletedTask;
			})
			.WithToolbarPlacement(ToolbarName)
			.WithIcon("General/collapse-all");
	}
}
