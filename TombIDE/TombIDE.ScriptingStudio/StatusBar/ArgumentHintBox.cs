using DarkUI.WPF;
using Nickelony.CodeKit.Editor.Wpf;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Scripting.Wpf.Highlighting;
using TombLib.WPF;
using TombLib.WPF.Theming;
using WpfStatusBar = System.Windows.Controls.Primitives.StatusBar;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The argument hint in the center of the status bar (plan T10): the signature in Consolas, muted and without a box, the argument under the caret underlined,
/// left-aligned and never wrapped. When the signature is wider than the box, the text slides so that the current argument and the next one
/// stay visible, and slides back to the start when the caret is on the first argument. Nothing is underlined when the caret is not in an argument.
/// </summary>
/// <remarks>
/// Widths come from real text measurement (<see cref="FormattedText"/>), not from a width per character. The box shows nothing while it has no hint.
/// </remarks>
internal sealed class ArgumentHintBox : Border
{
	private readonly TextBlock _text;
	private readonly TranslateTransform _slide = new();
	private static readonly Typeface s_typeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

	private const double DefaultFontSize = 12.0;

	/// <summary>The contrast that a colored part of the hint keeps on the bar: WCAG for normal text.</summary>
	public const double MinimumContrast = 4.5;

	/// <summary>The part of the text that the hint keeps from the text of the bar when no code color applies, in tenths of the way to the background.</summary>
	private const int MutedStep = 3;

	private ArgumentHint? _hint;
	private Func<string, IReadOnlyList<ScriptTextColor>>? _colorize;

	/// <summary>
	/// Initializes a new instance of the <see cref="ArgumentHintBox"/> class.
	/// </summary>
	public ArgumentHintBox()
	{
		_text = new TextBlock
		{
			FontFamily = s_typeface.FontFamily,
			TextWrapping = TextWrapping.NoWrap,
			TextAlignment = TextAlignment.Left,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center,
			RenderTransform = _slide
		};

		ClipToBounds = true;
		Child = _text;
		MinWidth = 0.0;

		SizeChanged += (_, _) => UpdateSlide();

		// The hint is plain muted text of the bar: no box, no weight, the text of the bar softened towards its background. A change of the theme changes the bar, so the colors are worked out
		// again; the deferred call runs after the resources of the new theme are in.
		UpdateMutedForeground();

		_ = ThemeTokens.WhenChanged(this, UpdateColors, deferred: true);
	}

	/// <summary>
	/// Gets the hint that is shown, or <see langword="null"/> when none is.
	/// </summary>
	public ArgumentHint? Hint => _hint;

	/// <summary>
	/// Gets the text of the box.
	/// </summary>
	public string Text => string.Concat(_text.Inlines.OfType<System.Windows.Documents.Run>().Select(static run => run.Text));

	/// <summary>
	/// Gets how far the text has slid to the left, in device-independent pixels.
	/// </summary>
	public double SlideOffset => -_slide.X;

	/// <summary>
	/// Shows a hint.
	/// </summary>
	/// <param name="hint">The hint, or <see langword="null"/> to clear the box.</param>
	public void SetHint(ArgumentHint? hint, Func<string, IReadOnlyList<ScriptTextColor>>? colorize = null)
	{
		_hint = hint;
		_colorize = colorize;

		_text.Inlines.Clear();

		if (hint is null)
		{
			_slide.X = 0.0;

			return;
		}

		// The signature reads like the code: the colors of the token theme of the editor, kept readable on the bar.
		Color?[] colors = GetColors(hint.Label, colorize);
		(int Start, int End)? active = hint.ActiveIndex is { } index && index >= 0 && index < hint.Parameters.Count
			? (hint.Parameters[index].Start, hint.Parameters[index].Start + hint.Parameters[index].Length)
			: null;

		int runStart = 0;

		for (int i = 1; i <= hint.Label.Length; i++)
		{
			bool boundary = i == hint.Label.Length || colors[i] != colors[runStart] || IsActive(i, active) != IsActive(runStart, active);

			if (!boundary)
				continue;

			var run = new System.Windows.Documents.Run(hint.Label[runStart..i]);

			if (colors[runStart] is { } color)
				run.Foreground = new SolidColorBrush(color);

			if (IsActive(runStart, active))
				run.TextDecorations = TextDecorations.Underline;

			_text.Inlines.Add(run);

			runStart = i;
		}

		UpdateSlide();
	}

	private static bool IsActive(int position, (int Start, int End)? active)
		=> active is { } range && position >= range.Start && position < range.End;

	private Color?[] GetColors(string label, Func<string, IReadOnlyList<ScriptTextColor>>? colorize)
	{
		var colors = new Color?[label.Length + 1];

		if (colorize is null || label.Length == 0)
			return colors;

		Color background = GetBarColors().Background;

		// The section ([Level]) and the command with its arguments are tokenized apart, as the two parts are never one line of a script.
		int split = label.StartsWith('[') && label.IndexOf(']') is var close and > 0 ? close + 1 : 0;
		(int Offset, string Text)[] segments = split > 0 ? [(0, label[..split]), (split, label[split..])] : [(0, label)];

		foreach ((int offset, string text) in segments)
		{
			foreach (ScriptTextColor part in colorize(text))
			{
				Color readable = EnsureContrast(part.Color, background);

				for (int i = offset + part.Start; i < offset + part.Start + part.Length && i < label.Length; i++)
					colors[i] = readable;
			}
		}

		return colors;
	}

	// The bar is the surface of the editor, so the colors of the code were made for it and mostly need no move; the clamp is a safety net for a theme whose code colors miss its own background.
	// What is measured is the bar as it is drawn (its own background and text, or the editor surface when the box is not in a bar yet), never a palette color of another surface.
	private (Color Background, Color Foreground) GetBarColors()
	{
		WpfStatusBar? bar = this.FindVisualAncestor<WpfStatusBar>();

		Color background = Solid(bar?.Background) ?? Solid(TryFindResource(EditorResourceKeys.EditorSurfaceBackground)) ?? ThemeTokens.Color("Color_Surface", this);
		Color foreground = Solid(bar?.Foreground) ?? Solid(TryFindResource(EditorResourceKeys.EditorSurfaceForeground)) ?? ThemeTokens.Color("Color_Text", this);

		return (background, foreground);
	}

	private static Color? Solid(object? resource)
		=> resource switch
		{
			SolidColorBrush brush => brush.Color,
			Color color => color,
			_ => null
		};

	private void UpdateMutedForeground()
	{
		(Color background, Color foreground) = GetBarColors();

		Color softened = Color.FromRgb(Mix(foreground.R, background.R, MutedStep), Mix(foreground.G, background.G, MutedStep), Mix(foreground.B, background.B, MutedStep));
		var brush = new SolidColorBrush(EnsureContrast(softened, background));

		brush.Freeze();

		_text.Foreground = brush;
	}

	private void UpdateColors()
	{
		UpdateMutedForeground();

		// The colored parts were clamped against the bar of the old theme.
		if (_hint is not null)
			SetHint(_hint, _colorize);
	}

	/// <summary>
	/// Moves a color towards the text color that reads best on a background until the contrast is at least <see cref="MinimumContrast"/>, so a color of the editor theme (made for the
	/// editor background) stays readable on the bar of any palette.
	/// </summary>
	/// <param name="color">The color of the token theme.</param>
	/// <param name="background">The background of the bar.</param>
	/// <returns>The color itself when it reads, otherwise the nearest step towards white or black that does.</returns>
	internal static Color EnsureContrast(Color color, Color background)
	{
		if (ColorContrast.GetRatio(color, background) >= MinimumContrast)
			return color;

		Color target = ColorContrast.GetRatio(Colors.White, background) >= ColorContrast.GetRatio(Colors.Black, background) ? Colors.White : Colors.Black;

		for (int step = 1; step <= 10; step++)
		{
			Color mixed = Color.FromRgb(Mix(color.R, target.R, step), Mix(color.G, target.G, step), Mix(color.B, target.B, step));

			if (ColorContrast.GetRatio(mixed, background) >= MinimumContrast)
				return mixed;
		}

		return target;
	}

	private static byte Mix(byte from, byte to, int step)
		=> (byte)Math.Round(from + ((to - from) * step / 10.0));

	/// <summary>
	/// Works out how far the text slides: nowhere while the caret is on the first argument or in none, otherwise far enough that the end of the
	/// next argument shows, but never so far that the start of the current argument leaves the box.
	/// </summary>
	/// <param name="activeStart">Where the current argument starts, in pixels from the start of the text.</param>
	/// <param name="nextEnd">Where the argument after it ends (or the current one, when it is the last).</param>
	/// <param name="width">The width of the box.</param>
	/// <param name="isFirst">Whether the caret is on the first argument, or in none.</param>
	/// <returns>The distance the text slides to the left.</returns>
	public static double ComputeSlide(double activeStart, double nextEnd, double width, bool isFirst)
	{
		if (isFirst || nextEnd <= width)
			return 0.0;

		return Math.Min(activeStart, nextEnd - width);
	}

	/// <summary>
	/// Works out how far the text of a hint slides in a box of a width, from the real measurement of the text at a pixel density.
	/// </summary>
	/// <param name="hint">The hint.</param>
	/// <param name="width">The width of the box in device-independent pixels.</param>
	/// <param name="pixelsPerDip">The pixels for each device-independent pixel of the screen (1.0 at 100%, 1.5 at 150%).</param>
	/// <param name="fontSize">The font size of the text.</param>
	/// <returns>The distance the text slides to the left; zero while the caret is on the first argument or in none.</returns>
	internal static double ComputeSlideOffset(ArgumentHint hint, double width, double pixelsPerDip, double fontSize = DefaultFontSize)
	{
		if (hint is not { ActiveIndex: { } active } || active <= 0 || active >= hint.Parameters.Count)
			return 0.0;

		(int start, _) = hint.Parameters[active];
		int nextIndex = Math.Min(active + 1, hint.Parameters.Count - 1);
		(int nextStart, int nextLength) = hint.Parameters[nextIndex];

		return ComputeSlide(MeasureText(hint.Label[..start], pixelsPerDip, fontSize), MeasureText(hint.Label[..(nextStart + nextLength)], pixelsPerDip, fontSize), width, isFirst: false);
	}

	/// <summary>
	/// Measures a text in the face of the box.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="pixelsPerDip">The pixels for each device-independent pixel of the screen.</param>
	/// <param name="fontSize">The font size of the text.</param>
	/// <returns>The width in device-independent pixels.</returns>
	internal static double MeasureText(string text, double pixelsPerDip, double fontSize = DefaultFontSize)
		=> new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, s_typeface, fontSize, Brushes.Black, pixelsPerDip).WidthIncludingTrailingWhitespace;

	private void UpdateSlide()
		=> _slide.X = _hint is { } hint ? -ComputeSlideOffset(hint, ActualWidth, VisualTreeHelper.GetDpi(this).PixelsPerDip, _text.FontSize > 0.0 ? _text.FontSize : DefaultFontSize) : 0.0;
}
