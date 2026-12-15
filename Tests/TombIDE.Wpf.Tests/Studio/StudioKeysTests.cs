using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Studio;
using TombIDE.Wpf.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Input;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Studio;

/// <summary>
/// The keys of the shell while the focus is in a Scripting Studio (plan step 8.1), routed through the real key bindings and the real router of the window: the studio has every key first, F4
/// launches the game when the studio lets it through (it walks the results of a search with it otherwise, as in the old IDE), and a key that the studio has for itself never reaches the shell.
/// </summary>
[TestClass]
public class StudioKeysTests
{
	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	private readonly List<string> _folders = [];

	// The Script page of a session that the test navigates to, with the empty page for a view.
	private sealed class ScriptPageFactory : ISessionPageFactory
	{
		public string Id => ShellPageIds.Script;

		public string TitleKey => "TombIDE.Shell.Modes.Script.Title";

		public ShellPageViewModel Create(ProjectSessionViewModel session)
			=> new EmptySessionPageViewModel(session);
	}

	// A key press as the input manager raises it: the preview event from the window down to the element, then, when nothing took it, the event that bubbles back up.
	private static void Press(UIElement target, Key key)
	{
		PresentationSource source = PresentationSource.FromVisual(target) ?? throw new AssertFailedException("The element is not in a window.");
		var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

		target.RaiseEvent(preview);

		if (!preview.Handled)
			target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
	}

	// A press of a mouse button as the input manager raises it: the event bubbles from the element up to the window.
	private static void Click(UIElement target, MouseButton button)
		=> target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = Mouse.MouseDownEvent, Source = target });

	[TestCleanup]
	public void DeleteFolders()
	{
		foreach (string folder in _folders.Where(Directory.Exists))
			Directory.Delete(folder, recursive: true);
	}

	[TestMethod]
	public void F4InAStudio_LaunchesTheGameWhenTheStudioLetsItThrough_AndOnlyThen() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Key Project", EngineIds.Ten));

		_ = WpfTestHost.Await(session.StartAsync());

		// The studio's own router reads the keys in the preview phase on its view, below the window, as the workbench of the studio does.
		bool studioWalksResults = false;
		var editor = new TextBox();
		var studioView = new Border { Child = editor };

		studioView.PreviewKeyDown += (_, e) =>
		{
			if (studioWalksResults && e.Key is Key.F4)
				e.Handled = true;
		};

		var window = new Window { Content = new StudioSurface { Child = studioView }, Width = 300, Height = 200, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };
		StudioFocus focus = StudioFocus.Over(() => editor);
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text, focus);
		var host = new CommandHost();

		_ = host.Register(contributor);

		string folder = Path.Combine(Path.GetTempPath(), "tombide-studio-keys-" + Guid.NewGuid().ToString("N"));

		_folders.Add(folder);

		WorkbenchKeyBindings keys = WpfTestHost.Await(WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), Path.Combine(folder, "ShellKeyBindings.json"), new NoEditor()));
		using var router = new WorkbenchKeyRouter(keys);

		try
		{
			window.Show();

			using IDisposable attachment = router.Attach(window);
			using IDisposable fallThrough = StudioKeyFallThrough.Attach(window, keys, focus);

			Press(editor, Key.F4);
			WpfTestHost.WaitUntil(() => parts.Starter.Programs.Count == 1, "F4 that the studio let through launched the game");

			// With results to walk the studio takes F4, and the game is not launched.
			studioWalksResults = true;
			Press(editor, Key.F4);
			WpfTestHost.Flush();

			Assert.AreEqual(1, parts.Starter.Programs.Count);

			// F3 is the studio's (find the next match): F3 never opened the folder since Shift+Alt+R became its key, and the studio's own Shift+Alt+R does that inside the studio.
			Press(editor, Key.F3);
			WpfTestHost.Flush();

			Assert.AreEqual(0, parts.Starter.Folders.Count);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void TheMouseBackAndForwardButtonsInAStudio_FallThroughToTheHistoryOfTheShell() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts([new EmptySessionPageFactory(), new ScriptPageFactory()]);
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Mouse Project", EngineIds.Ten));

		_ = WpfTestHost.Await(session.StartAsync());
		_ = session.NavigateTo(ShellPageIds.Script);

		var editor = new TextBox();
		var window = new Window { Content = new StudioSurface { Child = new Border { Child = editor } }, Width = 300, Height = 200, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };
		StudioFocus focus = StudioFocus.Over(() => editor);
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text, focus);
		var host = new CommandHost();

		_ = host.Register(contributor);

		string folder = Path.Combine(Path.GetTempPath(), "tombide-studio-mouse-" + Guid.NewGuid().ToString("N"));

		_folders.Add(folder);

		WorkbenchKeyBindings keys = WpfTestHost.Await(WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), Path.Combine(folder, "ShellKeyBindings.json"), new NoEditor()));
		using var router = new WorkbenchKeyRouter(keys);

		try
		{
			window.Show();

			using IDisposable attachment = router.Attach(window);
			using IDisposable fallThrough = StudioKeyFallThrough.Attach(window, keys, focus);

			Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);

			Click(editor, MouseButton.XButton1);
			WpfTestHost.Flush();

			Assert.AreNotEqual(ShellPageIds.Script, session.Navigation.Current?.PageId, "The back button of the mouse went back in the history of the shell, from inside the studio.");

			Click(editor, MouseButton.XButton2);
			WpfTestHost.Flush();

			Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId, "The forward button went forward.");
		}
		finally
		{
			window.Close();
		}
	});
}
