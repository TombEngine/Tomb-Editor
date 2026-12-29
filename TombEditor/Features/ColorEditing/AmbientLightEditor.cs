#nullable enable

using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.ColorEditing;

/// <summary>Applies live ambient lighting edits while retaining cancel and undo behavior.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="lighting">Lights the room again.</param>
/// <param name="notifications">Shows messages to the user.</param>
internal sealed class AmbientLightEditor(
    LevelSession session,
    ISelectionService selection,
    ILevelDocument document,
    EditorUndoManager history,
    ILevelLighting lighting,
    INotificationService notifications)
{
    /// <summary>Lets the user pick the ambient light of the selected room, which shows each color that the user tries out.</summary>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool EditSelected()
    {
        Room room = selection.Room;
        var originalColor = room.Properties.AmbientLight;
        var undo = new RoomPropertyUndoInstance(history, room);
        var picker = ServiceLocator.ResolveService<IColorPickerService>();
        var selectedColor = picker.PickColor(originalColor.ToShownColor(), color => Apply(room, color.ToStoredColor()));

        if (selectedColor is not { } color)
        {
            Apply(room, originalColor);
            return false;
        }

        LevelSettings settings = session.Level.Settings;

        if (!settings.Engine.Lights.HasColor && (color.X != color.Y || color.Y != color.Z))
            notifications.NotifyOrClear("Only grayscale lighting is possible for this game version.", PopupType.Info);

        var ambientColor = RoomAmbientLight.ForVersion(color.ToStoredColor(), settings.GameVersion);

        history.Push(undo);
        Apply(room, ambientColor);

        return true;
    }

    private void Apply(Room room, Vector3 color)
    {
        room.Properties.AmbientLight = color;
        lighting.UpdateRoom(room);
        document.AnnounceRoomPropertiesChange(room);
    }
}
