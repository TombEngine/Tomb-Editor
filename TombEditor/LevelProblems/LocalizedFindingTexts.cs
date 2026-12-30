#nullable enable

using TombLib.LevelData.Analysis;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.LevelProblems;

/// <summary>Writes the texts of the level checks in the language of the user (<see cref="FindingTextLocalization"/>).</summary>
/// <param name="localization">The texts of the program, or <see langword="null"/> to write them in English.</param>
internal sealed class LocalizedFindingTexts(ILocalizationService? localization = null) : IFindingTexts
{
    /// <inheritdoc/>
    public string Write(FindingText text)
        => localization is null ? text.ToString() : text.ToString(localization);
}
