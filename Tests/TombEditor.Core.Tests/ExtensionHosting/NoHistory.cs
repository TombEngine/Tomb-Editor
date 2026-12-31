using TombEditor.Extensions;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The history of a level to which nothing happened.
/// </summary>
internal sealed class NoHistory : ILevelHistory
{
    /// <inheritdoc />
    public IReadOnlyList<LevelHistoryEntry> Entries => [];

    /// <inheritdoc />
    public IReadOnlyList<LevelHistoryEntry> EntriesSinceSave => [];

    /// <inheritdoc />
    public int LostEntryCount => 0;

    /// <inheritdoc />
    public bool HasUnsavedChanges => false;
}
