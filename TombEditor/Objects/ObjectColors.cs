#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Objects;

/// <summary>Colors objects of the level.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="lighting">Lights the rooms of changed lights again.</param>
/// <param name="viewport">Hides the frame of the selection while the user tries out colors.</param>
/// <param name="picker">Asks the user for a color.</param>
public sealed class ObjectColors(ILevelDocument document, EditorUndoManager history, ILevelLighting lighting, IViewportService viewport, IColorPickerService picker)
{
    /// <summary>Gives an object a color, without an undo step.</summary>
    /// <param name="instance">The object. A group gives the color to each of its objects that can have one.</param>
    /// <param name="color">The color, where 1 is the color of the texture.</param>
    public void Apply(IColorable instance, Vector3 color)
    {
        instance.Color = color;
        TellColored(instance);
    }

    /// <summary>Asks for the color of an object. The object shows each color that the user tries out, without the frame of the selection.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="whenClosed">Gets the color that was picked, or the one that the object had, as the picker shows it: half as bright as the object stores it.</param>
    /// <param name="recordUndo">Whether a color that was picked is an undo step. The window of an object records the color with everything else that it changes.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Pick(IColorable instance, Action<Vector3>? whenClosed = null, bool recordUndo = true)
    {
        List<(IColorable Instance, Vector3 Color)> before = instance is ObjectGroup group
            ? [.. group.OfType<IColorable>().Select(static member => (member, member.Color))]
            : [(instance, instance.Color)];

        Vector3 shown = instance.Color.ToShownColor();

        viewport.HideSelection(true);

        try
        {
            Vector3? picked = picker.PickColor(shown, color => Apply(instance, color.ToStoredColor()));

            foreach ((IColorable member, Vector3 color) in before)
                member.Color = color;

            if (picked is { } newColor)
            {
                if (recordUndo && instance is PositionBasedObjectInstance positioned)
                    history.PushObjectPropertyChanged(positioned);

                Apply(instance, newColor.ToStoredColor());
            }
            else
            {
                TellColored(instance);
            }

            whenClosed?.Invoke(picked ?? shown);

            return picked is not null;
        }
        finally
        {
            viewport.HideSelection(false);
        }
    }

    private void TellColored(IColorable colored)
    {
        if (colored is not ObjectInstance instance)
            return;

        lighting.UpdateRooms(LitRooms.Of(instance).OfType<Room>());
        document.AnnounceObjectChange(instance, ObjectChangeType.Change);
    }
}
