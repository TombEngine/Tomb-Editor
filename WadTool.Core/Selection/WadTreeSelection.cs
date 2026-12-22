using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using WadTool.Sessions;

namespace WadTool.Selection;

/// <summary>
/// The objects that are selected in the tree of an open wad, which the tree reports and the commands read when they run without ids. It is a service of the session of the wad, so a
/// wad that replaces this one starts with nothing selected.
/// </summary>
/// <remarks>
/// The main selection, the one object that is shown and edited, spans both wads and is held by <see cref="IWadWorkspace.MainSelection"/>.
/// </remarks>
public sealed class WadTreeSelection
{
    private readonly IMessenger _messenger;

    /// <summary>Initializes a new instance of the <see cref="WadTreeSelection"/> class.</summary>
    /// <param name="session">The session of the wad of the tree.</param>
    /// <param name="messenger">The messenger of WadTool, on which the changes are announced.</param>
    public WadTreeSelection(WadSession session, IMessenger messenger)
    {
        Session = session;
        _messenger = messenger;
    }

    /// <summary>Gets the session of the wad of the tree.</summary>
    public WadSession Session { get; }

    /// <summary>Gets the ids of the selected objects, in the order of the tree; none when nothing is selected.</summary>
    public IReadOnlyList<IWadObjectId> Objects { get; private set; } = [];

    /// <summary>Gets the tree selection of a wad session.</summary>
    /// <param name="session">The session.</param>
    /// <returns>The selection, which the session makes at the first call.</returns>
    /// <exception cref="ObjectDisposedException">The session ended.</exception>
    public static WadTreeSelection Of(WadSession session)
        => session.Services.GetRequiredService<WadTreeSelection>();

    /// <summary>Gets the ids that are selected in the tree of a role, as a command that runs without ids reads them.</summary>
    /// <param name="workspace">The open wads.</param>
    /// <param name="area">The role of the tree.</param>
    /// <returns>The ids, in the order of the tree; none when nothing is selected or no wad is open in the role.</returns>
    public static IReadOnlyList<IWadObjectId> ObjectsOf(IWadWorkspace workspace, WadArea area)
        => workspace.Get(area) is { } session ? Of(session).Objects : [];

    /// <summary>Sets the selected objects and sends <see cref="TreeSelectionChangedMessage"/> when they differ from the ones before, in content or in order.</summary>
    /// <param name="ids">The ids, in the order of the tree.</param>
    /// <remarks>The tree reports at every refresh of its content, and most of those reports leave the selection as it was, so an equal report sends nothing.</remarks>
    public void Set(IEnumerable<IWadObjectId> ids)
    {
        IReadOnlyList<IWadObjectId> selected = [.. ids];
        IReadOnlyList<IWadObjectId> previous = Objects;

        if (previous.SequenceEqual(selected))
            return;

        Objects = selected;
        _messenger.Send(new TreeSelectionChangedMessage(Session, previous, selected));
    }
}
