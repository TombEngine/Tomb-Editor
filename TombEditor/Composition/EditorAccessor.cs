#nullable enable

using System;

namespace TombEditor.Composition;

/// <summary>
/// Gives the services of the container the editor, which does not exist when the container is built: the program builds the container before the single-instance
/// check and creates the <see cref="Editor"/> after it (and batch mode and a second instance never need the host).
/// </summary>
/// <remarks>
/// The editor is read when a service asks for it, never at registration, so a registration costs nothing until the editor is used. By default the editor is
/// <see cref="Editor.Instance"/>, which its constructor sets; a test gives the editor it owns.
/// </remarks>
public sealed class EditorAccessor
{
    private readonly Func<Editor?> _getEditor;

    /// <summary>
    /// Initializes a new instance of the <see cref="EditorAccessor"/> class over <see cref="Editor.Instance"/>.
    /// </summary>
    public EditorAccessor()
        : this(static () => Editor.Instance) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="EditorAccessor"/> class over a source of the editor.
    /// </summary>
    /// <param name="getEditor">Returns the editor, or <see langword="null"/> while there is none.</param>
    public EditorAccessor(Func<Editor?> getEditor)
        => _getEditor = getEditor;

    /// <summary>Gets a value that tells whether the editor exists.</summary>
    public bool IsAvailable
        => _getEditor() is not null;

    /// <summary>Gets the editor.</summary>
    /// <exception cref="InvalidOperationException">The editor has not been created yet.</exception>
    public Editor Current
        => _getEditor() ?? throw new InvalidOperationException("The editor has not been created yet.");
}
