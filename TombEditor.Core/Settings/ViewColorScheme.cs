using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// Makes the <see cref="ColorScheme"/> that the views draw with from the colors of the view (<see cref="ThemeSettings.ViewColors"/>) and the custom colors of the
/// color picker (<see cref="UiStateSettings.ColorPickerCustomColors"/>).
/// </summary>
public static class ViewColorScheme
{
    /// <summary>
    /// Makes the scheme of the settings as they are now.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>A new scheme, which shares nothing with <see cref="ColorScheme.Default"/>; a color that the settings do not hold as a color keeps its default.</returns>
    public static ColorScheme Read(ISettings settings)
    {
        ColorScheme scheme = ColorSchemeFields.Copy(ColorScheme.Default);

        foreach (ViewColor color in ThemeSettings.ViewColors)
        {
            if (ColorText.TryParse(settings.Get(color.Descriptor), out Vector4 value))
                ColorSchemeFields.Set(scheme, color.FieldName, value);
        }

        scheme.CustomColors = CustomColors(settings.Get(UiStateSettings.ColorPickerCustomColors));

        return scheme;
    }

    /// <summary>
    /// Gets the color of the view that a setting holds.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="descriptor">A color of <see cref="ThemeSettings.ViewColors"/>.</param>
    /// <returns>The color, or the default of the setting when the setting holds no color.</returns>
    public static Vector4 Get(ISettings settings, SettingDescriptor<string> descriptor)
        => ColorText.TryParse(settings.Get(descriptor), out Vector4 color) || ColorText.TryParse(descriptor.Default, out color) ? color : Vector4.Zero;

    /// <summary>
    /// Keeps the custom colors of the color picker.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="slots">The slots; a slot with no color has an alpha of zero.</param>
    /// <returns>The outcome of the write.</returns>
    public static Task<SettingsWriteResult> SaveCustomColors(ISettings settings, IReadOnlyList<Vector4> slots)
        => settings.SetAsync(UiStateSettings.ColorPickerCustomColors, LegacyConfigurationReader.CustomColors([.. slots.Select(LegacyConfigurationReader.CustomColorText)]));

    // Sixteen empty slots stand for the empty list.
    private static Vector4[] CustomColors(IReadOnlyList<string> slots)
        => slots.Count == 0
            ? new Vector4[16]
            : [.. slots.Select(static slot => ColorText.TryParse(slot, out Vector4 color) ? color : Vector4.Zero)];
}
