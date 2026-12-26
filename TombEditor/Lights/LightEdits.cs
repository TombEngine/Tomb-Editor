#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Lights;

/// <summary>Changes the values of a light of the level.</summary>
/// <param name="editor">The editor.</param>
public sealed class LightEdits(Editor editor)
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
            editor.UndoManager.PushObjectPropertyChanged(light);

        set(light, value);

        if (relight)
            editor.UpdateRoomLighting(light.Room);

        editor.ObjectChange(light, ObjectChangeType.Change);
    }

    /// <summary>
    /// Asks for the color of a light, which shows each color that the user tries out. Only a color that is picked is an undo step. A fog bulb of an engine that has no color for it is refused with a
    /// message.
    /// </summary>
    /// <param name="light">The light.</param>
    public void PickColor(LightInstance light)
    {
        if (light.Type == LightType.FogBulb && !editor.Level.Settings.Engine.Lights.HasFogBulbColor)
        {
            editor.SendMessage("To edit fog bulb intensity, use 'Intensity' field.", PopupType.Info);
            return;
        }

        Vector3 before = light.Color;
        var step = new ChangeObjectPropertyUndoInstance(editor.UndoManager, light);

        // The picker shows a color half as bright as the light stores it.
        Vector3? picked = ServiceLocator.ResolveService<IColorPickerService>().PickColor(before * 0.5f, tried => SetColor(light, tried * 2.0f));
        Vector3 color = picked * 2.0f ?? before;

        if (color != before)
            editor.UndoManager.Push(step);

        SetColor(light, color);
    }

    private void SetColor(LightInstance light, Vector3 color)
        => Set(light, color, static (each, value) => each.Color == value, static (each, value) => each.Color = value, recordUndo: false);
}
