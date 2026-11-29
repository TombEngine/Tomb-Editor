using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TombIDE.Core.Game;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The preview of the splash screen (design U04): the picture of the splash screen at 512 px, with the two bars of <c>splash.xml</c> drawn around it as gradients between their two colours, each
/// at its own opacity, and the message in the colour of the text. It redraws on every change of a setting, so the user sees what the launcher will draw; Live Preview runs the real launcher.
/// The heights of the bars are those of the mock of the design (18 px and 48 px at 512 px of width) until they are checked against the launcher.
/// </summary>
public sealed class SplashPreview : FrameworkElement
{
	/// <summary>The width of the preview at its full size.</summary>
	public const double FullWidth = 512;

	/// <summary>Identifies the <see cref="Source"/> dependency property.</summary>
	public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
		nameof(Source), typeof(ImageSource), typeof(SplashPreview), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="Settings"/> dependency property.</summary>
	public static readonly DependencyProperty SettingsProperty = DependencyProperty.Register(
		nameof(Settings), typeof(SplashSettings), typeof(SplashPreview), new FrameworkPropertyMetadata(SplashSettings.Default, FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="Message"/> dependency property.</summary>
	public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
		nameof(Message), typeof(string), typeof(SplashPreview), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

	private const double TopBarHeight = 18;
	private const double BottomBarHeight = 48;

	/// <summary>Gets or sets the picture of the splash screen; <see langword="null"/> for a project that has none.</summary>
	public ImageSource? Source
	{
		get => (ImageSource?)GetValue(SourceProperty);
		set => SetValue(SourceProperty, value);
	}

	/// <summary>Gets or sets the settings of <c>splash.xml</c>.</summary>
	public SplashSettings Settings
	{
		get => (SplashSettings)GetValue(SettingsProperty);
		set => SetValue(SettingsProperty, value);
	}

	/// <summary>Gets or sets the message that the launcher writes in the bottom bar.</summary>
	public string Message
	{
		get => (string)GetValue(MessageProperty);
		set => SetValue(MessageProperty, value);
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		double width = Math.Min(FullWidth, double.IsInfinity(availableSize.Width) ? FullWidth : availableSize.Width);

		return new Size(width, width / 2);
	}

	/// <inheritdoc/>
	protected override void OnRender(DrawingContext drawingContext)
	{
		double width = ActualWidth;
		double height = ActualHeight;

		if (width <= 0 || height <= 0)
			return;

		double scale = width / FullWidth;
		SplashSettings settings = Settings;
		Rect frame = new(0, 0, width, height);

		drawingContext.DrawRectangle(settings.WindowAccent == SplashAccent.None ? Brushes.Black : CreateBackdrop(), null, frame);

		if (Source is { } picture)
			drawingContext.DrawImage(picture, frame);

		// The bars are drawn only around a picture: a project with no picture has no splash screen.
		if (Source is null)
			return;

		var top = new Rect(0, 0, width, TopBarHeight * scale);
		var bottom = new Rect(0, height - (BottomBarHeight * scale), width, BottomBarHeight * scale);

		drawingContext.DrawRectangle(CreateBarBrush(settings.TopBar), null, top);
		drawingContext.DrawRectangle(CreateBarBrush(settings.BottomBar), null, bottom);

		if (Message.Length > 0)
		{
			var text = new FormattedText(
				Message,
				CultureInfo.CurrentUICulture,
				FlowDirection.LeftToRight,
				new Typeface("Segoe UI"),
				14 * scale,
				new SolidColorBrush(Color.FromRgb(settings.FontColor.Red, settings.FontColor.Green, settings.FontColor.Blue)),
				VisualTreeHelper.GetDpi(this).PixelsPerDip)
			{
				MaxTextWidth = Math.Max(1, width - (24 * scale)),
				MaxLineCount = 1,
				Trimming = TextTrimming.CharacterEllipsis
			};

			drawingContext.DrawText(text, new Point(12 * scale, bottom.Top + ((bottom.Height - text.Height) / 2)));
		}
	}

	// A stand-in for the blurred desktop that the acrylic accent shows behind the window.
	private static Brush CreateBackdrop()
	{
		var brush = new LinearGradientBrush(Color.FromRgb(0x3B, 0x4A, 0x5C), Color.FromRgb(0x1E, 0x24, 0x2C), 45.0);

		brush.Freeze();

		return brush;
	}

	private static Brush CreateBarBrush(SplashBar bar)
	{
		Color start = Color.FromArgb((byte)bar.StartAlpha, bar.StartColor.Red, bar.StartColor.Green, bar.StartColor.Blue);
		Color end = Color.FromArgb((byte)bar.EndAlpha, bar.EndColor.Red, bar.EndColor.Green, bar.EndColor.Blue);
		(Point from, Point to) = bar.Flow switch
		{
			SplashGradientFlow.LeftToRight => (new Point(0, 0.5), new Point(1, 0.5)),
			SplashGradientFlow.RightToLeft => (new Point(1, 0.5), new Point(0, 0.5)),
			SplashGradientFlow.BottomToTop => (new Point(0.5, 1), new Point(0.5, 0)),
			_ => (new Point(0.5, 0), new Point(0.5, 1))
		};

		var brush = new LinearGradientBrush(start, end, 0.0) { StartPoint = from, EndPoint = to };

		brush.Freeze();

		return brush;
	}
}
