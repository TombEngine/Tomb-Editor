using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.LevelData;

namespace TombEditor.Sessions;

/// <summary>
/// One open level: the level, an id, and the service scope that holds the state that belongs to this level (the selection among it). The state is resolved from
/// <see cref="Services"/>; the session itself holds nothing else.
/// </summary>
/// <remarks>
/// A session is made and ended by <see cref="ILevelSessionHost"/>. When it ends, its scope is disposed with every service that was resolved from it, so no state of the level
/// survives into the next one. A service of the session that needs the level takes the session by constructor: the scope resolves it.
/// </remarks>
public sealed class LevelSession
{
    private readonly IServiceScope _scope;

    internal LevelSession(Level level, IServiceScope scope)
    {
        Level = level;
        _scope = scope;
    }

    /// <summary>Gets the id of the session, which tells two sessions of the same level apart.</summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>Gets the level.</summary>
    public Level Level { get; }

    /// <summary>Gets the services of the session, made once per session; resolving one after the session ended throws <see cref="ObjectDisposedException"/>.</summary>
    public IServiceProvider Services => _scope.ServiceProvider;

    /// <summary>Gets a value that tells whether the session ended.</summary>
    public bool IsClosed { get; private set; }

    internal void Close()
    {
        if (IsClosed)
            return;

        IsClosed = true;
        _scope.Dispose();
    }
}
