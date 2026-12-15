using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DarkUI.WPF.CustomControls;

[TemplatePart(Name = "PART_ToggleButton", Type = typeof(ToggleButton))]
[TemplatePart(Name = "PART_Popup", Type = typeof(Popup))]
public class DropDownButton : ContentControl
{
	public static readonly DependencyProperty IsOpenProperty;
	public static readonly DependencyProperty DropDownPositionProperty;
	public static readonly DependencyProperty DropDownAlignmentProperty;
	public static readonly DependencyProperty MaxDropDownHeightProperty;
	public static readonly DependencyProperty DropDownContentProperty;
	public static readonly DependencyProperty ActualPlacementProperty;

	private static readonly DependencyPropertyKey s_actualPlacementPropertyKey;

	public bool IsOpen
	{
		get => (bool)GetValue(IsOpenProperty);
		set => SetValue(IsOpenProperty, value);
	}

	public PlacementMode DropDownPosition
	{
		get => (PlacementMode)GetValue(DropDownPositionProperty);
		set => SetValue(DropDownPositionProperty, value);
	}

	/// <summary>
	/// Gets or sets which edge of the button the drop-down lines up with when it opens below (<see cref="PlacementMode.Bottom"/>) or above (<see cref="PlacementMode.Top"/>) it:
	/// <see cref="HorizontalAlignment.Left"/>, the default, lines the left edges up, as the popup does by itself; <see cref="HorizontalAlignment.Right"/> lines the right edges up, so that
	/// a menu that is wider than a button at the right edge of its window opens towards the inside of the window. The other values act as <see cref="HorizontalAlignment.Left"/>.
	/// </summary>
	public HorizontalAlignment DropDownAlignment
	{
		get => (HorizontalAlignment)GetValue(DropDownAlignmentProperty);
		set => SetValue(DropDownAlignmentProperty, value);
	}

	/// <summary>
	/// Gets the placement that the popup of the template uses: <see cref="DropDownPosition"/>, or <see cref="PlacementMode.Custom"/> when the drop-down is lined up with the right edge of the
	/// button (<see cref="DropDownAlignment"/>).
	/// </summary>
	public PlacementMode ActualPlacement => (PlacementMode)GetValue(ActualPlacementProperty);

	public double MaxDropDownHeight
	{
		get => (double)GetValue(MaxDropDownHeightProperty);
		set => SetValue(MaxDropDownHeightProperty, value);
	}

	public object? DropDownContent
	{
		get => GetValue(DropDownContentProperty);
		set => SetValue(DropDownContentProperty, value);
	}

	public ToggleButton? ToggleButton { get; set; }
	public Popup? Popup { get; set; }

	static DropDownButton()
	{
		IsOpenProperty = DependencyProperty.Register(
			nameof(IsOpen),
			typeof(bool),
			typeof(DropDownButton),
			new PropertyMetadata(false));

		DropDownPositionProperty = DependencyProperty.Register(
			nameof(DropDownPosition),
			typeof(PlacementMode),
			typeof(DropDownButton),
			new PropertyMetadata(PlacementMode.Bottom, OnPlacementChanged));

		DropDownAlignmentProperty = DependencyProperty.Register(
			nameof(DropDownAlignment),
			typeof(HorizontalAlignment),
			typeof(DropDownButton),
			new PropertyMetadata(HorizontalAlignment.Left, OnPlacementChanged));

		s_actualPlacementPropertyKey = DependencyProperty.RegisterReadOnly(
			nameof(ActualPlacement),
			typeof(PlacementMode),
			typeof(DropDownButton),
			new PropertyMetadata(PlacementMode.Bottom));

		ActualPlacementProperty = s_actualPlacementPropertyKey.DependencyProperty;

		MaxDropDownHeightProperty = DependencyProperty.Register(
			nameof(MaxDropDownHeight),
			typeof(double),
			typeof(DropDownButton),
			new PropertyMetadata(SystemParameters.PrimaryScreenHeight / 2.0));

		DropDownContentProperty = DependencyProperty.Register(
			nameof(DropDownContent),
			typeof(object),
			typeof(DropDownButton),
			new PropertyMetadata(null));
	}

	public override void OnApplyTemplate()
	{
		base.OnApplyTemplate();

		ToggleButton = GetTemplateChild("PART_ToggleButton") as ToggleButton;
		Popup = GetTemplateChild("PART_Popup") as Popup;

		if (Popup is not null)
			Popup.CustomPopupPlacementCallback = PlaceAlignedToTheRight;
	}

	private static void OnPlacementChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
	{
		var button = (DropDownButton)sender;
		bool lineUpRight = button.DropDownAlignment == HorizontalAlignment.Right && button.DropDownPosition is PlacementMode.Bottom or PlacementMode.Top;

		button.SetValue(s_actualPlacementPropertyKey, lineUpRight ? PlacementMode.Custom : button.DropDownPosition);
	}

	// Below the button (or above it), with the right edge of the popup on the right edge of the button.
	private CustomPopupPlacement[] PlaceAlignedToTheRight(Size popupSize, Size targetSize, Point offset)
	{
		double y = DropDownPosition == PlacementMode.Top ? -popupSize.Height : targetSize.Height;

		return [new CustomPopupPlacement(new Point(targetSize.Width - popupSize.Width, y), PopupPrimaryAxis.Horizontal)];
	}
}
