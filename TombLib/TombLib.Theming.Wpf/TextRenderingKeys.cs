using System.Windows.Media;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The resource keys that carry the text rendering of the code editor. <see cref="AppThemeService"/> writes them into every theme it applies, next to the
/// <c>Text_RenderingMode</c> and <c>Text_FormattingMode</c> keys of the window, so the editor can differ from the window (the choice
/// <see cref="TextRenderingChoice.SmoothInScriptEditor"/>).
/// </summary>
public static class TextRenderingKeys
{
    /// <summary>The key of the <see cref="TextRenderingMode"/> of the code editor text.</summary>
    public const string EditorRenderingMode = "Text_Editor_RenderingMode";

    /// <summary>The key of the <see cref="TextFormattingMode"/> of the code editor text.</summary>
    public const string EditorFormattingMode = "Text_Editor_FormattingMode";
}
