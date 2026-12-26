#nullable enable

using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The cores that make objects as the commands and the clicks run them for the user: what they place is selected.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="placing">Places objects.</param>
/// <param name="ghostBlocks">Places ghost blocks.</param>
/// <param name="transforms">Moves and turns objects.</param>
public sealed class UserObjectServices(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ISelectionService selection,
    ObjectPlacing placing,
    GhostBlockPlacing ghostBlocks,
    ObjectTransforms transforms)
    : ObjectServices(session, history, document, selection, placing, ghostBlocks, transforms, selectResults: true);
