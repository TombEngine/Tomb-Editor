using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.KeyBindings;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// Shift+Alt+R shows the project folder in the file explorer (owner rule of 2026-11-23, the key of VS Code), from the studio itself: in the real executable a key of the WPF window that carries Alt
/// reaches the key router of the studio, and the form of the host never sees it before that (phase 8 review finding 9, phase 9 smoke), so the studio binds the chord too.
/// </summary>
[TestClass]
public class ProjectFolderKeyTests
{
	private sealed class RecordingShell : IFileShell
	{
		public List<string> Opened { get; } = [];

		public void OpenContainingFolder(string path)
			=> Opened.Add("containing:" + path);

		public void Open(string path)
			=> Opened.Add(path);
	}

	[TestMethod]
	public void TheChord_ShowsTheProjectFolder_FromEveryFocus() => WpfTestHost.RunAsync(async () =>
	{
		var shell = new RecordingShell();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.Replace(ServiceDescriptor.Singleton<IFileShell>(shell)));

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(new KeyPress(KeyCode.R, KeyCode.R, KeyModifiers.Shift | KeyModifiers.Alt)));

		await WpfTestHost.WaitUntilAsync(() => shell.Opened.Count == 1, "the chord showed a folder");

		Assert.AreEqual(Path.GetFullPath(studio.Root), Path.GetFullPath(shell.Opened[0]), "The folder of the project, not the script folder and not the folder of the active file.");
	});

	[TestMethod]
	public void TheCommand_IsInTheCatalog_ForThePaletteAndTheKeysPage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var host = studio.Provider.GetRequiredService<TombLib.Workbench.Commands.CommandHost>();

		Assert.IsTrue(host.CanRun(StudioCommandIds.ExplorerOpenProjectFolder));
	});
}
