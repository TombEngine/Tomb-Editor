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
	private readonly Typeface _typeface = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

	private ArgumentHint? _hint;

	/// <summary>
	/// Initializes a new instance of the <see cref="ArgumentHintBox"/> class.
	/// </summary>
	public ArgumentHintBox()
	{
		_text = new TextBlock
		{
			FontFamily = _typeface.FontFamily,
			FontWeight = FontWeights.Bold,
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

	private void UpdateSlide()
	{
		if (_hint is not { ActiveIndex: { } active } hint || active <= 0 || active >= hint.Parameters.Count)
		{
			_slide.X = 0.0;

			return;
		}

		(int start, _) = hint.Parameters[active];
		int nextIndex = Math.Min(active + 1, hint.Parameters.Count - 1);
		(int nextStart, int nextLength) = hint.Parameters[nextIndex];

		double activeStart = Measure(hint.Label[..start]);
		double nextEnd = Measure(hint.Label[..(nextStart + nextLength)]);

		_slide.X = -ComputeSlide(activeStart, nextEnd, ActualWidth, isFirst: false);

	}

	private double Measure(string text)
		=> new FormattedText(
			text,
			CultureInfo.CurrentUICulture,
			FlowDirection.LeftToRight,
			_typeface,
			_text.FontSize > 0.0 ? _text.FontSize : 12.0,
			Brushes.Black,
			VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
}
