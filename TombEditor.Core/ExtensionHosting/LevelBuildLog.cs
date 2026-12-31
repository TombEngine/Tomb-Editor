using System;
using System.Collections.Generic;
using System.Threading;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Follows one build for the extensions: it keeps the lines of the log and hands them on to the extension that has asked for the build.
/// </summary>
/// <param name="fileName">The full path of the level file for the game.</param>
/// <param name="isPreview">Whether it is the fast build for a preview.</param>
/// <param name="request">What an extension has asked for, or <see langword="null"/> for a build of the user.</param>
public sealed class LevelBuildLog(string fileName, bool isPreview, LevelBuildRequest? request)
{
    private readonly List<LevelBuildMessage> _messages = [];

    private IProgress<LevelBuildMessage>? _listener = request?.Progress;

    /// <summary>Gets whether an extension has asked for the build.</summary>
    public bool IsRequested => request is not null;

    /// <summary>Gets whether it is the fast build for a preview.</summary>
    public bool IsPreview => isPreview;

    /// <summary>Gets whether the window of the build closes by itself also after a failure.</summary>
    public bool ClosesWhenFailed => request?.Options.ClosesWhenFailed == true;

    /// <summary>Gets the token with which the extension ends the build.</summary>
    public CancellationToken CancellationToken => request?.CancellationToken ?? CancellationToken.None;

    /// <summary>
    /// Gets a reporter for the build.
    /// </summary>
    /// <param name="window">Shows the log to the user.</param>
    /// <returns>A reporter that keeps what it shows.</returns>
    public IProgressReporter Follow(IProgressReporter window)
        => new Reporter(this, window);

    /// <summary>
    /// Ends the log.
    /// </summary>
    /// <param name="end">How the build ended.</param>
    /// <param name="reason">Why it failed, or <see langword="null"/>.</param>
    /// <returns>What became of the build.</returns>
    internal LevelBuildOutcome Complete(BuildEnd end, string? reason)
    {
        lock (_messages)
        {
            var outcome = new LevelBuildOutcome(end) { Reason = reason, FileName = fileName, IsPreview = isPreview, Messages = [.. _messages] };

            if (request is not null)
                request.Outcome = outcome;

            return outcome;
        }
    }

    private void Add(LevelBuildMessage message)
    {
        lock (_messages)
        {
            if (message.Text.Length > 0)
                _messages.Add(message);
        }

        try
        {
            _listener?.Report(message);
        }
        catch (Exception)
        {
            // A faulty extension must not keep the user from building the level.
            _listener = null;
        }
    }

    private sealed class Reporter(LevelBuildLog log, IProgressReporter window) : IProgressReporter
    {
        public void ReportWarn(string message)
        {
            window.ReportWarn(message);
            log.Add(new LevelBuildMessage(message, MessageKind.Warning));
        }

        public void ReportInfo(string message)
        {
            window.ReportInfo(message);
            log.Add(new LevelBuildMessage(message, MessageKind.Information));
        }

        public void ReportProgress(float progress, string message)
        {
            window.ReportProgress(progress, message);
            log.Add(new LevelBuildMessage(message ?? string.Empty, MessageKind.Information) { Share = Math.Clamp(progress / 100.0, 0.0, 1.0) });
        }

        public void RaiseDialog(IDialogDescription description)
            => window.RaiseDialog(description);
    }
}

/// <summary>
/// The build that an extension asks for.
/// </summary>
/// <param name="progress">Gets the lines of the log as they come, or <see langword="null"/>.</param>
/// <param name="cancellationToken">Ends the build.</param>
public sealed class LevelBuildRequest(IProgress<LevelBuildMessage>? progress, CancellationToken cancellationToken)
{
    /// <summary>Gets what gets the lines of the log.</summary>
    public IProgress<LevelBuildMessage>? Progress => progress;

    /// <summary>Gets the token that ends the build.</summary>
    public CancellationToken CancellationToken => cancellationToken;

    /// <summary>Gets how the extension wants the level to be built.</summary>
    public LevelBuildOptions Options { get; init; } = new();

    /// <summary>Gets or sets what became of the build, or <see langword="null"/> as long as it has not ended.</summary>
    internal LevelBuildOutcome? Outcome { get; set; }
}
