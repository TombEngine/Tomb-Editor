using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.Wad;

namespace WadTool.Sessions;

/// <summary>
/// One open wad: the wad and the service scope that holds the state that belongs to it. The state is resolved from <see cref="Services"/>; the session itself holds nothing else, and
/// it does not know the role it has: only <see cref="IWadWorkspace"/> knows which session is the destination and which the source.
/// </summary>
/// <remarks>
/// A session is made and ended by <see cref="IWadWorkspace"/>. When it ends, its scope is disposed with every service that was resolved from it, so no state of the wad survives into
/// the wad that replaces it. A service of the session that needs the wad takes the session by constructor: the scope resolves it. Opening the same file twice, once in each role, makes
/// two sessions over two wads.
/// </remarks>
public sealed class WadSession
{
    private readonly IServiceScope _scope;

    internal WadSession(Wad2 wad, IServiceScope scope)
    {
        Wad = wad;
        _scope = scope;
    }

    /// <summary>Gets the wad.</summary>
    public Wad2 Wad { get; }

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
