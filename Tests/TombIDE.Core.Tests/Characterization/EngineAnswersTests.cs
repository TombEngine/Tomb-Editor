using TestSupport;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Extraction;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using TombLib.LevelData;

namespace TombIDE.Core.Tests.Characterization;

/// <summary>
/// What TombIDE answers for each engine of the level editor: which project it makes, what a new project and a new level get, what the shell shows, and how the game starts.
/// </summary>
/// <remarks>
/// A project runs on an engine of the catalog, and the level format of that engine names the engine of the table. Two engines of the table have no project.
/// </remarks>
[TestClass]
public class EngineAnswersTests
{
	// The first question says it in words; a dash keeps the columns of the others short.
	private const string NoProject = "-";

	private static readonly LevelCreator s_creator = new();

	[TestMethod]
	public void TombIdeAnswersEveryEngineQuestionAsTheTableSays()
	{
		var table = new EngineTable();

		AskAboutProjects(table);
		AskAboutNewProjects(table);
		AskAboutTheShell(table);
		AskAboutLevels(table);
		AskAboutTheGame(table);

		table.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombIDE.Core.Tests", "Characterization", "Goldens"), "EngineAnswers");
	}

	private static void AskAboutProjects(EngineTable table)
	{
		table.Section("Projects");
		table.Ask("the engine of the project whose levels compile for it", static game => FindEngine(game)?.Id ?? "no project");
		AskEngine(table, "the name of the engine", static engine => engine.DisplayName);
		AskEngine(table, "the badge of its levels", static engine => engine.LevelBadge);
		AskEngine(table, "the profile of its scripts", static engine => engine.ScriptProfile);
		table.Ask("an old project file with the name of the engine opens as a project of", ReadLegacyProject);
		AskEngine(table, "the levels that fit the project", static engine => EngineTable.Engines.Where(game => LevelFormats.Matches(new LevelSettings { GameVersion = game }, engine)).Select(EngineTable.NameOf));
		AskEngine(table, "the programs that are the engine", static engine => engine.Executables.Names);
		AskEngine(table, "the library beside the program that names the engine", static engine => engine.Executables.CompanionFile ?? "none");
		AskEngine(table, "the engine writes files of its own after an install", static engine => new EngineQuirkProvider().For(engine) is TombEngineQuirks);
	}

	private static void AskAboutNewProjects(EngineTable table)
	{
		table.Section("New project page");
		AskEngine(table, "offers the engine", static engine => engine.OfferedForNewProjects);
		AskEngine(table, "the place of the engine in the list", static engine => engine.OfferedForNewProjects
			? 1 + EngineCatalog.BuiltIn.Engines.Where(static other => other.OfferedForNewProjects).OrderBy(static other => other.ListOrder).ToList().IndexOf(engine)
			: "not in it");

		AskEngine(table, "the package is downloaded separately", static engine => engine.Install.DownloadedSeparately);
		AskOptions(table, "the script folder can be chosen", static options => options.Script is not null);
		AskOptions(table, "the plugins folder can be chosen", static options => options.Plugins is not null);
		AskOptions(table, "offers FLEP", static options => options.HasFlep);
		AskOptions(table, "offers the music pack", static options => options.HasMusicPack);
		AskOptions(table, "asks for the audio of the original game", static options => options.HasOriginalAudio);
		AskCreation(table, "a project is made", static request => request);
		AskCreation(table, "a project is made with a script folder of its own", static request => request with { ScriptFolder = Path.Combine(request.ProjectFolder, "Elsewhere") });
		AskCreation(table, "a project is made with a plugins folder of its own", static request => request with { PluginsFolder = Path.Combine(request.ProjectFolder, "Elsewhere") });
		AskCreation(table, "a project is made with FLEP", static request => request with { IncludeFlep = true });
	}

	private static void AskAboutTheShell(EngineTable table)
	{
		table.Section("Shell");

		AskShell(table, "the modes of the sidebar", static (parts, _) => parts.Sidebar.Modes.Select(static mode => mode.Id));
		AskShell(table, "the plugin manager lists the plugins", static (parts, session) =>
		{
			try
			{
				_ = parts.Plugins.ListAsync(session.Session.Project).GetAwaiter().GetResult();

				return "accepted";
			}
			catch (Exception exception) when (exception is not AssertFailedException)
			{
				return new EngineAnswer("refused", exception.Message.Replace(parts.Workspace.Root, string.Empty, StringComparison.OrdinalIgnoreCase));
			}
		});

		AskEngine(table, "the status bar shows the version of the engine", static engine => engine.Features.ShowsVersionNumber);
		AskEngine(table, "the engine can be updated, from the version", static engine => engine.Update is { } rules ? rules.MinimumAutoUpdateVersion : "never");
		AskEngine(table, "why an older version is not updated", static engine => engine.Update is { } rules ? rules.BelowMinimumReason : "none");
		AskEngine(table, "game page: the pictures that can be replaced", static engine => engine.Images.Slots.Select(static slot => slot.Id));
	}

	private static void AskAboutLevels(EngineTable table)
	{
		table.Section("Levels");
		AskNewLevelPage(table, "new level page: offers the horizon", static script => script.HasHorizon);
		AskNewLevelPage(table, "new level page: the ambient sound at first", static script => script.AmbientSoundText);
		AskNewLevelPage(table, "new level page: what is generated", static script => script.GenerateText);
		AskEngine(table, "a renamed level is renamed in", static engine => engine.Levels.RenameEntries);
		AskEngine(table, "the audio folder", static engine => engine.Levels.AudioFolder);
		AskNewLevel(table, "a new level: the engine in its settings", static settings => settings.GameVersion);
		AskNewLevel(table, "a new level: aggressive texture packing", static settings => settings.AgressiveTexturePacking);
		AskNewLevel(table, "a new level: the texture padding", static settings => settings.TexturePadding);
		AskNewLevel(table, "a new level: the script file of the level", static settings => settings.TenLuaScriptFile);
		AskNewLevel(table, "a new level: the compiled level", static settings => Path.GetFileName(settings.GameLevelFilePath.Replace('\\', '/')));
	}

	private static void AskAboutTheGame(EngineTable table)
	{
		table.Section("Start of the game");

		foreach (bool isCompiled in new[] { false, true })
		{
			AskShell(table, isCompiled ? "start with a compiled script" : "start without a compiled script", (parts, session) =>
			{
				Project project = session.Session.Project;

				if (isCompiled && project.Engine.Features.CompiledScriptFile is { } script)
				{
					string file = Path.Combine(project.EngineRoot, script);

					_ = Directory.CreateDirectory(Path.GetDirectoryName(file) ?? string.Empty);
					File.WriteAllText(file, "compiled");
				}

				var decision = parts.Launcher.Launch(project);

				return decision.MissingFile is null ? decision.Status.ToString() : new EngineAnswer(decision.Status.ToString(), decision.MissingFile);
			});
		}

		AskShell(table, "the arguments that the game starts with", static (parts, session) => parts.Launcher.Evaluate(session.Session.Project).Arguments is { Count: > 0 } arguments ? string.Join(' ', arguments) : "none");
	}

	private static EngineDefinition? FindEngine(TRVersion.Game game)
		=> EngineCatalog.BuiltIn.Engines.SingleOrDefault(engine => LevelFormats.GameOf(engine) == game);

	private static void AskEngine(EngineTable table, string question, Func<EngineDefinition, object?> answer)
		=> table.Ask(question, game => FindEngine(game) is { } engine ? answer(engine) : NoProject);

	private static void AskOptions(EngineTable table, string question, Func<NewProjectOptionsViewModel, object?> answer)
		=> AskEngine(table, "options: " + question, engine => answer(new NewProjectOptionsViewModel(
			engine,
			EchoLocalizer.Create(),
			static _ => Task.FromResult<string?>(null),
			static _ => Task.FromResult<string?>(null),
			static _ => { },
			static () => { })));

	private static void AskCreation(EngineTable table, string question, Func<NewProjectRequest, NewProjectRequest> change)
		=> AskEngine(table, question, engine =>
		{
			using var workspace = new FixtureWorkspace();
			var installation = FakeInstallation.Create(workspace);
			var creator = new ProjectCreator(EngineCatalog.BuiltIn, new ToolkitArchiveExtractor(), new EngineQuirkProvider(), installation.Resources);

			try
			{
				(EnginePackage package, IEnginePackageSource source) = installation.PackageAsync(engine.Id).GetAwaiter().GetResult();
				var request = new NewProjectRequest
				{
					Name = "My Project",
					ProjectFolder = Path.GetFullPath(workspace.PathOf("projects/My Project")),
					Engine = engine.Id,
					Package = package,
					PackageSource = source
				};

				_ = creator.CreateAsync(change(request)).GetAwaiter().GetResult();

				return "accepted";
			}
			catch (ProjectSetupException exception)
			{
				return new EngineAnswer("refused", exception.Problem + ": " + exception.Message);
			}
		});

	private static void AskShell(EngineTable table, string question, Func<ShellParts, ProjectSessionViewModel, object?> answer)
		=> AskEngine(table, question, engine =>
		{
			using var parts = new ShellParts(static self => self.StandardPages());

			return answer(parts, parts.OpenAsync("Verdant Temple", engine.Id).GetAwaiter().GetResult());
		});

	private static void AskNewLevelPage(EngineTable table, string question, Func<ScriptSectionViewModel, object?> answer)
		=> AskShell(table, question, (_, session) =>
		{
			var levels = (LevelManagerPageViewModel)session.CurrentPage!;

			levels.Loaded.GetAwaiter().GetResult();
			levels.List.CreateCommand.Execute(null);

			return answer(((NewLevelPageViewModel)session.CurrentPage!).Script);
		});

	private static void AskNewLevel(EngineTable table, string question, Func<LevelSettings, object?> answer)
		=> AskEngine(table, question, engine =>
		{
			using var workspace = new FixtureWorkspace();
			FixtureProject fixture = workspace.CreateProject(engine.Id);
			Project project = Documents.ProjectOf(fixture);

			new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();
			_ = s_creator.CreateAsync(project, new NewLevelRequest { Name = "Tide Pool", DataFileName = "tide_pool" }).GetAwaiter().GetResult();

			return answer(Prj2Fixtures.ReadSettings(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2")));
		});

	private static EngineAnswer ReadLegacyProject(TRVersion.Game game)
	{
		string folder = Path.Combine(Path.GetTempPath(), "ide-engines-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(folder);

		try
		{
			string file = Path.Combine(folder, "Old.trproj");

			File.WriteAllText(file, "<Project><Name>Old</Name><GameVersion>" + game + "</GameVersion><Levels /></Project>");

			return new EngineAnswer(new ProjectFileReader(EngineCatalog.BuiltIn).Read(file).Document.Engine);
		}
		catch (ProjectFileException exception)
		{
			return new EngineAnswer(exception.Problem.ToString(), exception.Message);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
