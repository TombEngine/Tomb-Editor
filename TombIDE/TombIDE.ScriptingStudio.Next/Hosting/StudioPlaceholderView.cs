using System.Windows;
using System.Windows.Controls;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The empty workbench of the new studio, until the workbench view is built (plan phase 5, "Workbench view").
/// </summary>
internal sealed class StudioPlaceholderView : UserControl
{
	public StudioPlaceholderView(ILocalizationService localization)
	{
		Content = new TextBlock
		{
			Text = localization["~TombIDE.StudioPlaceholderView.Message"],
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap
		};
	}
}
