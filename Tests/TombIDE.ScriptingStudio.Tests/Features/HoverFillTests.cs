using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Wpf.Palette;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The fill of a hovered part of the studio (the row and the group header of the result lists, the command center box) is an overlay of the palette that paints something, and
/// the text of the palette reads on the surface with it. The studio painted them with Brush_HoverHighlight, the opaque brush of DarkUI, which is solid white on the Dark palette:
/// a hovered result was a white bar with its text lost on it.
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
			// A part that is drawn by a ControlChrome (the DarkUI list row and group header) shows its hover as the overlay of the chrome; a template of the studio sets a background.
			foreach (TriggerBase trigger in template.Triggers.Where(static trigger => HoversOn(trigger)))
			{
				foreach (Setter setter in SettersOf(trigger).Where(static setter => setter.Property == Border.BackgroundProperty || setter.Property == ControlChrome.OverlayBrushProperty).Where(static setter => setter.Value is DynamicResourceExtension))
					yield return (part, (string)((DynamicResourceExtension)setter.Value).ResourceKey!);
			}
		}
	}

	private static bool HoversOn(TriggerBase trigger)
		=> trigger switch
		{
			Trigger single => single.Property == UIElement.IsMouseOverProperty,
			MultiTrigger multi => multi.Conditions.Any(static condition => condition.Property == UIElement.IsMouseOverProperty && Equals(condition.Value, true)),
			_ => false
		};

	private static IEnumerable<Setter> SettersOf(TriggerBase trigger)
		=> trigger switch
		{
			Trigger single => single.Setters.OfType<Setter>(),
			MultiTrigger multi => multi.Setters.OfType<Setter>(),
			_ => []
		};

	// The template of a style, or of the style that it is based on.
	private static ControlTemplate TemplateOf(Style style)
	{
		for (Style? current = style; current is not null; current = current.BasedOn)
		{
			if (current.Setters.OfType<Setter>().FirstOrDefault(static setter => setter.Property == Control.TemplateProperty)?.Value is ControlTemplate template)
				return template;
		}

		throw new InvalidOperationException("The style has no template.");
	}

	[TestMethod]
	public void TheHoverFillsOfTheStudio_PaintOverlaysOfThePalette_AndTheirTextReadsOnEveryPalette() => WpfTestHost.Run(() =>
	{
		(string Part, string Key)[] fills = [.. FillKeys()];

		// The result row, the group header and the command center box each have a hover, so a template that lost its trigger is noticed.
		Assert.AreEqual(3, fills.Length, "The templates hold another number of hover fills than the studio defines.");

		var failures = new List<string>();

		NickelonyThemeBridge.EnsureRegistered(WpfTestHost.Themes);

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);

				var surface = ((SolidColorBrush)Application.Current.Resources["Brush_Surface"]).Color;
				var text = ((SolidColorBrush)Application.Current.Resources["Brush_Text"]).Color;

				foreach ((string part, string key) in fills)
				{
					var brush = (SolidColorBrush)Application.Current.FindResource(key);
					double alpha = brush.Color.A / 255.0 * brush.Opacity;

					if (alpha <= 0.0)
						failures.Add($"{palette}: the hover fill of the {part} ({key}) paints nothing");

					var tinted = Color.FromRgb(
						(byte)((brush.Color.R * alpha) + (surface.R * (1.0 - alpha))),
						(byte)((brush.Color.G * alpha) + (surface.G * (1.0 - alpha))),
						(byte)((brush.Color.B * alpha) + (surface.B * (1.0 - alpha))));

					double ratio = ThemeTestKit.ContrastRatio(text, tinted);

					ContrastReport.Record("HoverFill", $"text on the hover fill of the {part} ({key})", palette.ToString(), $"{text} on {tinted}", ratio, ContrastReport.Secondary);

					if (ratio < ContrastReport.Secondary)
						failures.Add($"{palette}: the text of the {part} reads at {ratio:0.0}:1 on its hover fill ({key})");
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
