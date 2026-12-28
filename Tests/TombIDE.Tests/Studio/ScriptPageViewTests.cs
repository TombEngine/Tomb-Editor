using DarkUI.WPF.CustomControls;
using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using static TombIDE.Tests.Infrastructure.VisualTree;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Studio;

/// <summary>
/// The Script mode in the window: the view offers its surface and its window to the session each time it is loaded and takes the studio out of the surface when it is unloaded, so the
/// studio of the session survives the view that is built again; and while the focus is in the studio, the keys that it binds for itself are not the shell's.
/// </summary>
[TestClass]
public class ScriptPageViewTests
{
	private static DependencyObject FindVisualRoot(DependencyObject element)
	{
		DependencyObject current = element;

		while (VisualTreeHelper.GetParent(current) is { } parent)
			current = parent;

		return current;
	}

	[TestMethod]
	public void TheNoticeRegionAboveTheStudioHasItsGapUnderTheLastNoticeAndTheStudioFillsThePageWithoutOne() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts([new ScriptPageFactory(EchoLocalizer.Create())]);

		// The fixtures are projects of the older XML format, so opening one converts it and gives the notice.
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("View Project", EngineIds.Ten));
		var window = new Window { Width = 800, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			// The composition of the shell window: the notice region over the page.
			var view = new ScriptPageView { DataContext = session.CurrentPage };
			var host = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
			var region = new NoticeRegionView { DataContext = parts.Shell.Notices };

			Grid.SetRow(view, 1);
			host.Children.Add(region);
			host.Children.Add(view);

			window.Content = host;
			window.Show();
			WpfTestHost.Flush();

			InfoBar bar = FindAll<InfoBar>(region).Single(static candidate => AutomationProperties.GetAutomationId(candidate) == "ConversionNotice");
			StudioSurface surface = FindAll<StudioSurface>(view).Single();
			Point barTopLeft = bar.TranslatePoint(new Point(0, 0), host);

			Assert.AreEqual(16.0, barTopLeft.X, 0.5, "The notice is inset by 16 px.");
			Assert.AreEqual(16.0, barTopLeft.Y, 0.5, "The notice is 16 px under the title bar.");
			Assert.AreEqual(bar.TranslatePoint(new Point(0, bar.ActualHeight), host).Y + 16.0, surface.TranslatePoint(new Point(0, 0), host).Y, 0.5, "The studio starts 16 px under the notice.");

			Button dismiss = FindAll<Button>(bar).Single(static button => AutomationProperties.GetAutomationId(button) == "DismissNotice");

			dismiss.Command.Execute(null);
			WpfTestHost.Flush();
			host.UpdateLayout();

			Assert.AreEqual(0.0, surface.TranslatePoint(new Point(0, 0), host).Y, 0.5, "The notice is dismissed and the studio fills the page.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void LoadingTheView_OffersItsSurfaceAndItsWindow_AndUnloadingItTakesTheStudioOut() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts([new ScriptPageFactory(EchoLocalizer.Create())]);
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("View Project", EngineIds.Ten));
		FakeStudio studio = parts.Studios.Studios["View Project"];
		var window = new Window { Width = 400, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Content = new ScriptPageView { DataContext = new ScriptPageViewModel(session, "Script") };
			window.Show();
			WpfTestHost.Flush();

			var target = (StudioHostTarget?)studio.MountedInto;

			Assert.IsNotNull(target, "The studio is mounted when the view is loaded.");
			Assert.AreSame(window, target.Owner, "The window comes from the tree of the view, not from a global lookup.");
			Assert.IsInstanceOfType(target.Surface, typeof(StudioSurface));

			window.Content = null;
			WpfTestHost.Flush();

			Assert.IsNull(studio.MountedInto, "The view went away: the studio is out of its surface, and still running.");
			Assert.AreEqual(1, studio.Unmounted.Count);
			Assert.AreSame(target, studio.Unmounted[0]);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AViewThatIsBuiltAgain_ShowsTheSameStudioInItsOwnSurface() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts([new ScriptPageFactory(EchoLocalizer.Create())]);
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Again Project", EngineIds.Ten));
		FakeStudio studio = parts.Studios.Studios["Again Project"];
		var window = new Window { Width = 400, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };
		var page = new ScriptPageViewModel(session, "Script");

		try
		{
			var first = new ScriptPageView { DataContext = page };

			window.Content = first;
			window.Show();
			WpfTestHost.Flush();

			var firstTarget = (StudioHostTarget)studio.MountedInto!;

			window.Content = null;
			WpfTestHost.Flush();

			var second = new ScriptPageView { DataContext = page };

			window.Content = second;
			WpfTestHost.Flush();

			var secondTarget = (StudioHostTarget?)studio.MountedInto;

			Assert.IsNotNull(secondTarget);
			Assert.AreNotSame(firstTarget.Surface, secondTarget.Surface, "A new view has a surface of its own.");
			Assert.AreEqual(2, studio.Mounts);
			Assert.AreEqual(1, studio.Starts, "The studio is started once, by the session, and never by a view.");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void TheStudiosOfTwoSessions_AreShownOneAtATimeInTheSameWindow() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts([new ScriptPageFactory(EchoLocalizer.Create())]);
		ProjectSessionViewModel first = WpfTestHost.Await(parts.OpenAsync("Page One", EngineIds.Ten));
		ProjectSessionViewModel second = WpfTestHost.Await(parts.OpenAsync("Page Two", EngineIds.Trng));
		FakeStudio studioOne = parts.Studios.Studios["Page One"];
		FakeStudio studioTwo = parts.Studios.Studios["Page Two"];
		var window = new Window { Width = 400, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Content = new ScriptPageView { DataContext = new ScriptPageViewModel(first, "Script") };
			window.Show();
			WpfTestHost.Flush();

			Assert.IsNotNull(studioOne.MountedInto);
			Assert.IsNull(studioTwo.MountedInto);

			// The shell swaps the page of the window when another session comes to the front.
			window.Content = new ScriptPageView { DataContext = new ScriptPageViewModel(second, "Script") };
			WpfTestHost.Flush();

			Assert.IsNull(studioOne.MountedInto, "The studio of the project that went to the background is out of the window.");
			Assert.IsNotNull(studioTwo.MountedInto);
			Assert.AreEqual(1, studioOne.Starts);
			Assert.AreEqual(1, studioTwo.Starts);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void TheSameViewShowingThePageOfAnotherSession_TakesTheFirstStudioOutAndPutsTheSecondIn() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts([new ScriptPageFactory(EchoLocalizer.Create())]);
		ProjectSessionViewModel first = WpfTestHost.Await(parts.OpenAsync("Swap One", EngineIds.Ten));
		ProjectSessionViewModel second = WpfTestHost.Await(parts.OpenAsync("Swap Two", EngineIds.Trng));
		FakeStudio studioOne = parts.Studios.Studios["Swap One"];
		FakeStudio studioTwo = parts.Studios.Studios["Swap Two"];
		var window = new Window { Width = 400, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };
		var view = new ScriptPageView { DataContext = new ScriptPageViewModel(first, "Script") };

		try
		{
			window.Content = view;
			window.Show();
			WpfTestHost.Flush();

			Assert.IsNotNull(studioOne.MountedInto);

			// The shell shows another session in front: a data template for the same type of page keeps the view and changes only its data context, so no Loaded or Unloaded is raised.
			view.DataContext = new ScriptPageViewModel(second, "Script");
			WpfTestHost.Flush();

			Assert.IsNull(studioOne.MountedInto, "The studio of the project that went to the background left the surface.");
			Assert.IsNotNull(studioTwo.MountedInto, "The studio of the project in front is in the surface now.");
			Assert.AreSame(((StudioHostTarget)studioTwo.MountedInto).Surface, ((StudioHostTarget)studioOne.Unmounted.Single()).Surface, "It is the same surface: only the studio in it changed.");

			view.DataContext = new ScriptPageViewModel(first, "Script");
			WpfTestHost.Flush();

			Assert.IsNotNull(studioOne.MountedInto, "Back to the first project: its studio is shown again.");
			Assert.IsNull(studioTwo.MountedInto);
			Assert.AreEqual(2, studioOne.Mounts);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void TheFocusInAStudio_IsFoundFromAnyElementBelowItsSurface() => WpfTestHost.Run(() =>
	{
		var surface = new StudioSurface();
		var editor = new TextBox();
		var panel = new StackPanel();
		var outside = new TextBox();

		panel.Children.Add(editor);
		surface.Child = panel;

		Assert.AreSame(surface, StudioSurface.FindAbove(editor));
		Assert.AreSame(surface, StudioSurface.FindAbove(surface));
		Assert.IsNull(StudioSurface.FindAbove(outside));
		Assert.IsNull(StudioSurface.FindAbove(null));

		Assert.IsTrue(StudioFocus.Over(() => editor).IsInStudio);
		Assert.IsFalse(StudioFocus.Over(() => outside).IsInStudio);
		Assert.IsFalse(StudioFocus.Over(() => null).IsInStudio);
	});

	[TestMethod]
	public void TheFocusInAPopupOfAStudio_IsInTheStudio() => WpfTestHost.Run(() =>
	{
		// A popup of the studio (a palette, a list) is a window of its own: its elements have no visual parent above the popup, and the focus in it is still in the studio.
		var editor = new TextBox();
		var popup = new Popup { Child = editor, StaysOpen = true, Placement = PlacementMode.Absolute, HorizontalOffset = -10000, VerticalOffset = -10000 };
		var surface = new StudioSurface { Child = new Grid { Children = { popup } } };
		var window = new Window { Content = surface, Width = 300, Height = 200, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();
			popup.IsOpen = true;
			WpfTestHost.WaitUntil(() => popup.IsOpen && PresentationSource.FromVisual(editor) is not null, "The popup is open");

			Assert.AreNotSame(window, FindVisualRoot(editor), "The editor is in the window of the popup.");
			Assert.AreSame(surface, StudioSurface.FindAbove(editor));
			Assert.IsTrue(StudioFocus.Over(() => editor).IsInStudio);
		}
		finally
		{
			popup.IsOpen = false;
			window.Close();
		}
	});

	[TestMethod]
	public void WithTheFocusInAStudio_TheKeysThatItBindsAreNotTheShells_AndTheOthersStillWork() => WpfTestHost.Run(() =>
	{
		var editor = new TextBox();
		var surface = new StudioSurface { Child = editor };

		StudioFocus inStudio = StudioFocus.Over(() => editor);
		StudioFocus elsewhere = StudioFocus.Over(() => null);

		// The studio has Ctrl+P and Ctrl+Shift+P (its palettes), F3 (find next), Shift+Alt+R (open the project folder), Ctrl+O (open a file) and Alt+Left and Alt+Right (its history).
		foreach (string commandId in new[] { ShellCommandIds.GoToAnything, ShellCommandIds.ShowAllCommands, ShellCommandIds.OpenProjectFolder, ShellCommandIds.OpenProjectFile, ShellCommandIds.NavigateBack, ShellCommandIds.NavigateForward })
		{
			Assert.IsFalse(inStudio.IsKeyAvailable(commandId), commandId);
			Assert.IsTrue(elsewhere.IsKeyAvailable(commandId), commandId);
		}

		// These work from everywhere, the studio included, but after the studio had the key: F4 walks the results of a search in the studio.
		Assert.IsFalse(inStudio.IsKeyAvailable(ShellCommandIds.LaunchGame));
		Assert.IsFalse(inStudio.IsKeyAvailable(ShellCommandIds.SwitchProject));
		Assert.IsTrue(inStudio.AfterStudio(() => inStudio.IsKeyAvailable(ShellCommandIds.LaunchGame)));
		Assert.IsTrue(inStudio.AfterStudio(() => inStudio.IsKeyAvailable(ShellCommandIds.SwitchProject)));
		Assert.IsFalse(inStudio.AfterStudio(() => inStudio.IsKeyAvailable(ShellCommandIds.OpenProjectFolder)), "Shift+Alt+R is the studio's own command (explorer.openProjectFolder), so the shell does not run it a second time.");
		Assert.IsFalse(inStudio.IsKeyAvailable(ShellCommandIds.LaunchGame), "The phase after the studio ends with its dispatch.");
		Assert.IsTrue(elsewhere.IsKeyAvailable(ShellCommandIds.LaunchGame));
		GC.KeepAlive(surface);
	});

	[TestMethod]
	public void TheShellCommandsOfTheCommandHost_AreUnavailableForTheKeyWhileTheFocusIsInAStudio() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		var editor = new TextBox();
		var surface = new StudioSurface { Child = editor };
		DependencyObject? focused = null;
		_ = WpfTestHost.Await(parts.OpenAsync("Key Project", EngineIds.Ten));

		var contributor = new ShellCommandContributor(parts.Shell, parts.Text, StudioFocus.Over(() => focused));
		var host = new CommandHost();

		_ = host.Register(contributor);

		Dictionary<string, WorkbenchKeyBinding> keys = contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform).ToDictionary(static key => key.CommandId);

		bool HasKey(string commandId)
			=> keys[commandId].AreKeysAvailable!();

		Assert.IsTrue(HasKey(ShellCommandIds.GoToAnything), "No focus in a studio: the key of the shell works.");
		Assert.IsTrue(HasKey(ShellCommandIds.LaunchGame));

		focused = editor;

		Assert.IsFalse(HasKey(ShellCommandIds.GoToAnything), "The studio has the key while the focus is in it, and the key falls through to the editor.");
		Assert.IsFalse(HasKey(ShellCommandIds.LaunchGame), "The studio has F4 first; the fall-through gives the shell what it lets through.");
		Assert.IsTrue(host.CanRun(ShellCommandIds.LaunchGame) == parts.Shell.LaunchGameCommand.CanExecute(null), "The rule is for the key alone.");

		GC.KeepAlive(surface);
	});
}
