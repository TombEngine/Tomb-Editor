using Nickelony.Toolkit.SingleInstance;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Updates;
using TombLib.Updates;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The update of the suite for the shell (<see cref="IAppUpdater"/>), over the Velopack updater of <see cref="SuiteUpdater"/>.
/// </summary>
internal sealed class SuiteAppUpdater : IAppUpdater
{
	// Made on the first check, not when the shell is built, so a broken install never stops TombIDE from starting.
	private readonly Lazy<SuiteUpdater> _updater = new(() => new SuiteUpdater());

	private SuiteUpdateCheck? _found;
	private bool _downloaded;
	private bool _othersClosed;

	/// <inheritdoc/>
	public async Task<AppUpdateCheck> CheckAsync(CancellationToken cancellationToken = default)
	{
		SuiteUpdateCheck check = await _updater.Value.CheckAsync(cancellationToken);

		_found = check.State is SuiteUpdateState.Available ? check : null;
		_downloaded = false;
		_othersClosed = false;

		AppUpdateState state = check.State switch
		{
			SuiteUpdateState.Available => AppUpdateState.Available,
			SuiteUpdateState.UpToDate => AppUpdateState.UpToDate,
			SuiteUpdateState.Failed => AppUpdateState.Failed,
			_ => AppUpdateState.NotInstalled
		};

		return new AppUpdateCheck(state, check.CurrentVersion, check.NewVersion, _updater.Value.Channel, check.Error);
	}

	/// <inheritdoc/>
	public async Task DownloadAsync(CancellationToken cancellationToken = default)
	{
		if (_found?.Update is not { } update)
			throw new InvalidOperationException("No update was found to download.");

		await _updater.Value.DownloadAsync(update, cancellationToken: cancellationToken);

		_downloaded = true;
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<string>> CloseOtherToolsAsync(CancellationToken cancellationToken = default)
	{
		string reason = "Updating to " + (_found?.NewVersion ?? "a new version");
		SingleInstanceCloseResult closed = await SuiteUpdater.CloseOtherToolsAsync(SuiteCloseSlot.Current, reason, cancellationToken);

		_othersClosed = closed.CanProceed;

		return closed.CanProceed ? [] : SuiteUpdater.DescribeStillOpen(closed);
	}

	/// <inheritdoc/>
	public void ApplyOnExit()
	{
		if (!_downloaded || !_othersClosed || _found?.Update is not { } update)
			throw new InvalidOperationException("The update is not downloaded, or another tool is still open.");

		_updater.Value.ApplyOnExit(update, restart: false);
	}
}
