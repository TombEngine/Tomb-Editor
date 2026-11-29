using Nickelony.Toolkit.NativeIcons;
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.Wpf.Imaging;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// A square picture drawn at the size of the device pixels of the window that shows it (<see cref="PreviewScaler"/>): pixels that are larger than the square are scaled on the CPU to its
/// exact size and drawn 1:1, so that the graphics card does not shrink them and alias them; pixels that are not larger are drawn by WPF, which enlarges them. The 96 px tile of the icon mosaic
/// is the 256 px image drawn this way. The element reads the scale of the display from the element and draws again when it changes, as when the window is moved to another display.
/// </summary>
public sealed class ScaledImage : FrameworkElement
{
	/// <summary>Identifies the <see cref="Pixels"/> dependency property.</summary>
	public static readonly DependencyProperty PixelsProperty = DependencyProperty.Register(
		nameof(Pixels), typeof(RasterImage), typeof(ScaledImage), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>Identifies the <see cref="DrawnSize"/> dependency property.</summary>
	public static readonly DependencyProperty DrawnSizeProperty = DependencyProperty.Register(
		nameof(DrawnSize), typeof(int), typeof(ScaledImage), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

	/// <summary>
	/// Initializes a new instance of the <see cref="ScaledImage"/> class; it is drawn on whole device pixels.
	/// </summary>
	public ScaledImage()
	{
		SnapsToDevicePixels = true;
		UseLayoutRounding = true;

		RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
	}

	/// <summary>Gets or sets the pixels of the picture.</summary>
	public RasterImage? Pixels
	{
		get => (RasterImage?)GetValue(PixelsProperty);
		set => SetValue(PixelsProperty, value);
	}

	/// <summary>Gets or sets the edge of the square that the picture is drawn in, in device-independent units.</summary>
	public int DrawnSize
	{
		get => (int)GetValue(DrawnSizeProperty);
		set => SetValue(DrawnSizeProperty, value);
	}

	/// <summary>Gets how many times the element was drawn, for the tests.</summary>
	internal int RenderCount { get; private set; }

	/// <summary>
	/// Gets the bitmap that is drawn for a display scale.
	/// </summary>
	/// <param name="pixels">The pixels of the picture.</param>
	/// <param name="size">The edge of the square in device-independent units.</param>
	/// <param name="dpi">The scale of the display.</param>
	/// <returns>The pixels scaled to the device pixels of the square when they are larger than it, otherwise the picture as it is; <see langword="null"/> when there is nothing to draw.</returns>
	internal static BitmapSource? GetBitmap(RasterImage? pixels, int size, DpiScale dpi)
	{
		if (pixels is null || size <= 0)
			return null;

		return PreviewScaler.GetKey(pixels.Width, pixels.Height, null, size, size, dpi.DpiScaleX, dpi.DpiScaleY) is { } key ? PreviewScaler.GetScaled(pixels, key) : RasterImageConverter.ToBitmap(pixels);
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
		=> new(Math.Max(0, DrawnSize), Math.Max(0, DrawnSize));

	/// <inheritdoc/>
	protected override void OnRender(DrawingContext drawingContext)
	{
		RenderCount++;

		if (GetBitmap(Pixels, DrawnSize, VisualTreeHelper.GetDpi(this)) is { } bitmap)
			drawingContext.DrawImage(bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
	}

	/// <inheritdoc/>
	protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
	{
		base.OnDpiChanged(oldDpi, newDpi);

		// The bitmap has the size of the device pixels of the display that it was made for; another display needs another one.
		InvalidateVisual();
	}
}
