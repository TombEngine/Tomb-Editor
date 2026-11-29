using System.Windows;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Wpf.Tests.Infrastructure;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// What the tests of the views of the Level Manager share: finding elements in the visual tree, and a project that is open on the Level Manager.
/// </summary>
internal static class LevelViewTestSupport
{
	public static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T deeper in FindAll<T>(child))
				yield return deeper;
		}
	}

	public static string AutomationId(DependencyObject element)
		=> System.Windows.Automation.AutomationProperties.GetAutomationId(element);

	public static T ById<T>(DependencyObject root, string id)
		where T : DependencyObject
		=> FindAll<T>(root).First(element => AutomationId(element) == id);

	public static (ProjectSessionViewModel Session, LevelManagerPageViewModel Page) OpenLevelManager(ShellParts parts, string engineId = EngineIds.Ten)
	{
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", engineId));
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		WpfTestHost.Await(page.Loaded);

		return (session, page);
	}
}
