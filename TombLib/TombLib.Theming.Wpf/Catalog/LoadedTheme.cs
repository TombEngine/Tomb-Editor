using DarkUI.WPF.Theming;
using Nickelony.CodeKit.ColorThemes;
using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace TombLib.Theming.Wpf;

/// <summary>
/// A theme file as it was read: the CodeKit theme, the text that CodeKit parsed (read once, so the <c>darkui</c> section and the
/// workbench colours come from the same text) and the stamp of the file, which tells a later read whether the file changed.
/// </summary>
internal sealed class LoadedTheme
{
    private readonly Lazy<DarkUiSection> _section;
    private readonly Lazy<IReadOnlyDictionary<string, Color>> _workbenchColors;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadedTheme"/> class.
    /// </summary>
    /// <param name="theme">The theme that CodeKit read from the text and the files that it includes.</param>
    /// <param name="text">The text of the top file.</param>
    /// <param name="lastWriteTimeUtc">The time the top file was last written, taken before it was read.</param>
    /// <param name="length">The size of the top file in bytes, taken before it was read.</param>
    public LoadedTheme(ColorTheme theme, string text, DateTime lastWriteTimeUtc, long length)
    {
        Theme = theme;
        Text = text;
        LastWriteTimeUtc = lastWriteTimeUtc;
        Length = length;

        _section = new Lazy<DarkUiSection>(() => DarkUiSectionReader.Read(text));
        _workbenchColors = new Lazy<IReadOnlyDictionary<string, Color>>(() => CodeKitThemeSeam.WorkbenchColors(theme, text));
    }

    /// <summary>
    /// Gets the theme that CodeKit read from the text and the files that it includes.
    /// </summary>
    public ColorTheme Theme { get; }

    /// <summary>
    /// Gets the text of the top file.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the time the top file was last written, taken before it was read.
    /// </summary>
    public DateTime LastWriteTimeUtc { get; }

    /// <summary>
    /// Gets the size of the top file in bytes, taken before it was read.
    /// </summary>
    public long Length { get; }

    /// <summary>
    /// Gets the <c>darkui</c> section of the top file: the token overrides, the text rendering and the problems of both.
    /// </summary>
    public DarkUiSection Section
        => _section.Value;

    /// <summary>
    /// Gets the workbench colours of the theme, which the chrome resolves its tokens from (see <see cref="CodeKitThemeSeam"/>).
    /// </summary>
    public IReadOnlyDictionary<string, Color> WorkbenchColors
        => _workbenchColors.Value;

    /// <summary>
    /// Tells whether another read of the file saw the same file: the same write time and the same size.
    /// </summary>
    /// <param name="other">The other read, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the stamps are equal.</returns>
    public bool HasSameStampAs(LoadedTheme? other)
        => other is not null && other.LastWriteTimeUtc == LastWriteTimeUtc && other.Length == Length;
}
