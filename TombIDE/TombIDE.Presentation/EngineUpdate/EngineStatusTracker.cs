using Nickelony.Toolkit.Localization;
using System.Runtime.CompilerServices;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// Keeps the state of the engine of each open project (<see cref="SessionEngineStatus"/>): the status bar shows the one of the project in front, the Level Manager its notice, and the Update Engine
/// page works on it. A project that closes takes its state with it; the tracker holds no project.
/// </summary>
public sealed class EngineStatusTracker
{
	private readonly ConditionalWeakTable<ProjectSessionViewModel, SessionEngineStatus> _statuses = [];
	private readonly IEngineUpdateService _updates;
	private readonly IEnginePackageSource _source;
	private readonly IInstalledVersionSource _versions;
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly IProjectNoticeStore _notices;
	private readonly Localizer _text;

	/// <summary>
	/// Creates the tracker.
	/// </summary>
	/// <param name="updates">The update service, which gives the state of an engine.</param>
	/// <param name="source">The packages that an update can use.</param>
	/// <param name="versions">Reads the installed version of the engine.</param>
	/// <param name="starter">Opens the page of the releases.</param>
	/// <param name="prompts">Explains a legacy project structure.</param>
	/// <param name="notices">Keeps the notices that the user hid in a project (the update that the notice offered).</param>
	/// <param name="text">The texts.</param>
	public EngineStatusTracker(IEngineUpdateService updates, IEnginePackageSource source, IInstalledVersionSource versions, IProgramStarter starter, IShellPrompts prompts, IProjectNoticeStore notices, Localizer text)
	{
		_updates = updates;
		_source = source;
		_versions = versions;
		_starter = starter;
		_prompts = prompts;
		_notices = notices;
		_text = text;
	}

	/// <summary>Gets the packages that an update of this tracker uses, which the Update Engine page hands to the update service.</summary>
	public IEnginePackageSource Source => _source;

	/// <summary>Gets the update service.</summary>
	public IEngineUpdateService Updates => _updates;

	/// <summary>
	/// Gets the state of the engine of a project, made when it is first asked for.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The state; it reads the update service when <see cref="SessionEngineStatus.RefreshAsync"/> is called.</returns>
	public SessionEngineStatus For(ProjectSessionViewModel session)
		=> _statuses.GetValue(session, key => new SessionEngineStatus(key, _updates, _source, _versions, _starter, _prompts, _notices, _text));
}
