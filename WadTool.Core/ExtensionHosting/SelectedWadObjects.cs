using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;
using WadTool.Extensions;
using WadTool.Selection;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Tells the extensions what is selected in the lists of the open wads.
/// </summary>
/// <remarks>A list reports its selection in the middle of a refresh, so the notices are raised in a turn of their own on the UI thread, one for each list.</remarks>
public sealed class SelectedWadObjects : IWadSelection, IDisposable
{
    private readonly IWadWorkspace _workspace;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly NoticeQueue<WadPlace> _queue;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectedWadObjects"/> class and starts listening.
    /// </summary>
    /// <param name="workspace">The open wads.</param>
    /// <param name="messenger">The messenger of WadTool.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public SelectedWadObjects(IWadWorkspace workspace, IMessenger messenger, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _workspace = workspace;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _queue = new NoticeQueue<WadPlace>(dispatcher, (place, _) => notices.Raise(Changed, new WadSelectionNotice(place)));

        messenger.Register<SelectedWadObjects, TreeSelectionChangedMessage>(this, static (selection, message) => selection.Add(message.Session));

        // The selection belongs to the wad, so it goes with it and nobody reports that.
        messenger.Register<SelectedWadObjects, WadSessionChangedMessage>(this, static (selection, message) => selection._queue.Add(WadPlaces.GetPlace(message.Area)));
    }

    /// <inheritdoc />
    public event Func<WadSelectionNotice, Task>? Changed;

    /// <inheritdoc />
    public IReadOnlyList<WadSlot> Get(WadPlace place)
    {
        WadArea area = WadPlaces.GetArea(place);
        IReadOnlyList<WadSlot> slots = [];

        _dispatcher.RunOnUiThread(() => slots = [.. WadTreeSelection.ObjectsOf(_workspace, area).Select(WadSlots.GetSlot)]);

        return slots;
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private void Add(WadSession session)
    {
        if (session == _workspace.Destination)
            _queue.Add(WadPlace.Destination);
        else if (session == _workspace.Source)
            _queue.Add(WadPlace.Source);
    }
}
