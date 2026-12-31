using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Engines;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// The state of the engine of one open project: the engine item of the status bar (the engine and its installed version, then "Latest", "Update available", "Outdated" or
/// "Newer than this TombIDE") and the notice of the Level Manager that a state which needs the user adds under the heading. The state is read from the update service against the packages that the
/// IDE has (<see cref="RefreshAsync"/>), and again after an update, so that the item follows what is installed.
/// </summary>
public sealed class SessionEngineStatus : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly IEngineUpdateService _updates;
	private readonly IEnginePackageSource _source;
	private readonly IInstalledVersionSource _versions;
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly IProjectNoticeStore _notices;
	private readonly Localizer _text;

	// A state that was read less than this long ago is used again by the places that do not force a read.
	private const long FreshMilliseconds = 10_000;

	private Task<bool> _refreshing = Task.FromResult(false);
	private long _readAt;
	private int _refreshes;
	private EngineStatusKind _kind;
	private EngineUpdateStatus? _status;
	private IReadOnlyList<UpdateBlocker> _blockers = [];
	private Version? _installed;
	private EngineNoticeViewModel? _notice;
	private EngineNoticeViewModel? _legacyNotice;

	// The version that the user asked not to be told about again in this project, read with the state of the engine.
	private string? _hiddenUpdate;

	internal SessionEngineStatus(
		ProjectSessionViewModel session,
		IEngineUpdateService updates,
		IEnginePackageSource source,
		IInstalledVersionSource versions,
		IProgramStarter starter,
		IShellPrompts prompts,
		IProjectNoticeStore notices,
		Localizer text)
	{
		_session = session;
		_updates = updates;
		_source = source;
		_versions = versions;
		_starter = starter;
		_prompts = prompts;
		_notices = notices;
		_text = text;

		_installed = TryReadInstalled();

		RefreshLegacyNotice();
	}

	/// <summary>Gets where the engine stands.</summary>
	public EngineStatusKind Kind => _kind;

	/// <summary>Gets what the update service said when the status was last read, or <see langword="null"/> before that.</summary>
	public EngineUpdateStatus? Status => _status;

	/// <summary>Gets what keeps an available update from starting (the game runs, a file is open); empty when nothing does.</summary>
	public IReadOnlyList<UpdateBlocker> Blockers => _blockers;

	/// <summary>Gets the installed version of the engine, or <see langword="null"/> when it cannot be read.</summary>
	public Version? Installed => _installed;

	/// <summary>Gets the engine item of the status bar: the engine and its installed version ("Tomb Engine 1.9.1.0"), or the name alone for an engine that has no version to show.</summary>
	public string ItemText
	{
		get
		{
			string version = _session.Session.Project.Engine.Features.ShowsVersionNumber && _installed is not null ? " " + _installed : string.Empty;

			return _session.EngineName + version;
		}
	}

	/// <summary>Gets the state after the version: "Latest", "Update available", "Outdated", "Newer than this TombIDE", or an empty text.</summary>
	public string ItemStateText => _kind switch
	{
		EngineStatusKind.Latest => _text["TombIDE.Shell.EngineUpdate.Item.Latest"],
		EngineStatusKind.UpdateAvailable => _text["TombIDE.Shell.EngineUpdate.Item.Available"],
		EngineStatusKind.ManualUpdate => _text["TombIDE.Shell.EngineUpdate.Item.Outdated"],
		EngineStatusKind.NewerThanIde => _text["TombIDE.Shell.EngineUpdate.Item.Newer"],
		_ => string.Empty
	};

	/// <summary>Gets the tone of the state: a tick for the latest version, the warning icon for a state that needs the user.</summary>
	public EngineItemTone ItemTone => _kind switch
	{
		EngineStatusKind.Latest => EngineItemTone.Good,
		EngineStatusKind.UpdateAvailable or EngineStatusKind.ManualUpdate or EngineStatusKind.NewerThanIde => EngineItemTone.Warning,
		_ => EngineItemTone.None
	};

	/// <summary>Gets the key of the icon of the state.</summary>
	public string ItemIconKey => ItemTone == EngineItemTone.Good ? "Misc/tick" : ItemTone == EngineItemTone.Warning ? "General/severity-warning" : string.Empty;

	/// <summary>Gets the tooltip of the engine item.</summary>
	public string ItemTooltip => CanOpenUpdatePage ? _text["TombIDE.Shell.EngineUpdate.Item.Tooltip"] : _text["TombIDE.Shell.EngineUpdate.Item.TooltipNone"];

	/// <summary>Gets a value indicating whether the engine has an update page: the engine item opens it. An engine that the IDE cannot update (it has no update rules) has none.</summary>
	public bool CanOpenUpdatePage => _session.Session.Project.Engine.Update is not null;

	/// <summary>
	/// Gets why the IDE has no version to install, as the Update Engine page says it, or <see langword="null"/> when it has one or the state was not read yet.
	/// </summary>
	public string? NotUpdatableReason => _status is not { } status ? null : _kind switch
	{
		EngineStatusKind.UpdateAvailable or EngineStatusKind.Latest => null,
		EngineStatusKind.ManualUpdate or EngineStatusKind.NewerThanIde => _notice?.Message ?? string.Empty,
		EngineStatusKind.PackageUnavailable => _text.Format("TombIDE.Shell.EngineUpdate.Page.NoPackage", status.Engine.DisplayName),
		_ => _text.Format("TombIDE.Shell.EngineUpdate.Page.NotSupported", status.Engine.DisplayName)
	};

	/// <summary>Gets the notice that the state of the engine adds under the heading of the Level Manager, or <see langword="null"/> when the status bar item is enough.</summary>
	public EngineNoticeViewModel? Notice => _notice;

	/// <summary>Gets the note that the project has a legacy structure, or <see langword="null"/>. It does not block anything.</summary>
	public EngineNoticeViewModel? LegacyNotice => _legacyNotice;

	/// <summary>
	/// Reads the state of the engine: the installed version, the latest package, and what keeps an update from starting. Calls that come while a read runs share it.
	/// </summary>
	/// <returns>A task that ends when the state is up to date.</returns>
	public Task RefreshAsync()
		=> RefreshAsync(force: true);

	/// <summary>
	/// Reads the state of the engine, unless it was read a moment ago. Reading the latest package opens the package, so the places that ask whenever a project comes to the front or its Level Manager is made
	/// use this one; the Update Engine page and the end of an update always read again.
	/// </summary>
	/// <param name="force">Whether to read even when the state is fresh.</param>
	/// <returns>A task that ends when the state is up to date.</returns>
	public Task RefreshAsync(bool force)
	{
		if (!_refreshing.IsCompleted)
			return _refreshing;

		if (!force && _status is not null && Environment.TickCount64 - _readAt < FreshMilliseconds)
			return Task.CompletedTask;

		_refreshing = RefreshCoreAsync();

		return _refreshing;
	}

	/// <summary>
	/// Reads the state of the engine as it is after this call: a read that runs already can have seen what was there before, so it is waited for and not shared.
	/// </summary>
	/// <returns><see langword="false"/> when the state could not be read, or the read was dropped; the former state stays then.</returns>
	public async Task<bool> ReadAgainAsync()
	{
		_ = await Task.WhenAny(_refreshing);

		// Another caller that waited too can have begun the next read, which is as new as this one needs.
		_ = RefreshAsync(force: true);

		return await _refreshing;
	}

	/// <summary>
	/// Applies an update, or the same version again, that a read of the state offered, and brings the state up to date afterwards whether the update was done, failed or was canceled: what the Update
	/// Engine page and the command of an agent do.
	/// </summary>
	/// <param name="status">The state that the user confirmed (<see cref="EngineUpdateStatus.CanApply"/>).</param>
	/// <param name="progress">Receives the progress.</param>
	/// <param name="cancellationToken">A token that cancels the update before the files are replaced.</param>
	/// <returns>What the update did.</returns>
	/// <exception cref="EngineUpdateException">The update cannot be done or failed.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled before the files were replaced.</exception>
	public async Task<EngineUpdateResult> UpdateAsync(EngineUpdateStatus status, IProgress<EngineUpdateProgress>? progress, CancellationToken cancellationToken)
	{
		try
		{
			return await _updates.UpdateAsync(_session.Session.Project, status, _source, progress, cancellationToken);
		}
		finally
		{
			NotifyInstalledChanged();

			_ = RefreshAsync();
		}
	}

	/// <summary>
	/// Tells the item that the installed version changed (an update just replaced the files) before the next read gives the state.
	/// </summary>
	public void NotifyInstalledChanged()
	{
		_installed = TryReadInstalled();

		OnPropertyChanged(nameof(Installed));
		OnPropertyChanged(nameof(ItemText));
	}

	/// <summary>
	/// Describes what keeps an update from starting, as a sentence.
	/// </summary>
	/// <param name="blocker">The blocker.</param>
	/// <param name="brief">Whether to give the sentence of the notice ("Close the game to update.") and not the line of the checks of the page.</param>
	/// <returns>The sentence.</returns>
	public string DescribeBlocker(UpdateBlocker blocker, bool brief = false)
		=> _text.Format("TombIDE.Shell.EngineUpdate." + (brief ? "BlockerShort." : "Blocker.") + blocker.Kind, blocker.Detail ?? string.Empty);

	private async Task<bool> RefreshCoreAsync()
	{
		int generation = ++_refreshes;

		try
		{
			EngineUpdateStatus status = await _updates.GetStatusAsync(_session.Session.Project, _source);
			IReadOnlyList<UpdateBlocker> blockers = [];

			if (status.CanApply)
				blockers = await _updates.CheckPreflightAsync(_session.Session.Project, status);

			// The notice that the user hid for a version is read with the state, so that it is gone from the first look at the Level Manager.
			string? hidden = await _notices.GetHiddenAsync(_session.Session.Project.Root, ProjectNotices.EngineUpdate);

			if (generation != _refreshes)
				return false;

			_hiddenUpdate = hidden;

			Apply(status, blockers);

			_readAt = Environment.TickCount64;

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or EngineUpdateException)
		{
			s_logger.Warn(exception, "The state of the engine of {0} could not be read.", _session.Name);

			return false;
		}
	}

	private void Apply(EngineUpdateStatus status, IReadOnlyList<UpdateBlocker> blockers)
	{
		_status = status;
		_blockers = blockers;
		_installed = status.Installed == InstalledVersionReader.Unknown ? null : status.Installed;
		_kind = status.State switch
		{
			EngineUpdateState.NotSupported => EngineStatusKind.NotChecked,
			EngineUpdateState.PackageUnavailable => EngineStatusKind.PackageUnavailable,
			EngineUpdateState.Blocked => EngineStatusKind.ManualUpdate,
			EngineUpdateState.Available => EngineStatusKind.UpdateAvailable,
			EngineUpdateState.UpToDate => EngineStatusKind.Latest,
			_ => EngineStatusKind.NewerThanIde
		};

		_notice = CreateNotice(status, blockers);

		RefreshLegacyNotice();

		OnPropertyChanged(string.Empty);
	}

	private EngineNoticeViewModel? CreateNotice(EngineUpdateStatus status, IReadOnlyList<UpdateBlocker> blockers)
	{
		string engine = status.Engine.DisplayName;
		string installed = status.Installed.ToString();

		switch (_kind)
		{
			case EngineStatusKind.UpdateAvailable:
			{
				string offered = status.Latest?.ToString() ?? string.Empty;

				// The user hid the notice for this version in this project; a newer version offers it again. The status bar item stays.
				if (offered.Length > 0 && string.Equals(_hiddenUpdate, offered, StringComparison.Ordinal))
					return null;

				string sentence = _text.Format("TombIDE.Shell.EngineUpdate.Notice.Available", engine, installed, offered);
				bool blocked = blockers.Count > 0;

				if (blocked)
					sentence += " " + DescribeBlocker(blockers[0], brief: true);

				var update = new NoticeAction(_text["TombIDE.Shell.EngineUpdate.Notice.Update"], new RelayCommand(OpenUpdatePage, () => !blocked), AutomationId: "EngineNoticeAction");
				var hide = new NoticeAction(_text["TombIDE.Shell.EngineUpdate.Notice.DontShowAgain"], new AsyncRelayCommand(() => HideUpdateNoticeAsync(offered)), AutomationId: "EngineNoticeHide");

				return new EngineNoticeViewModel(isWarning: true, sentence, update, hideAction: offered.Length > 0 ? hide : null);
			}

			case EngineStatusKind.ManualUpdate:
				return new EngineNoticeViewModel(isWarning: true, _text.Format("TombIDE.Shell.EngineUpdate.Notice.Manual." + status.BlockReason, engine, installed));

			case EngineStatusKind.NewerThanIde:
				return new EngineNoticeViewModel(isWarning: true, _text.Format("TombIDE.Shell.EngineUpdate.Notice.Newer", installed), new NoticeAction(_text["TombIDE.Shell.EngineUpdate.Notice.CheckTombIde"], new RelayCommand(OpenReleases), AutomationId: "EngineNoticeAction"));

			default:
				return null;
		}
	}

	// "Don't show again": the notice is gone for the version that it offered, in this project only, and the answer is kept in the state of the project, so that it stays gone when the project is opened
	// again. A read that is running is dropped, so that it cannot bring the notice back with the answer that it read before this one was saved. The item of the status bar stays and opens the update.
	private async Task HideUpdateNoticeAsync(string version)
	{
		_refreshes++;
		_hiddenUpdate = version;
		_notice = null;

		OnPropertyChanged(nameof(Notice));

		if (!await _notices.HideAsync(_session.Session.Project.Root, ProjectNotices.EngineUpdate, version))
			s_logger.Warn("The answer of {0} not to be told about the version {1} again could not be saved, so the notice comes back when the project is opened again.", _session.Name, version);
	}

	private void RefreshLegacyNotice()
		=> _legacyNotice = _session.Session.Project.Structure.IsLegacy
			? new EngineNoticeViewModel(isWarning: false, _text["TombIDE.Shell.EngineUpdate.Notice.Legacy"], link: new NoticeAction(_text["TombIDE.Shell.EngineUpdate.Notice.LegacyLink"], new AsyncRelayCommand(ExplainLegacyAsync), AutomationId: "EngineNoticeLink"))
			: null;

	private void OpenUpdatePage()
		=> _ = _session.NavigateTo(ShellPageIds.UpdateEngine);

	private void OpenReleases()
	{
		try
		{
			_starter.OpenAddress(ShellLinks.Releases);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The releases page could not be opened.");
		}
	}

	private Task ExplainLegacyAsync()
		=> _prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.EngineUpdate.Notice.LegacyExplain"]);

	private Version? TryReadInstalled()
	{
		try
		{
			Version version = _versions.ReadInstalled(_session.Session.Project);

			return version == InstalledVersionReader.Unknown ? null : version;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
		{
			s_logger.Warn(exception, "The version of the engine of {0} could not be read.", _session.Name);

			return null;
		}
	}
}
