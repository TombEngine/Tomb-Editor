using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.Core.Game;
using TombIDE.Wpf.Imaging;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The preview of a picture of the game (design U02, U03, U16, U17). A full-screen picture is drawn as the game draws it on the screen shape of the preview: the frame has the shape of the
/// screen and is black, and the picture is drawn into it by the layout of the engine (stretched, with bars at the sides, cropped at the sides or at the top and bottom). A logo has no layout:
/// it is drawn at its real size on a checkerboard, so that its transparency shows.
/// </summary>
public sealed class PicturePreview : FrameworkElement
{
	/// <summary>The height of the frame of a full-screen preview.</summary>
	public const double ScreenHeight = 216;

	/// <summary>Identifies the <see cref="Source"/> dependency property.</summary>
	public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
		nameof(Source), typeof(ImageSource), typeof(PicturePreview), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="Layout"/> dependency property.</summary>
	public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
		nameof(Layout), typeof(ShapeLayout), typeof(PicturePreview), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="FrameRatio"/> dependency property.</summary>
	public static readonly DependencyProperty FrameRatioProperty = DependencyProperty.Register(
		nameof(FrameRatio), typeof(double), typeof(PicturePreview), new FrameworkPropertyMetadata(16.0 / 9.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="IsBlank"/> dependency property.</summary>
	public static readonly DependencyProperty IsBlankProperty = DependencyProperty.Register(
		nameof(IsBlank), typeof(bool), typeof(PicturePreview), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

	private static readonly Brush s_light = Freeze(new SolidColorBrush(Color.FromRgb(0x3C, 0x3C, 0x3C)));
	private static readonly Brush s_dark = Freeze(new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)));
	private static readonly Pen s_edge = new(Freeze(new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55))), 1.0);

	static PicturePreview()
		=> s_edge.Freeze();

	/// <summary>
	/// Initializes a new instance of the <see cref="PicturePreview"/> class; it is drawn on whole device pixels.
	/// </summary>
	public PicturePreview()
	{
		SnapsToDevicePixels = true;
		UseLayoutRounding = true;
	}

	/// <summary>Gets or sets the picture that is drawn.</summary>
	public ImageSource? Source
	{
		get => (ImageSource?)GetValue(SourceProperty);
		set => SetValue(SourceProperty, value);
	}

	/// <summary>Gets or sets how the game draws the picture on the screen of the frame; <see langword="null"/> for a logo, which is drawn at its real size.</summary>
	public ShapeLayout? Layout
	{
		get => (ShapeLayout?)GetValue(LayoutProperty);
		set => SetValue(LayoutProperty, value);
	}

	/// <summary>Gets or sets the shape of the frame of a full-screen preview: the width divided by the height of the screen.</summary>
	public double FrameRatio
	{
		get => (double)GetValue(FrameRatioProperty);
		set => SetValue(FrameRatioProperty, value);
	}

	/// <summary>Gets or sets a value indicating whether the slot holds the blank: the frame is black, and a logo slot shows nothing.</summary>
	public bool IsBlank
	{
		get => (bool)GetValue(IsBlankProperty);
		set => SetValue(IsBlankProperty, value);
	}

	/// <summary>Gets how many times the element was drawn, for the tests.</summary>
	internal int RenderCount { get; private set; }

	/// <inheritdoc/>
	protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
	{
		base.OnDpiChanged(oldDpi, newDpi);

		// The scaled bitmaps have the size of the device pixels of the display that they were made for, and the picture is snapped to its device pixels: another display needs both again.
		InvalidateVisual();
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		if (Layout is not null || (Source is null && IsBlank))
			return new Size(Math.Min(ScreenHeight * FrameRatio, double.IsInfinity(availableSize.Width) ? double.MaxValue : availableSize.Width), ScreenHeight);

		if (Source is not { } source)
			return new Size(0, 0);

		double width = Math.Min(source.Width, double.IsInfinity(availableSize.Width) ? source.Width : availableSize.Width);

		return new Size(width, source.Height * width / source.Width);
	}

	/// <inheritdoc/>
	protected override void OnRender(DrawingContext drawingContext)
	{
		RenderCount++;

		Rect frame = new(0, 0, ActualWidth, ActualHeight);

		if (frame.Width <= 0 || frame.Height <= 0)
			return;

		if (Layout is { } layout)
		{
			drawingContext.DrawRectangle(Brushes.Black, s_edge, frame);

			if (Source is { } picture && !IsBlank)
				DrawPicture(drawingContext, picture, layout, frame);

			return;
		}

		if (IsBlank && Source is null)
		{
			drawingContext.DrawRectangle(Brushes.Black, s_edge, frame);

			return;
		}

		DrawCheckerboard(drawingContext, frame);

		if (Source is { } logo)
			drawingContext.DrawImage(GetScaled(logo, null, Snap(frame)) ?? logo, frame);

		drawingContext.DrawRectangle(null, s_edge, frame);
	}

	private void DrawPicture(DrawingContext drawingContext, ImageSource picture, ShapeLayout layout, Rect frame)
	{
		Rect destination = Snap(new Rect(
			frame.X + (layout.Destination.X * frame.Width),
			frame.Y + (layout.Destination.Y * frame.Height),
			layout.Destination.Width * frame.Width,
			layout.Destination.Height * frame.Height));
		var crop = new Rect(layout.Source.X, layout.Source.Y, layout.Source.Width, layout.Source.Height);

		// A picture that is much larger than its frame is scaled on the CPU to the device pixels and drawn 1:1; WPF would shrink it on the graphics card, which aliases.
		if (GetScaled(picture, crop, destination) is { } scaled)
		{
			drawingContext.DrawImage(scaled, destination);

			return;
		}

		var brush = new ImageBrush(picture)
		{
			Stretch = Stretch.Fill,
			ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
			Viewbox = crop
		};

		RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);

		drawingContext.DrawRectangle(brush, null, destination);
	}

	// The picture cut to the crop and scaled to the pixels of the destination, or null when it is not larger than the destination (WPF enlarges it) or was not made by the converter.
	private BitmapSource? GetScaled(ImageSource picture, Rect? crop, Rect destination)
	{
		if (RasterImageConverter.PixelsOf(picture) is not { } pixels)
			return null;

		DpiScale dpi = VisualTreeHelper.GetDpi(this);

		return PreviewScaler.GetKey(pixels.Width, pixels.Height, crop, destination.Width, destination.Height, dpi.DpiScaleX, dpi.DpiScaleY) is { } key ? PreviewScaler.GetScaled(pixels, key) : null;
	}

	// A rectangle on whole device pixels, so that an image drawn 1:1 does not land on a half pixel and blur.
	private Rect Snap(Rect rect)
	{
		DpiScale dpi = VisualTreeHelper.GetDpi(this);
		double left = Math.Round(rect.Left * dpi.DpiScaleX) / dpi.DpiScaleX;
		double top = Math.Round(rect.Top * dpi.DpiScaleY) / dpi.DpiScaleY;
		double right = Math.Round(rect.Right * dpi.DpiScaleX) / dpi.DpiScaleX;
		double bottom = Math.Round(rect.Bottom * dpi.DpiScaleY) / dpi.DpiScaleY;

		return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
	}

	private static void DrawCheckerboard(DrawingContext drawingContext, Rect frame)
	{
		const double cell = 8;

		drawingContext.DrawRectangle(s_dark, null, frame);

		for (double y = 0; y < frame.Height; y += cell)
		{
			for (double x = ((int)(y / cell) % 2) * cell; x < frame.Width; x += 2 * cell)
				drawingContext.DrawRectangle(s_light, null, new Rect(x, y, Math.Min(cell, frame.Width - x), Math.Min(cell, frame.Height - y)));
		}
	}

	private static Brush Freeze(Brush brush)
	{
		brush.Freeze();

		return brush;
	}
}
