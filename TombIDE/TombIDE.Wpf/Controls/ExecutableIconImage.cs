using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.Wpf.Imaging;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The icon of a program (the game of a project) at a size of its own: 32 px for an open project of the project switcher, 16 px for its history. The icon is read off the UI thread and kept for
/// each path and size (<see cref="ExecutableIconConverter"/>); a row shows nothing for the moment that the read takes, and the logo of TombIDE when the program has no icon or is not there.
/// The pixels asked for follow the scale of the display, so that the icon of a 125 percent display is not enlarged from a smaller one.
/// </summary>
public sealed class ExecutableIconImage : Image
{
	/// <summary>Identifies the <see cref="LauncherPath"/> dependency property.</summary>
	public static readonly DependencyProperty LauncherPathProperty = DependencyProperty.Register(
		nameof(LauncherPath), typeof(string), typeof(ExecutableIconImage), new PropertyMetadata(null, static (d, _) => ((ExecutableIconImage)d).Refresh()));

	/// <summary>Identifies the <see cref="IconVersion"/> dependency property.</summary>
	public static readonly DependencyProperty IconVersionProperty = DependencyProperty.Register(
		nameof(IconVersion), typeof(int), typeof(ExecutableIconImage), new PropertyMetadata(0, static (d, _) => ((ExecutableIconImage)d).Refresh()));

	/// <summary>Identifies the <see cref="IconSize"/> dependency property.</summary>
	public static readonly DependencyProperty IconSizeProperty = DependencyProperty.Register(
		nameof(IconSize), typeof(double), typeof(ExecutableIconImage), new PropertyMetadata(32.0, static (d, _) => ((ExecutableIconImage)d).OnIconSizeChanged()));

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private int _version;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExecutableIconImage"/> class.
	/// </summary>
	public ExecutableIconImage()
	{
		RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
		SnapsToDevicePixels = true;
		OnIconSizeChanged();
	}

	/// <summary>Gets or sets the path of the program whose icon is shown, or <see langword="null"/> for the logo.</summary>
	public string? LauncherPath
	{
		get => (string?)GetValue(LauncherPathProperty);
		set => SetValue(LauncherPathProperty, value);
	}

	/// <summary>
	/// Gets or sets a number that a view changes when the icon inside the program changed and the path did not (the Game page writes an icon into the launcher): the icon is read again.
	/// </summary>
	public int IconVersion
	{
		get => (int)GetValue(IconVersionProperty);
		set => SetValue(IconVersionProperty, value);
	}

	/// <summary>Gets or sets the size of the icon in device independent pixels; the element is that wide and that tall.</summary>
	public double IconSize
	{
		get => (double)GetValue(IconSizeProperty);
		set => SetValue(IconSizeProperty, value);
	}

	/// <inheritdoc/>
	protected override AutomationPeer OnCreateAutomationPeer()
		=> new DecorationPeer(this);

	/// <inheritdoc/>
	protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
	{
		base.OnDpiChanged(oldDpi, newDpi);

		Refresh();
	}

	private void OnIconSizeChanged()
	{
		SetCurrentValue(WidthProperty, IconSize);
		SetCurrentValue(HeightProperty, IconSize);

		Refresh();
	}

	// The pixels that the display needs for the size of the element.
	private int PixelSize
		=> Math.Max(16, (int)Math.Ceiling(IconSize * VisualTreeHelper.GetDpi(this).DpiScaleX));

	private void Refresh()
	{
		int version = ++_version;
		string? path = LauncherPath;

		if (string.IsNullOrEmpty(path))
		{
			Source = Logo();

			return;
		}

		int pixels = PixelSize;

		if (ExecutableIconConverter.TryGetCached(path, pixels, out BitmapSource? cached))
		{
			Source = cached ?? Logo();

			return;
		}

		Source = null;

		_ = ShowAsync(path, pixels, version);
	}

	private async Task ShowAsync(string path, int pixels, int version)
	{
		BitmapSource? icon = null;

		try
		{
			icon = await ExecutableIconConverter.LoadAsync(path, pixels);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			s_logger.Warn(exception, "The icon of {0} could not be read.", path);
		}

		// The row was bound to another program meanwhile (the list is made again, or the element is reused): the answer is old.
		if (version == _version)
			Source = icon ?? Logo();
	}

	// The icon is decoration: the row names the project, so a screen reader does not read the picture as a content or a control element.
	private sealed class DecorationPeer(ExecutableIconImage owner) : ImageAutomationPeer(owner)
	{
		protected override bool IsContentElementCore()
			=> false;

		protected override bool IsControlElementCore()
			=> false;
	}

	private static ImageSource? Logo()
		=> ShellImageConverter.Load(ShellImageKind.Icon, ShellImageConverter.LogoKey);
}
