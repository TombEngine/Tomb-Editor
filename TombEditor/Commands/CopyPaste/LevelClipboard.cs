#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.CopyPaste;

/// <summary>Takes copies of what is selected in the open level, and brings objects and rooms that were copied, maybe in another window, into it.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">What the user picked: the sequence that the flyby timeline shows.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="navigation">Selects rooms.</param>
/// <param name="text">The texts of the program, or <see langword="null"/> for the texts of a language service of its own.</param>
internal sealed class LevelClipboard(
    LevelSession session,
    ISelectionService selection,
    IPickService picks,
    EditorUndoManager history,
    ILevelDocument document,
    RoomNavigation navigation,
    ILocalizationService? text = null)
{
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Takes a copy of an object.</summary>
    /// <param name="instance">The object, or a group.</param>
    /// <returns>The copy.</returns>
    public ObjectClipboardData Copy(ObjectInstance instance)
        => new(session.Level, instance);

    /// <summary>Takes a copy of the selected rooms, which is held in their middle.</summary>
    /// <returns>The copy.</returns>
    public RoomClipboardData CopyRooms()
        => new(session.Level, selection.Rooms);

    /// <summary>Takes a copy of the selected rooms.</summary>
    /// <param name="position">The place on the map where the copy is held, in sectors.</param>
    /// <returns>The copy.</returns>
    public RoomClipboardData CopyRooms(Vector2 position)
        => new(session.Level, selection.Rooms, position);

    /// <summary>
    /// Makes the object of a copy, or a group when it holds several, and takes the imported geometry and the event sets that it needs over into the level. What that changes in the level is an undo
    /// step, so open a step around it and the placement of the object. Flyby cameras join the sequence that the flyby timeline shows, or sequence 0 when it shows none.
    /// </summary>
    /// <param name="data">The copy.</param>
    /// <param name="mergeSettings">Whether the level takes over what the object needs; <see langword="false"/> only looks at what the copy holds.</param>
    /// <returns>The object, which is in no room yet, or <see langword="null"/> when the copy holds none that the game of the level has.</returns>
    public ObjectInstance? MakeObject(ObjectClipboardData data, bool mergeSettings = true)
        => data.MergeGetSingleObject(session.Level, history, picks.FlybySequence ?? 0, mergeSettings);

    /// <summary>Tells the user that <see cref="MakeObject"/> made no object.</summary>
    /// <param name="notifications">Shows the message.</param>
    public static void TellNoObject(INotificationService notifications)
        => notifications.Refuse("The copied object is not supported in current game version.", PopupType.Info);

    /// <summary>Adds the rooms of a copy to the level, as one undo step.</summary>
    /// <param name="data">The copy.</param>
    /// <param name="offset">How far the rooms are moved from where they were copied, in sectors.</param>
    /// <returns>What had to be repaired in rooms that an older version copied, and that rooms of a newer version lost something, or <see langword="null"/>.</returns>
    public string? AddRooms(RoomClipboardData data, VectorInt2 offset)
    {
        string? repair = data.MergeInto(session.Level, history, document, navigation, offset, out bool hasUnknownData);

        if (!hasUnknownData)
            return repair;

        string lost = _text["~TombEditor.Clipboard.NewerRooms"];

        return repair is null ? lost : lost + "\n\n" + repair;
    }

    /// <summary>Adds the rooms of a copy to the level, and shows the user what had to be repaired in them or was lost, as opening their level does.</summary>
    /// <param name="data">The copy.</param>
    /// <param name="owner">The window that the dialog belongs to.</param>
    /// <param name="offset">How far the rooms are moved from where they were copied, in sectors.</param>
    public void PasteRooms(RoomClipboardData data, IWindowOwner? owner, VectorInt2 offset)
    {
        if (AddRooms(data, offset) is { } repair)
            UserDialogs.Show(owner, repair, "Paste rooms", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
