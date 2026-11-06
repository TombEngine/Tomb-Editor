using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Markup;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TombLib.Scripting.UI.Rendering;

/// <summary>
/// Builds shared hover tooltip content for plain, markdown, and combined hover-diagnostic displays.
/// </summary>
public static class TextHoverToolTipContentFactory
{
	/// <summary>
	/// Creates the visual content for a hover tooltip.
	/// </summary>
	public static FrameworkElement CreateHoverContent(HoverInformation hoverInfo, Brush foreground, Brush background)
	{
		return hoverInfo.Content.Kind == MarkupKind.Markdown
			? MarkdownToolTipRenderer.CreateContent(hoverInfo.Content.Value, foreground, background)
			: MarkdownToolTipRenderer.CreatePlainTextContent(hoverInfo.Content.Value, foreground);
	}

	/// <summary>
	/// Creates the visual content for a combined hover and diagnostic tooltip.
	/// </summary>
	public static FrameworkElement CreateCombinedContent(
		HoverInformation hoverInfo,
		Diagnostic diagnosticInfo,
		Brush foreground,
		Brush background,
		double maxWidth,
		double fontSize,
		Func<DiagnosticSeverity, (SolidColorBrush Border, SolidColorBrush Background)> getDiagnosticColors)
	{
		(SolidColorBrush diagnosticBorder, SolidColorBrush diagnosticBackground) = getDiagnosticColors(diagnosticInfo.Severity);

		var panel = new StackPanel { MaxWidth = maxWidth };
		panel.Children.Add(CreateHoverContent(hoverInfo, foreground, background));

		panel.Children.Add(new Border
		{
			Background = diagnosticBackground,
			BorderBrush = diagnosticBorder,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(3.0),
			Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
			Child = new TextBlock
			{
				Text = diagnosticInfo.Message,
				Foreground = foreground,
				FontFamily = SystemFonts.MessageFontFamily,
				FontSize = fontSize,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = maxWidth
			}
		});

		return panel;
	}
}
