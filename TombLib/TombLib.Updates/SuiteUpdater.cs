using Nickelony.Toolkit.SingleInstance;
using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace TombLib.Updates;

/// <summary>
/// The update of the suite: one Velopack package for every tool, published as GitHub releases of <see cref="RepositoryUrl"/> in two channels,
/// <see cref="StableChannel"/> and <see cref="NightlyChannel"/>.
/// </summary>
/// <remarks>
/// <para>
/// The steps are separate so a tool can ask its user between them: <see cref="CheckAsync"/>, <see cref="DownloadAsync"/>, then
/// <see cref="CloseOtherToolsAsync"/> (which asks every other running tool to save and exit), then <see cref="ApplyOnExit"/>, and last, when the
/// process really ends, <see cref="ApplyPendingUpdate"/>.
/// </para>
/// <para>
/// The GitHub source of Velopack reads only the newest page of releases (about ten), so a stable release must stay among the newest releases of
/// <see cref="RepositoryUrl"/>: nightly pre-releases that pile up after it hide it from the stable channel.
/// </para>
/// <para>
/// The environment variable <see cref="FeedEnvironmentVariable"/> names a local folder or a web address of releases in place of GitHub, for a test
/// of the update before the owner publishes it.
/// </para>
/// </remarks>
public sealed class SuiteUpdater
{
    /// <summary>The GitHub repository whose releases hold the packages.</summary>
    public const string RepositoryUrl = "https://github.com/TombEngine/TombEditorReleases";

    /// <summary>The channel of the releases.</summary>
    public const string StableChannel = "stable";

    /// <summary>The channel of the nightly builds, published as GitHub pre-releases.</summary>
    public const string NightlyChannel = "nightly";

    /// <summary>The environment variable that names another feed: a folder or a web address that holds the release files.</summary>
    public const string FeedEnvironmentVariable = "TOMBEDITOR_UPDATE_FEED";

    // Any process may set the foreground window, so the prompt of a tool that is asked to close shows in front.
    private const int AllowAnyProcess = -1;

    // How long an update waits for the exit of its tool; a later exit (the user cancelled the close) applies nothing.
    private static readonly TimeSpan s_pendingLifetime = TimeSpan.FromMinutes(2);

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static PendingUpdate? s_pending;

    private readonly UpdateManager _manager;

    /// <summary>
    /// Creates the updater for a channel.
    /// </summary>
    /// <param name="channel">The channel, or <see langword="null"/> for the channel of the installed package (<see cref="GetInstalledChannel"/>).</param>
    public SuiteUpdater(string? channel = null)
    {
        Channel = channel ?? GetInstalledChannel();

        var options = new UpdateOptions { ExplicitChannel = Channel };
        string? feed = Environment.GetEnvironmentVariable(FeedEnvironmentVariable);

        _manager = string.IsNullOrWhiteSpace(feed)
            ? new UpdateManager(new GithubSource(RepositoryUrl, null, prerelease: Channel == NightlyChannel), options)
            : new UpdateManager(feed.Trim().Trim('"'), options);
    }

    /// <summary>Gets the channel the updater reads.</summary>
    public string Channel { get; }

    /// <summary>Gets a value indicating whether the tools run from a Velopack install; a build folder or an old install cannot update itself.</summary>
    public bool IsInstalled => _manager.IsInstalled;

    /// <summary>Gets the installed version, or <see langword="null"/> outside an install.</summary>
    public string? CurrentVersion => _manager.CurrentVersion?.ToString();

    /// <summary>
    /// Gets the channel of the installed package: <see cref="NightlyChannel"/> for a nightly package, and <see cref="StableChannel"/> for any other
    /// (a stable package, a package without a channel, or no install).
    /// </summary>
    /// <returns>The channel.</returns>
    public static string GetInstalledChannel()
    {
        try
        {
            return NormalizeChannel(VelopackLocator.Current.Channel);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException)
        {
            return StableChannel;
        }
    }

    /// <summary>
    /// Asks the feed whether a newer version of the channel exists.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the check.</param>
    /// <returns>What the check found.</returns>
    public async Task<SuiteUpdateCheck> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!_manager.IsInstalled)
            return new SuiteUpdateCheck(SuiteUpdateState.NotInstalled, null, null, null, null);

        try
        {
            UpdateInfo? update = await _manager.CheckForUpdatesAsync().WaitAsync(cancellationToken);

            if (update is null)
                return new SuiteUpdateCheck(SuiteUpdateState.UpToDate, CurrentVersion, null, null, null);

            return new SuiteUpdateCheck(SuiteUpdateState.Available, CurrentVersion, update.TargetFullRelease.Version.ToString(), update, null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Any failure of the feed is an answer of the check: a timeout of the web client is a TaskCanceledException, and a bad feed throws
            // its own errors.
            s_logger.Warn(exception, "The check for updates of channel {0} failed.", Channel);

            return new SuiteUpdateCheck(SuiteUpdateState.Failed, CurrentVersion, null, null, exception.Message);
        }
    }

    /// <summary>
    /// Downloads an update: the deltas from the installed version when the feed has them, the full package otherwise.
    /// </summary>
    /// <param name="update">The update that <see cref="CheckAsync"/> found.</param>
    /// <param name="progress">Takes the progress in percent, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">A token that cancels the download.</param>
    /// <returns>The download.</returns>
    public Task DownloadAsync(UpdateInfo update, Action<int>? progress = null, CancellationToken cancellationToken = default)
        => _manager.DownloadUpdatesAsync(update, progress, cancellationToken);

    /// <summary>
    /// Asks every other running tool of the suite to save its work and exit, and waits for their answers.
    /// </summary>
    /// <remarks>
    /// The tools are asked at once, and each one that agrees exits right after its answer: when another tool refuses, the ones that agreed are
    /// closed already (their users saved or discarded their work), and the update is not applied.
    /// </remarks>
    /// <param name="ownSlot">The slot of the tool that runs the update, which closes itself; <see langword="null"/> asks every tool.</param>
    /// <param name="reason">What the tools tell their users, such as "Updating Tomb Editor".</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The answers; <see cref="SingleInstanceCloseResult.CanProceed"/> holds when every other tool closed or was not running.</returns>
    public static Task<SingleInstanceCloseResult> CloseOtherToolsAsync(SuiteCloseSlot? ownSlot, string reason, CancellationToken cancellationToken = default)
    {
        List<string> names = [.. SuiteApp.All.SelectMany(app => app.GetCloseNames()).Where(name => name != ownSlot?.Name)];

        _ = AllowSetForegroundWindow(AllowAnyProcess);

        return SingleInstanceCloser.CloseAsync(new SingleInstanceCloseRequest { AppNames = names, Reason = reason }, cancellationToken);
    }

    /// <summary>
    /// Tells the user which tools stay open after <see cref="CloseOtherToolsAsync"/>.
    /// </summary>
    /// <param name="result">The answers.</param>
    /// <returns>One line per tool that stays open, with its reason.</returns>
    public static IReadOnlyList<string> DescribeStillOpen(SingleInstanceCloseResult result)
    {
        return [.. result.StillOpen.Select(answer =>
        {
            string name = SuiteApp.All.FirstOrDefault(app => app.GetCloseNames().Contains(answer.AppName))?.DisplayName ?? answer.AppName;

            return name + ": " + (answer.Reason ?? answer.Outcome.ToString());
        })];
    }

    /// <summary>
    /// Marks the downloaded update to apply when this process exits. The caller closes its window right after, so the tool saves its layout and
    /// settings as on any exit, and its <c>Main</c> calls <see cref="ApplyPendingUpdate"/> last.
    /// </summary>
    /// <param name="update">The update.</param>
    /// <param name="restart">
    /// <see langword="true"/> to start Tomb Editor, the main executable of the package, on the new version; any other tool passes
    /// <see langword="false"/>, since Velopack can start only the main executable.
    /// </param>
    public void ApplyOnExit(UpdateInfo update, bool restart)
        => s_pending = new PendingUpdate(_manager, update.TargetFullRelease, restart, Stopwatch.GetTimestamp());

    /// <summary>
    /// Starts the update that <see cref="ApplyOnExit"/> marked, as the last step of <c>Main</c>: Velopack waits for this process to exit (up to a
    /// minute, then it ends every process of the install) and replaces the files. An update marked more than two minutes ago is dropped, since the
    /// user cancelled that exit and the other tools may run again.
    /// </summary>
    public static void ApplyPendingUpdate()
    {
        if (s_pending is not { } pending)
            return;

        s_pending = null;

        if (Stopwatch.GetElapsedTime(pending.Timestamp) > s_pendingLifetime)
        {
            s_logger.Warn("The update to {0} was not applied: the tool exited long after the other tools closed.", pending.Asset.Version);

            return;
        }

        try
        {
            pending.Manager.WaitExitThenApplyUpdates(pending.Asset, silent: false, restart: pending.Restart);
        }
        catch (Exception exception)
        {
            // The process is ending: the update stays downloaded, and the next check finds it again.
            s_logger.Error(exception, "The update to {0} could not be started.", pending.Asset.Version);
        }
    }

    internal static string NormalizeChannel(string? channel)
        => string.Equals(channel, NightlyChannel, StringComparison.OrdinalIgnoreCase) ? NightlyChannel : StableChannel;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    private sealed record PendingUpdate(UpdateManager Manager, VelopackAsset Asset, bool Restart, long Timestamp);
}

/// <summary>
/// What a check for updates found.
/// </summary>
/// <param name="State">The outcome.</param>
/// <param name="CurrentVersion">The installed version, or <see langword="null"/> outside an install.</param>
/// <param name="NewVersion">The version of the update, or <see langword="null"/> when there is none.</param>
/// <param name="Update">The update to download, or <see langword="null"/> when there is none.</param>
/// <param name="Error">Why the check failed, or <see langword="null"/>.</param>
public sealed record SuiteUpdateCheck(SuiteUpdateState State, string? CurrentVersion, string? NewVersion, UpdateInfo? Update, string? Error);

/// <summary>
/// The outcome of a check for updates.
/// </summary>
public enum SuiteUpdateState
{
    /// <summary>The tools do not run from a Velopack install (a build folder or an old install), so they cannot update themselves.</summary>
    NotInstalled,

    /// <summary>No newer version is published in the channel.</summary>
    UpToDate,

    /// <summary>A newer version is published.</summary>
    Available,

    /// <summary>The feed could not be read.</summary>
    Failed
}
