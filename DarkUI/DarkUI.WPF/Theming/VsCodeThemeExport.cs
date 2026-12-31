using System.Collections.Generic;
using System.Windows.Media;

namespace DarkUI.WPF.Theming;

/// <summary>A VS Code key that two tokens want to write with different colors. The key keeps the color of one token.</summary>
/// <param name="Key">The VS Code color key.</param>
/// <param name="Winner">The token whose color the key got.</param>
/// <param name="WinnerColor">The color of the winning token.</param>
/// <param name="Loser">The token whose color was skipped.</param>
/// <param name="LoserColor">The color of the skipped token.</param>
public sealed record VsCodeKeyConflict(string Key, string Winner, Color WinnerColor, string Loser, Color LoserColor);

/// <summary>The result of <see cref="VsCodeThemeWriter"/>: the text of a VS Code color theme file and what was left out of it.</summary>
/// <param name="Text">The theme file, with LF line endings and ASCII characters only.</param>
/// <param name="Colors">The <c>colors</c> member of the file: VS Code key and color text.</param>
/// <param name="Conflicts">The keys that two tokens wanted with different colors.</param>
public sealed record VsCodeThemeExport(string Text, IReadOnlyDictionary<string, string> Colors, IReadOnlyList<VsCodeKeyConflict> Conflicts);
