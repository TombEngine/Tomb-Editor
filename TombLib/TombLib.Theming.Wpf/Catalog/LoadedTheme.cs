using Nickelony.CodeKit.ColorThemes;
using System;

namespace TombLib.Theming.Wpf;

/// <summary>
/// A theme file as the catalog read it: the CodeKit theme, the text that CodeKit parsed (read once, so the <c>darkui</c> section and the
/// workbench colours come from the same text) and the stamp of the file, which tells a later read whether the file changed.
/// </summary>
/// <param name="Theme">The theme that CodeKit read from the text and the files that it includes.</param>
/// <param name="Text">The text of the top file.</param>
/// <param name="LastWriteTimeUtc">The time the top file was last written, taken before it was read.</param>
/// <param name="Length">The size of the top file in bytes, taken before it was read.</param>
internal sealed record LoadedTheme(ColorTheme Theme, string Text, DateTime LastWriteTimeUtc, long Length);
