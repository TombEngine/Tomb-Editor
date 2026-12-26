using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Linq;
using TombEditor.Sessions;

namespace TombEditor.Picks;

/// <summary>
/// Announces that what was picked in the previous level (the chosen items, the texture and the bookmark) is not picked in the new one.
/// </summary>
/// <param name="messenger">The messenger of the program.</param>
public sealed class PicksHandover(IMessenger messenger) : ILevelSessionHandover
{
    /// <inheritdoc/>
    public void Announce(LevelSession previous, LevelSession current)
    {
        var before = previous.Services.GetRequiredService<IPickService>();
        var now = current.Services.GetRequiredService<IPickService>();

        if (!before.ChosenItems.SequenceEqual(now.ChosenItems))
            messenger.Send(new ChosenItemsChangedMessage(before.ChosenItems, now.ChosenItems));

        if (before.Texture != now.Texture)
            messenger.Send(new SelectedTextureChangedMessage(before.Texture, now.Texture));

        if (!ReferenceEquals(before.Bookmark, now.Bookmark))
            messenger.Send(new BookmarkChangedMessage(before.Bookmark, now.Bookmark));
    }
}
