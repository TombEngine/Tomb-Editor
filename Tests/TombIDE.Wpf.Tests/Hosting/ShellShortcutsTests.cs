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

	private static async Task<(WorkbenchKeyBindings Keys, WpfShortcutBindings Registry, CommandHost Host)> StartAsync(ShellParts parts, string file, IKeyBindingOverrideStore? store = null)
	{
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
		var host = new CommandHost();

		host.Register(contributor);

		WorkbenchKeyBindings keys = store is null
			? await WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), file, new NoEditor())
			: await WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), store, new NoEditor());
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
			Assert.AreEqual("Alt+Left / Back Button", registry.Get(ShellCommandIds.NavigateBack), "The button of the mouse is a key of Back, shown next to Alt+Left.");
			Assert.AreEqual("Alt+Right / Forward Button", registry.Get(ShellCommandIds.NavigateForward));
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
	public void TwoProcessesThatRebindDifferentCommandsKeepBothRebinds()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			// Two TombIDE processes on one configuration folder: each starts, reads the file, and keeps its own picture of the shortcuts.
			(_, WpfShortcutBindings first, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));
			(_, WpfShortcutBindings second, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));

			Assert.IsTrue(WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")).IsApplied);

			// The second process has not read the file since: a store that wrote its own picture would take the first rebind back.
			Assert.IsTrue(WpfTestHost.Await(second.ChangeAsync(ShellCommandIds.OpenProjectFolder, "Ctrl+F7")).IsApplied);

			(_, WpfShortcutBindings third, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));

			Assert.AreEqual("Ctrl+F6", third.Get(ShellCommandIds.LaunchGame), "The rebind of the first process is still there.");
			Assert.AreEqual("Ctrl+F7", third.Get(ShellCommandIds.OpenProjectFolder), "And the one of the second.");
		});
	}

	[TestMethod]
	public void AResetInOneProcessTakesBackOnlyItsOwnRebind()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			(_, WpfShortcutBindings first, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));
			(_, WpfShortcutBindings second, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));

			Assert.IsTrue(WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")).IsApplied);
			Assert.IsTrue(WpfTestHost.Await(second.ChangeAsync(ShellCommandIds.OpenProjectFolder, "Ctrl+F7")).IsApplied);

			WpfTestHost.Await(first.ResetAsync(ShellCommandIds.LaunchGame).ContinueWith(static _ => true));

			(_, WpfShortcutBindings third, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));

			Assert.AreEqual("F4", third.Get(ShellCommandIds.LaunchGame), "The reset of the first process holds.");
			Assert.AreEqual("Ctrl+F7", third.Get(ShellCommandIds.OpenProjectFolder), "The rebind of the second process is not taken back.");
		});
	}

	[TestMethod]
	public void RebindsThatTwoProcessesMakeAtTheSameMomentAreAllKept()
	{
		using ShellParts parts = new();
		string file = NewFile();
		string[] firstKeys = ["Ctrl+F6", "Ctrl+F8", "Ctrl+F9", "Ctrl+F10"];
		string[] secondKeys = ["Ctrl+F7", "Ctrl+F11", "Ctrl+F12", "Ctrl+Shift+F6"];

		WpfTestHost.Run(() =>
		{
			(_, WpfShortcutBindings first, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));
			(_, WpfShortcutBindings second, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));

			Task<ShortcutChangeResult>[] changes =
			[
				.. firstKeys.Select(key => Task.Run(() => first.ChangeAsync(ShellCommandIds.LaunchGame, key))),
				.. secondKeys.Select(key => Task.Run(() => second.ChangeAsync(ShellCommandIds.OpenProjectFolder, key)))
			];

			WpfTestHost.Await(Task.WhenAll(changes));

			(_, WpfShortcutBindings third, _) = WpfTestHost.Await(StartAsync(parts, file, new SharedKeyBindingOverrideStore(file)));

			Assert.IsTrue(third.IsCustomized(ShellCommandIds.LaunchGame), "A rebind of the first process is in the file.");
			Assert.IsTrue(third.IsCustomized(ShellCommandIds.OpenProjectFolder), "A rebind of the second process is in the file.");
			Assert.IsTrue(firstKeys.Contains(third.Get(ShellCommandIds.LaunchGame)));
			Assert.IsTrue(secondKeys.Contains(third.Get(ShellCommandIds.OpenProjectFolder)));
		});
	}

	[TestMethod]
	public void AFileThatCannotBeReadKeepsTheDefaultsIsLeftAsItIsAndRefusesEverySave()
	{
		using ShellParts parts = new();
		string file = NewFile();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		File.WriteAllText(file, "this is not json");

		WpfTestHost.Run(() =>
		{
			var store = new SharedKeyBindingOverrideStore(file);
			(_, WpfShortcutBindings registry, _) = WpfTestHost.Await(StartAsync(parts, file, store));

			Assert.IsNotNull(store.RejectionReason);
			Assert.AreEqual("F4", registry.Get(ShellCommandIds.LaunchGame), "The defaults apply.");
			Assert.IsFalse(WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")).IsApplied, "The save is refused.");
			Assert.AreEqual("this is not json", File.ReadAllText(file), "The file stays as the user wrote it.");
		});
	}

	[TestMethod]
	public void AFileThatAnotherProgramHoldsKeepsTheDefaultsAndRefusesEverySaveUntilItIsReadAgain()
	{
		using ShellParts parts = new();
		string file = NewFile();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		File.WriteAllText(file, "{}");

		WpfTestHost.Run(() =>
		{
			var store = new SharedKeyBindingOverrideStore(file);

			using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			{
				(_, WpfShortcutBindings registry, _) = WpfTestHost.Await(StartAsync(parts, file, store));

				Assert.IsNotNull(store.RejectionReason, "The store of the Toolkit throws the I/O error of a file it cannot open now, and the shell starts with the defaults.");
				Assert.AreEqual("F4", registry.Get(ShellCommandIds.LaunchGame));
				Assert.IsFalse(WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")).IsApplied, "The save is refused.");
			}

			_ = WpfTestHost.Await(store.LoadAsync());

			Assert.IsNull(store.RejectionReason, "A later load that reads the file lifts the refusal.");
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
