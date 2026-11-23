using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Compiler Output pane (phase 7): its error and warning colours are the ones of the editor theme, and follow it when the theme changes.
/// </summary>
[TestClass]
public class OutputViewTests
{
	private static Color ForegroundOf(OutputView view, int index)
	{
		view.UpdateLayout();

		var container = (ListBoxItem)view.Lines.ItemContainerGenerator.ContainerFromIndex(index);
		TextBlock text = FindText(container);

		return ((SolidColorBrush)text.Foreground).Color;
	}

	private static TextBlock FindText(DependencyObject parent)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);

			if (child is TextBlock block)
				return block;

			if (FindText(child) is { } found)
				return found;
		}

		return null!;
	}

	[TestMethod]
	public void TheErrorAndWarningColours_AreTheEditorThemeBrushes_AndFollowAChangeOfTheTheme() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		var window = new Window { Content = view, Width = 600, Height = 300 };

		window.Show();

		output.Append("plain");
		output.Append("an error", DiagnosticSeverity.Error);
		output.Append("a warning", DiagnosticSeverity.Warning);

		view.UpdateLayout();

		var error = (SolidColorBrush)Application.Current.FindResource(EditorResourceKeys.DiagnosticsRendererErrorBrush);
		var warning = (SolidColorBrush)Application.Current.FindResource(EditorResourceKeys.DiagnosticsRendererWarningBrush);

		Assert.AreEqual(error.Color, ForegroundOf(view, 1), "An error line has the colour of the squiggle of an error.");
		Assert.AreEqual(warning.Color, ForegroundOf(view, 2));
		Assert.AreNotEqual(error.Color, ForegroundOf(view, 0), "A plain line keeps the text colour.");

		// A theme writes its own brush into the application resources, and the line follows it without being rebuilt.
		Application.Current.Resources[EditorResourceKeys.DiagnosticsRendererErrorBrush] = new SolidColorBrush(Colors.HotPink);

		try
		{
			view.UpdateLayout();

			Assert.AreEqual(Colors.HotPink, ForegroundOf(view, 1));
		}
		finally
		{
			Application.Current.Resources[EditorResourceKeys.DiagnosticsRendererErrorBrush] = error;
			window.Close();
		}

		await Task.CompletedTask;
	});
}
