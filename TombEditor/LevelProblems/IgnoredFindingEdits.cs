#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;

namespace TombEditor.LevelProblems;

/// <summary>What the user does with the messages of the level checks that the level does not have to hear about: ignore them, write why, and stop ignoring them. Each call is one undo step.</summary>
/// <remarks>A message is ignored by its id, and with it every problem of the level or of the room that has it. A call that changes nothing makes no step and leaves the level unchanged.</remarks>
/// <param name="session">The session of the level.</param>
/// <param name="problems">The problems of the level.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class IgnoredFindingEdits(LevelSession session, ILevelProblemList problems, EditorUndoManager history)
{
    /// <summary>Tells whether a problem can be ignored: its text has an id, and it is not ignored yet.</summary>
    /// <param name="finding">The problem.</param>
    /// <param name="inRoom">Whether to ignore it in its rooms only, which must be in the level then.</param>
    /// <returns><see langword="true"/> when <see cref="Ignore"/> takes it.</returns>
    public bool CanIgnore(LevelFinding finding, bool inRoom)
        => finding.Id is not null && problems.FindIgnored(finding) is null && (!inRoom || AreInLevel(finding));

    /// <summary>Finds the note that the rooms of problems have already. A problem that was ignored in its rooms is listed again when it reaches another room.</summary>
    /// <param name="findings">The problems.</param>
    /// <returns>The note, or an empty text when there is none or more than one.</returns>
    public string FindNoteInRooms(IEnumerable<LevelFinding> findings)
    {
        string[] notes =
        [
            .. findings.Where(finding => CanIgnore(finding, inRoom: true))
                .SelectMany(static finding => finding.Rooms.Select(room => room.IgnoredFindings.GetValueOrDefault(finding.Id!, string.Empty)))
                .Where(static note => note.Length > 0).Distinct()
        ];

        return notes.Length == 1 ? notes[0] : string.Empty;
    }

    /// <summary>Ignores the messages of problems. The ones that cannot be ignored are left out (<see cref="CanIgnore"/>).</summary>
    /// <param name="findings">The problems.</param>
    /// <param name="inRoom">Whether to ignore each in its rooms only, or else in the whole level.</param>
    /// <param name="note">Why, or an empty text for no note. It is put on one line of at most <see cref="IgnoredFindings.MaxNoteLength"/> characters.</param>
    /// <param name="shownNote">The note that the user was shown before (<see cref="FindNoteInRooms"/>). When <paramref name="note"/> is still the same, a room that has a note keeps its own.</param>
    public void Ignore(IEnumerable<LevelFinding> findings, bool inRoom, string note, string shownNote = "")
    {
        string line = Clean(note);
        var draft = new Draft(session.Level);

        foreach (LevelFinding finding in findings.Where(finding => CanIgnore(finding, inRoom)))
            draft.Set(PlacesOf(finding, inRoom), finding.Id!, line, keepsNote: note == shownNote);

        Apply(draft);
    }

    /// <summary>Writes another note for ignored messages, each where it is ignored: in the level, or in the rooms of the problem that are still in the level.</summary>
    /// <param name="findings">The problems; one that is not ignored is left out, and so is one that has this note already, also when it is a longer one of a newer version.</param>
    /// <param name="note">Why they are ignored, or an empty text for no note. It is put on one line of at most <see cref="IgnoredFindings.MaxNoteLength"/> characters.</param>
    public void SetNote(IEnumerable<LevelFinding> findings, string note)
    {
        string line = Clean(note);
        var draft = new Draft(session.Level);

        foreach (LevelFinding finding in findings)
        {
            if (problems.FindIgnored(finding) is { } ignored && ignored.Note != note)
                draft.Set(PlacesOf(finding, ignored.InRoom), finding.Id!, line, keepsNote: false);
        }

        Apply(draft);
    }

    /// <summary>Stops ignoring messages, in the whole level and in the rooms of the problems, so that the problems are listed again.</summary>
    /// <param name="findings">The problems; one that is not ignored is left out.</param>
    public void StopIgnoring(IEnumerable<LevelFinding> findings)
    {
        var draft = new Draft(session.Level);

        foreach (LevelFinding finding in findings)
        {
            if (finding.Id is not { } id)
                continue;

            draft.Remove(null, id);

            foreach (Room room in finding.Rooms.Where(IsInLevel))
                draft.Remove(room, id);
        }

        Apply(draft);
    }

    private static string Clean(string note)
        => SingleLineText.Fit(note.Trim(), IgnoredFindings.MaxNoteLength);

    // The level itself has no room.
    private IEnumerable<Room?> PlacesOf(LevelFinding finding, bool inRoom)
        => inRoom ? finding.Rooms.Where(IsInLevel) : [null];

    private bool AreInLevel(LevelFinding finding)
        => finding.Room is not null && finding.Rooms.All(IsInLevel);

    private bool IsInLevel(Room room)
        => Array.IndexOf(session.Level.Rooms, room) >= 0;

    private void Apply(Draft draft)
    {
        if (!draft.IsChanged)
            return;

        IgnoredFindingsState change = draft.ToState();

        history.Push(new IgnoredFindingsUndoInstance(history, problems, change));
        problems.SetIgnored(change);
    }

    // What is ignored after a call. The lists cannot be changed, so an edit that changes nothing gives the same one.
    private sealed class Draft(Level level)
    {
        private readonly Dictionary<Room, ImmutableSortedDictionary<string, string>> _rooms = [];

        private ImmutableSortedDictionary<string, string> _level = level.Settings.IgnoredFindings;

        public bool IsChanged => _rooms.Count > 0 || _level != level.Settings.IgnoredFindings;

        public void Set(IEnumerable<Room?> places, string id, string note, bool keepsNote)
        {
            foreach (Room? room in places)
            {
                if (!keepsNote || ListOf(room).GetValueOrDefault(id, string.Empty).Length == 0)
                    Replace(room, ListOf(room).SetItem(id, note));
            }
        }

        public void Remove(Room? room, string id)
            => Replace(room, ListOf(room).Remove(id));

        public IgnoredFindingsState ToState()
            => new(_level, _rooms);

        private ImmutableSortedDictionary<string, string> ListOf(Room? room)
            => room is null ? _level : _rooms.GetValueOrDefault(room, room.IgnoredFindings);

        private void Replace(Room? room, ImmutableSortedDictionary<string, string> list)
        {
            if (room is null)
                _level = list;
            else if (list != ListOf(room))
                _rooms[room] = list;
        }
    }
}
