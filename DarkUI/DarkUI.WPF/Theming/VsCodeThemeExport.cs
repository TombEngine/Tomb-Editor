using System.Collections.Generic;
using System.Windows.Media;

namespace DarkUI.WPF.Theming;

/// <summary>A VS Code key that two tokens want to write with different colours. The key keeps the colour of one token.</summary>
/// <param name="Key">The VS Code colour key.</param>
/// <param name="Winner">The token whose colour the key got.</param>
/// <param name="WinnerColor">The colour of the winning token.</param>
/// <param name="Loser">The token whose colour was skipped.</param>
/// <param name="LoserColor">The colour of the skipped token.</param>
public sealed record VsCodeKeyConflict(string Key, string Winner, Color WinnerColor, string Loser, Color LoserColor);

/// <summary>The result of <see cref="VsCodeThemeWriter"/>: the text of a VS Code colour theme file and what was left out of it.</summary>
/// <param name="Text">The theme file, with LF line endings and ASCII characters only.</param>
/// <param name="Colors">The <c>colors</c> member of the file: VS Code key and colour text.</param>
/// <param name="Conflicts">The keys that two tokens wanted with different colours.</param>
public sealed record VsCodeThemeExport(string Text, IReadOnlyDictionary<string, string> Colors, IReadOnlyList<VsCodeKeyConflict> Conflicts);
