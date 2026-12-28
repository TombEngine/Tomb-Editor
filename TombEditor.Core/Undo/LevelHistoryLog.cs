using System;
using System.Collections.Generic;
using TombEditor.Extensions;

namespace TombEditor.Undo;

/// <summary>
/// Notes what happens to the level of one session, in its order. Unlike the undo list it keeps what was undone, and it knows the saves.
/// </summary>
/// <param name="time">Gives the time, or <see langword="null"/> for the clock of the computer.</param>
public sealed class LevelHistoryLog(TimeProvider? time = null)
{
    private const int MaxEntries = 1000;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Queue<LevelHistoryEntry> _entries = new();

    /// <summary>Gets a value indicating whether nothing happened after the last save.</summary>
    public bool EndsWithSave { get; private set; }

    /// <summary>
    /// Notes that something happened, on any thread.
    /// </summary>
    /// <param name="kind">What happened.</param>
    /// <param name="title">The text of the change, or the path of the saved file.</param>
    public void Add(LevelHistoryKind kind, string title)
    {
        lock (_entries)
        {
            if (_entries.Count == MaxEntries)
                _entries.Dequeue();

            _entries.Enqueue(new(kind, title, _time.GetLocalNow()));
            EndsWithSave = kind is LevelHistoryKind.Saved;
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
}
