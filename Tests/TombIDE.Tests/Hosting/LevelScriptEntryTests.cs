using System.IO.Compression;
using TestSupport;
using TombIDE.Extensions;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The script entry that an extension adds for a level, in the real script editor and in the files of each engine: the outcome says what the scripts have afterwards.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelScriptEntryTests
{
	private readonly FixtureWorkspace _workspace = new();
	private readonly ExtensionFolder _folder = new();

	private Ide? _ide;

	[TestCleanup]
	public void Delete()
	{
		WpfTestHost.Run(() => _ide?.Dispose());
		_folder.Dispose();
		_workspace.Dispose();
	}

	private IProjectLevels Open(string engine, Action<string> prepare, out ProjectId id)
	{
		FixtureProject project = _workspace.CreateProject(engine, new FixtureOptions { WithExternalLevel = false }, "First");

		prepare(Path.Combine(project.Root, project.ScriptFolder));
		_ide = new Ide(_folder);
		_ = _ide.Start();

		ProjectSessionViewModel session = WpfTestHost.Await(_ide.Get<ShellViewModel>().OpenProjectAsync(project.TrprojPath)).Session!;

		WpfTestHost.Await(session.WhenStartedAsync());
		id = new ProjectId(session.Session.Id);

		return _ide.Get<IProjectLevels>();
	}

	private static string Find(string folder, string name)
		=> Directory.GetFiles(folder, name, SearchOption.AllDirectories).First();

	[TestMethod]
	[Timeout(180000)]
	[DataRow(EngineIds.Ten, "Strings.lua", "local strings = {}\r\n")]
	[DataRow(EngineIds.Trle, "English.txt", "[Strings]\r\nTomb Raider\r\n")]
	public void AnEntryThatIsNotCompleteIsSaidToBeSo(string engine, string file, string text) => WpfTestHost.Run(() =>
	{
		IProjectLevels levels = Open(engine, folder => File.WriteAllText(Find(folder, file), text), out ProjectId id);
		LevelOutcome made = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Old Mill") { ScriptEntry = new LevelScriptEntry() }));

		Assert.AreEqual((OutcomeKind.Done, true), (made.Kind, made.Scripts!.IsChanged));
		StringAssert.StartsWith(made.Scripts.Reason, "The scripts have only a part of what the engine needs about Old Mill.");
		Assert.AreEqual(made.Scripts.Reason, made.Warnings.Single());
	});

	[TestMethod]
	[Timeout(180000)]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	[DataRow(EngineIds.Tr1x)]
	public void ACompleteEntryHasNoWarning_AndCanBeRenamedAndRemoved(string engine) => WpfTestHost.Run(() =>
	{
		IProjectLevels levels = Open(engine, folder => Fill(engine, folder), out ProjectId id);
		LevelOutcome made = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Old Mill") { ScriptEntry = new LevelScriptEntry() }));

		Assert.AreEqual((OutcomeKind.Done, true, null, 0), (made.Kind, made.Scripts!.IsChanged, made.Scripts.Reason, made.Warnings.Count), made.Scripts.Reason ?? made.Reason);

		LevelScriptState state = WpfTestHost.Await(levels.ReadScriptEntryAsync(id, "Old Mill"))!;

		Assert.AreEqual((true, null, null), (state.HasEntry, state.RenameObstacle, state.RemovalObstacle));
		Assert.IsTrue(WpfTestHost.Await(levels.RenameAsync(id, made.Level!.Folder, new LevelRename("New Mill"))).Scripts!.IsChanged);
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(levels.RemoveScriptEntryAsync(id, "New Mill")).Kind);
	});

	private static void Fill(string engine, string folder)
	{
		switch (engine)
		{
			case EngineIds.Ten:
				File.WriteAllText(Find(folder, "Strings.lua"), "local strings =\r\n{\r\n\tone = { \"One\" }\r\n}\r\n\r\nTEN.Flow.SetStrings(strings)\r\n");
				break;

			case EngineIds.Trle or EngineIds.Trng:
				File.WriteAllText(Find(folder, "English.txt"), "[Strings]\r\nTomb Raider\r\nEMPTY STRING SLOT 1\r\nEMPTY STRING SLOT 2\r\n");
				break;

			case EngineIds.Tr1x:
				string flow = Find(folder, "*gameflow.json5");
				using (ZipArchive preset = ZipFile.OpenRead(Path.Combine(RepositoryLocator.FindRoot(), "TombIDE", "TombIDE", "TIDE", "Templates", "Presets", "TR1.zip")))
				{
					preset.GetEntry("Engine/cfg/tr1/gameflow.json5")!.ExtractToFile(flow, overwrite: true);
					preset.GetEntry("Engine/cfg/tr1/strings.json5")!.ExtractToFile(Path.Combine(Path.GetDirectoryName(flow)!, "strings.json5"), overwrite: true);
				}

				break;
		}
	}
}
