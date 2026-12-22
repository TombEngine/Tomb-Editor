using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The status of an agent in the status bar (right zone, first): while an agent is connected it says so, what the agent runs now and in which mode, with the Stop that sets
/// TombIDE to ask before every edit and ends the sessions of the agents. Nothing shows while no agent is connected.
/// </summary>
internal sealed class AgentStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly AgentStatusViewModel _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="AgentStatusContributor"/> class.
	/// </summary>
	/// <param name="controller">The controller of the bridge of the studio.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	public AgentStatusContributor(AgentToolController controller, IUiDispatcher dispatcher)
	{
		// The model keys the localization it is given to its own texts, so it gets an instance of its own.
		_model = new AgentStatusViewModel(controller, new LocalizationService(), dispatcher);
	}

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("agent.status", StatusBarZone.Right, 0, new AgentStatusIndicator { DataContext = _model });
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _model.Dispose();
}
