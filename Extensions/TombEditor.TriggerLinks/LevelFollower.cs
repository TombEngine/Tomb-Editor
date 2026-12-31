using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// Keeps a copy of the open level. The whole level is read once, and later only what has changed. It is used on the UI thread, and the links are worked out in the background.
/// </summary>
/// <param name="level">The open level.</param>
/// <param name="eventSets">Its event sets.</param>
internal sealed class LevelFollower(IOpenLevel level, ILevelEventSets eventSets)
{
    private const string EventEngine = "TombEngine";

    // There is no smaller read for these.
    private const LevelParts WholeParts = LevelParts.RoomList | LevelParts.RoomSettings | LevelParts.Settings;

    private readonly Dictionary<RoomId, RoomSectors> _sectors = [];
    private LevelCopy? _copy;

    /// <summary>
    /// Gets the level as it is now.
    /// </summary>
    /// <param name="cancellationToken">Ends the work because something newer is wanted. What was read before stays.</param>
    /// <returns>The copy, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    public async Task<LevelCopy?> GetAsync(CancellationToken cancellationToken)
    {
        LevelChanges? changes = _copy is { } old ? await level.GetChangesSinceAsync(old.Revision, cancellationToken) : null;
        LevelCopy? copy = _copy is null || changes is null || (changes.Parts & WholeParts) != 0
            ? await ReadAllAsync(cancellationToken)
            : await ReadChangesAsync(_copy, changes, cancellationToken);

        // A newer call can have ended meanwhile.
        cancellationToken.ThrowIfCancellationRequested();

        if (changes is null)
            _sectors.Clear();
        else if ((changes.Parts & (LevelParts.RoomGeometry | LevelParts.RoomList)) != 0)
        {
            foreach (RoomId room in changes.Rooms)
                _sectors.Remove(room);
        }

        return _copy = copy;
    }

    /// <summary>
    /// Gets the sectors of a room as they were at the last call of <see cref="GetAsync"/> or later.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="cancellationToken">Ends the work.</param>
    /// <returns>The sectors, or <see langword="null"/> when the room is gone.</returns>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    public async Task<RoomSectors?> GetSectorsAsync(RoomId room, CancellationToken cancellationToken)
    {
        if (_sectors.TryGetValue(room, out RoomSectors? known))
            return known;

        RoomSectors? sectors = await level.ReadSectorsAsync(room, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (sectors is not null)
            _sectors[room] = sectors;

        return sectors;
    }

    /// <summary>Forgets the level, because another one is open or nobody needs it.</summary>
    public void Forget()
    {
        _copy = null;
        _sectors.Clear();
    }

    private async Task<LevelCopy?> ReadAllAsync(CancellationToken cancellationToken)
    {
        if (await level.ReadAsync(cancellationToken) is not { } content)
            return null;

        bool hasEvents = content.Engine == EventEngine;
        IReadOnlyList<LevelEventSet> sets = hasEvents ? await ReadEventSetsAsync(cancellationToken) : [];

        return await AddLinksAsync(new LevelCopy(content.Revision, content.Rooms.ToDictionary(static room => room.Id, static room => room.Position), content.Objects.ToDictionary(static instance => instance.Id), sets) { HasEvents = hasEvents }, cancellationToken);
    }

    private async Task<LevelCopy?> ReadChangesAsync(LevelCopy copy, LevelChanges changes, CancellationToken cancellationToken)
    {
        LevelCopy next = copy with { Revision = changes.Revision };
        bool hasNewSets = copy.HasEvents && changes.Parts.HasFlag(LevelParts.EventSets);

        if (hasNewSets)
            next = next with { EventSets = await ReadEventSetsAsync(cancellationToken) };

        if (changes.Objects.Count > 0)
        {
            if (await level.ReadObjectsAsync(changes.Objects, cancellationToken) is not { } read)
                return null;

            next = next with { Objects = Replace(copy.Objects, changes.Objects, read.Objects) };
        }

        return hasNewSets || changes.Objects.Count > 0 ? await AddLinksAsync(next, cancellationToken) : next;
    }

    private Task<LevelCopy> AddLinksAsync(LevelCopy copy, CancellationToken cancellationToken)
        => Task.Run(() => copy with { Links = LinkIndex.Create(copy, copy.EventSets.Count == 0 ? [] : eventSets.Functions) }, cancellationToken);

    private async Task<IReadOnlyList<LevelEventSet>> ReadEventSetsAsync(CancellationToken cancellationToken)
        => (await eventSets.ReadAsync(cancellationToken))?.Sets ?? [];

    // An object that is still there keeps its place in the order.
    private static Dictionary<ObjectId, LevelObject> Replace(IReadOnlyDictionary<ObjectId, LevelObject> objects, IReadOnlySet<ObjectId> changed, IReadOnlyList<LevelObject> read)
    {
        Dictionary<ObjectId, LevelObject> now = read.ToDictionary(static instance => instance.Id);
        var result = new Dictionary<ObjectId, LevelObject>(objects.Count + read.Count);

        foreach ((ObjectId id, LevelObject instance) in objects)
        {
            if (!changed.Contains(id))
                result.Add(id, instance);
            else if (now.Remove(id, out LevelObject? newer))
                result.Add(id, newer);
        }

        foreach (LevelObject added in read.Where(instance => now.ContainsKey(instance.Id)))
            result.Add(added.Id, added);

        return result;
    }
}
