#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// The words of the undo bridge: the names of the steps that no command run names, and the messages of a step that is refused. The English words are here, so the bridge works
/// without a language file (the editor of a test has none); the program gives a lookup that answers from the language file of the user (<see cref="Lookup"/>).
/// </summary>
public sealed class LegacyUndoTexts
{
    private static readonly Dictionary<string, string> s_english = new(StringComparer.Ordinal)
    {
        ["StepEdit"] = "Edit",
        ["StepGeometry"] = "Change geometry",
        ["StepRoomProperties"] = "Change room properties",
        ["StepRooms"] = "Change rooms",
        ["StepObjects"] = "Change objects",
        ["StepSettings"] = "Change level settings",
        ["UndoIgnored"] = "Level state changed. Undo action ignored.",
        ["RedoIgnored"] = "Level state changed. Redo action ignored.",
        ["Blocked"] = "Undo and redo are unavailable right now.",
        ["EditUndo"] = "Undo",
        ["EditRedo"] = "Redo",
        ["EditUndoDescription"] = "Undoes the newest step of the undo list, whoever made it: a step of the user is undone as well as a step of an agent. Answers how it ended (applied, refused with the reason, or nothing to apply), the name of the step and who made it (user or agent).",
        ["EditRedoDescription"] = "Redoes the newest undone step, whoever made it: a step of the user is redone as well as a step of an agent. Answers how it ended (applied, refused with the reason, or nothing to apply), the name of the step and who made it (user or agent).",
        ["EditUndoNext"] = "Undo {0}",
        ["EditRedoNext"] = "Redo {0}",
        ["NothingToUndo"] = "There is nothing to undo.",
        ["NothingToRedo"] = "There is nothing to redo.",
        ["NoEditor"] = "No level is open.",
        ["Cleared"] = "the undo list was cleared",
        ["RunOpen"] = "Undo and redo are unavailable while a command is running.",
        ["CounterFailed"] = "The step was removed from the undo history because it cannot be played back: {0}",
        ["CheckFailed"] = "The step was removed from the undo history because it could not be checked against the level: {0}",
        ["HistoryEnded"] = "The undo history was cleared because a step could not be played back: {0}",
        ["AgentStep"] = "Agent: {0}",
        ["AgentUndo"] = "Undo agent steps",
        ["AgentUndoDescription"] = "Takes back your own newest undo steps, newest first, and never a step of the user: each step records who made it, and the undo stops at the first step that is not yours. When the newest step is the user's, nothing is undone and the command refuses; ask the user, who can undo it with Undo. Every edit of yours outside a batch is one step named \"Agent: \" and the title of its command; a run_batch is one step named \"Agent: \" and the title of the batch, which holds every edit of the batch and which this command takes back as one step. This command, edit.undo and edit.redo cannot be in a batch: a batch that holds one of them is refused and changes nothing. Answers the steps that were undone, why it stopped early, how many of your steps are left on top of the undo list, and the step that an undo would take back now.",
        ["AgentUndoNotByAgent"] = "The next step is not yours: {0}. Only the user can undo it.",
        ["BatchRunOpen"] = "Another command is still running, so a command of the batch cannot start now.",
        ["BatchHistoryMoved"] = "Another change reached the undo list after \"{0}\" began, so taking it back would undo over that change. It stays as one step to undo.",
        ["BatchObsolete"] = "Level state changed, so \"{0}\" cannot be taken back. It stays as one step to undo.",
        ["BatchPartlyTakenBack"] = "Level state changed, so only part of \"{0}\" was taken back. The rest stays in the level with no step to undo."
    };

    /// <summary>
    /// Gets the English words by their keys, which the language file of the editor holds under <c>TombEditor.Undo</c> as well.
    /// </summary>
    public static IReadOnlyDictionary<string, string> English => s_english;

    /// <summary>
    /// Gets or sets the lookup that answers a key from the language of the user, or <see langword="null"/> for the English words. A lookup that has no words for a key answers
    /// <see langword="null"/> or an empty text, and the English words stand in.
    /// </summary>
    public Func<string, string?>? Lookup { get; set; }

    /// <summary>
    /// Gets the words of a key.
    /// </summary>
    /// <param name="key">The key, one of <see cref="English"/>.</param>
    /// <returns>The words.</returns>
    public string Get(string key)
        => Lookup?.Invoke(key) is { Length: > 0 } text ? text : s_english[key];

    /// <summary>
    /// Gets the words of a key with the arguments put in.
    /// </summary>
    /// <param name="key">The key, one of <see cref="English"/>.</param>
    /// <param name="arguments">The arguments of the format.</param>
    /// <returns>The words.</returns>
    public string Format(string key, params object[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);

    /// <summary>
    /// Names a step that no command run named, by what its first instance changes (a stroke of the mouse, a dialog, a panel).
    /// </summary>
    /// <param name="instances">The instances of the step.</param>
    /// <returns>The name, such as "Change geometry".</returns>
    public string Describe(IReadOnlyList<UndoRedoInstance> instances)
    {
        if (instances.Count == 0)
            return Get("StepEdit");

        return Get(instances[0] switch
        {
            GeometryUndoInstance => "StepGeometry",
            RoomPropertyUndoInstance or RoomNameUndoInstance or AlternateGroupUndoInstance or PortalPropertyUndoInstance => "StepRoomProperties",
            AddRoomUndoInstance or AddAdjoiningRoomUndoInstance or MoveRoomsUndoInstance or RoomStructureUndoInstance => "StepRooms",
            AddSectorBasedObjectUndoInstance or AddRemoveObjectUndoInstance or TransformObjectUndoInstance or ChangeObjectPropertyUndoInstance
                or AddRemoveGhostBlockUndoInstance or TransformGhostBlockUndoInstance or ObjectsDeletionUndoInstance or ObjectStateUndoInstance or EditorUndoRedoBatch => "StepObjects",
            LevelSettingsUndoInstance or PaletteUndoInstance or EventSetsUndoInstance or LuaNamesUndoInstance => "StepSettings",
            _ => "StepEdit"
        });
    }
}
