#nullable enable

namespace TombLib.LevelData.Analysis;

/// <summary>A text that a check of the level can say, in English and with a key by which a program finds it in the language of the user.</summary>
/// <param name="Key">The key of the text, unique among all of them, such as <c>Lara.None</c>.</param>
/// <param name="English">The text, a composite format string (<see cref="string.Format(string, object[])"/>).</param>
/// <remarks>
/// Each one is a static field of the class that says it. The English file of the localization has the same text under the same key, which a test holds them to.
/// </remarks>
public sealed record FindingFormat(string Key, string English)
{
    /// <summary>Gets the text without a translation, for one that takes no values.</summary>
    /// <param name="format">The format.</param>
    public static implicit operator FindingText(FindingFormat format)
        => format.With();

    /// <summary>Fills in the values of the text.</summary>
    /// <param name="arguments">The values. A <see cref="FindingText"/> among them is translated with this one; what can change later is written out now.</param>
    /// <returns>The text.</returns>
    public FindingText With(params object[] arguments)
        => FindingText.Of(this, arguments);
}
