using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DarkUI.WPF.CustomControls;

public class ColorPickerButton : Button
{
	public static readonly DependencyProperty SelectedColorProperty;

	public Color SelectedColor
	{
		get => (Color)GetValue(SelectedColorProperty);
		set => SetValue(SelectedColorProperty, value);
	}

	static ColorPickerButton()
	{
		SelectedColorProperty = DependencyProperty.Register(
			nameof(SelectedColor),
			typeof(Color),
			typeof(ColorPickerButton),
			new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
	}

	// The swatch is painted on change only, so paint the default colour once; a Background set in XAML still wins.
	public ColorPickerButton()
		=> Background = new SolidColorBrush(SelectedColor);

	protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
	{
		base.OnPropertyChanged(e);

		if (e.Property == SelectedColorProperty)
			Background = new SolidColorBrush(SelectedColor);
	}
}
