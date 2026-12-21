using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.DependencyInjection;

namespace WadTool.Sessions;

/// <summary>
/// The editors open on one wad: it makes the session of each editor that works on the wad and ends every one still open when the wad session ends, so no editor outlives the wad
/// it edits. It is a service of the wad session.
/// </summary>
public sealed class WadEditorSessions : IDisposable
{
    private readonly WadSession _session;
    private readonly IServiceScopeFactory _scopes;
    private readonly List<EditorSession> _open = [];
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="WadEditorSessions"/> class.</summary>
    /// <param name="session">The wad session whose editors it holds.</param>
    /// <param name="scopes">Makes the service scope of each editor session.</param>
    public WadEditorSessions(WadSession session, IServiceScopeFactory scopes)
    {
        _session = session;
        _scopes = scopes;
    }

    /// <summary>Gets the editor sessions that are open on the wad, in the order they were opened.</summary>
    public IReadOnlyList<EditorSession> Sessions => _open;

    /// <summary>Gets the editors of a wad session.</summary>
    /// <param name="session">The wad session.</param>
    /// <returns>The editors, which the session makes at the first call.</returns>
    /// <exception cref="ObjectDisposedException">The session ended.</exception>
    public static WadEditorSessions Of(WadSession session)
        => session.Services.GetRequiredService<WadEditorSessions>();

    /// <summary>Makes the session of an editor that works on the wad.</summary>
    /// <param name="target">What the editor works on; its wad session is this one.</param>
    /// <returns>The session, which the caller ends (disposes) when the editor closes.</returns>
    /// <exception cref="ArgumentException">The target names another wad session, or a parent editor session that ended.</exception>
    /// <exception cref="ObjectDisposedException">The wad session ended.</exception>
    public EditorSession Open(EditorTarget target)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (target.Session != _session)
            throw new ArgumentException("The target belongs to another wad session: an editor session is opened by the wad session that it works on.", nameof(target));

        if (target is ParentEditorTarget { Parent.IsClosed: true })
            throw new ArgumentException("The parent editor session ended.", nameof(target));

        EditorSession editor = _scopes.CreateSession(scope => new EditorSession(target, scope, Forget));

        _open.Add(editor);

        return editor;
    }

    /// <summary>Ends every editor session that is still open on the wad, the last opened first.</summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        foreach (EditorSession editor in Enumerable.Reverse(_open.ToList()))
            editor.Dispose();
    }

    // An editor session ends: the sessions nested in it end before it, and it leaves the list.
    private void Forget(EditorSession editor)
    {
        foreach (EditorSession nested in _open.Where(open => open.Target is ParentEditorTarget parent && parent.Parent == editor).ToList())
            nested.Dispose();

        _ = _open.Remove(editor);
    }
}
