#nullable enable

using TombEditor.Lights;
using TombEditor.Objects;
using TombEditor.Selection;
using TombLib.LevelData;

namespace TombEditor.Features.Dialogs;

/// <summary>Opens the color picker for an object of the level in place of its window.</summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="colors">Colors objects.</param>
/// <param name="lights">Changes lights.</param>
internal sealed class ObjectColorPicking(ISelectionService selection, ObjectColors colors, LightEdits lights)
{
    /// <summary>Lets the user pick the color of an object.</summary>
    /// <param name="instance">The object.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Pick(IColorable instance)
        => colors.Pick(instance);

    /// <summary>Lets the user pick the color of the selected light. The color that is edited is the one of the selected light, whichever light the user pointed at.</summary>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool PickOfSelectedLight()
    {
        return selection.Object is LightInstance selected && lights.PickColor(selected);
    }
}
