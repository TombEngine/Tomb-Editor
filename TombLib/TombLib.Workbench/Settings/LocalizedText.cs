namespace TombLib.Workbench.Settings;

/// <summary>
/// A text that the user sees, as a key into the string table of the application plus the English text that stands in until a table has it.
/// </summary>
/// <remarks>
/// The neutral workbench has no localization service (it lives in <c>TombLib.WPF</c>); the Options window resolves <see cref="Key"/> through the
/// application's service and shows <see cref="English"/> when the key is missing.
/// </remarks>
/// <param name="Key">The key of the text in the string table, for example <c>~TombIDE.Settings.editor.fontSize.Title</c>.</param>
/// <param name="English">The English text.</param>
public readonly record struct LocalizedText(string Key, string English)
{
    /// <summary>
    /// Returns the English text.
    /// </summary>
    /// <returns>The English text.</returns>
    public override string ToString()
        => English;
}
