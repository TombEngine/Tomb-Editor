using Nickelony.CodeKit.Editor.Wpf;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The argument hint box in the centre of the status bar (plan T10): the signature in Consolas bold, the argument under the caret underlined,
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
	private static readonly Typeface s_typeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

	private const double DefaultFontSize = 12.0;

	private ArgumentHint? _hint;

	/// <summary>
	/// Initializes a new instance of the <see cref="ArgumentHintBox"/> class.
	/// </summary>
	public ArgumentHintBox()
	{
		_text = new TextBlock
		{
			FontFamily = s_typeface.FontFamily,
			FontWeight = FontWeights.Bold,
			TextWrapping = TextWrapping.NoWrap,
			TextAlignment = TextAlignment.Left,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center,
			RenderTransform = _slide
		};

		// The colours are the ones of the editor theme, so the hint reads like the code it describes and follows a change of the theme.
		SetResourceReference(BackgroundProperty, EditorResourceKeys.EditorSurfaceBackground);
		_text.SetResourceReference(TextBlock.ForegroundProperty, EditorResourceKeys.EditorSurfaceForeground);

		ClipToBounds = true;
		Child = _text;
		MinWidth = 0.0;

		SizeChanged += (_, _) => UpdateSlide();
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
	public void SetHint(ArgumentHint? hint)
	{
		_hint = hint;

		_text.Inlines.Clear();

		if (hint is null)
		{
			_slide.X = 0.0;

			return;
		}

		int position = 0;

		if (hint.ActiveIndex is { } active && active >= 0 && active < hint.Parameters.Count)
		{
			(int start, int length) = hint.Parameters[active];

			_text.Inlines.Add(new System.Windows.Documents.Run(hint.Label[..start]));
			_text.Inlines.Add(new System.Windows.Documents.Run(hint.Label.Substring(start, length)) { TextDecorations = TextDecorations.Underline });

			position = start + length;
		}

		_text.Inlines.Add(new System.Windows.Documents.Run(hint.Label[position..]));

		UpdateSlide();
	}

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
