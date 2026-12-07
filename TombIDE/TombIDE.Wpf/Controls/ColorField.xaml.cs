using DarkUI.WPF.CustomControls;
using Nickelony.Toolkit.ColorPicker;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// A colour of a setting, with a popup that is the colour picker of the Toolkit with the recent colours and the standard colours.
/// </summary>
public partial class ColorField : UserControl
{
	/// <summary>Identifies the <see cref="SelectedColor"/> dependency property.</summary>
	public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
		nameof(SelectedColor), typeof(Color), typeof(ColorField), new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

	/// <summary>Identifies the <see cref="AutomationName"/> dependency property.</summary>
	public static readonly DependencyProperty AutomationNameProperty = DependencyProperty.Register(nameof(AutomationName), typeof(string), typeof(ColorField), new PropertyMetadata(string.Empty));

	private const int RecentCount = 8;
	private const string KeyPrefix = "TombIDE.Shell.Game.View.Color.";

	private static readonly ObservableCollection<Color> s_recent = [];
	private Color _openedWith;

	/// <summary>Initializes a new instance of the <see cref="ColorField"/> class.</summary>
	public ColorField()
	{
		InitializeComponent();

		// The popup is outside the logical tree of the field, so a binding by the name of an element does not find it from inside the popup (the picker showed white, not the colour of the field):
		// the content of the popup has the field as its data context.
		Picker.DataContext = this;

		Picker.Labels = CreateLabels(Localizer.Current);
		Picker.Palettes = [new ColorPalette(Localize(Localizer.Current, "Standard", "Standard colours"), Standard.Select(ToArgb).Cast<ArgbColor?>())];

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

	/// <summary>Gets the converter between a colour and the colour of the Toolkit picker, which the popup binds.</summary>
	public static IValueConverter ArgbConverter { get; } = new ArgbColorConverter();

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

	private static ArgbColor ToArgb(Color color)
		=> ArgbColor.FromRgb(color.R, color.G, color.B);

	private static string Localize(Localizer? localizer, string key, string fallback)
		=> localizer is not null && localizer.TryGetValue(KeyPrefix + key, out string? text) ? text : fallback;

	// The texts of the picker are the keys of the colour section of the file, and the English ones of the package where there is no localizer (a test host) or no key.
	private static ColorPickerLabels CreateLabels(Localizer? localizer)
	{
		ColorPickerLabels labels = ColorPickerLabels.Default;

		return labels with
		{
			Hex = Localize(localizer, "Hex", labels.Hex),
			Red = Localize(localizer, "Red", labels.Red),
			Green = Localize(localizer, "Green", labels.Green),
			Blue = Localize(localizer, "Blue", labels.Blue),
			RedName = Localize(localizer, "RedName", labels.RedName),
			GreenName = Localize(localizer, "GreenName", labels.GreenName),
			BlueName = Localize(localizer, "BlueName", labels.BlueName),
			HueName = Localize(localizer, "HueName", labels.HueName),
			SquareName = Localize(localizer, "SquareName", labels.SquareName),
			RecentColors = Localize(localizer, "Recent", labels.RecentColors),
			SwatchGridName = Localize(localizer, "SwatchGridName", labels.SwatchGridName),
			EmptySwatchName = Localize(localizer, "EmptySwatchName", labels.EmptySwatchName),
			Details = Localize(localizer, "Details", labels.Details),
			Accept = Localize(localizer, "Accept", labels.Accept),
			Cancel = Localize(localizer, "Cancel", labels.Cancel)
		};
	}

	private static string ToHex(Color color)
		=> "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) + color.G.ToString("X2", CultureInfo.InvariantCulture) + color.B.ToString("X2", CultureInfo.InvariantCulture);

	private void OnIsOpenChanged(object? sender, EventArgs e)
	{
		if (DropButton.IsOpen)
		{
			_openedWith = SelectedColor;

			// The picker shows the colours that the fields chose lately, which are kept for as long as the application runs.
			Picker.RecentColors.Replace(s_recent.Select(ToArgb).Cast<ArgbColor?>());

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

	// Enter in a part of the picker that holds an edit, and the OK button, commit: the colour stays and the popup closes.
	private void OnPickerCommitted(object? sender, EventArgs e)
		=> DropButton.IsOpen = false;

	// Escape in a part of the picker that holds an edit, and the Cancel button, put the colour back to what it was when the popup opened.
	private void OnPickerCanceled(object? sender, EventArgs e)
	{
		SelectedColor = _openedWith;
		DropButton.IsOpen = false;
	}

	// Esc puts back the colour that the field had when the popup opened; Enter keeps the colour and closes the popup. A key in the picker is its own first: it applies a typed value and
	// ends its edit (OnPickerCommitted, OnPickerCanceled), and only a key that it leaves, because no edit is pending, ends the popup here.
	private void OnPreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (!DropButton.IsOpen || IsInPicker(e.OriginalSource))
			return;

		EndPopup(e);
	}

	private void OnKeyDown(object sender, KeyEventArgs e)
	{
		if (DropButton.IsOpen && IsInPicker(e.OriginalSource))
			EndPopup(e);
	}

	private bool IsInPicker(object? source)
		=> source is DependencyObject element && (ReferenceEquals(element, Picker) || Picker.IsAncestorOf(element));

	private void EndPopup(KeyEventArgs e)
	{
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

	private sealed class ArgbColorConverter : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> value is Color color ? ToArgb(color) : ArgbColor.Black;

		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> value is ArgbColor color ? Color.FromRgb(color.R, color.G, color.B) : Colors.Black;
	}

	private sealed class ColorBrushConverter : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> new SolidColorBrush(value is Color color ? color : Colors.Transparent);

		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> throw new NotSupportedException();
	}
}
