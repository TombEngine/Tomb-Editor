#nullable enable

using System;

namespace TombEditor.Composition;

/// <summary>
/// Holds the editor for one level session, for the registrations of the classes that still take the editor by constructor (<see cref="EditorSlotRegistrations"/>). The editor
/// binds itself when it takes the session.
/// </summary>
/// <remarks>
/// The editor itself is not registered in the container: a service that the container made from a factory would be disposed with the scope, and the editor with its first level. The slot
/// hands it over without that. A class that takes its services by constructor needs no slot, so its uses only become fewer (<c>AmbientAccessRatchetTests</c>), and it goes with the editor.
/// </remarks>
internal sealed class EditorSlot
{
    private Editor? _editor;

    /// <summary>Gets the editor of the session.</summary>
    /// <exception cref="InvalidOperationException">No editor has taken the session.</exception>
    public Editor Editor
        => _editor ?? throw new InvalidOperationException("No editor has taken the level session, so a class that still takes the editor cannot be made.");

    /// <summary>Binds the editor of the session, unless another editor bound itself first.</summary>
    /// <param name="editor">The editor.</param>
    public void Bind(Editor editor)
        => _editor ??= editor;
}
