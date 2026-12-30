#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Lighting;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Features.DockableViews.PalettePanel;

/// <summary>
/// What a click on a color of the palette does in the open level: the color becomes the one that new lights get, and the selected object takes it.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">Takes the color that the user uses.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="colors">Colors the objects.</param>
/// <param name="choices">Stores the palette in the level.</param>
internal sealed class PaletteColorEdits(
    LevelSession session,
    ISelectionService selection,
    IPickService picks,
    EditorUndoManager history,
    ObjectColors colors,
    LevelSettingsChoices choices)
{
    /// <summary>Gets the color of the selected object, in which 2 is the full brightness, or <see langword="null"/> when nothing is selected that has a color.</summary>
    public Vector3? ColorOfSelectedObject => selection.Object is IColorable instance ? instance.Color : null;

    /// <summary>Gets whether the selected object takes a color now.</summary>
    public bool CanColorSelectedObject => selection.Object is { } instance && instance.CanBeColored();

    /// <summary>Uses a color for the next lights.</summary>
    /// <param name="color">The color.</param>
    public void Use(ColorC color)
        => picks.UsePaletteColor(color);

    /// <summary>Starts the undo step for the colors that the selected object gets while the mouse is held.</summary>
    public void BeginUndoStep()
    {
        if (selection.Object is PositionBasedObjectInstance selectedObject && selectedObject is IColorable)
            history.PushObjectPropertyChanged(selectedObject);
    }

    /// <summary>Gives the selected object a color.</summary>
    /// <param name="color">The color, in which 2 is the full brightness.</param>
    public void ColorSelectedObject(Vector3 color)
    {
        if (selection.Object is IColorable instance)
            colors.Apply(instance, color);
    }

    /// <summary>Gets the color that the color picker starts with, in which 1 is the full brightness.</summary>
    /// <param name="paletteColor">The color of the palette, for a selected object that has no color.</param>
    /// <returns>The color.</returns>
    public Vector3 GetPickerStart(Vector3 paletteColor) => selection.Object switch
    {
        LightInstance light => light.Color.ToShownColor(),
        StaticInstance staticInstance => staticInstance.Color.ToShownColor(),
        MoveableInstance moveable when session.Level.Settings.Engine.Objects.HasTintOnEveryMesh => moveable.Color.ToShownColor(),
        _ => paletteColor
    };

    /// <summary>Stores the palette in the level.</summary>
    /// <param name="palette">The colors; the level takes this list.</param>
    public void SetPalette(List<ColorC> palette)
        => choices.SetPalette(palette);
}
