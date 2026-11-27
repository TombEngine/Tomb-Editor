using Nickelony.Toolkit.KeyBindings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The shortcuts of the shell over the real key bindings of the workbench (plan step 4.6): the declarations of the contributor are accepted without conflicts, the defaults resolve to the text that
/// the design shows, and a rebind is kept in the file of the user and restored by a reset.
/// </summary>
[TestClass]
public class ShellShortcutsTests
{
	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	private static async Task<(WorkbenchKeyBindings Keys, WpfShortcutBindings Registry, CommandHost Host)> StartAsync(ShellParts parts, string file)
	{
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
		var host = new CommandHost();

		host.Register(contributor);

		WorkbenchKeyBindings keys = await WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), file, new NoEditor());
		var registry = new WpfShortcutBindings(parts.Text);

		registry.Attach(keys);

		return (keys, registry, host);
	}

	private readonly List<string> _folders = [];

	[TestCleanup]
	public void DeleteFolders()
	{
		foreach (string folder in _folders.Where(Directory.Exists))
			Directory.Delete(folder, recursive: true);
	}

	private string NewFile()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-shortcut-tests-" + Guid.NewGuid().ToString("N"));

		_folders.Add(folder);

		return Path.Combine(folder, "ShellKeyBindings.json");
	}

	[TestMethod]
	public void TheDefaultsAreAcceptedAndShownAsTheDesignWritesThem()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			(WorkbenchKeyBindings keys, WpfShortcutBindings registry, CommandHost host) = WpfTestHost.Await(StartAsync(parts, file));

			Assert.IsNull(keys.RejectionReason);
			Assert.AreEqual(0, keys.FindUnknownCommands(host.Catalog).Count);
			Assert.AreEqual("F4", registry.Get(ShellCommandIds.LaunchGame));
			Assert.AreEqual("F3", registry.Get(ShellCommandIds.OpenProjectFolder));
			Assert.AreEqual("Ctrl+Alt+P", registry.Get(ShellCommandIds.SwitchProject));
			Assert.AreEqual("Ctrl+Shift+P / F1", registry.Get(ShellCommandIds.ShowAllCommands), "Both keys are shown.");
			Assert.IsFalse(registry.IsCustomized(ShellCommandIds.LaunchGame));
		});
	}

	[TestMethod]
	public void EveryCommandOfTheShellIsInTheCommandHost()
	{
		using ShellParts parts = new();

		WpfTestHost.Run(() =>
		{
			(_, _, CommandHost host) = WpfTestHost.Await(StartAsync(parts, NewFile()));

			foreach (ShellCommand command in parts.Shell.Commands.Commands)
				Assert.IsTrue(host.Catalog.Descriptors.Any(descriptor => descriptor.Id == command.Id), command.Id);
		});
	}

	[TestMethod]
	public void ARebindIsKeptForTheNextStartAndAResetRestoresTheDefault()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			(_, WpfShortcutBindings registry, _) = WpfTestHost.Await(StartAsync(parts, file));
			ShortcutChangeResult result = WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6"));

			Assert.IsTrue(result.IsApplied, result.Problem);
			Assert.AreEqual("Ctrl+F6", registry.Get(ShellCommandIds.LaunchGame));
			Assert.IsTrue(registry.IsCustomized(ShellCommandIds.LaunchGame));

			(_, WpfShortcutBindings second, _) = WpfTestHost.Await(StartAsync(parts, file));

			Assert.AreEqual("Ctrl+F6", second.Get(ShellCommandIds.LaunchGame), "The next start reads the file of the user.");

			WpfTestHost.Await(second.ResetAsync(ShellCommandIds.LaunchGame).ContinueWith(static _ => true));

			Assert.AreEqual("F4", second.Get(ShellCommandIds.LaunchGame));
			Assert.IsFalse(second.IsCustomized(ShellCommandIds.LaunchGame));
		});
	}

	[TestMethod]
	public void AShortcutOfAnotherCommandIsRefusedAndNamesIt()
	{
		using ShellParts parts = new();

		WpfTestHost.Run(() =>
		{
			(_, WpfShortcutBindings registry, _) = WpfTestHost.Await(StartAsync(parts, NewFile()));
			ShortcutChangeResult result = WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "F3"));

			Assert.IsFalse(result.IsApplied);
			Assert.AreEqual(ShellCommandIds.OpenProjectFolder, result.ConflictingCommandId);
			Assert.AreEqual("F4", registry.Get(ShellCommandIds.LaunchGame));
		});
	}

	[TestMethod]
	public void TextThatIsNotAShortcutIsRefused()
	{
		using ShellParts parts = new();

		WpfTestHost.Run(() =>
		{
			(_, WpfShortcutBindings registry, _) = WpfTestHost.Await(StartAsync(parts, NewFile()));
			ShortcutChangeResult result = WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "launch the game"));

			Assert.IsFalse(result.IsApplied);
			Assert.IsNotNull(result.Problem);
		});
	}
}
