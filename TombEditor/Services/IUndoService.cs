#nullable enable

namespace TombEditor.Services;

/// <summary>
/// The undo manager that the commands push their steps to. The history bridge of the suite architecture replaces what is behind it.
/// </summary>
public interface IUndoService
{
    /// <summary>Gets the undo manager of the editor.</summary>
    EditorUndoManager UndoManager { get; }
}
