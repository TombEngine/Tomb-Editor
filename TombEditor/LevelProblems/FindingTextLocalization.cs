#nullable enable

using TombLib.LevelData.Analysis;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.LevelProblems;

/// <summary>Writes the texts of the level checks in the language of the user.</summary>
internal static class FindingTextLocalization
{
    /// <summary>Writes a text with the translations of the section <c>LevelChecks</c>; what has none stays English.</summary>
    /// <param name="text">The text.</param>
    /// <param name="localization">The texts of the program.</param>
    /// <returns>The text in the language of the user.</returns>
    public static string ToString(this FindingText text, ILocalizationService localization)
        => text.ToString(key => localization.TryGet("~TombEditor.LevelChecks." + key, out string? translation) ? translation : null);
}
