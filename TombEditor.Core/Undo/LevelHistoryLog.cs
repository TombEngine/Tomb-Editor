using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.Undo;

/// <summary>
/// Notes what happens to the level of one session, in its order. Unlike the undo list it keeps what was undone, and it knows the saves.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
/// <param name="time">Gives the time, or <see langword="null"/> for the clock of the computer.</param>
public sealed class LevelHistoryLog(LevelIds ids, TimeProvider? time = null)
{
    private const int MaxEntries = 1000;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly LinkedList<LevelHistoryEntry> _entries = new();
    private int _lost;

    /// <summary>Gets a value indicating whether nothing happened after the last save.</summary>
    public bool EndsWithSave { get; private set; }

    /// <summary>Gets the number of older entries that were let go.</summary>
    public int LostEntryCount
    {
        get
        {
            lock (_entries)
                return _lost;
        }
    }

    /// <summary>
    /// Notes that something happened, on any thread.
    /// </summary>
    /// <param name="kind">What happened.</param>
    /// <param name="title">The text of the change, or the path of the saved file.</param>
    /// <param name="rooms">The rooms that it changed, or <see langword="null"/> for none.</param>
    public void Add(LevelHistoryKind kind, string title, IEnumerable<Room>? rooms = null)
    {
        IReadOnlyList<LevelHistoryRoom> changed = Describe(rooms ?? []);

        lock (_entries)
        {
            if (_entries.Count == MaxEntries)
            {
                _entries.RemoveFirst();
                _lost++;
            }

            _entries.AddLast(new LevelHistoryEntry(kind, title, _time.GetLocalNow()) { Rooms = changed });
            EndsWithSave = kind is LevelHistoryKind.Saved;
        }
    }

    /// <summary>
    /// Notes that the newest change went on in more rooms, on any thread.
    /// </summary>
    /// <param name="rooms">The rooms. The names of those that the change has already are the present ones then.</param>
    public void AddRooms(IEnumerable<Room> rooms)
    {
        IReadOnlyList<LevelHistoryRoom> changed = Describe(rooms);

        lock (_entries)
        {
            if (_entries.Last is not { } newest)
                return;

            Dictionary<RoomId, LevelHistoryRoom> renamed = changed.ToDictionary(static room => room.Id);

            newest.Value = newest.Value with { Rooms = [.. newest.Value.Rooms.Select(room => renamed.GetValueOrDefault(room.Id, room)).Union(changed)] };
        }
    }

    /// <summary>
    /// Gets the newest entries.
    /// </summary>
    /// <returns>A copy, oldest first.</returns>
    public IReadOnlyList<LevelHistoryEntry> GetEntries()
    {
        lock (_entries)
            return [.. _entries];
    }

    // A room that took the place of another one has its id.
    private IReadOnlyList<LevelHistoryRoom> Describe(IEnumerable<Room> rooms)
        => [.. rooms.DistinctBy(ids.GetId).Select(room => new LevelHistoryRoom(ids.GetId(room), room.Name))];
}
