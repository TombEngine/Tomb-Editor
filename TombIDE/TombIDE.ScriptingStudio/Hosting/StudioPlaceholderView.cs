using System.Windows;
using System.Windows.Controls;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The empty workbench that the studio shows while the project scope has no content.
/// </summary>
internal sealed class StudioPlaceholderView : UserControl
{
	public StudioPlaceholderView(ILocalizationService localization)
	{
		Content = new TextBlock
		{
			Text = localization["~TombIDE.StudioPlaceholder.Message"],
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap
		};
	}
}
