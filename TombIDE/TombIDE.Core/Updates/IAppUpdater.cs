using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Updates;

/// <summary>
/// The update of the suite that TombIDE ships in (one package for Tomb Editor, WadTool, SoundTool and TombIDE). The host implements it over the
/// updater; the tests give the shell a fake.
/// </summary>
/// <remarks>
/// The steps run in this order: <see cref="CheckAsync"/>, <see cref="DownloadAsync"/>, then the shell closes its own projects, then
/// <see cref="CloseOtherToolsAsync"/>, and last <see cref="ApplyOnExit"/>. A failed download or request throws.
/// </remarks>
public interface IAppUpdater
{
	/// <summary>
	/// Asks the feed of the channel of the install whether a newer version exists, and keeps what it found for <see cref="DownloadAsync"/>.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>What the check found.</returns>
	Task<AppUpdateCheck> CheckAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Downloads the update that the last check found.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the download.</param>
	/// <returns>The download.</returns>
	Task DownloadAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Asks the other running tools of the suite to save their work and exit.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The tools that stay open, one line each with the reason; empty when the update can be applied.</returns>
	Task<IReadOnlyList<string>> CloseOtherToolsAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Marks the downloaded update to apply once TombIDE has exited, when every other tool closed. The caller exits right after.
	/// </summary>
	void ApplyOnExit();
}

/// <summary>
/// What a check for updates found.
/// </summary>
/// <param name="State">The outcome.</param>
/// <param name="CurrentVersion">The installed version, or <see langword="null"/> outside an install.</param>
/// <param name="NewVersion">The version of the update, or <see langword="null"/> when there is none.</param>
/// <param name="Channel">The channel that was read, such as <c>stable</c>.</param>
/// <param name="Error">Why the check failed, or <see langword="null"/>.</param>
public sealed record AppUpdateCheck(AppUpdateState State, string? CurrentVersion, string? NewVersion, string Channel, string? Error);

/// <summary>
/// The outcome of a check for updates.
/// </summary>
public enum AppUpdateState
{
	/// <summary>TombIDE does not run from an install of the updater (a build folder or an old install), so it cannot update itself.</summary>
	NotInstalled,

	/// <summary>No newer version is published in the channel.</summary>
	UpToDate,

	/// <summary>A newer version is published.</summary>
	Available,

	/// <summary>The feed could not be read.</summary>
	Failed
}
