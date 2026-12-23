using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The panel of a long drop-down list: it makes only the entries in view, and is as wide as the widest of all entries, so the drop-down opens in the size it has when every entry is made and
/// does not change it while it scrolls.
/// </summary>
/// <remarks>Only for a <see cref="ComboBox"/> whose entries show the text of their item: it finds the widest entries by their text.</remarks>
public class TextListPanel : VirtualizingStackPanel
{
	// The width of a text is first added up from its characters, which can be a little off, so this many of the widest texts are measured as real entries.
	private const int MeasuredEntries = 8;
	private const int SampleLength = 16;

	private double? _widestEntry;

	/// <summary>Initializes a new instance of the <see cref="TextListPanel"/> class.</summary>
	public TextListPanel()
		=> IsVisibleChanged += (_, _) => ForgetWidestEntry(); // An item that was renamed since the list was open last does not say so.

	/// <inheritdoc/>
	protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
	{
		ForgetWidestEntry();
		base.OnItemsChanged(sender, args);
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size constraint)
	{
		Size size = base.MeasureOverride(constraint);

		size.Width = Math.Min(constraint.Width, Math.Max(size.Width, _widestEntry ??= MeasureWidestEntry()));

		return size;
	}

	private void ForgetWidestEntry()
	{
		_widestEntry = null;
		InvalidateMeasure();
	}

	private double MeasureWidestEntry()
	{
		if (ItemsControl.GetItemsOwner(this) is not { HasItems: true } owner)
			return 0.0;

		var characters = new Dictionary<char, double>();

		string[] widest =
		[
			.. owner.Items.Cast<object?>()
				.Select(static item => item?.ToString() ?? string.Empty)
				.OrderByDescending(text => EstimateWidth(text, characters))
				.Take(MeasuredEntries)
		];

		// The entry is a child for its fonts and styles only: it is never arranged or drawn.
		var entry = new ComboBoxItem { Style = owner.ItemContainerStyle ?? TryFindResource(typeof(ComboBoxItem)) as Style };
		double width = 0.0;

		AddVisualChild(entry);

		try
		{
			foreach (string text in widest)
			{
				entry.Content = text;
				entry.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
				width = Math.Max(width, entry.DesiredSize.Width);
			}
		}
		finally
		{
			RemoveVisualChild(entry);
		}

		return width;
	}

	private double EstimateWidth(string text, Dictionary<char, double> characters)
	{
		double width = 0.0;

		foreach (char character in text)
		{
			if (!characters.TryGetValue(character, out double characterWidth))
				characters.Add(character, characterWidth = MeasureCharacter(character));

			width += characterWidth;
		}

		return width;
	}

	private double MeasureCharacter(char character)
	{
		var typeface = new Typeface(TextElement.GetFontFamily(this), TextElement.GetFontStyle(this), TextElement.GetFontWeight(this), TextElement.GetFontStretch(this));

		return new FormattedText(new string(character, SampleLength), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, TextElement.GetFontSize(this), Brushes.Black, null,
			TextOptions.GetTextFormattingMode(this), VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
	}
}
