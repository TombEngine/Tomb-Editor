using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombEditor.Undo;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells extensions what happened to the level of the current session. Before the first level there is nothing to tell.
/// </summary>
/// <param name="sessions">Tells whether there is a level.</param>
/// <param name="log">The notes of the open level.</param>
/// <param name="document">Knows whether the open level has unsaved changes.</param>
public sealed class OpenLevelHistory(ILevelSessionHost sessions, ICurrent<LevelHistoryLog> log, ICurrent<ILevelDocument> document) : ILevelHistory
{
    /// <inheritdoc />
    public IReadOnlyList<LevelHistoryEntry> Entries
        => sessions.Current is null ? [] : log.Value.GetEntries();

    /// <inheritdoc />
    public IReadOnlyList<LevelHistoryEntry> EntriesSinceSave
        => [.. Entries.Reverse().TakeWhile(static entry => entry.Kind != LevelHistoryKind.Saved).Reverse()];

    /// <inheritdoc />
    public int LostEntryCount
        => sessions.Current is null ? 0 : log.Value.LostEntryCount;

    /// <inheritdoc />
    public bool HasUnsavedChanges
        => sessions.Current is not null && document.Value.HasUnsavedChanges;
}
