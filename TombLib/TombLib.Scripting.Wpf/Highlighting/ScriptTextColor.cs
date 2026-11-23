using System.Windows.Media;

namespace TombLib.Scripting.Wpf.Highlighting;

/// <summary>
/// The colour that the syntax highlighting of the language gives a part of a text.
/// </summary>
/// <param name="Start">The start of the part, in characters.</param>
/// <param name="Length">The length of the part, in characters.</param>
/// <param name="Color">The foreground colour of the token theme.</param>
public readonly record struct ScriptTextColor(int Start, int Length, Color Color);
