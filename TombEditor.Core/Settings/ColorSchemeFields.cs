using System;
using System.Numerics;
using System.Reflection;
using TombLib.Rendering;

namespace TombEditor.Settings;

/// <summary>
/// Reads and writes a color of a <see cref="ColorScheme"/> by the name of its field, which is how <see cref="ThemeSettings.ViewColors"/> names them.
/// </summary>
internal static class ColorSchemeFields
{
    /// <summary>
    /// Gets a color.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    /// <param name="fieldName">The name of a <see cref="Vector4"/> field of the scheme.</param>
    /// <returns>The color.</returns>
    public static Vector4 Get(ColorScheme scheme, string fieldName)
        => Field(fieldName).GetValue(scheme) is Vector4 color ? color : Vector4.Zero;

    /// <summary>
    /// Sets a color.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    /// <param name="fieldName">The name of a <see cref="Vector4"/> field of the scheme.</param>
    /// <param name="color">The color.</param>
    public static void Set(ColorScheme scheme, string fieldName, Vector4 color)
        => Field(fieldName).SetValue(scheme, color);

    /// <summary>
    /// Copies a scheme: its colors and its custom colors.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    /// <returns>The copy, which shares nothing with <paramref name="scheme"/>.</returns>
    public static ColorScheme Copy(ColorScheme scheme)
    {
        var copy = new ColorScheme();

        foreach (FieldInfo field in typeof(ColorScheme).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.FieldType == typeof(Vector4))
                field.SetValue(copy, field.GetValue(scheme));
        }

        copy.CustomColors = scheme.CustomColors is null ? new Vector4[16] : (Vector4[])scheme.CustomColors.Clone();

        return copy;
    }

    private static FieldInfo Field(string fieldName)
    {
        FieldInfo? field = typeof(ColorScheme).GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);

        return field is not null && field.FieldType == typeof(Vector4) ? field : throw new ArgumentException("The color scheme has no color named " + fieldName + ".", nameof(fieldName));
    }
}
