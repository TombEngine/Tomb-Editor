using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Threading;
using TombLib.LevelData;
using TombLib.Workbench.DependencyInjection;

namespace TombEditor.Sessions;

/// <summary>
/// The level session host of the program: it makes a service scope per level and ends the scope of the level that it replaces.
/// </summary>
public sealed class LevelSessionHost : ILevelSessionHost, IDisposable
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IMessenger _messenger;
    private readonly IEnumerable<ILevelSessionStart> _starts;
    private readonly IEnumerable<ILevelSessionHandover> _handovers;

    private LevelSession? _current;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelSessionHost"/> class.
    /// </summary>
    /// <param name="scopes">Makes the service scope of each session.</param>
    /// <param name="messenger">The messenger of the editor, on which a new session is announced.</param>
    /// <param name="starts">What starts with every session, in the order in which it runs.</param>
    /// <param name="handovers">What announces the differences between two sessions, in the order in which it runs.</param>
    public LevelSessionHost(IServiceScopeFactory scopes, IMessenger messenger, IEnumerable<ILevelSessionStart> starts, IEnumerable<ILevelSessionHandover> handovers)
    {
        _scopes = scopes;
        _messenger = messenger;
        _starts = starts;
        _handovers = handovers;
    }

    /// <inheritdoc/>
    public LevelSession? Current => Volatile.Read(ref _current);

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">The host was disposed.</exception>
    public LevelSession Open(Level level)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        LevelSession session = _scopes.CreateSession(scope => new LevelSession(level, scope));
        LevelSession? previous = _current;

        Volatile.Write(ref _current, session);

        try
        {
            _messenger.Send(new LevelSessionChangedMessage(previous, session));
            HandOver(previous, session);
        }
        finally
        {
            previous?.Close();
        }

        return session;
    }

    // Starts the services that follow the level, then announces what differs from the level before: whoever hears a difference finds the services of the new level at work.
    private void HandOver(LevelSession? previous, LevelSession session)
    {
        foreach (ILevelSessionStart start in _starts)
            start.Start(session);

        if (previous is null)
            return;

        foreach (ILevelSessionHandover handover in _handovers)
            handover.Announce(previous, session);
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
