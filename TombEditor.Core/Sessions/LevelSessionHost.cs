using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;
using TombLib.LevelData;

namespace TombEditor.Sessions;

/// <summary>
/// The level session host of the program: it makes a service scope per level and ends the scope of the level that it replaces.
/// </summary>
public sealed class LevelSessionHost : ILevelSessionHost, IDisposable
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IMessenger _messenger;

    private LevelSession? _current;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelSessionHost"/> class.
    /// </summary>
    /// <param name="scopes">Makes the service scope of each session.</param>
    /// <param name="messenger">The messenger of the editor, on which a new session is announced.</param>
    public LevelSessionHost(IServiceScopeFactory scopes, IMessenger messenger)
    {
        _scopes = scopes;
        _messenger = messenger;
    }

    /// <inheritdoc/>
    public LevelSession? Current => Volatile.Read(ref _current);

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">The host was disposed.</exception>
    public LevelSession Open(Level level)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        IServiceScope scope = _scopes.CreateScope();
        var session = new LevelSession(level, scope);
        LevelSession? previous = _current;

        scope.ServiceProvider.GetRequiredService<LevelSessionSlot>().Session = session;

        Volatile.Write(ref _current, session);

        try
        {
            _messenger.Send(new LevelSessionChangedMessage(previous, session));
        }
        finally
        {
            previous?.Close();
        }

        return session;
    }

    /// <summary>
    /// Ends the current session, if there is one, and opens no other.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        Interlocked.Exchange(ref _current, null)?.Close();
    }
}
