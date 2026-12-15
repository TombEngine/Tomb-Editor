using DarkUI.WPF;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TombLib.Scripting.Wpf.Highlighting;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The argument hint in the center of the status bar (plan T10): the signature in Consolas, muted and without a box, the argument under the caret underlined,
/// left-aligned and never wrapped. When the signature is wider than the box, the text slides so that the current argument and the next one
/// stay visible, and slides back to the start when the caret is on the first argument. Nothing is underlined when the caret is not in an argument.
/// </summary>
/// <remarks>
/// Widths come from real text measurement (<see cref="FormattedText"/>), not from a width per character. The box shows nothing while it has no hint.
/// Where text is cut off at the left or right edge of the box, it fades out (an opacity mask over the box, so it follows the text color of every theme).
/// </remarks>
internal sealed class ArgumentHintBox : Border
{
	private readonly TextBlock _text;
	private static readonly Typeface s_typeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

	private const double DefaultFontSize = 12.0;

	/// <summary>The width of the fade at an edge where text is cut off, in device-independent pixels.</summary>
	public const double FadeWidth = 16.0;

	// Measured widths are floating-point sums, so an edge that is off by this much is not a cut.
	private const double Tolerance = 0.5;

	/// <summary>The contrast that a colored part of the hint keeps on the bar: WCAG for normal text.</summary>
	public const double MinimumContrast = 4.5;

	/// <summary>The part of the text that the hint keeps from the text of the bar when no code color applies, in tenths of the way to the background.</summary>
	private const int MutedStep = 3;

	private ArgumentHint? _hint;
	private Func<string, IReadOnlyList<ScriptTextColor>>? _colorize;
	private bool _fadesStart;
	private bool _fadesEnd;
	private double _slideOffset;
	private double _maskWidth;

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
			VerticalAlignment = VerticalAlignment.Center
		};

		// Code reads left to right in every culture, and the slide and the fade are worked out from the left edge.
		FlowDirection = FlowDirection.LeftToRight;
		ClipToBounds = true;
		Child = _text;
		MinWidth = 0.0;

		SizeChanged += (_, _) => UpdateView();

		// The slide is worked out for the text as it is drawn: its font size and its way of drawing (the Classic theme draws in Display mode) come from the bar, and a change of either moves the slide.
		// The text is watched, not the box, because an inherited change reaches the box before the text and the text would still be the old one.
		DependencyPropertyDescriptor.FromProperty(TextBlock.FontSizeProperty, typeof(TextBlock)).AddValueChanged(_text, (_, _) => UpdateView());
		DependencyPropertyDescriptor.FromProperty(TextOptions.TextFormattingModeProperty, typeof(TextBlock)).AddValueChanged(_text, (_, _) => UpdateView());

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
	public string Text => string.Concat(_text.Inlines.OfType<Run>().Select(static run => run.Text));

	/// <summary>
	/// Gets how far the text has slid to the left, in device-independent pixels.
	/// </summary>
	public double SlideOffset => _slideOffset;

	/// <summary>
	/// Gets a value indicating whether text is cut off at the left edge of the box, which then fades out there.
	/// </summary>
	public bool FadesStart => _fadesStart;

	/// <summary>
	/// Gets a value indicating whether text is cut off at the right edge of the box, which then fades out there.
	/// </summary>
	public bool FadesEnd => _fadesEnd;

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
			UpdateView();

			return;
		}

		// The signature reads like the code: the colors of the token theme of the editor, kept readable on the bar.
		Color?[] colors = GetColors(hint.Label, colorize);
		(int Start, int End)? active = hint.GetHighlightedIndex() is { } index
			? (hint.Parameters[index].Start, hint.Parameters[index].Start + hint.Parameters[index].Length)
			: null;

		int runStart = 0;

		for (int i = 1; i <= hint.Label.Length; i++)
		{
			bool boundary = i == hint.Label.Length || colors[i] != colors[runStart] || IsActive(i, active) != IsActive(runStart, active);

			if (!boundary)
				continue;

			var run = new Run(hint.Label[runStart..i]);

			if (colors[runStart] is { } color)
				run.Foreground = new SolidColorBrush(color);

			if (IsActive(runStart, active))
				run.TextDecorations = TextDecorations.Underline;

			_text.Inlines.Add(run);

			runStart = i;
		}

		UpdateView();
	}

	/// <inheritdoc/>
	protected override void OnDpiChanged(DpiScale oldDpiScaleInfo, DpiScale newDpiScaleInfo)
	{
		base.OnDpiChanged(oldDpiScaleInfo, newDpiScaleInfo);

		UpdateView(newDpiScaleInfo.PixelsPerDip);
	}

	private static bool IsActive(int position, (int Start, int End)? active)
		=> active is { } range && position >= range.Start && position < range.End;

	private Color?[] GetColors(string label, Func<string, IReadOnlyList<ScriptTextColor>>? colorize)
	{
		var colors = new Color?[label.Length + 1];

		if (colorize is null || label.Length == 0)
			return colors;

		Color background = StatusBarSurface.Resolve(this).Background;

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

	private void UpdateMutedForeground()
	{
		// The bar is the surface of the editor, so the colors of the code were made for it and mostly need no move; the clamp is a safety net for a theme whose code colors miss its own background. What is
		// measured is the bar as it is drawn, never a palette color of another surface.
		(Color background, Color foreground) = StatusBarSurface.Resolve(this);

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
	/// Works out how far the text slides when the caret is in an argument other than the first: far enough that the next argument ends in view, but never so far
	/// that the start of the current argument leaves the box. A margin of the fade stays free at an edge where more text follows, so the fade covers the separator
	/// and not the argument.
	/// </summary>
	/// <param name="activeStart">Where the current argument starts, in pixels from the start of the text.</param>
	/// <param name="nextEnd">Where the argument after it ends (or the current one, when it is the last).</param>
	/// <param name="textWidth">The width of the whole text.</param>
	/// <param name="width">The width of the box.</param>
	/// <param name="fade">The width of the fade at a cut edge.</param>
	/// <returns>The distance the text slides to the left, from 0 to the width that the text is wider than the box.</returns>
	public static double ComputeSlide(double activeStart, double nextEnd, double textWidth, double width, double fade)
	{
		double maximum = Math.Max(0.0, textWidth - width);

		if (maximum <= 0.0)
			return 0.0;

		// The next argument ends in view, with the room of the fade when text follows it.
		double byNext = (nextEnd < textWidth ? nextEnd + fade : nextEnd) - width;

		// The current argument starts in view, after the room of the fade.
		double byStart = activeStart - fade;

		return Math.Clamp(Math.Min(byNext, byStart), 0.0, maximum);
	}

	/// <summary>
	/// Works out how far the text of a hint slides in a box of a width, from the real measurement of the text at a pixel density.
	/// </summary>
	/// <param name="hint">The hint.</param>
	/// <param name="width">The width of the box in device-independent pixels.</param>
	/// <param name="pixelsPerDip">The pixels for each device-independent pixel of the screen (1.0 at 100%, 1.5 at 150%).</param>
	/// <param name="fontSize">The font size of the text.</param>
	/// <param name="formattingMode">How the text is drawn: Display mode snaps each glyph to whole pixels and measures wider or narrower than Ideal mode.</param>
	/// <returns>The distance the text slides to the left; zero while the caret is on the first argument, in none, or when the text fits the box.</returns>
	internal static double ComputeSlideOffset(ArgumentHint hint, double width, double pixelsPerDip, double fontSize = DefaultFontSize, TextFormattingMode formattingMode = TextFormattingMode.Ideal)
		=> ComputeView(hint, width, pixelsPerDip, fontSize, formattingMode).Offset;

	/// <summary>
	/// Works out how the text of a hint stands in a box of a width: how far it slides, and on which side it is cut off.
	/// </summary>
	/// <remarks>
	/// The caret on the first argument or in none shows the start of the text. A caret past the end of a list that repeats keeps its last argument in view;
	/// past the end of a signature that does not repeat, the end of the signature shows and nothing is highlighted. A text that fits the box never slides.
	/// </remarks>
	/// <param name="hint">The hint.</param>
	/// <param name="width">The width of the box in device-independent pixels.</param>
	/// <param name="pixelsPerDip">The pixels for each device-independent pixel of the screen.</param>
	/// <param name="fontSize">The font size of the text.</param>
	/// <param name="formattingMode">How the text is drawn.</param>
	/// <returns>The slide and the cut edges.</returns>
	internal static ArgumentHintView ComputeView(ArgumentHint hint, double width, double pixelsPerDip, double fontSize = DefaultFontSize, TextFormattingMode formattingMode = TextFormattingMode.Ideal)
	{
		if (width <= 0.0)
			return default;

		double textWidth = MeasureText(hint.Label, pixelsPerDip, fontSize, formattingMode);

		if (textWidth <= width + Tolerance)
			return default;

		double offset = 0.0;

		if (hint.GetHighlightedIndex() is { } active)
		{
			if (active > 0)
			{
				(int start, int length) = hint.Parameters[active];
				(int nextStart, int nextLength) = hint.Parameters[Math.Min(active + 1, hint.Parameters.Count - 1)];
				double activeStart = MeasureText(hint.Label[..start], pixelsPerDip, fontSize, formattingMode);
				double nextEnd = Math.Max(MeasureText(hint.Label[..(start + length)], pixelsPerDip, fontSize, formattingMode), MeasureText(hint.Label[..(nextStart + nextLength)], pixelsPerDip, fontSize, formattingMode));

				offset = ComputeSlide(activeStart, nextEnd, textWidth, width, GetFade(width));
			}
		}
		else if (hint.IsPastEnd)
		{
			offset = textWidth - width;
		}

		offset = Math.Clamp(offset, 0.0, textWidth - width);

		return new ArgumentHintView(offset, offset > Tolerance, textWidth - offset > width + Tolerance);
	}

	/// <summary>
	/// Measures a text in the face of the box.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="pixelsPerDip">The pixels for each device-independent pixel of the screen.</param>
	/// <param name="fontSize">The font size of the text.</param>
	/// <param name="formattingMode">How the text is drawn; the width is measured the way the text is drawn (the Classic theme draws in Display mode).</param>
	/// <returns>The width in device-independent pixels.</returns>
	internal static double MeasureText(string text, double pixelsPerDip, double fontSize = DefaultFontSize, TextFormattingMode formattingMode = TextFormattingMode.Ideal)
		=> new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, s_typeface, fontSize, Brushes.Black, null, formattingMode, pixelsPerDip).WidthIncludingTrailingWhitespace;

	// A box narrower than two fades gives each edge half of it, so the two never overlap.
	private static double GetFade(double width)
		=> Math.Min(FadeWidth, width / 2.0);

	// Slides the text and fades the cut edges for the size, the density and the font of now; it runs again whenever one of them or the hint changes.
	private void UpdateView(double? pixelsPerDip = null)
	{
		double fontSize = _text.FontSize;
		ArgumentHintView view = _hint is { } hint
			? ComputeView(hint, ActualWidth, pixelsPerDip ?? VisualTreeHelper.GetDpi(this).PixelsPerDip, fontSize > 0.0 ? fontSize : DefaultFontSize, TextOptions.GetTextFormattingMode(_text))
			: default;

		// The text slides by a negative margin, not by a render transform: WPF clips a text that is wider than its slot to the slot, and the clip of a transformed element moves with it,
		// so a slide past the width of the box left only the part of the text between the slide and the width, which is nothing at all from there on. With the margin the slot widens
		// by the slide and starts at the slid position, so the clip is the box.
		_slideOffset = view.Offset;
		_text.Margin = new Thickness(-view.Offset, 0.0, 0.0, 0.0);

		UpdateFade(view.IsStartCut, view.IsEndCut);
	}

	// The mask works on the alpha of what the box draws, so the text fades whatever its color and the bar behind it.
	private void UpdateFade(bool start, bool end)
	{
		// The mask is the same brush while the cut sides and the width are the same, so a slide to another argument does not rebuild it.
		bool isUnchanged = start == _fadesStart && end == _fadesEnd && ActualWidth == _maskWidth;

		_fadesStart = start;
		_fadesEnd = end;
		_maskWidth = ActualWidth;

		if (!start && !end)
		{
			OpacityMask = null;

			return;
		}

		if (isUnchanged && OpacityMask is not null)
			return;

		double fraction = GetFade(ActualWidth) / ActualWidth;

		// In the coordinates of the box, not of the bounds of what it draws, which include the whole text that the box clips.
		var mask = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0.0, 0.0), EndPoint = new Point(ActualWidth, 0.0) };
		Color clear = Color.FromArgb(0, 0, 0, 0);

		mask.GradientStops.Add(new GradientStop(start ? clear : Colors.Black, 0.0));

		if (start)
			mask.GradientStops.Add(new GradientStop(Colors.Black, fraction));

		if (end)
			mask.GradientStops.Add(new GradientStop(Colors.Black, 1.0 - fraction));

		mask.GradientStops.Add(new GradientStop(end ? clear : Colors.Black, 1.0));
		mask.Freeze();

		OpacityMask = mask;
	}
}

/// <summary>
/// How the text of a hint stands in its box: how far it slides, and whether text is cut off at the start or at the end.
/// </summary>
/// <param name="Offset">The distance the text slides to the left.</param>
/// <param name="IsStartCut">Whether text is cut off at the left edge.</param>
/// <param name="IsEndCut">Whether text is cut off at the right edge.</param>
internal readonly record struct ArgumentHintView(double Offset, bool IsStartCut, bool IsEndCut);
