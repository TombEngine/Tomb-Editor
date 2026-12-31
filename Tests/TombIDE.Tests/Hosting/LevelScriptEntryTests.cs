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

	// The strings table of the preset has the name too, for no level.
	[TestMethod]
	[Timeout(180000)]
	public void ANameThatTheStringsHaveAlreadyIsNoReasonForAWarning() => WpfTestHost.Run(() =>
	{
		IProjectLevels levels = Open(EngineIds.Ten, folder => Extract("TEN.zip", "Engine/Scripts/", (Find(folder, "Gameflow.lua"), "Gameflow.lua"), (Find(folder, "Strings.lua"), "Strings.lua")), out ProjectId id);
		LevelOutcome made = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Test Level") { ScriptEntry = new LevelScriptEntry() }));

		Assert.AreEqual((OutcomeKind.Done, true, null, 0), (made.Kind, made.Scripts!.IsChanged, made.Scripts.Reason, made.Warnings.Count), made.Scripts.Reason ?? made.Reason);
	});

	[TestMethod]
	[Timeout(180000)]
	public void RemovingTheOldNameOfARenamedLevelLeavesIt() => WpfTestHost.Run(() =>
	{
		IProjectLevels levels = Open(EngineIds.Tr1x, folder => Fill(EngineIds.Tr1x, folder), out ProjectId id);
		LevelOutcome caves = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Caves") { ScriptEntry = new LevelScriptEntry() }));

		_ = WpfTestHost.Await(levels.RenameAsync(id, caves.Level!.Folder, new LevelRename("Dungeon")));
		_ = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Caves")));

		Assert.IsFalse(WpfTestHost.Await(levels.ReadScriptEntryAsync(id, "Caves"))!.HasEntry);
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(levels.RemoveScriptEntryAsync(id, "Caves")).Kind);
		Assert.IsTrue(WpfTestHost.Await(levels.ReadScriptEntryAsync(id, "Dungeon"))!.HasEntry);
	});

	[TestMethod]
	[Timeout(180000)]
	public void ACommentBeforeTheNameOfARenamedLevelStays() => WpfTestHost.Run(() =>
	{
		string file = "";
		IProjectLevels levels = Open(EngineIds.Ten, folder => { Fill(EngineIds.Ten, folder); file = Find(folder, "Strings.lua"); }, out ProjectId id);
		LevelOutcome made = WpfTestHost.Await(levels.CreateAsync(id, new NewLevel("Old Mill") { ScriptEntry = new LevelScriptEntry() }));
		string strings = File.ReadAllText(file).Replace("{ \"Old Mill\"", "{ --[[ English ]] \"Old Mill\"", StringComparison.Ordinal);

		StringAssert.Contains(strings, "--[[ English ]]");
		File.WriteAllText(file, strings);

		LevelOutcome renamed = WpfTestHost.Await(levels.RenameAsync(id, made.Level!.Folder, new LevelRename("New Mill")));

		Assert.AreEqual(strings.Replace("Old Mill", "New Mill", StringComparison.Ordinal), File.ReadAllText(file), renamed.Scripts?.Reason);
	});

	[TestMethod]
	[Timeout(180000)]
	public void ALevelWhoseVariableOthersUseTooIsNotRemoved() => WpfTestHost.Run(() =>
	{
		string file = "";
		string flow = string.Concat(new[] { "alpha", "beta", "gamma" }.Select(static key => $"level = Level.new()\r\nlevel.nameKey = \"{key}\"\r\nFlow.AddLevel(level)\r\n\r\n"));
		IProjectLevels levels = Open(EngineIds.Ten, folder =>
		{
			file = Find(folder, "Gameflow.lua");
			File.WriteAllText(file, flow);
			File.WriteAllText(Find(folder, "Strings.lua"), "local strings =\r\n{\r\n\talpha = { \"Alpha\" },\r\n\tbeta = { \"Beta\" },\r\n\tgamma = { \"Gamma\" },\r\n}\r\n\r\nTEN.Flow.SetStrings(strings)\r\n");
		}, out ProjectId id);

		Assert.AreNotEqual(OutcomeKind.Done, WpfTestHost.Await(levels.RemoveScriptEntryAsync(id, "Gamma")).Kind);
		Assert.AreEqual(flow, File.ReadAllText(file));
	});

	private static void Extract(string preset, string folder, params (string Target, string Name)[] files)
	{
		using ZipArchive archive = ZipFile.OpenRead(Path.Combine(RepositoryLocator.FindRoot(), "TombIDE", "TombIDE", "TIDE", "Templates", "Presets", preset));

		foreach ((string target, string name) in files)
			archive.GetEntry(folder + name)!.ExtractToFile(target, overwrite: true);
	}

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
				Extract("TR1.zip", "Engine/cfg/tr1/", (flow, "gameflow.json5"), (Path.Combine(Path.GetDirectoryName(flow)!, "strings.json5"), "strings.json5"));
				break;
		}
	}
}
