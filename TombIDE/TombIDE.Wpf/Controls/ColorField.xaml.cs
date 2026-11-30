using DarkUI.WPF.CustomControls;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// A colour of a setting, with a popup of recent colours, standard colours and the colour picker of DarkUI.
/// </summary>
public partial class ColorField : UserControl
{
	/// <summary>Identifies the <see cref="SelectedColor"/> dependency property.</summary>
	public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
		nameof(SelectedColor), typeof(Color), typeof(ColorField), new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

	/// <summary>Identifies the <see cref="AutomationName"/> dependency property.</summary>
	public static readonly DependencyProperty AutomationNameProperty = DependencyProperty.Register(nameof(AutomationName), typeof(string), typeof(ColorField), new PropertyMetadata(string.Empty));

	private const int RecentCount = 8;

	private static readonly ObservableCollection<Color> s_recent = [];
	private Color _openedWith;

	/// <summary>Initializes a new instance of the <see cref="ColorField"/> class.</summary>
	public ColorField()
	{
		InitializeComponent();

		// The popup is outside the logical tree of the field, so a binding by the name of an element does not find it from inside the popup (the picker showed white, not the colour of the field):
		// the content of the popup has the field as its data context.
		PopupContent.DataContext = this;

		DependencyPropertyDescriptor.FromProperty(DropDownButton.IsOpenProperty, typeof(DropDownButton)).AddValueChanged(DropButton, OnIsOpenChanged);
	}

	/// <summary>Gets the standard colours of the popup.</summary>
	public static Color[] Standard { get; } =
	[
		Colors.White, Color.FromRgb(0xC0, 0xC0, 0xC0), Color.FromRgb(0x80, 0x80, 0x80), Colors.Black,
		Color.FromRgb(0xE5, 0x39, 0x35), Color.FromRgb(0xFB, 0x8C, 0x00), Color.FromRgb(0xFD, 0xD8, 0x35), Color.FromRgb(0x43, 0xA0, 0x47),
		Color.FromRgb(0x00, 0xAC, 0xC1), Color.FromRgb(0x1E, 0x88, 0xE5), Color.FromRgb(0x8E, 0x24, 0xAA), Color.FromRgb(0xD8, 0x1B, 0x60)
	];

	/// <summary>Gets the converter that turns a colour into its hex text.</summary>
	public static IValueConverter HexConverter { get; } = new HexTextConverter();

	/// <summary>Gets the converter that turns a colour into a brush.</summary>
	public static IValueConverter BrushConverter { get; } = new ColorBrushConverter();

	/// <summary>Gets the colours that the user chose lately, newest first. They are kept for as long as the application runs.</summary>
	public ObservableCollection<Color> Recent => s_recent;

	/// <summary>Gets or sets the colour.</summary>
	public Color SelectedColor
	{
		get => (Color)GetValue(SelectedColorProperty);
		set => SetValue(SelectedColorProperty, value);
	}

	/// <summary>Gets or sets the name that a screen reader gives the field ("Start colour of the top bar").</summary>
	public string AutomationName
	{
		get => (string)GetValue(AutomationNameProperty);
		set => SetValue(AutomationNameProperty, value);
	}

	private static string ToHex(Color color)
		=> "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) + color.G.ToString("X2", CultureInfo.InvariantCulture) + color.B.ToString("X2", CultureInfo.InvariantCulture);

	private void OnIsOpenChanged(object? sender, EventArgs e)
	{
		if (DropButton.IsOpen)
		{
			_openedWith = SelectedColor;

			return;
		}

		Remember(SelectedColor);
	}

	private void Remember(Color color)
	{
		_ = s_recent.Remove(color);

		s_recent.Insert(0, color);

		while (s_recent.Count > RecentCount)
			s_recent.RemoveAt(s_recent.Count - 1);
	}

	private void OnSwatchClick(object sender, RoutedEventArgs e)
	{
		if (sender is ColorPickerButton swatch)
			SelectedColor = swatch.SelectedColor;
	}

	// Esc puts back the colour that the field had when the popup opened; Enter keeps the colour and closes the popup.
	private void OnPreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (!DropButton.IsOpen)
			return;

		if (e.Key == Key.Escape)
		{
			SelectedColor = _openedWith;
			DropButton.IsOpen = false;
			e.Handled = true;
		}
		else if (e.Key == Key.Enter)
		{
			DropButton.IsOpen = false;
			e.Handled = true;
		}
	}

	private sealed class HexTextConverter : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> value is Color color ? ToHex(color) : string.Empty;

		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> throw new NotSupportedException();
	}

	private sealed class ColorBrushConverter : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> new SolidColorBrush(value is Color color ? color : Colors.Transparent);

		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> throw new NotSupportedException();
	}
}
