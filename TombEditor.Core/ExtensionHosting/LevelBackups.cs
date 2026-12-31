using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.AutoSave;
using TombEditor.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the extensions of the automatic backups, and writes the copies of the level that they ask for.
/// </summary>
public sealed class LevelBackups : ILevelBackups, IDisposable
{
    private readonly IMessenger _messenger;
    private readonly ExtensionNotices _notices;
    private readonly Func<string, bool, ExtensionRun?, LevelCopyOutcome>? _writeCopy;
    private readonly ExtensionRuns? _runs;
    private readonly IUiDispatcher? _dispatcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelBackups"/> class and starts listening.
    /// </summary>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="writeCopy">Writes a copy to a path, over a file that exists or not, for the run of an extension, or <see langword="null"/> when nobody asks for one.</param>
    /// <param name="runs">Knows the run that a copy comes from, or <see langword="null"/> when there are none.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelBackups(
        IMessenger messenger, ExtensionNotices notices, Func<string, bool, ExtensionRun?, LevelCopyOutcome>? writeCopy = null, ExtensionRuns? runs = null, IUiDispatcher? dispatcher = null)
    {
        _messenger = messenger;
        _notices = notices;
        _writeCopy = writeCopy;
        _runs = runs;
        _dispatcher = dispatcher;

        messenger.Register<LevelBackups, AutoSaveCompletedMessage>(this, static (backups, message) => backups.Raise(message));
    }

    /// <inheritdoc />
    public event Func<LevelBackup, Task>? Written;

    /// <inheritdoc />
    public event Func<LevelBackupFailure, Task>? Failed;

    /// <inheritdoc />
    public Task<LevelCopyOutcome> WriteCopyAsync(string path, bool replaces = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_writeCopy is not { } write)
            throw new InvalidOperationException("The program writes no copies.");

        // The UI thread need not know who asked it.
        ExtensionRun? run = _runs?.Current;

        return _dispatcher.RunOnUiThreadAsync(() => write(path, replaces, run), cancellationToken);
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private void Raise(AutoSaveCompletedMessage message)
    {
        if (message.Error is { } error)
            _notices.Raise(Failed, new LevelBackupFailure(error.Message));
        else
            _notices.Raise(Written, new LevelBackup(message.FileName, message.Time));
    }
}
