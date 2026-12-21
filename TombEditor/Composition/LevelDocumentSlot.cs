#nullable enable

using System;
using TombEditor.Services;

namespace TombEditor.Composition;

/// <summary>
/// Holds the level document of one level session, so that the services of the session that restore through it (the undo history) can take it by constructor. The editor fills it
/// when it takes the session, before it resolves any of those services.
/// </summary>
/// <remarks>
/// The editor holds the document, which is not registered in the container: a service that the container made from a factory would be disposed with the scope, and the editor
/// with it. The slot hands it over without that.
/// </remarks>
public sealed class LevelDocumentSlot
{
    private ILevelDocument? _document;

    /// <summary>Gets the level document of the session.</summary>
    /// <exception cref="InvalidOperationException">No editor has taken the session yet.</exception>
    public ILevelDocument Document
        => _document ?? throw new InvalidOperationException("No editor has taken the level session yet: the level document of a session is bound by the editor that opened it.");

    /// <summary>Binds the level document of the session, unless another editor bound its own first.</summary>
    /// <param name="document">The level document.</param>
    internal void Bind(ILevelDocument document)
        => _document ??= document;
}
