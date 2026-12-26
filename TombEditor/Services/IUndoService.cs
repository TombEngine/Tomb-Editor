#nullable enable

namespace TombEditor.Services;

/// <summary>
/// The undo history that the commands push their steps to: the one of the current level session, which ends with its level.
/// </summary>
public interface IUndoService
{
    /// <summary>Gets the undo history of the current level.</summary>
    EditorUndoManager UndoManager { get; }
}
