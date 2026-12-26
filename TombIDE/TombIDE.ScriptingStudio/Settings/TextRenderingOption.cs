using TombLib.Theming.Wpf;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// One value of the choice "Text rendering" on the page "Theme", with the name that the list shows.
/// </summary>
/// <param name="Choice">The value.</param>
/// <param name="Label">The localized name.</param>
internal sealed record TextRenderingOption(TextRenderingChoice Choice, string Label);
