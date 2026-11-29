using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TombIDE.Core.Game;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The preview of the splash screen (design U04): the picture of the splash screen at 512 px, with the two bars of <c>splash.xml</c> drawn above and below it as gradients between their two
/// colours, each at its own opacity, and the message in the colour of the text. It redraws on every change of a setting, so the user sees what the launcher will draw; Live Preview runs the real
/// launcher.
/// </summary>
/// <remarks>
/// The geometry is the launcher's, measured with a PrintWindow of <c>PLAY.exe -p</c> at 100 % display scaling (2026-11-29, 8.2g): the picture is drawn at its own size, and the bars are outside
/// it, a bar of 26 px above and a bar of 75 px below whatever the size of the picture, so the window is 101 px higher than the picture (a 1024 x 512 picture gives a window of 1024 x 613, a
/// 512 x 256 picture one of 512 x 357). The preview shows the picture at 512 px of width, so everything is scaled by 512 over the width of the picture.
/// </remarks>
public sealed class SplashPreview : FrameworkElement
{
	/// <summary>The width of the preview at its full size.</summary>
	public const double FullWidth = 512;

	/// <summary>The height of the top bar of the launcher in pixels at the size of the picture.</summary>
	public const double LauncherTopBarHeight = 26;

	/// <summary>The height of the bottom bar of the launcher in pixels at the size of the picture.</summary>
	public const double LauncherBottomBarHeight = 75;

	/// <summary>Identifies the <see cref="Source"/> dependency property.</summary>
	public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
		nameof(Source), typeof(ImageSource), typeof(SplashPreview), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="Settings"/> dependency property.</summary>
	public static readonly DependencyProperty SettingsProperty = DependencyProperty.Register(
		nameof(Settings), typeof(SplashSettings), typeof(SplashPreview), new FrameworkPropertyMetadata(SplashSettings.Default, FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="Message"/> dependency property.</summary>
	public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
		nameof(Message), typeof(string), typeof(SplashPreview), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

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

	/// <summary>
	/// Gets the height that a preview of a picture takes at a width: the picture (2 to 1) and the two bars of the launcher, scaled as the picture is.
	/// </summary>
	/// <param name="width">The width of the preview.</param>
	/// <param name="pictureWidth">The width of the picture in pixels, or <see langword="null"/> for no picture, which has no bars.</param>
	/// <returns>The height.</returns>
	public static double GetHeight(double width, double? pictureWidth)
		=> (width / 2) + (pictureWidth is > 0 ? (LauncherTopBarHeight + LauncherBottomBarHeight) * (width / pictureWidth.Value) : 0);

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		double width = Math.Min(FullWidth, double.IsInfinity(availableSize.Width) ? FullWidth : availableSize.Width);

		return new Size(width, GetHeight(width, Source?.Width));
	}

	/// <inheritdoc/>
	protected override void OnRender(DrawingContext drawingContext)
	{
		double width = ActualWidth;
		double height = ActualHeight;

		if (width <= 0 || height <= 0)
			return;

		SplashSettings settings = Settings;
		Rect frame = new(0, 0, width, height);

		drawingContext.DrawRectangle(settings.WindowAccent == SplashAccent.None ? Brushes.Black : CreateBackdrop(), null, frame);

		// The bars are drawn only around a picture: a project with no picture has no splash screen.
		if (Source is not { } picture)
			return;

		double scale = picture.Width > 0 ? width / picture.Width : 1;
		double topHeight = LauncherTopBarHeight * scale;
		double bottomHeight = LauncherBottomBarHeight * scale;

		drawingContext.DrawImage(picture, new Rect(0, topHeight, width, height - topHeight - bottomHeight));

		var top = new Rect(0, 0, width, topHeight);
		var bottom = new Rect(0, height - bottomHeight, width, bottomHeight);

		drawingContext.DrawRectangle(CreateBarBrush(settings.TopBar), null, top);
		drawingContext.DrawRectangle(CreateBarBrush(settings.BottomBar), null, bottom);

		if (Message.Length > 0)
		{
			var text = new FormattedText(
				Message,
				CultureInfo.CurrentUICulture,
				FlowDirection.LeftToRight,
				new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
				14 * scale,
				new SolidColorBrush(Color.FromRgb(settings.FontColor.Red, settings.FontColor.Green, settings.FontColor.Blue)),
				VisualTreeHelper.GetDpi(this).PixelsPerDip)
			{
				MaxTextWidth = Math.Max(1, width - (24 * scale)),
				MaxLineCount = 1,
				TextAlignment = TextAlignment.Center,
				Trimming = TextTrimming.CharacterEllipsis
			};

			// The launcher centres its message in the bottom bar, in both directions.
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
