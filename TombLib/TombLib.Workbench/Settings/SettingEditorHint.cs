using System.Collections.Generic;

namespace TombLib.Workbench.Settings;

/// <summary>
/// Tells the generated Options window which control suits a setting beyond its value type (plan T43).
/// </summary>
public abstract record SettingEditorHint
{
    /// <summary>
    /// A number in a range, shown as a slider or a numeric box.
    /// </summary>
    /// <param name="Minimum">The smallest value.</param>
    /// <param name="Maximum">The largest value.</param>
    /// <param name="Step">The step of the control.</param>
    public sealed record Range(double Minimum, double Maximum, double Step = 1.0) : SettingEditorHint;

    /// <summary>
    /// One of a fixed set of values, shown as a drop-down; the value is the text of the chosen entry.
    /// </summary>
    /// <param name="Values">The values, in the order of the list; they are what the files store.</param>
    /// <param name="Labels">
    /// The texts that the drop-down shows for the values, in the same order, or <see langword="null"/> to show the values themselves.
    /// </param>
    public sealed record Choice(IReadOnlyList<string> Values, IReadOnlyList<LocalizedText>? Labels = null) : SettingEditorHint;

    /// <summary>
    /// A font family name.
    /// </summary>
    public sealed record Font : SettingEditorHint;

    /// <summary>
    /// A color, stored as text such as <c>#RRGGBB</c>.
    /// </summary>
    public sealed record Color : SettingEditorHint;

    /// <summary>
    /// A path of a file or folder.
    /// </summary>
    /// <param name="IsFolder"><see langword="true"/> for a folder, <see langword="false"/> for a file.</param>
    /// <param name="Filter">The file filter of the picker, or <see langword="null"/> for any file.</param>
    public sealed record Path(bool IsFolder, string? Filter = null) : SettingEditorHint;
}
