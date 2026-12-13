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
	private readonly SuiteUpdater _updater = new();

	private SuiteUpdateCheck? _found;
	private bool _prepared;

	/// <inheritdoc/>
	public async Task<AppUpdateCheck> CheckAsync(CancellationToken cancellationToken = default)
	{
		SuiteUpdateCheck check = await _updater.CheckAsync(cancellationToken);

		_found = check.State is SuiteUpdateState.Available ? check : null;
		_prepared = false;

		AppUpdateState state = check.State switch
		{
			SuiteUpdateState.Available => AppUpdateState.Available,
			SuiteUpdateState.UpToDate => AppUpdateState.UpToDate,
			SuiteUpdateState.Failed => AppUpdateState.Failed,
			_ => AppUpdateState.NotInstalled
		};

		return new AppUpdateCheck(state, check.CurrentVersion, check.NewVersion, _updater.Channel, check.Error);
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<string>> PrepareAsync(CancellationToken cancellationToken = default)
	{
		if (_found?.Update is not { } update)
			throw new InvalidOperationException("No update was found to download.");

		await _updater.DownloadAsync(update, cancellationToken: cancellationToken);

		SingleInstanceCloseResult closed = await SuiteUpdater.CloseOtherToolsAsync(SuiteCloseSlot.Current, "Updating to " + _found.NewVersion, cancellationToken);

		_prepared = closed.CanProceed;

		return closed.CanProceed ? [] : SuiteUpdater.DescribeStillOpen(closed);
	}

	/// <inheritdoc/>
	public void ApplyOnExit()
	{
		if (!_prepared || _found?.Update is not { } update)
			throw new InvalidOperationException("The update is not downloaded, or another tool is still open.");

		_updater.ApplyOnExit(update);
	}
}
