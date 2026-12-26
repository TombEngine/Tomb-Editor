using Nickelony.CodeKit.Markdown;
using Nickelony.CodeKit.Markdown.Wpf;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The row of links under the text of a hover card ("Go to Definition (F12) | Find References (Shift+F12)"): each link acts on the hovered item, and the keys of the command that
/// does the same for the caret stand beside it as secondary text.
/// </summary>
/// <remarks>
/// The row is made of elements rather than of Markdown, because Markdown has no secondary text. It takes the colors of the Markdown theme of the popup (the link color and the
/// muted color of the theme dictionary of the renderer, or the colors that the host set on the theme), so it reads as part of the card.
/// </remarks>
internal static class HoverActionRow
{
	/// <summary>
	/// One link of the row.
	/// </summary>
	/// <param name="Text">The text of the link.</param>
	/// <param name="Shortcut">The keys of the command that does the same for the caret, or <see langword="null"/> for none.</param>
	/// <param name="Invoke">What the link does when it is clicked.</param>
	public sealed record Entry(string Text, string? Shortcut, Action Invoke);

	// What the muted color of the renderer is made of when the host sets the colors of its theme itself.
	private const double MutedBlendRatio = 0.45;

	private const string Separator = " | ";

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="entries">The links, in the order they show.</param>
	/// <param name="theme">The Markdown theme of the popup, which gives the font and the colors.</param>
	/// <returns>The element to show under the text of the card.</returns>
	public static FrameworkElement Create(IReadOnlyList<Entry> entries, MarkdownRenderTheme theme)
	{
		var block = new TextBlock
		{
			FontFamily = string.IsNullOrWhiteSpace(theme.BodyFontFamily) ? SystemFonts.MessageFontFamily : new FontFamily(theme.BodyFontFamily),
			FontSize = theme.BodyFontSize,
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = theme.MaxWidth,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};

		SetForeground(block, TextBlock.ForegroundProperty, theme.Foreground, MarkdownResourceKeys.MarkdownRendererForeground);

		for (int i = 0; i < entries.Count; i++)
		{
			if (i > 0)
				block.Inlines.Add(CreateMuted(Separator, theme));

			block.Inlines.Add(CreateLink(entries[i], theme));

			if (entries[i].Shortcut is { Length: > 0 } shortcut)
				block.Inlines.Add(CreateMuted($" ({shortcut})", theme));
		}

		return block;
	}

	private static Hyperlink CreateLink(Entry entry, MarkdownRenderTheme theme)
	{
		var link = new Hyperlink(new Run(entry.Text)) { Cursor = Cursors.Hand };

		SetForeground(link, TextElement.ForegroundProperty, theme.LinkForeground, MarkdownResourceKeys.MarkdownRendererLinkForeground);

		// The popup never takes the keyboard focus, so the link works by pointer, and a press on it keeps the popup open until the action hides it.
		link.Click += (_, e) =>
		{
			e.Handled = true;
			entry.Invoke();
		};

		return link;
	}

	private static Run CreateMuted(string text, MarkdownRenderTheme theme)
	{
		var run = new Run(text);

		if (theme is { Foreground: { } foreground, SurfaceBackground: { } surface })
			run.Foreground = new SolidColorBrush(ToColor(ArgbColor.Blend(foreground, surface, MutedBlendRatio)));
		else
			run.SetResourceReference(TextElement.ForegroundProperty, MarkdownResourceKeys.MarkdownRendererMutedForeground);

		return run;
	}

	// A color that the theme sets is an explicit override; otherwise the element refers to the key of the theme dictionary, so it follows the theme variant of the popup.
	private static void SetForeground(FrameworkContentElement element, DependencyProperty property, ArgbColor? color, ComponentResourceKey key)
	{
		if (color is { } explicitColor)
			element.SetValue(property, new SolidColorBrush(ToColor(explicitColor)));
		else
			element.SetResourceReference(property, key);
	}

	private static void SetForeground(FrameworkElement element, DependencyProperty property, ArgbColor? color, ComponentResourceKey key)
	{
		if (color is { } explicitColor)
			element.SetValue(property, new SolidColorBrush(ToColor(explicitColor)));
		else
			element.SetResourceReference(property, key);
	}

	private static Color ToColor(ArgbColor color)
		=> Color.FromArgb(color.A, color.R, color.G, color.B);
}
