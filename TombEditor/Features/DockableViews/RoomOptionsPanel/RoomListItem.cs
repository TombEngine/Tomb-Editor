#nullable enable

namespace TombEditor.Features.DockableViews.RoomOptionsPanel;

/// <summary>A slot of the level in the room list. The list can be filtered by a search, so the slot is known from the item and never from its place in the list.</summary>
/// <param name="Slot">The slot of the room.</param>
/// <param name="Text">The slot with the name of its room, or with the text for an empty slot.</param>
public sealed record RoomListItem(int Slot, string Text)
{
    /// <summary>Returns the text, which the list shows and searches.</summary>
    public override string ToString()
        => Text;
}
