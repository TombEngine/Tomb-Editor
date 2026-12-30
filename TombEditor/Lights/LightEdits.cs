#nullable enable

using System;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Lights;

/// <summary>Changes the values of a light of the level.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="lighting">Lights the room of a changed light again.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="picker">Asks the user for a color.</param>
public sealed class LightEdits(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ILevelLighting lighting,
    INotificationService notifications,
    IColorPickerService picker)
{
    /// <summary>Gives a light another value. Nothing happens when it has the value already.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="light">The light.</param>
    /// <param name="value">The value.</param>
    /// <param name="has">Tells whether a light has the value.</param>
    /// <param name="set">Gives a light the value.</param>
    /// <param name="recordUndo">Whether the change is an undo step.</param>
    /// <param name="relight">Whether the lighting of the room shows the value.</param>
    public void Set<T>(LightInstance light, T value, Func<LightInstance, T, bool> has, Action<LightInstance, T> set, bool recordUndo = true, bool relight = true)
    {
        if (has(light, value))
            return;

        if (recordUndo)
            history.PushObjectPropertyChanged(light);

        set(light, value);

        if (relight)
            lighting.UpdateRoom(light.Room);

        document.AnnounceObjectChange(light, ObjectChangeType.Change);
    }

    /// <summary>
    /// Asks for the color of a light, which shows each color that the user tries out. Only a color that is picked is an undo step. A fog bulb of an engine that has no color for it is refused with a
    /// message.
    /// </summary>
    /// <param name="light">The light.</param>
    /// <returns><see langword="false"/> when the user cancelled, or when the light has no color.</returns>
    public bool PickColor(LightInstance light)
    {
        if (light.Type == LightType.FogBulb && !session.Level.Settings.Engine.Lights.HasFogBulbColor)
        {
            notifications.Refuse("To edit fog bulb intensity, use 'Intensity' field.", PopupType.Info);
            return false;
        }

        Vector3 before = light.Color;
        var step = new ChangeObjectPropertyUndoInstance(history, light);

        // The picker shows a color half as bright as the light stores it.
        Vector3? picked = picker.PickColor(before.ToShownColor(), tried => SetColor(light, tried.ToStoredColor()));
        Vector3 color = picked?.ToStoredColor() ?? before;

        if (color != before)
            history.Push(step);

        SetColor(light, color);

        return picked is not null;
    }

    private void SetColor(LightInstance light, Vector3 color)
        => Set(light, color, static (each, value) => each.Color == value, static (each, value) => each.Color = value, recordUndo: false);
}
