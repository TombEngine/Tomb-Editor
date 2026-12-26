using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace WadTool.Sessions;

/// <summary>
/// One open editor: its target and the service scope that holds what the editor owns (its undo stack, its messenger, its tool windows). The editor resolves them from
/// <see cref="Services"/>; a service of the editor session takes the session, or the editor messenger, by constructor, so it fails in a scope of any other kind.
/// </summary>
/// <remarks>
/// <para>
/// A session is made by <see cref="WadEditorSessions.Open"/> of the wad session it works on, and ends when it is disposed (the editor window closed), when its parent editor
/// session ends, or when its wad session ends. Its scope is disposed with every service that was resolved from it, so nothing of one editor reaches the next.
/// </para>
/// <para>
/// The editor messenger (<see cref="Messenger"/>) carries the signals among the parts of one editor: the view model of its window, its tool windows and its undo stack. No such
/// signal goes on the messenger of the program, so two editors never hear each other.
/// </para>
/// </remarks>
public sealed class EditorSession : IDisposable
{
    /// <summary>The key of the editor messenger among the services of the editor session.</summary>
    public const string MessengerKey = "WadTool.EditorMessenger";

    private readonly IServiceScope _scope;
    private readonly Action<EditorSession> _ending;

    internal EditorSession(EditorTarget target, IServiceScope scope, Action<EditorSession> ending)
    {
        Target = target;
        _scope = scope;
        _ending = ending;
    }

    /// <summary>Gets what the editor works on.</summary>
    public EditorTarget Target { get; }

    /// <summary>Gets the services of the session, made once per session; resolving one after the session ended throws <see cref="ObjectDisposedException"/>.</summary>
    public IServiceProvider Services => _scope.ServiceProvider;

    /// <summary>Gets the messenger of this editor, which no other editor and nothing of the program hears.</summary>
    /// <exception cref="ObjectDisposedException">The session ended.</exception>
    public IMessenger Messenger => Services.GetRequiredKeyedService<IMessenger>(MessengerKey);

    /// <summary>Gets a value that tells whether the session ended.</summary>
    public bool IsClosed { get; private set; }

    /// <summary>Ends the session: the editor sessions nested in it end first, then its services are disposed. Ending it again does nothing.</summary>
    public void Dispose()
    {
        if (IsClosed)
            return;

        IsClosed = true;
        _ending(this);
        _scope.Dispose();
    }
}
