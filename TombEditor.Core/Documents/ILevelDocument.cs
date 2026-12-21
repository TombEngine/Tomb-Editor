using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// The level document of one level session: the level, whether it has changes that were not saved, the apply of new level settings and the step height of a move in it. Each change
/// is announced on the messenger of the editor; a document whose session ended announces nothing and changes nothing.
/// </summary>
/// <remarks>
/// It is a service of the level session: the scope of a session makes one, and it ends with the session. A new level gets a new document, which starts with no unsaved changes;
/// <see cref="ILevelOpener"/> makes a level the open one.
/// </remarks>
public interface ILevelDocument
{
    /// <summary>Gets the level.</summary>
    Level Level { get; }

    /// <summary>Gets a value that tells whether the level has changes that were not saved.</summary>
    bool HasUnsavedChanges { get; }

    /// <summary>Gets a value that tells whether the step height of the settings applies to the level: a TombEngine level, or any level when the settings enable it for every engine.</summary>
    bool IsPreciseGeometryAllowed { get; }

    /// <summary>Gets the height of one step of a move, a raise or a lower, in level units: the step height of the settings where it applies, else one click of the level.</summary>
    int IncrementReference { get; }

    /// <summary>Marks the level as changed since it was saved; sends <see cref="UnsavedChangesChangedMessage"/> when it was not marked yet.</summary>
    void MarkChanged();

    /// <summary>Marks the level as saved; sends <see cref="UnsavedChangesChangedMessage"/> when it was marked as changed.</summary>
    void MarkSaved();

    /// <summary>
    /// Applies new settings to the level. It sends <see cref="LevelSettingsAppliedMessage"/> with what the new settings changed, then marks the level as changed, then sends
    /// <see cref="LevelSettingsReplacedMessage"/> when the level has another settings object now.
    /// </summary>
    /// <param name="newSettings">The settings; the level takes over the entries of its lists that the new settings share with the old ones.</param>
    void UpdateLevelSettings(LevelSettings newSettings);
}
