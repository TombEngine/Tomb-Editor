#nullable enable

using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.ColorEditing;

/// <summary>Applies live ambient lighting edits while retaining cancel and undo behavior.</summary>
internal static class AmbientLightEditor
{
    public static void Edit(Editor editor)
    {
        var room = editor.SelectedRoom;
        var originalColor = room.Properties.AmbientLight;
        var undo = new RoomPropertyUndoInstance(editor.UndoManager, room);
        var picker = ServiceLocator.ResolveService<IColorPickerService>();
        var selectedColor = picker.PickColor(originalColor * 0.5f, color => Apply(editor, room, color * 2.0f));

        if (selectedColor is not { } color)
        {
            Apply(editor, room, originalColor);
            return;
        }

        LevelSettings settings = editor.Level.Settings;

        if (!settings.Engine.Lights.HasColor && (color.X != color.Y || color.Y != color.Z))
            editor.SendMessage("Only grayscale lighting is possible for this game version.", PopupType.Info);

        var ambientColor = RoomAmbientLight.ForVersion(color * 2.0f, settings.GameVersion);

        editor.UndoManager.Push(undo);
        Apply(editor, room, ambientColor);
    }

    private static void Apply(Editor editor, Room room, Vector3 color)
    {
        room.Properties.AmbientLight = color;
        editor.UpdateRoomLighting(room);
        editor.RoomPropertiesChange(room);
    }
}
