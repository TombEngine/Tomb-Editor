using Nickelony.Toolkit.KeyBindings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The shortcuts of the shell over the real key bindings of the workbench (plan step 4.6, F47): the declarations of the contributor are accepted without conflicts, the defaults resolve to the text
/// that the design shows, and a rebind through the source of the shortcut table is kept in the file of the user and restored by a reset.
/// </summary>
[TestClass]
public class ShellShortcutsTests
{
	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	// One start of the shell: the key bindings over the file, the texts that the views read, and the source that the shortcut table edits.
	private sealed record Shell(WorkbenchKeyBindings Keys, WpfShortcutBindings Texts, WorkbenchShortcutSource Source, CommandHost Host)
	{
		public Task<KeyBindingOutcome> ChangeAsync(string commandId, string text)
			=> Source.ApplyAsync(commandId, [Keys.Parser.TryParseChord(text, out KeyChord chord) ? chord : throw new AssertFailedException(text)], CancellationToken.None);

		public Task<KeyBindingOutcome> ResetAsync(string commandId)
			=> Source.ResetAsync(commandId, CancellationToken.None);

		public bool IsCustomized(string commandId)
			=> !Source.GetBindings(commandId).SequenceEqual(Source.GetDefaults(commandId));
	}

	private static async Task<Shell> StartAsync(ShellParts parts, string file, IKeyBindingOverrideStore? store = null)
	{
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
		var host = new CommandHost();

		host.Register(contributor);

		WorkbenchKeyBindings keys = store is null
			? await WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), file, new NoEditor())
			: await WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), store, new NoEditor());
		var texts = new WpfShortcutBindings();

		texts.Attach(keys);

		return new Shell(keys, texts, ShellShortcutSource.Create(keys, parts.Shell.Commands), host);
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
			Shell registry = WpfTestHost.Await(StartAsync(parts, file));

			Assert.IsNull(registry.Keys.RejectionReason);
			Assert.AreEqual(0, registry.Keys.FindUnknownCommands(registry.Host.Catalog).Count);
			Assert.AreEqual("F4", registry.Texts.Get(ShellCommandIds.LaunchGame));
			Assert.AreEqual("F3", registry.Texts.Get(ShellCommandIds.OpenProjectFolder));
			Assert.AreEqual("Ctrl+Alt+P", registry.Texts.Get(ShellCommandIds.SwitchProject));
			Assert.AreEqual("Ctrl+Shift+P", registry.Texts.Get(ShellCommandIds.ShowAllCommands), "F1 is no key of the Quick Pick.");
			Assert.AreEqual("Alt+Left / Back Button", registry.Texts.Get(ShellCommandIds.NavigateBack), "The button of the mouse is a key of Back, shown next to Alt+Left.");
			Assert.AreEqual("Alt+Right / Forward Button", registry.Texts.Get(ShellCommandIds.NavigateForward));
			Assert.IsFalse(registry.IsCustomized(ShellCommandIds.LaunchGame));
		});
	}

	[TestMethod]
	public void EveryCommandOfTheShellIsInTheCommandHost()
	{
		using ShellParts parts = new();

		WpfTestHost.Run(() =>
		{
			CommandHost host = WpfTestHost.Await(StartAsync(parts, NewFile())).Host;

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
			Shell registry = WpfTestHost.Await(StartAsync(parts, file));
			KeyBindingOutcome result = WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6"));

			Assert.AreEqual(KeyBindingOutcome.Succeeded, result);
			Assert.AreEqual("Ctrl+F6", registry.Texts.Get(ShellCommandIds.LaunchGame));
			Assert.IsTrue(registry.IsCustomized(ShellCommandIds.LaunchGame));

			Shell second = WpfTestHost.Await(StartAsync(parts, file));

			Assert.AreEqual("Ctrl+F6", second.Texts.Get(ShellCommandIds.LaunchGame), "The next start reads the file of the user.");

			WpfTestHost.Await(second.ResetAsync(ShellCommandIds.LaunchGame).ContinueWith(static _ => true));

			Assert.AreEqual("F4", second.Texts.Get(ShellCommandIds.LaunchGame));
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
			Shell first = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));
			Shell second = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")));

			// The second process has not read the file since: a store that wrote its own picture would take the first rebind back.
			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(second.ChangeAsync(ShellCommandIds.OpenProjectFolder, "Ctrl+F7")));

			Shell third = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.AreEqual("Ctrl+F6", third.Texts.Get(ShellCommandIds.LaunchGame), "The rebind of the first process is still there.");
			Assert.AreEqual("Ctrl+F7", third.Texts.Get(ShellCommandIds.OpenProjectFolder), "And the one of the second.");
		});
	}

	[TestMethod]
	public void AResetInOneProcessTakesBackOnlyItsOwnRebind()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			Shell first = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));
			Shell second = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")));
			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(second.ChangeAsync(ShellCommandIds.OpenProjectFolder, "Ctrl+F7")));

			WpfTestHost.Await(first.ResetAsync(ShellCommandIds.LaunchGame).ContinueWith(static _ => true));

			Shell third = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.AreEqual("F4", third.Texts.Get(ShellCommandIds.LaunchGame), "The reset of the first process holds.");
			Assert.AreEqual("Ctrl+F7", third.Texts.Get(ShellCommandIds.OpenProjectFolder), "The rebind of the second process is not taken back.");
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
			Shell first = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));
			Shell second = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Task<KeyBindingOutcome>[] changes =
			[
				.. firstKeys.Select(key => Task.Run(() => first.ChangeAsync(ShellCommandIds.LaunchGame, key))),
				.. secondKeys.Select(key => Task.Run(() => second.ChangeAsync(ShellCommandIds.OpenProjectFolder, key)))
			];

			WpfTestHost.Await(Task.WhenAll(changes));

			Shell third = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.IsTrue(third.IsCustomized(ShellCommandIds.LaunchGame), "A rebind of the first process is in the file.");
			Assert.IsTrue(third.IsCustomized(ShellCommandIds.OpenProjectFolder), "A rebind of the second process is in the file.");
			Assert.IsTrue(firstKeys.Contains(third.Texts.Get(ShellCommandIds.LaunchGame)));
			Assert.IsTrue(secondKeys.Contains(third.Texts.Get(ShellCommandIds.OpenProjectFolder)));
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
			var store = new ShellKeyBindingOverrideStore(file);
			Shell registry = WpfTestHost.Await(StartAsync(parts, file, store));

			Assert.IsNotNull(store.RejectionReason);
			Assert.AreEqual("F4", registry.Texts.Get(ShellCommandIds.LaunchGame), "The defaults apply.");
			Assert.AreNotEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")), "The save is refused.");
			Assert.AreEqual("this is not json", File.ReadAllText(file), "The file stays as the user wrote it.");
		});
	}

	[TestMethod]
	public void AFileThatAnotherProgramHoldsKeepsTheDefaultsAndRefusesEverySave_AndALaterLoadLiftsOnlyTheReason()
	{
		using ShellParts parts = new();
		string file = NewFile();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		File.WriteAllText(file, "{}");

		WpfTestHost.Run(() =>
		{
			var store = new ShellKeyBindingOverrideStore(file);

			using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			{
				Shell registry = WpfTestHost.Await(StartAsync(parts, file, store));

				Assert.IsNotNull(store.RejectionReason, "The store of the Toolkit throws the I/O error of a file it cannot open now, and the shell starts with the defaults.");
				Assert.AreEqual("F4", registry.Texts.Get(ShellCommandIds.LaunchGame));
				Assert.AreNotEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(registry.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")), "The save is refused.");
			}

			_ = WpfTestHost.Await(store.LoadAsync());

			// The load is a reload of the key service, which judges it: the reason is gone, and the saves are open once the service has accepted the file (LiftRejection).
			Assert.IsNull(store.RejectionReason, "A later load that reads the file lifts the reason.");
		});
	}

	[TestMethod]
	public void AFileThatGivesOneKeyToTwoCommandsKeepsTheDefaultsAndRefusesEverySave()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			Shell first = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")));
			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.OpenProjectFolder, "Ctrl+F7")));

			// A hand edit makes the second command take the key of the first: the key service refuses the document, which parses.
			string edited = File.ReadAllText(file).Replace("F7", "F6", StringComparison.Ordinal);

			File.WriteAllText(file, edited);

			var store = new ShellKeyBindingOverrideStore(file);
			Shell second = WpfTestHost.Await(StartAsync(parts, file, store));

			Assert.IsNotNull(store.RejectionReason, "The refusal of the service is the reason, for the store of TombIDE as well.");
			Assert.AreEqual("F4", second.Texts.Get(ShellCommandIds.LaunchGame), "The defaults apply, and the shell starts.");
			Assert.AreNotEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(second.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F8")), "The save is refused.");
			Assert.AreEqual(edited, File.ReadAllText(file), "The file stays as the user wrote it.");
		});
	}

	[TestMethod]
	public void ARefusedFileStaysRefusedWhenTheTableReadsItAgainAndNoChangeOfTheTableWritesOverIt()
	{
		using ShellParts parts = new();
		string file = NewFile();

		WpfTestHost.Run(() =>
		{
			Shell first = WpfTestHost.Await(StartAsync(parts, file, new ShellKeyBindingOverrideStore(file)));

			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.LaunchGame, "Ctrl+F6")));
			Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(first.ChangeAsync(ShellCommandIds.OpenProjectFolder, "Ctrl+F7")));

			string edited = File.ReadAllText(file).Replace("F7", "F6", StringComparison.Ordinal);

			File.WriteAllText(file, edited);

			var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
			var host = new CommandHost();

			host.Register(contributor);

			var store = new ShellKeyBindingOverrideStore(file);
			var keys = new WorkbenchKeyBindingsFactory(host, [contributor], new NoEditor(), file, overridesStore: store);
			var sources = new ShellShortcutSources(() => keys, () => parts.Shell.Commands, () => null, new LocalizationService());

			// The start refuses the file. The table opens and reads the file again, which the service refuses once more, so the refusal stays.
			Assert.IsNotNull(WpfTestHost.Await(keys.GetAsync()).RejectionReason);

			IShortcutSource source = WpfTestHost.Await(sources.GetSourcesAsync(CancellationToken.None))[0];

			Assert.IsNotNull(store.RejectionReason, "The reload of the table keeps the refusal of the file.");

			Assert.IsTrue(WpfTestHost.Await(keys.GetAsync()).Parser.TryParseChord("Ctrl+F8", out KeyChord chord));
			Assert.AreNotEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(source.ApplyAsync(ShellCommandIds.LaunchGame, [chord], CancellationToken.None)), "The write of the table is refused.");
			Assert.AreEqual(edited, File.ReadAllText(file), "The file stays as the user wrote it.");
		});
	}
}
