namespace TombLib.Extensions;

/// <summary>
/// Gives the texts of the extension in the language of the program. They are in the folder <c>Texts</c> of the extension, one file for each language, such as <c>en.json</c> and <c>de.json</c>:
/// <c>{ "open": "Open the folder" }</c>.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>A text that the language does not have comes from <c>en.json</c>.</remarks>
public interface IExtensionTexts
{
    /// <summary>Gets a text.</summary>
    /// <param name="key">The key of the text.</param>
    /// <returns>The text, or the key when no file has it.</returns>
    string this[string key] { get; }

    /// <summary>
    /// Gets a text with values in it.
    /// </summary>
    /// <param name="key">The key of the text, which has the places <c>{0}</c>, <c>{1}</c> and so on.</param>
    /// <param name="values">The values.</param>
    /// <returns>The text.</returns>
    string Format(string key, params object[] values);
}
