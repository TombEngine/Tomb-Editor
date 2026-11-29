using System;
using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The first band of an <see cref="InfoBar"/>: three children, the glyph, the text and the actions, in that order. The glyph and the actions are centred on the first 24 px of the band,
/// where the first line of the text is. The actions sit at the right of the text; when the text would get less than <see cref="MinimumTextWidth"/> beside them they move under it,
/// right-aligned, and the text takes the whole width.
/// </summary>
internal sealed class InfoBarBandPanel : Panel
{
	/// <summary>Identifies the <see cref="MinimumTextWidth"/> dependency property.</summary>
	public static readonly DependencyProperty MinimumTextWidthProperty = DependencyProperty.Register(
		nameof(MinimumTextWidth), typeof(double), typeof(InfoBarBandPanel),
		new FrameworkPropertyMetadata(320.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

	private const double IconGap = 8;
	private const double ActionsGap = 16;

	private bool _isStacked;

	/// <summary>Gets or sets the width that the text needs beside the actions.</summary>
	public double MinimumTextWidth
	{
		get => (double)GetValue(MinimumTextWidthProperty);
		set => SetValue(MinimumTextWidthProperty, value);
	}

	/// <summary>Gets a value indicating whether the actions are under the text.</summary>
	public bool IsStacked => _isStacked;

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		if (InternalChildren.Count < 3)
			return default;

		UIElement icon = InternalChildren[0];
		UIElement text = InternalChildren[1];
		UIElement actions = InternalChildren[2];

		icon.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		actions.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

		double width = availableSize.Width;
		double textStart = icon.DesiredSize.Width + IconGap;
		double actionsWidth = actions.DesiredSize.Width;
		bool hasActions = actions.Visibility != Visibility.Collapsed && actionsWidth > 0;
		double beside = width - textStart - ActionsGap - actionsWidth;

		_isStacked = hasActions && !double.IsInfinity(width) && beside < MinimumTextWidth;

		double textWidth = double.IsInfinity(width) ? double.PositiveInfinity : Math.Max(0, width - textStart - (hasActions && !_isStacked ? ActionsGap + actionsWidth : 0));

		text.Measure(new Size(textWidth, double.PositiveInfinity));

		double textHeight = Math.Max(InfoBar.BandHeight, text.DesiredSize.Height);
		double height = _isStacked ? textHeight + actions.DesiredSize.Height : Math.Max(textHeight, hasActions ? actions.DesiredSize.Height : 0);
		double desiredWidth = textStart + text.DesiredSize.Width + (hasActions && !_isStacked ? ActionsGap + actionsWidth : 0);

		return new Size(double.IsInfinity(width) ? desiredWidth : width, height);
	}

	/// <inheritdoc/>
	protected override Size ArrangeOverride(Size finalSize)
	{
		if (InternalChildren.Count < 3)
			return finalSize;

		UIElement icon = InternalChildren[0];
		UIElement text = InternalChildren[1];
		UIElement actions = InternalChildren[2];

		double textStart = icon.DesiredSize.Width + IconGap;
		double actionsWidth = actions.DesiredSize.Width;
		bool hasActions = actions.Visibility != Visibility.Collapsed && actionsWidth > 0;
		double textWidth = Math.Max(0, finalSize.Width - textStart - (hasActions && !_isStacked ? ActionsGap + actionsWidth : 0));
		double textHeight = Math.Max(InfoBar.BandHeight, text.DesiredSize.Height);

		icon.Arrange(new Rect(0, (InfoBar.BandHeight - icon.DesiredSize.Height) / 2, icon.DesiredSize.Width, icon.DesiredSize.Height));
		text.Arrange(new Rect(textStart, 0, textWidth, textHeight));

		if (hasActions)
		{
			double x = finalSize.Width - actionsWidth;
			double y = _isStacked ? textHeight : (InfoBar.BandHeight - actions.DesiredSize.Height) / 2;

			actions.Arrange(new Rect(x, y, actionsWidth, actions.DesiredSize.Height));
		}
		else
		{
			actions.Arrange(new Rect(0, 0, 0, 0));
		}

		return finalSize;
	}
}
