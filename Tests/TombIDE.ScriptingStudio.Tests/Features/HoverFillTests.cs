using DarkUI.WPF;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The fill of a hovered part of the studio (the row and the group header of the result lists, the command center box) is a translucent tint of the palette. The
/// studio painted them with Brush_HoverHighlight, the opaque brush of DarkUI, which is solid white on the Dark palette: a hovered result was a white bar with its text lost on it.
/// </summary>
[TestClass]
public class HoverFillTests
{
	// The keys that the triggers of mouse over set on a background, in the templates that the studio defines for these parts.
	private static IEnumerable<(string Part, string Key)> FillKeys()
	{
		var results = new ResourceDictionary { Source = new Uri("/TombIDE.ScriptingStudio;component/Features/Results/ResultStyles.xaml", UriKind.Relative) };

		foreach ((string part, ControlTemplate template) in new (string, ControlTemplate)[]
		{
			("result row", TemplateOf((Style)results["Studio_ResultListItem"])),
			("result group header", TemplateOf((Style)results[typeof(ResultGroupHeader)])),
			("command center box", new CommandCenterBox("Go to file or command", static () => { }, static () => string.Empty, static () => string.Empty).Template),
		})
		{
			foreach (Trigger trigger in template.Triggers.OfType<Trigger>())
			{
				if (trigger.Property != UIElement.IsMouseOverProperty)
					continue;

				foreach (Setter setter in trigger.Setters.OfType<Setter>().Where(static setter => setter.Property == Border.BackgroundProperty && setter.Value is DynamicResourceExtension))
					yield return (part, (string)((DynamicResourceExtension)setter.Value).ResourceKey!);
			}
		}
	}

	private static ControlTemplate TemplateOf(Style style)
		=> (ControlTemplate)style.Setters.OfType<Setter>().Single(static setter => setter.Property == Control.TemplateProperty).Value;

	[TestMethod]
	public void TheHoverFillsOfTheStudio_AreTranslucentTints_AndTheirTextReadsOnEveryPalette() => WpfTestHost.Run(() =>
	{
		(string Part, string Key)[] fills = [.. FillKeys()];

		// The result row, the group header and the command center box each have a hover, so a template that lost its trigger is noticed.
		Assert.AreEqual(3, fills.Length, "The templates hold another number of hover fills than the studio defines.");

		var failures = new List<string>();

		NickelonyThemeBridge.Install();

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);

				var surface = ((SolidColorBrush)Application.Current.Resources["Brush_Background"]).Color;
				var text = ((SolidColorBrush)Application.Current.Resources["Brush_Text"]).Color;

				foreach ((string part, string key) in fills)
				{
					var brush = (SolidColorBrush)Application.Current.FindResource(key);
					double alpha = brush.Color.A / 255.0 * brush.Opacity;

					if (alpha is <= 0.0 or >= 0.6)
						failures.Add($"{palette}: the hover fill of the {part} ({key}) paints at an alpha of {alpha:0.00}, which hides the part under it");

					var tinted = Color.FromRgb(
						(byte)((brush.Color.R * alpha) + (surface.R * (1.0 - alpha))),
						(byte)((brush.Color.G * alpha) + (surface.G * (1.0 - alpha))),
						(byte)((brush.Color.B * alpha) + (surface.B * (1.0 - alpha))));

					double ratio = ThemeTestKit.ContrastRatio(text, tinted);

					ContrastReport.Record("HoverFill", $"text on the hover fill of the {part} ({key})", palette.ToString(), $"{text} on {tinted}", ratio, ContrastReport.Secondary);
				}
			}
		}
		finally
		{
			NickelonyThemeBridge.Uninstall();
			ThemeManager.Apply(Theme.Dark);
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
