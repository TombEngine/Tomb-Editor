using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The page "AI agents" of the Options window: the one Copy Agent Setup of the suite, and every tool of the suite with the same control as in its own options (the switch, the mode, and
/// under Advanced what Auto allows of the commands of TombIDE, its studio and its projects). The values live in the agent settings of the suite, a file of the Windows account that every
/// tool follows, so the page belongs to the user in every project.
/// </summary>
/// <remarks>
/// The page edits drafts: Apply and OK write them, as the user's request (a start of the bridge that fails is shown), and Cancel drops them. The setup acts at once.
/// </remarks>
internal sealed class AgentsOptionsPage : IOptionsResettablePage
{
	private readonly ILocalizationService _localization;
	private readonly AgentSuiteViewModel _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="AgentsOptionsPage"/> class.
	/// </summary>
	/// <param name="controller">The controller of the bridge of the studio, which holds the settings file and the commands of TombIDE.</param>
	/// <param name="request">Marks the writes of Apply as the user's request.</param>
	/// <param name="localization">The texts of the window.</param>
	/// <param name="host">The bridges that the host serves beside the studio's own, whose commands the page lists too.</param>
	public AgentsOptionsPage(AgentToolController controller, AgentBridgeUserRequest request, ILocalizationService localization, HostAgentTools host)
	{
		_localization = localization;

		// Each model keys the localization it is given to its own texts, so each gets an instance of its own.
		_model = new AgentSuiteViewModel(
			controller.Settings,
			controller.Tool,
			[new AgentToolPermissions(controller.Tool, controller.Permissions), .. host.Tools],
			static () => new LocalizationService(),
			request);
	}

	/// <inheritdoc/>
	public string Id => "Agents";

	/// <inheritdoc/>
	public string Title => _localization["~TombIDE.Settings.Page.Agents"];

	/// <inheritdoc/>
	public IReadOnlyList<string> Keywords => [_localization["~TombIDE.Settings.Agents.Keywords"]];

	/// <inheritdoc/>
	public int Order => 91;

	/// <inheritdoc/>
	public bool HasChanges => _model.HasChanges;

	/// <inheritdoc/>
	public bool IsPerUser => true;

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
		=> new AgentSuiteView { DataContext = _model, Margin = new Thickness(12.0) };

	/// <inheritdoc/>
	public bool Search(string text)
		=> Title.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| Keywords.Any(keyword => keyword.Contains(text, StringComparison.OrdinalIgnoreCase))
			|| _model.Tools.Any(tool => tool.ToolName.Contains(text, StringComparison.OrdinalIgnoreCase))
			|| _model.Tools.SelectMany(static tool => tool.AutoCommands).Any(command => command.Title.Contains(text, StringComparison.OrdinalIgnoreCase));

	/// <inheritdoc/>
	public Task<string?> ApplyAsync(CancellationToken cancellationToken)
		=> Task.FromResult(_model.Apply());

	/// <inheritdoc/>
	public void Cancel()
		=> _model.Cancel();

	/// <inheritdoc/>
	public Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken)
	{
		_model.ResetToDefaults();

		return Task.FromResult(_model.Apply());
	}
}
