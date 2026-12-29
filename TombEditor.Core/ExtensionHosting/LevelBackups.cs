using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Threading.Tasks;
using TombEditor.AutoSave;
using TombEditor.Extensions;
using TombLib.Extensions.Hosting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the extensions of the automatic backups.
/// </summary>
public sealed class LevelBackups : ILevelBackups, IDisposable
{
    private readonly IMessenger _messenger;
    private readonly ExtensionNotices _notices;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelBackups"/> class and starts listening.
    /// </summary>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    public LevelBackups(IMessenger messenger, ExtensionNotices notices)
    {
        _messenger = messenger;
        _notices = notices;

        messenger.Register<LevelBackups, AutoSaveCompletedMessage>(this, static (backups, message) => backups.Raise(message));
    }

    /// <inheritdoc />
    public event Func<LevelBackup, Task>? Written;

    /// <inheritdoc />
    public event Func<LevelBackupFailure, Task>? Failed;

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
