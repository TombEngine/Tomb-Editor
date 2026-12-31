using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Sessions;

namespace TombEditor.Selection;

/// <summary>
/// Announces that the object that was selected in the previous level is not selected in the new one. The selected rooms are announced later, when the level was opened
/// (<see cref="Documents.ILevelOpener"/>): the views need the list of the rooms of the new level first.
/// </summary>
/// <param name="messenger">The messenger of the program.</param>
public sealed class SelectionHandover(IMessenger messenger) : ILevelSessionHandover
{
    /// <inheritdoc/>
    public void Announce(LevelSession previous, LevelSession current)
    {
        var before = previous.Services.GetRequiredService<ISelectionService>();
        var now = current.Services.GetRequiredService<ISelectionService>();

        if (!ReferenceEquals(before.Object, now.Object))
            messenger.Send(new ObjectSelectionChangedMessage(before.Object, now.Object));
    }
}
