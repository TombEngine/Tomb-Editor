using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the level checks to the extensions: it takes their own checks, runs all of them as the command of the program does, and tells what was found.
/// </summary>
public sealed class LevelCheckAccess : IDisposable
{
    private const string CheckCommand = "CheckLevel";

    private readonly AddedLevelChecks _checks;
    private readonly LevelProblemReader _reader;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ILevelProblemList> _problems;
    private readonly IOpenLevel _level;
    private readonly ExtensionNotices _notices;
    private readonly IMessenger _messenger;
    private readonly ExtensionRuns? _runs;
    private readonly Func<IProgramCommands>? _getCommands;
    private readonly IUiDispatcher? _dispatcher;

    private long _revision;
    private int _begun;
    private bool _isRunning;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelCheckAccess"/> class and starts listening.
    /// </summary>
    /// <param name="checks">Takes the checks of the extensions.</param>
    /// <param name="reader">Copies the problems.</param>
    /// <param name="sessions">Gives the current session.</param>
    /// <param name="problems">The problems of the open level.</param>
    /// <param name="level">Knows the revision of the open level.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="runs">Knows the work that may only read, or <see langword="null"/> when there is none.</param>
    /// <param name="getCommands">Gets what runs the commands of the program for extensions, or <see langword="null"/> when they start no check.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelCheckAccess(AddedLevelChecks checks, LevelProblemReader reader, ILevelSessionHost sessions, ICurrent<ILevelProblemList> problems, IOpenLevel level, ExtensionNotices notices,
        IMessenger messenger, ExtensionRuns? runs = null, Func<IProgramCommands>? getCommands = null, IUiDispatcher? dispatcher = null)
    {
        _checks = checks;
        _reader = reader;
        _sessions = sessions;
        _problems = problems;
        _level = level;
        _notices = notices;
        _messenger = messenger;
        _runs = runs;
        _getCommands = getCommands;
        _dispatcher = dispatcher;

        messenger.Register<LevelCheckAccess, LevelProblemsChangedMessage>(this, static (access, _) => access.Follow());

        // The list of a level that is closed while its checks run says nothing about the end.
        messenger.Register<LevelCheckAccess, LevelOpenedMessage>(this, static (access, _) => access._isRunning = false);
    }

    private event Func<LevelCheckNotice, Task>? Checked;

    /// <summary>
    /// Gets the level checks as an extension knows them.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The level checks.</returns>
    public ILevelChecks For(ExtensionManifest extension)
        => new ExtensionChecks(this, extension);

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    // The list says when a run begins and when it ends, and nothing about the revision that it was for. An edit stops a run, so the one at the end is that of the whole run.
    private void Follow()
    {
        ILevelProblemList list = _problems.Value;

        if (list.Running is not null)
        {
            _begun += _isRunning ? 0 : 1;
            _isRunning = true;
            return;
        }

        if (!_isRunning)
            return;

        _isRunning = false;

        if (list.LastEnd is not LevelCheckEnd.Done)
            return;

        _revision = _level.Revision;

        if (Checked is null || _reader.Read(list, _revision) is not { } problems)
            return;

        if (_dispatcher is null)
            _notices.Raise(Checked, new LevelCheckNotice(problems));
        else
            _dispatcher.PostNotice(() => _notices.Raise(Checked, new LevelCheckNotice(problems)));
    }

    private LevelCheckResult? Read()
        => _sessions.Current is null ? null : _reader.Read(_problems.Value, _revision);

    private IReadOnlyList<LevelCheckInfo>? ReadChecks()
        => _sessions.Current is null ? null : _reader.ReadChecks(_problems.Value);

    // It is the command of the user, so the panel shows how far it is, and it is refused when that one would be.
    private async Task<LevelCheckOutcome> RunAsync(CancellationToken cancellationToken)
    {
        IProgramCommands commands = _getCommands?.Invoke() ?? throw new InvalidOperationException("The program checks no levels.");

        cancellationToken.ThrowIfCancellationRequested();

        // The list waits for a check, which would wait for the list, and a build waits for the work before it.
        if (_runs?.Current is { IsReadOnly: true })
            return Refuse(RefusalKind.Busy, _reader.Write(AddedCheckTexts.NotNow));

        Task<LevelCheckOutcome> run = await _dispatcher.RunOnUiThreadAsync(() => RunHereAsync(commands, cancellationToken), CancellationToken.None).ConfigureAwait(false);

        return await run.ConfigureAwait(false);
    }

    private async Task<LevelCheckOutcome> RunHereAsync(IProgramCommands commands, CancellationToken cancellationToken)
    {
        ILevelProblemList list = _problems.Value;
        int before = _begun;

        CommandOutcome outcome;

        // The command itself has ended as soon as the check goes on in the background, and does not stop it any more.
        using (cancellationToken.Register(() => StopSince(list, before)))
            outcome = await commands.RunAsync(CheckCommand, cancellationToken: cancellationToken).ConfigureAwait(false);

        return await _dispatcher.RunOnUiThreadAsync(() => Describe(outcome, list, hasBegun: _begun != before, cancellationToken), CancellationToken.None).ConfigureAwait(false);
    }

    // A run that another one began meanwhile goes on.
    private void StopSince(ILevelProblemList list, int before)
    {
        if (_dispatcher is null)
            Stop();
        else
            _dispatcher.Post(Stop);

        void Stop()
        {
            if (_begun == before + 1)
                list.Stop();
        }
    }

    private LevelCheckOutcome Describe(CommandOutcome outcome, ILevelProblemList list, bool hasBegun, CancellationToken cancellationToken)
    {
        if (outcome.Kind is CommandOutcomeKind.Done)
            return new LevelCheckOutcome(OutcomeKind.Done) { Result = _reader.Read(list, _revision) };

        cancellationToken.ThrowIfCancellationRequested();

        return outcome.Kind switch
        {
            CommandOutcomeKind.Cancelled => Refuse(RefusalKind.Declined, _reader.Write(AddedCheckTexts.RunStopped)),
            CommandOutcomeKind.Failed => Refuse(RefusalKind.Failed, outcome.Reason),
            _ when hasBegun && list.LastEnd is LevelCheckEnd.Changed => Refuse(RefusalKind.Changed, outcome.Reason),
            _ when hasBegun && list.LastEnd is LevelCheckEnd.NothingOpen => Refuse(RefusalKind.NothingOpen, outcome.Reason),
            _ => Refuse(RefusalKind.Busy, outcome.Reason)
        };
    }

    private static LevelCheckOutcome Refuse(RefusalKind refusal, string? reason)
        => new(OutcomeKind.Refused) { Refusal = refusal, Reason = reason };

    private sealed class ExtensionChecks(LevelCheckAccess access, ExtensionManifest extension) : ILevelChecks
    {
        public event Func<LevelCheckNotice, Task> Checked
        {
            add => access.Checked += value;
            remove => access.Checked -= value;
        }

        public void Add(LevelCheck check)
            => access._checks.Add(extension, check);

        public Task<IReadOnlyList<LevelCheckInfo>?> ReadChecksAsync(CancellationToken cancellationToken = default)
            => access._dispatcher.RunOnUiThreadAsync(access.ReadChecks, cancellationToken);

        public Task<LevelCheckResult?> ReadResultAsync(CancellationToken cancellationToken = default)
            => access._dispatcher.RunOnUiThreadAsync(access.Read, cancellationToken);

        public Task<LevelCheckOutcome> RunAsync(CancellationToken cancellationToken = default)
            => access.RunAsync(cancellationToken);
    }
}
