using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Localization;
using System.Windows;
using TombIDE.Core.Settings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The shortcut table of TombIDE over its two real files: the shell's <c>ShellKeyBindings.json</c> and the Studio's <c>ScriptingStudioKeyBindings.json</c> keep their names and ids, their
/// ids never meet, both round-trip, the Studio's keys are edited with no project open, every open studio follows a change at once, and two TombIDE processes keep each other's rebinds.
/// </summary>
[TestClass]
public class StudioShortcutsTests
{
	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	// One run of TombIDE on a configuration folder: the key bindings of the shell, the containers of the Studio as the shell composes them, and the sources of the table.
	private sealed class Run : IAsyncDisposable
	{
		private readonly ServiceProvider _shell;

		private Run(ServiceProvider shell, StudioContainers studios, ShellShortcutSources sources)
		{
			_shell = shell;
			Studios = studios;
			Sources = sources;
		}

		public StudioContainers Studios { get; }

		public ShellShortcutSources Sources { get; }

		public static Run Start(ShellParts parts, string configs)
		{
			var services = new ServiceCollection();

			services.AddSingleton<ILocalizationService, LocalizationService>();
			services.AddSingleton(WpfTestHost.Themes);
			services.AddSingleton<IUiDispatcher>(UiDispatcher.FromCurrent());
			_ = services.AddTombIdeStudio(new AppEnvironment(configs, Path.Combine(configs, "TombIDE.exe"), configs, null, "test"));

			ServiceProvider shell = services.BuildServiceProvider();
			var studios = shell.GetRequiredService<StudioContainers>();
			var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
			var host = new CommandHost();

			_ = host.Register(contributor);

			string shellFile = Path.Combine(configs, "ShellKeyBindings.json");
			var shellKeys = new WorkbenchKeyBindingsFactory(host, [contributor], new NoEditor(), shellFile, overridesStore: new ShellKeyBindingOverrideStore(shellFile));
			var sources = new ShellShortcutSources(() => shellKeys, () => parts.Shell.Commands, () => new ExtensionCommands([]), () => studios, shell.GetRequiredService<ILocalizationService>());

			return new Run(shell, studios, sources);
		}

		public ShortcutTableViewModel Table()
		{
			IReadOnlyList<IShortcutSource> sources = WpfTestHost.Await(Sources.GetSourcesAsync(CancellationToken.None));

			return new ShortcutTableViewModel(sources, new LocalizationService(), KeyboardClassicPreset.Keys, NullLogger<ShortcutTableViewModel>.Instance);
		}

		public async ValueTask DisposeAsync()
		{
			await Studios.DisposeAsync();
			await _shell.DisposeAsync();
		}
	}

	private readonly List<string> _folders = [];

	[TestCleanup]
	public void DeleteFolders()
	{
		foreach (string folder in _folders.Where(Directory.Exists))
			Directory.Delete(folder, recursive: true);
	}

	private string NewFolder()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-studio-shortcut-tests-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(folder);
		_folders.Add(folder);

		return folder;
	}

	private static KeyChord Chord(KeyCode code, KeyModifiers modifiers = KeyModifiers.None)
		=> new(new KeyStroke(code, modifiers));

	private static string PrefixOf(string commandId)
		=> commandId[..Math.Max(0, commandId.IndexOf('.', StringComparison.Ordinal))];

	private static ShortcutRow Row(ShortcutTableViewModel table, string commandId)
		=> table.AllRows.Single(row => row.CommandId == commandId);

	private static void Assign(ShortcutTableViewModel table, string commandId, KeyChord chord)
	{
		table.SelectedRow = Row(table, commandId);
		table.Record(chord);

		Assert.IsTrue(table.Assign(takeOver: false), table.Note);
	}

	[TestMethod]
	public void TheIdsOfTheShellAndOfTheStudioNeverMeet_AndEveryRowHasATitleAndAGroup()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		WpfTestHost.Run(() =>
		{
			Run run = Run.Start(parts, configs);

			try
			{
				IReadOnlyList<IShortcutSource> sources = WpfTestHost.Await(run.Sources.GetSourcesAsync(CancellationToken.None));
				string[] shell = [.. sources[0].Commands.Select(static command => command.CommandId)];
				string[] studio = [.. sources[1].Commands.Select(static command => command.CommandId)];

				Assert.AreEqual(2, sources.Count, "The table has the keys of the shell and of the Studio, with no project open.");
				Assert.IsTrue(shell.Length > 10 && studio.Length > 50);
				Assert.AreEqual(0, shell.Intersect(studio, StringComparer.Ordinal).Count(), "A command id of one file never names a command of the other: " + string.Join(", ", shell.Intersect(studio, StringComparer.Ordinal)));

				// The first part of an id (shell, game, levels, plugins, page; file, edit, view and the others) is never shared either, so a command added later cannot land in the other file's namespace.
				string[] sharedPrefixes = [.. shell.Select(PrefixOf).Intersect(studio.Select(PrefixOf), StringComparer.Ordinal)];

				Assert.AreEqual(0, sharedPrefixes.Length, "The two files share a namespace of ids: " + string.Join(", ", sharedPrefixes));

				string[] untitled = [.. sources[1].Commands.Where(static command => command.Title == command.CommandId || command.Category.Length == 0).Select(static command => command.CommandId)];

				Assert.AreEqual(0, untitled.Length, "Each command of the Studio has a title and a group: " + string.Join(", ", untitled));
			}
			finally
			{
				WpfTestHost.Await(run.DisposeAsync().AsTask());
			}
		});
	}

	[TestMethod]
	public void BothFilesKeepTheirNames_AndRoundTripTheKeysThatTheTableWrites()
	{
		using ShellParts parts = new();
		string configs = NewFolder();
		string shellFile = Path.Combine(configs, "ShellKeyBindings.json");
		string studioFile = Path.Combine(configs, StudioWorkbenchOptions.KeyBindingsFileName);

		WpfTestHost.Run(() =>
		{
			Run first = Run.Start(parts, configs);

			try
			{
				ShortcutTableViewModel table = first.Table();

				Assign(table, ShellCommandIds.LaunchGame, Chord(KeyCode.F6, KeyModifiers.Control));
				Assign(table, "file.save", Chord(KeyCode.F7, KeyModifiers.Control));

				Assert.IsNull(WpfTestHost.Await(table.ApplyAsync(CancellationToken.None)));
			}
			finally
			{
				WpfTestHost.Await(first.DisposeAsync().AsTask());
			}

			Assert.AreEqual("ScriptingStudioKeyBindings.json", Path.GetFileName(studioFile));
			StringAssert.Contains(File.ReadAllText(shellFile), "\"" + ShellCommandIds.LaunchGame + "\"");
			StringAssert.Contains(File.ReadAllText(studioFile), "\"file.save\"");

			// The next start reads both files: the keys come back as they were written.
			Run second = Run.Start(parts, configs);

			try
			{
				ShortcutTableViewModel table = second.Table();

				Assert.AreEqual("Ctrl+F6", Row(table, ShellCommandIds.LaunchGame).Shortcut);
				Assert.AreEqual("Ctrl+F7", Row(table, "file.save").Shortcut);

				table.ResetAll();

				Assert.IsNull(WpfTestHost.Await(table.ApplyAsync(CancellationToken.None)));
			}
			finally
			{
				WpfTestHost.Await(second.DisposeAsync().AsTask());
			}

			Assert.IsFalse(File.ReadAllText(shellFile).Contains(ShellCommandIds.LaunchGame, StringComparison.Ordinal), "A key that is the default again leaves the file.");
			Assert.IsFalse(File.ReadAllText(studioFile).Contains("file.save", StringComparison.Ordinal));
		});
	}

	[TestMethod]
	public void TheTableEditsTheKeysOfTheStudioWithNoProjectOpen_AndAnOpenStudioFollowsAtOnce()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		WpfTestHost.Run(() =>
		{
			Run run = Run.Start(parts, configs);
			StudioContainer open = run.Studios.Create();

			try
			{
				WorkbenchKeyBindings studioKeys = WpfTestHost.Await(open.GetKeyBindingsAsync(CancellationToken.None));
				ShortcutTableViewModel table = run.Table();

				Assign(table, "file.save", Chord(KeyCode.F7, KeyModifiers.Control));

				Assert.IsNull(WpfTestHost.Await(table.ApplyAsync(CancellationToken.None)));
				StringAssert.Contains(File.ReadAllText(Path.Combine(configs, StudioWorkbenchOptions.KeyBindingsFileName)), "\"file.save\"", "The keys of the Studio need no studio to be written.");
				CollectionAssert.AreEqual(new[] { Chord(KeyCode.F7, KeyModifiers.Control) }, studioKeys.Service.GetBindings("file.save").ToArray(), "An open studio reads the file again at once.");
			}
			finally
			{
				WpfTestHost.Await(open.DisposeAsync().AsTask());
				WpfTestHost.Await(run.DisposeAsync().AsTask());
			}
		});
	}

	[TestMethod]
	public void TwoProcessesThatRebindDifferentCommandsOfTheStudioKeepBothRebinds()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		WpfTestHost.Run(() =>
		{
			// Two TombIDE processes on one configuration folder: each reads the file and keeps its own picture of the keys.
			Run first = Run.Start(parts, configs);
			Run second = Run.Start(parts, configs);

			try
			{
				ShortcutTableViewModel firstTable = first.Table();
				ShortcutTableViewModel secondTable = second.Table();

				Assign(firstTable, "file.save", Chord(KeyCode.F7, KeyModifiers.Control));
				Assert.IsNull(WpfTestHost.Await(firstTable.ApplyAsync(CancellationToken.None)));

				// The second process has not read the file since: a store that wrote its own picture would take the first rebind back.
				Assign(secondTable, "file.new", Chord(KeyCode.F8, KeyModifiers.Control));
				Assert.IsNull(WpfTestHost.Await(secondTable.ApplyAsync(CancellationToken.None)));
			}
			finally
			{
				WpfTestHost.Await(first.DisposeAsync().AsTask());
				WpfTestHost.Await(second.DisposeAsync().AsTask());
			}

			Run third = Run.Start(parts, configs);

			try
			{
				ShortcutTableViewModel table = third.Table();

				Assert.AreEqual("Ctrl+F7", Row(table, "file.save").Shortcut, "The rebind of the first process is still there.");
				Assert.AreEqual("Ctrl+F8", Row(table, "file.new").Shortcut, "And the one of the second.");
			}
			finally
			{
				WpfTestHost.Await(third.DisposeAsync().AsTask());
			}
		});
	}

	[TestMethod]
	public void AStudioThatClosesWhileTheOthersReadTheFile_IsSkipped()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		WpfTestHost.Run(() =>
		{
			Run run = Run.Start(parts, configs);
			StudioContainer open = run.Studios.Create();
			StudioContainer closing = run.Studios.Create();

			try
			{
				_ = WpfTestHost.Await(open.GetKeyBindingsAsync(CancellationToken.None));
				_ = WpfTestHost.Await(closing.GetKeyBindingsAsync(CancellationToken.None));

				// The first studio waits for its turn on the file while the second one closes.
				IDisposable turn = WpfTestHost.Await(CrossProcessFileLock.AcquireAsync(Path.Combine(configs, StudioWorkbenchOptions.KeyBindingsFileName)));
				Task reload = run.Studios.ReloadKeyBindingsAsync(CancellationToken.None);

				WpfTestHost.Await(closing.DisposeAsync().AsTask());
				turn.Dispose();
				WpfTestHost.Await(reload);

				Assert.IsTrue(reload.IsCompletedSuccessfully, "A studio that closed has nothing to read.");
			}
			finally
			{
				WpfTestHost.Await(open.DisposeAsync().AsTask());
				WpfTestHost.Await(run.DisposeAsync().AsTask());
			}
		});
	}

	[TestMethod]
	public void HelpKeyboardShortcutsWithNoProjectOpen_ShowsTheOneTableInDarkAndLight()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		WpfTestHost.Run(() =>
		{
			Run run = Run.Start(parts, configs);
			Theme before = ThemeManager.Current.BaseTheme;

			try
			{
				// The test shell names its commands by their keys; the render shows the English texts.
				Localizer text = ShellLocalization.Create();
				IReadOnlyList<IShortcutSource> sources = WpfTestHost.Await(run.Sources.GetSourcesAsync(CancellationToken.None));
				var shell = (WorkbenchShortcutSource)sources[0];
				ShortcutTableViewModel table = new([Named(shell, text), sources[1]], new LocalizationService(), KeyboardClassicPreset.Keys, NullLogger<ShortcutTableViewModel>.Instance);

				// Each theme gets a view of its own in a shown window, as the dialog is built after a change of theme.
				foreach ((Theme theme, string name) in new[] { (Theme.Dark, "shortcut-table-help-dark"), (Theme.Light, "shortcut-table-help-light") })
				{
					ThemeManager.Apply(theme);

					var view = new ShortcutsDialogView { DataContext = new ShortcutsDialogViewModel(table, text) };
					var window = new Window { Content = view, SizeToContent = SizeToContent.WidthAndHeight, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

					try
					{
						window.Show();
						WpfTestHost.Flush();
						window.UpdateLayout();

						_ = WpfTestHost.Render(view, 760, 560, name);
					}
					finally
					{
						window.Content = null;
						window.Close();
					}
				}

				Assert.IsTrue(table.AllRows.Any(static row => row.CommandId == ShellCommandIds.LaunchGame) && table.AllRows.Any(static row => row.CommandId == "file.save"));
			}
			finally
			{
				ThemeManager.Apply(before);
				WpfTestHost.Await(run.DisposeAsync().AsTask());
			}
		});
	}

	// The shell source with the English titles and groups instead of the keys of the test localizer.
	private static IShortcutSource Named(WorkbenchShortcutSource shell, Localizer text)
		=> new RenamedSource(shell, [.. shell.Commands.Select(command => command with { Title = text[command.Title], Category = text[command.Category] })]);

	private sealed class RenamedSource(IShortcutSource inner, IReadOnlyList<ShortcutCommand> commands) : IShortcutSource
	{
		public IReadOnlyList<ShortcutCommand> Commands => commands;

		public IReadOnlyList<KeyChord> GetBindings(string commandId)
			=> inner.GetBindings(commandId);

		public IReadOnlyList<KeyChord> GetDefaults(string commandId)
			=> inner.GetDefaults(commandId);

		public string GetDisplayText(KeyStroke stroke)
			=> inner.GetDisplayText(stroke);

		public KeyBindingValidationResult Validate(string commandId, IReadOnlyList<KeyChord> chords)
			=> inner.Validate(commandId, chords);

		public Task<KeyBindingOutcome> ApplyAsync(string commandId, IReadOnlyList<KeyChord> chords, CancellationToken cancellationToken)
			=> inner.ApplyAsync(commandId, chords, cancellationToken);

		public Task<KeyBindingOutcome> ResetAsync(string commandId, CancellationToken cancellationToken)
			=> inner.ResetAsync(commandId, cancellationToken);

		public Task NotifyAppliedAsync(CancellationToken cancellationToken)
			=> inner.NotifyAppliedAsync(cancellationToken);
	}
}
