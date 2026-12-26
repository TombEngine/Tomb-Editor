namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the list of imported geometry of the level changed, or a model of
/// it was loaded again.
/// </summary>
/// <param name="WatchFiles">Whether the watcher of the level files watches the files of the new list; <see langword="false"/> when the files are watched already, as after a reload
/// of one of them.</param>
public sealed record LoadedImportedGeometriesChangedMessage(bool WatchFiles) : ILevelChange;
