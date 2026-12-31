using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using TombLib.Workbench.Threading;
using WadTool.Extensions;
using WadTool.Selection;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Tells the extensions what is selected in the lists of the open wads, and selects something else for them.
/// </summary>
/// <remarks>A list reports its selection in the middle of a refresh, so the notices are raised in a turn of their own on the UI thread, one for each list.</remarks>
public sealed class SelectedWadObjects : IWadSelection, IDisposable
{
    private readonly IWadWorkspace _workspace;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly NoticeQueue<WadArea> _queue;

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
        _queue = new NoticeQueue<WadArea>(dispatcher, (area, _) => notices.Raise(Changed, new WadSelectionNotice(WadPlaces.GetPlace(area))));

        messenger.Register<SelectedWadObjects, TreeSelectionChangedMessage>(this, static (selection, message) => selection.Add(message.Session));

        // The selection belongs to the wad, so it goes with it and nobody reports that.
        messenger.Register<SelectedWadObjects, WadSessionChangedMessage>(this, static (selection, message) => selection._queue.Add(message.Area));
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

    /// <inheritdoc />
    public void Select(WadPlace place, IReadOnlyList<WadSlot> slots)
    {
        WadArea area = WadPlaces.GetArea(place);

        _dispatcher.RunOnUiThread(() => Select(area, slots));
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private void Select(WadArea area, IReadOnlyList<WadSlot> slots)
    {
        WadSession session = _workspace.Get(area) ?? throw new InvalidOperationException("No wad is open there.");
        var ids = new HashSet<IWadObjectId>();

        foreach (WadSlot slot in slots)
        {
            IWadObjectId id = WadSlots.GetId(slot);

            if (!session.Wad.Contains(id))
                throw new ArgumentException($"The wad has nothing in the slot {slot}.", nameof(slots));

            ids.Add(id);
        }

        // The list has the objects in this order.
        Wad2 wad = session.Wad;
        IEnumerable<IWadObjectId> all = [.. wad.Moveables.Keys, .. wad.Statics.Keys, .. wad.SpriteSequences.Keys];
        IWadObjectId[] ordered = [.. all.Where(ids.Contains)];

        WadTreeSelection.Of(session).Set(ordered);

        if (ordered.Length > 0)
            _workspace.MainSelection = new MainSelection { WadArea = area, Id = ordered[0] };
    }

    private void Add(WadSession session)
    {
        if (session == _workspace.Destination)
            _queue.Add(WadArea.Destination);
        else if (session == _workspace.Source)
            _queue.Add(WadArea.Source);
    }
}
