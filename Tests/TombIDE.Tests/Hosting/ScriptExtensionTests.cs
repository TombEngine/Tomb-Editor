using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Controls;
using TestSupport;
using TombIDE.Core.Build;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Extensions;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// Extensions that work with the scripts and the builds of a project, over the composition of the program with a real script editor: a list of the open points in the scripts, a tool that gives a
/// name to all places where it stands, and a build of chosen levels.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ScriptExtensionTests
{
	private const string Code = """
		#nullable enable
		using System.Collections.Generic;
		using System.IO;
		using System.Linq;
		using TombIDE.Extensions;

		public sealed class Entry(IOpenProjects projects, IProjectScripts scripts, IScriptEdits edits, IScriptProblems problems, IProjectBuilds builds, IExtensionMessages messages) : IExtension
		{
			private readonly List<string> _heard = [];
			private int _answers;
			private long _revision;
			private string _file = "";

			private ProjectId Project => projects.Front!.Id;

			public void Register(IExtensionRegistration registration)
			{
				scripts.Changed += notice => Hear("changed", notice);
				scripts.Saved += notice => Hear("saved", notice);
				scripts.OpenFilesChanged += _ => Hear("tabs");
				scripts.ActiveChanged += _ => Hear("active");
				problems.Changed += _ => Hear("problems");
				builds.LevelBuildEnded += notice => Hear("levels " + Tell(notice.Outcome));
				builds.ScriptBuildEnded += notice => Hear("script " + notice.Outcome.End + " " + notice.IsAfterSave);

				// A list of what is still to do, which stands in the Problems list and can be opened from there.
				Add("Points", async _ =>
				{
					List<ScriptProblem> points = [];
					IReadOnlyList<ScriptFile> files = (await scripts.GetFilesAsync(Project))!;

					foreach (ScriptFile file in files)
					{
						ScriptText? text = await scripts.ReadAsync(Project, file.FileName);
						string[] lines = text!.Text.Split('\n');

						for (int line = 0; line < lines.Length; line++)
						{
							int column = lines[line].IndexOf("TODO");

							if (column >= 0)
								points.Add(new ScriptProblem(file.FileName, new TextRange(new TextPlace(line + 1, column + 1), new TextPlace(line + 1, column + 5)), MessageKind.Information, lines[line][column..].Trim()));
						}
					}

					bool isShown = problems.Set(Project, points);
					ScriptProblems list = (await problems.ReadAsync(Project))!;

					return $"{files.Count} files, {string.Join(", ", files.Select(file => file.Language).Distinct())}, {points.Count} points, {isShown}: "
						+ string.Join("; ", list.Items.Where(item => item.Source.StartsWith("Scripts")).Select(item => $"{Path.GetFileName(item.FileName)} {item.Range!.Value.Start.Line}:{item.Range!.Value.Start.Column} {item.Message} [{item.Source}]"));
				}, ScriptMenus.Editor);

				Add("Clear", _ => Task.FromResult(problems.Set(Project, []).ToString()));

				// One name for all places, or for none.
				Add("Rename", async _ =>
				{
					List<ScriptChange> changes = [];

					foreach (ScriptFile file in (await scripts.GetFilesAsync(Project))!)
					{
						ScriptText text = (await scripts.ReadAsync(Project, file.FileName))!;

						if (text.Text.Contains("Tomb"))
							changes.Add(new SetText(file.FileName, text.Text.Replace("Tomb", "Temple")) { ExpectedRevision = text.Revision });
					}

					return Tell(await edits.ApplyAsync(new ScriptEdit(Project, "Rename the tomb", changes)));
				});

				Add("Read", async _ =>
				{
					_file = (await scripts.GetFilesAsync(Project))!.First(file => Path.GetFileName(file.FileName) is "Script.txt").FileName;
					_revision = (await scripts.ReadAsync(Project, _file))!.Revision;

					return "read";
				});

				Add("Write", async _ => Tell(await edits.ApplyAsync(new ScriptEdit(Project, "Late", [new CreateScript("Late.txt", "; late"), new SetText(_file, "") { ExpectedRevision = _revision }]))));
				Add("Outside", async _ => Tell(await edits.ApplyAsync(new ScriptEdit(Project, "Outside", [new CreateScript("../Outside.txt", "")])))
					+ " | " + (await scripts.ReadAsync(Project, Path.Combine(projects.Front!.Folder, "Outside.txt")) is null)
					+ " | " + (await scripts.ShowAsync(Project, "../Outside.txt")).Refusal);

				Add("Show", async _ =>
				{
					ScriptFile file = (await scripts.GetFilesAsync(Project))!.First();
					ProjectOutcome shown = await scripts.ShowAsync(Project, file.FileName, new TextRange(new TextPlace(2, 1), new TextPlace(2, 5)));
					ActiveScript? active = scripts.GetActive(Project);

					return $"{shown.Kind} {shown.Reason}{Path.GetFileName(active?.File.FileName)} {active?.File.IsOpen} {active?.Selection}";
				});

				Add("Levels", async _ => Tell(await builds.BuildLevelsAsync(Project, [(await projects.GetLevelsAsync(Project))![0].Folder])));
				Add("Script", async _ =>
				{
					ScriptBuildOutcome outcome = await builds.BuildScriptAsync(Project);

					return $"{outcome.End} {outcome.Refusal} {outcome.Reason}";
				});

				Add("Heard", _ =>
				{
					string heard = string.Join(", ", _heard);

					_heard.Clear();

					return Task.FromResult(heard);
				});

				void Add(string name, Func<CommandRun, Task<string>> answer, params ContextMenuPlace[] places)
					=> registration.Add(new ExtensionCommand(name, name, async run =>
					{
						string text = await answer(run);

						messages.Show($"{++_answers}) {text}");
					})
					{ ContextMenus = places });
			}

			private Task Hear(string what, ScriptFileNotice? notice = null)
			{
				string text = notice is null ? what : $"{what} {Path.GetFileName(notice.FileName)} {(notice.IsOwn ? "own" : "other")}";

				if (_heard.LastOrDefault() != text)
					_heard.Add(text);

				return Task.CompletedTask;
			}

			private static string Tell(ScriptEditOutcome outcome)
				=> $"{outcome.Kind} {outcome.Refusal} {outcome.RefusedChange} {outcome.Reason}".Trim();

			private static string Tell(LevelBuildOutcome outcome)
				=> $"{outcome.End} {string.Join(", ", outcome.Levels.Select(level => $"{Path.GetFileName(level.Folder)} {level.End} {level.Warnings.Count}"))} {outcome.Reason}".Trim();
		}
		""";

	private readonly FixtureWorkspace _workspace = new();
	private readonly FakeBuildService _builder = new();
	private readonly ExtensionFolder _folder = new();

	private Ide _ide = null!;

	[TestCleanup]
	public void Delete()
	{
		WpfTestHost.Run(() => _ide?.Dispose());
		_folder.Dispose();
		_workspace.Dispose();
	}

	private ProjectSessionViewModel Open(string engine)
	{
		FixtureProject project = _workspace.CreateProject(engine, new FixtureOptions { WithExternalLevel = false }, "First");
		string id = _folder.AddFor(["TombIDE"], "Scripts", "TombIDE", Code, typeof(IOpenProjects).Assembly.Location);

		foreach (string file in GetScripts(project).ToArray())
			File.WriteAllText(file, file.EndsWith(".json5", StringComparison.Ordinal) ? "{\r\n// TODO: the Tomb\r\n}\r\n" : file.EndsWith(".lua", StringComparison.Ordinal) ? "\r\n-- TODO: the Tomb\r\n" : "\r\n; TODO: the Tomb\r\n");

		_ide = new Ide(_folder, services => services.AddSingleton<IBuildService>(_builder), id);
		_ = _ide.Start();
		_ide.Get<ExtensionProgram>().AnnounceReady();
		Assert.AreEqual(1, _ide.Get<ExtensionHost>().Running.Count, _ide.Get<ExtensionHost>().Failures.FirstOrDefault()?.Reason);

		return WpfTestHost.Await(_ide.Get<ShellViewModel>().OpenProjectAsync(project.TrprojPath)).Session ?? throw new AssertFailedException("The project did not open.");
	}

	private static IEnumerable<string> GetScripts(FixtureProject project)
		=> Directory.EnumerateFiles(Path.Combine(project.Root, project.ScriptFolder), "*", SearchOption.AllDirectories).Where(static file => Path.GetExtension(file) is ".txt" or ".lua" or ".json5");

	private string Ask(string command)
		=> _ide.Ask(command);

	// The notices come after the work that they tell of.
	private string Hear(string expected)
	{
		string heard = string.Empty;

		for (int time = 0; time < 100 && !heard.Contains(expected, StringComparison.Ordinal); time++)
		{
			heard += ", " + Ask("Heard");
			Thread.Sleep(20);
		}

		StringAssert.Contains(heard, expected);

		return heard;
	}

	[TestMethod]
	[Timeout(180000)]
	[DataRow(EngineIds.Trle, "Script.txt", 2)]
	[DataRow(EngineIds.Ten, "Gameflow.lua", 4)]
	[DataRow(EngineIds.Tr1x, "TR1X_gameflow.json5", 1)]
	public void TheOpenPointsOfTheScriptsAreInTheProblemsList_AndTheTextsAreChangedTogether(string engine, string file, int count) => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(engine);
		string folder = session.Session.Project.ScriptDirectory;
		string points = Ask("Points");

		StringAssert.StartsWith(points, $"{count} files, ");
		StringAssert.Contains(points, $" {count} points, True: ");
		StringAssert.Contains(points, $"{file} 2:");
		StringAssert.Contains(points, "TODO: the Tomb [Scripts (extension)]");
		_ = Hear("problems");

		Assert.AreEqual("Done", Ask("Rename"));
		StringAssert.Contains(File.ReadAllText(Path.Combine(folder, file)), "TODO: the Temple");
		StringAssert.Contains(Hear($"saved {file} own"), $"changed {file} own");
		Assert.AreEqual("Unchanged", Ask("Rename"));
		Assert.AreEqual("True", Ask("Clear"));

		StringAssert.StartsWith(Ask("Outside"), "Refused NotPossible 0 ");
		StringAssert.EndsWith(Ask("Outside"), " | True | NotPossible");
		Assert.IsFalse(File.Exists(Path.Combine(folder, "..", "Outside.txt")));
	});

	[TestMethod]
	[Timeout(180000)]
	public void AnEditOfATextThatTheUserChangedSinceIsRefusedWhole() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);
		string folder = session.Session.Project.ScriptDirectory;

		Assert.AreEqual("read", Ask("Read"));

		var studio = (IStudioAccess)session.Studio!;

		_ = WpfTestHost.Await(studio.Scripts.EditAsync(new StudioScriptEdit("Typed", [new StudioSetText("Script.txt", "; mine\r\n")])));

		string refused = Ask("Write");

		StringAssert.StartsWith(refused, "Refused Changed 1 ");
		StringAssert.Contains(refused, "Script.txt");
		Assert.AreEqual("; mine\r\n", File.ReadAllText(Path.Combine(folder, "Script.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(folder, "Late.txt")), "Nothing of the edit is done.");
		_ = Hear("changed Script.txt other");
	});

	[TestMethod]
	[Timeout(180000)]
	public void TheLinesOfAnExtensionFollowTheScriptsToTheirNewFolder() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);
		string before = session.Session.Project.ScriptDirectory;

		StringAssert.Contains(Ask("Points"), " 2 points, True: ");

		foreach (string name in new[] { "Second", "Third" })
		{
			_ = WpfTestHost.Await(session.RenameAsync(new ProjectRenamer(), name, renameFolder: true));

			string folder = session.Session.Project.ScriptDirectory;

			Assert.AreNotEqual(before, folder);

			IStudioAccess studio = WpfTestHost.Await(_ide.Get<OpenStudios>().StartAsync(session, CancellationToken.None))!;
			StudioProblemList list = WpfTestHost.Await(studio.Problems.ReadAsync(CancellationToken.None));
			string[] files = [.. list.Problems.Where(static problem => problem.Message.StartsWith("TODO", StringComparison.Ordinal)).Select(static problem => problem.FilePath!)];

			Assert.AreEqual(2, files.Length);
			Assert.IsTrue(files.All(file => file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(file)), string.Join("; ", files));
		}
	});

	[TestMethod]
	[Timeout(180000)]
	public void APlaceIsShownInTheWindow_AndTheMenuOfTheEditorHasTheCommand() => WpfTestHost.Run(() =>
	{
		_ = Open(EngineIds.Trle);

		ShellWindow window = _ide.Get<ShellWindow>();

		window.ShowExtensionCommands(_ide.Get<ExtensionsMenu>(), _ide.Get<CommandHost>(), _ide.Get<OpenStudios>());
		window.Show();

		try
		{
			_ = Ask("Clear");

			string shown = Ask("Show");

			StringAssert.StartsWith(shown, "Done ");
			StringAssert.Contains(shown, ".txt True TextRange { Start = TextPlace { Line = 2, Column = 1 }, End = TextPlace { Line = 2, Column = 5 } }");
			_ = Hear("active");
			ProjectSessionViewModel front = _ide.Get<ShellViewModel>().ActiveSession!;

			Assert.AreSame(front.GetPage(ShellPageIds.Script), front.CurrentPage);

			ContextMenu? menu = null;

			WpfTestHost.WaitUntil(() => (menu = VisualTree.FindAll<ICSharpCode.AvalonEdit.TextEditor>(window).FirstOrDefault()?.ContextMenu) is not null, "the editor in the window");

			for (int time = 0; time < 2; time++)
			{
				menu!.IsOpen = true;
				WpfTestHost.WaitUntil(() => menu.IsLoaded, "the menu");
				WpfTestHost.Flush();
				Assert.AreEqual(1, menu.Items.OfType<MenuItem>().Count(static item => item.Header as string == "Points"));
				menu.IsOpen = false;
				WpfTestHost.Flush();
			}
		}
		finally
		{
			window.Hide();
		}
	});

	[TestMethod]
	[Timeout(180000)]
	public void ChosenLevelsAreBuilt_AndEveryBuildIsTold() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Ten);

		Assert.AreEqual("Done Moss Garden Done 0", Ask("Levels"));
		Assert.AreEqual("Moss Garden.prj2", string.Join(", ", _builder.Requests.Single().Prj2Files.Select(Path.GetFileName)));
		_ = Hear("levels Done Moss Garden Done 0");

		_ = _builder.FailingFiles.Add("Moss Garden.prj2");
		StringAssert.StartsWith(Ask("Levels"), "Failed Moss Garden Failed 0 Not every level was built.");

		StringAssert.StartsWith(Ask("Script"), "Refused NotPossible ", "A Lua script has nothing to build.");
		StringAssert.Contains(Ask("Script"), session.Name);
	});
}
