#nullable enable

using System;
using TombEditor.Services;

namespace TombEditor.Composition;

/// <summary>
/// Holds the change notices of the editor for one level session (<see cref="IEditorChanges"/>: the events that tell the views what changed, and the lighting of rooms), so that
/// the services of the session that announce what they restored (the undo history) can take them by constructor. The editor fills it when it takes the session, before it
/// resolves any of those services.
/// </summary>
/// <remarks>
/// The editor raises the notices, and it is not registered in the container: a service that the container made from a factory would be disposed with the scope, and the editor
/// with it. The slot hands it over without that.
/// </remarks>
public sealed class EditorChangesSlot
{
    private IEditorChanges? _changes;

    /// <summary>Gets the change notices of the session.</summary>
    /// <exception cref="InvalidOperationException">No editor has taken the session yet.</exception>
    public IEditorChanges Changes
        => _changes ?? throw new InvalidOperationException("No editor has taken the level session yet: the change notices of a session are bound by the editor that opened it.");

    /// <summary>Binds the change notices of the session, unless another editor bound its own first.</summary>
    /// <param name="changes">The change notices.</param>
    internal void Bind(IEditorChanges changes)
        => _changes ??= changes;
}
