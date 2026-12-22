using System;
using System.Collections.Generic;
using System.Globalization;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// Declares the settings of Tomb Editor alike: the text keys under <c>~TombEditor.Settings</c>, the range of a number and the validation that goes with it.
/// </summary>
/// <remarks>
/// The range of a number is what the Options window offers; the validation takes every value that the editor can work with, which can be wider (a speed that
/// a user typed into the old configuration file stays valid even above the range of the window). A value that the validation refuses is ignored, and the default
/// applies.
/// </remarks>
internal static class SettingFactory
{
    /// <summary>
    /// Makes the title of a setting.
    /// </summary>
    /// <param name="id">The id of the setting.</param>
    /// <param name="english">The English text.</param>
    /// <returns>The text.</returns>
    public static LocalizedText Title(string id, string english)
        => new("~TombEditor.Settings." + id + ".Title", english);

    /// <summary>
    /// Makes the description of a setting.
    /// </summary>
    /// <param name="id">The id of the setting.</param>
    /// <param name="english">The English text.</param>
    /// <returns>The text.</returns>
    public static LocalizedText Description(string id, string english)
        => new("~TombEditor.Settings." + id + ".Description", english);

    /// <summary>
    /// Declares a switch.
    /// </summary>
    public static SettingDescriptor<bool> Flag(string id, string category, bool defaultValue, string title, string description)
        => new(id, category, defaultValue, Title(id, title), Description(id, description));

    /// <summary>
    /// Declares a whole number with a range.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="category">The page and group.</param>
    /// <param name="defaultValue">The default.</param>
    /// <param name="minimum">The smallest value that the editor works with, which is also the smallest value of the control.</param>
    /// <param name="maximum">The largest value of the control.</param>
    /// <param name="title">The English title.</param>
    /// <param name="description">The English description.</param>
    /// <param name="validMaximum">The largest value that the editor works with, or <see langword="null"/> for <paramref name="maximum"/>.</param>
    /// <returns>The declaration.</returns>
    public static SettingDescriptor<int> Whole(string id, string category, int defaultValue, int minimum, int maximum, string title, string description, int? validMaximum = null)
    {
        int highest = validMaximum ?? maximum;

        return new(id, category, defaultValue, Title(id, title), Description(id, description), SettingScopes.User, new SettingEditorHint.Range(minimum, maximum),
            value => value >= minimum && value <= highest ? null : string.Format(CultureInfo.InvariantCulture, "The value is between {0} and {1}.", minimum, highest));
    }

    /// <summary>
    /// Declares a number with a fraction and a range.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="category">The page and group.</param>
    /// <param name="defaultValue">The default.</param>
    /// <param name="minimum">The smallest value of the control.</param>
    /// <param name="maximum">The largest value of the control.</param>
    /// <param name="step">The step of the control.</param>
    /// <param name="title">The English title.</param>
    /// <param name="description">The English description.</param>
    /// <param name="validMinimum">The smallest value that the editor works with, or <see langword="null"/> for <paramref name="minimum"/>.</param>
    /// <param name="validMaximum">The largest value that the editor works with, or <see langword="null"/> for no limit.</param>
    /// <returns>The declaration.</returns>
    public static SettingDescriptor<float> Real(
        string id,
        string category,
        float defaultValue,
        double minimum,
        double maximum,
        double step,
        string title,
        string description,
        float? validMinimum = null,
        float? validMaximum = null)
    {
        float lowest = validMinimum ?? (float)minimum;
        float highest = validMaximum ?? float.MaxValue;

        return new(id, category, defaultValue, Title(id, title), Description(id, description), SettingScopes.User, new SettingEditorHint.Range(minimum, maximum, step),
            value => float.IsFinite(value) && value >= lowest && value <= highest
                ? null
                : string.Format(CultureInfo.InvariantCulture, "The value is a number between {0} and {1}.", lowest, highest));
    }

    /// <summary>
    /// Declares a text.
    /// </summary>
    public static SettingDescriptor<string> Text(string id, string category, string defaultValue, string title, string description, SettingEditorHint? editor = null, Func<string, string?>? validate = null)
        => new(id, category, defaultValue, Title(id, title), Description(id, description), SettingScopes.User, editor, validate);

    /// <summary>
    /// Declares a choice of the values of an enum; a number that names no value is refused.
    /// </summary>
    public static SettingDescriptor<TEnum> Choice<TEnum>(string id, string category, TEnum defaultValue, string title, string description)
        where TEnum : struct, Enum
        => new(id, category, defaultValue, Title(id, title), Description(id, description), SettingScopes.User, null,
            static value => Enum.IsDefined(value) ? null : "The value names no choice.");

    /// <summary>
    /// Declares a color of the view, stored as <c>#RRGGBB</c> (or <c>#RRGGBBAA</c> when it is not opaque).
    /// </summary>
    public static SettingDescriptor<string> Color(string id, string category, string defaultValue, string title, string description)
        => new(id, category, defaultValue, Title(id, title), Description(id, description), SettingScopes.User, new SettingEditorHint.Color(),
            static value => ColorText.TryParse(value, out _) ? null : "The color is written as #RRGGBB or #RRGGBBAA.");

    /// <summary>
    /// Declares a value that the editor keeps for itself (the page <c>State</c>, which the Options window does not show).
    /// </summary>
    public static SettingDescriptor<T> State<T>(string id, string category, T defaultValue, string title, string description, Func<T, string?>? validate = null)
        => new(id, category, defaultValue, Title(id, title), Description(id, description), SettingScopes.User, null, validate);

    /// <summary>
    /// Refuses a list that holds a <see langword="null"/> entry, which a hand edit can write.
    /// </summary>
    /// <typeparam name="T">The type of the entries.</typeparam>
    /// <param name="list">The list.</param>
    /// <returns>The reason, or <see langword="null"/> when the list is fine.</returns>
    public static string? NoNullEntry<T>(IReadOnlyList<T> list)
    {
        foreach (T entry in list)
        {
            if (entry is null)
                return "The list has an empty entry.";
        }

        return null;
    }
}
