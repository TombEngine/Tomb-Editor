using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// The level document of one level session: the level, whether it has changes that were not saved, the changes of the level, the apply of new level settings and the step height
/// of a move in it. Each change is announced on the messenger of the program; a document whose session ended announces nothing and changes nothing.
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

    /// <summary>
    /// Gets a number that is another one after each <see cref="MarkChanged"/> and each <see cref="MarkSaved"/>, so that a tool that takes its own changes back can tell whether anything else
    /// happened to the level in the meantime.
    /// </summary>
    int ChangeNumber { get; }

    /// <summary>Gets a value that tells whether the step height of the settings applies to the level: a TombEngine level, or any level when the settings enable it for every engine.</summary>
    bool IsPreciseGeometryAllowed { get; }

    /// <summary>Gets the height of one step of a move, a raise or a lower, in level units: the step height of the settings where it applies, else one click of the level.</summary>
    int IncrementReference { get; }

    /// <summary>Marks the level as changed since it was saved; sends <see cref="UnsavedChangesChangedMessage"/> when it was not marked yet.</summary>
    void MarkChanged();

    /// <summary>
    /// Marks the level as changed like <see cref="MarkChanged"/>, for a choice that the level only keeps for the user: a favorite, a color of the palette, an ignored problem. The level is as good or as bad as before, so what the level
    /// checks found stays true.
    /// </summary>
    void MarkChoiceChanged();

    /// <summary>Marks the level as saved; sends <see cref="UnsavedChangesChangedMessage"/> when it was marked as changed.</summary>
    void MarkSaved();

    /// <summary>
    /// Announces a change of the level, which leaves the level with changes that were not saved. The level is marked as changed first (<see cref="MarkChanged"/>), then the message
    /// of the change is sent on the channel of the level session, where the services of the session that follow the level hear it, and then to every other recipient, the views
    /// among them (<see cref="LevelSessionChannel"/>). A change that work in the background made is announced on the UI thread, and the caller goes on when everybody heard it.
    /// <see cref="LevelDocumentNotices"/> has a method for each change.
    /// </summary>
    /// <typeparam name="TChange">
    /// The type of the message, a change of the level (<see cref="ILevelChange"/>) such as <see cref="RoomGeometryChangedMessage"/> or <see cref="ObjectChangedMessage"/>; the
    /// messenger delivers it to the recipients of that exact type.
    /// </typeparam>
    /// <param name="change">The message of the change.</param>
    void Announce<TChange>(TChange change) where TChange : class, ILevelChange;

    /// <summary>
    /// Announces that what the program shows about the file of the level is read again (<see cref="LevelFileNameChangedMessage"/>). It is no change of the level, so it does not mark
    /// the level as changed.
    /// </summary>
    void AnnounceFileName();

    /// <summary>
    /// Applies new settings to the level. It sends <see cref="LevelSettingsAppliedMessage"/> with what the new settings changed, then announces each changed part by itself: the
    /// objects that lost their model, the imported geometry, the textures, the wads, the sound catalogs, the animated textures, the merged statics, the file name and the game
    /// version. Another quality of the lights updates the lighting of the rooms when the light preview is of high quality. Then the level is marked as changed, and
    /// <see cref="LevelSettingsReplacedMessage"/> comes last, when the level has another settings object now.
    /// </summary>
    /// <param name="newSettings">The settings; the level takes over the entries of its lists that the new settings share with the old ones.</param>
    void UpdateLevelSettings(LevelSettings newSettings);
}
