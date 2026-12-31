#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Sessions;

namespace TombEditor.Undo;

/// <summary>
/// Announces the undo history of the new level, which is empty, so the menus and the toolbar no longer offer the steps of the previous one. It is announced for every level that
/// replaces another, as every change of a history is.
/// </summary>
/// <param name="messenger">The messenger of the program.</param>
public sealed class UndoHistoryHandover(IMessenger messenger) : ILevelSessionHandover
{
    /// <inheritdoc/>
    public void Announce(LevelSession previous, LevelSession current)
        => messenger.Send(current.Services.GetRequiredService<EditorUndoManager>().CreateStackMessage());
}
