using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.MessageBox;
using System.Reflection;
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
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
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
		#pragma warning disable TESUITE006
		using System.Collections.Generic;
		using System.IO;
		using System.Linq;
		using TombIDE.Extensions;

		public sealed class Entry(IOpenProjects projects, IProjectScripts scripts, IScriptEdits edits, IScriptProblems problems, IProjectBuilds builds, IProjectPlugins plugins, IExtensionMessages messages) : IExtension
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
								points.Add(new ScriptProblem(file.FileName, new TextRange(new TextPlace(line + 1, column + 1), new TextPlace(line + 1, column + 5)), MessageKind.Information, lines[line][column..].Trim()) { Code = "open-point" });
						}
					}

					bool isShown = problems.Set(Project, points);
					ScriptProblems list = (await problems.ReadAsync(Project))!;

					return $"{files.Count} files, {string.Join(", ", files.Select(file => file.Language).Distinct())}, {points.Count} points, {isShown}: "
						+ string.Join("; ", list.Items.Where(item => item.Source.StartsWith("Scripts")).Select(item => $"{Path.GetFileName(item.FileName)} {item.Range!.Value.Start.Line}:{item.Range!.Value.Start.Column} {item.Message} [{item.Source}] {item.Code}"));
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

					return $"{shown.Kind} {shown.Reason}{Path.GetFileName(active?.File.FileName)} {active?.File.IsOpen} {active?.Selection} caret {active?.Caret?.Line}:{active?.Caret?.Column}";
				});

				Add("Install", async _ =>
				{
					PluginOutcome installed = await plugins.InstallAsync(Project, Path.Combine(projects.Front!.Folder, "Download"));

					string script = (await scripts.GetFilesAsync(Project))!.First(static file => file.FileName.EndsWith("Script.txt", StringComparison.OrdinalIgnoreCase)).FileName;

					return $"{installed.Kind} {installed.Reason}{installed.Plugin?.ScriptName} {installed.Plugin?.IsInEngineFolder} {string.Join("; ", installed.Warnings)} | {(await scripts.ReadAsync(Project, script))!.Text}";
				});

				Add("Lines", _ => Task.FromResult(scripts.GetActive(Project)?.VisibleLines is { } lines ? $"{lines.First} to {lines.Last}" : "none"));

				Add("ShowLine", async run =>
				{
					ScriptFile file = (await scripts.GetFilesAsync(Project))!.First();

					_ = await scripts.ShowAsync(Project, file.FileName, new TextRange(new TextPlace(1, 1), new TextPlace(1, 1)));

					ProjectOutcome shown = await scripts.ShowLineAsync(Project, file.FileName, 300);

					return $"{shown.Kind} {shown.Reason}{scripts.GetActive(Project)?.Selection} {(await scripts.ShowLineAsync(Project, "Missing.txt", 1)).Refusal}";
				});

				Add("Check", async _ =>
				{
					string first = Tell(await edits.CheckAsync(new ScriptEdit(Project, "Try", [new CreateScript("Extra.txt", "; extra")])));

					return first + " | " + Tell(await edits.CheckAsync(new ScriptEdit(Project, "Try", [new CreateScript("Extra.txt", "; extra"), new SetText("Missing.txt", "")])));
				});

				Add("Create", async _ => Tell(await edits.ApplyAsync(new ScriptEdit(Project, "Extra", [new CreateScript("Extra.txt", "; extra")]))));
				Add("Draft", async _ => Tell(await edits.ApplyAsync(new ScriptEdit(Project, "Draft", [new SetText("English.txt", "; draft"), new CreateScript("Fresh.txt", "; fresh")]) { LeavesUnsaved = true }))
					+ " | " + string.Join(", ", (await scripts.GetFilesAsync(Project))!.Where(file => file.HasUnsavedChanges).Select(file => Path.GetFileName(file.FileName) + " " + file.IsOpen)));
				Add("Review", async _ =>
				{
					List<ScriptChange> changes = [];

					foreach (ScriptFile file in (await scripts.GetFilesAsync(Project))!)
						changes.Add(new SetText(file.FileName, (await scripts.ReadAsync(Project, file.FileName))!.Text.Replace("Tomb", "Temple")));

					ScriptReviewOutcome outcome = await edits.ReviewAsync(new ScriptReview(Project, "Rename the tomb", changes) { OffersToSave = true, Description = "The Tomb is a Temple now." });

					return $"{outcome.Kind} {outcome.Refusal} {outcome.RefusedChange} {outcome.Reason}".Trim() + " | "
						+ string.Join(", ", outcome.Files.OrderBy(file => file.FileName).Select(file => $"{Path.GetFileName(file.FileName)} {file.Applied} {file.LeftOut} {file.IsSaved}"));
				});

				Add("ReviewNew", async _ =>
				{
					ScriptReviewOutcome outcome = await edits.ReviewAsync(new ScriptReview(Project, "New", [new CreateScript("Later.txt", "")]));

					return $"{outcome.Kind} {outcome.Refusal} {outcome.RefusedChange} {outcome.Reason}";
				});

				Add("Delete", async _ =>
				{
					ScriptEditOutcome deleted = await edits.DeleteAsync(Project, "Extra.txt");

					return Tell(deleted) + (deleted.IsRecycled ? " recycled" : "");
				});
				Add("DeleteMain", async _ => Tell(await edits.DeleteAsync(Project, "Script.txt")));

				Add("Wait", async _ =>
				{
					ScriptProblems list = (await problems.ReadAsync(Project, System.TimeSpan.FromMinutes(1)))!;

					return $"{list.IsComplete} {list.Unchecked.Count}";
				});

				Add("CheckFiles", async _ =>
				{
					List<string> names = [.. (await scripts.GetFilesAsync(Project))!.Select(file => file.FileName).Order(), "Missing.txt"];
					ScriptCheck check = (await problems.CheckAsync(Project, names, System.TimeSpan.FromMinutes(1)))!;

					return string.Join(", ", check.Unchecked.Select(file => Path.GetFileName(file.FileName) + " " + file.Reason)) + " | "
						+ string.Join("; ", check.Items.Where(item => item.Kind == MessageKind.Error).Select(item => $"{Path.GetFileName(item.FileName)} {item.Range?.Start.Line} {item.Source}"))
						+ " | " + (await problems.CheckAsync(new ProjectId(System.Guid.NewGuid()), names, System.TimeSpan.Zero) is null);
				});

				Add("Levels", async _ => Tell(await builds.BuildLevelsAsync(Project, [(await projects.GetLevelsAsync(Project))![0].Folder])));
				Add("Script", async _ =>
				{
					ScriptBuildOutcome outcome = await builds.BuildScriptAsync(Project);

					return $"{outcome.End} {outcome.Refusal} {outcome.Reason}";
				});

				Add("Heard", _ =>
				{
					string heard = "- " + string.Join(", ", _heard);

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
	private readonly Questions _questions = new();
	private readonly RecordingPrompts _prompts = new();
	private readonly Reviews _reviews = new();

	private readonly DeletingBin _bin = new();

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

		_ide = new Ide(
			_folder,
			services => Ide.ConfigureStudio(services.AddSingleton<IBuildService>(_builder).AddSingleton<IShellPrompts>(_prompts), studio => studio.AddSingleton<IRecycleBin>(_bin).AddSingleton<IMessageBoxService>(_questions).AddSingleton<IChangeReviewPrompt>(_reviews)),
			id);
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
		StringAssert.Contains(points, "TODO: the Tomb [Scripts (extension)] open-point");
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
	public void AFileIsDeletedAfterTheQuestion_AndAnEditIsTriedBeforeItIsMade() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);
		string extra = Path.Combine(session.Session.Project.ScriptDirectory, "Extra.txt");
		string check = Ask("Check");

		StringAssert.StartsWith(check, "Done | Refused NotPossible 1 ");
		Assert.IsFalse(File.Exists(extra));
		Assert.AreEqual("Done", Ask("Create"));
		Assert.AreEqual("True 0", Ask("Wait"));
		Assert.IsTrue(File.Exists(extra));

		StringAssert.StartsWith(Ask("DeleteMain"), "Refused NotPossible ");
		Assert.AreEqual(0, _questions.Asked.Count, "A file that cannot be deleted is not asked about.");

		Assert.AreEqual("Refused Declined  The file Extra.txt was not deleted.", Ask("Delete"));
		Assert.IsTrue(File.Exists(extra));

		_questions.Answer = MessageBoxOutcome.Yes;
		_bin.HasBin = false;
		Assert.AreEqual("Refused NotPossible  The file Extra.txt is on a drive that has no recycle bin, so it cannot be deleted from here.", Ask("Delete"));
		Assert.IsTrue(File.Exists(extra));
		_bin.HasBin = true;

		using (session.BeginOperation("Something else"))
			StringAssert.StartsWith(Ask("Delete"), "Refused Busy ");

		Assert.AreEqual(1, _questions.Asked.Count);
		_ = Ask("Heard");
		Assert.AreEqual("Done recycled", Ask("Delete"));
		Assert.IsFalse(File.Exists(extra));
		_ = Hear("changed Extra.txt own");
		StringAssert.StartsWith(Ask("Delete"), "Refused NotPossible ");
	});

	[TestMethod]
	[Timeout(180000)]
	public void APluginOfTheGameIsInstalledAfterTheQuestion_AndTheScriptsGetIt() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trng);
		string source = Path.Combine(session.Session.Project.Root, "Download");

		_ = Directory.CreateDirectory(source);
		File.WriteAllText(Path.Combine(source, "plugin_lanterns.dll"), "library");
		File.WriteAllText(Path.Combine(session.Session.Project.ScriptDirectory, "Script.txt"), "[Options]\r\n");

		_prompts.ConfirmAnswer = false;

		string declined = Ask("Install");

		StringAssert.StartsWith(declined, "Refused The plugin plugin_lanterns was not installed.");
		Assert.IsFalse(declined.Split('|')[1].Contains("plugin_lanterns", StringComparison.OrdinalIgnoreCase));
		StringAssert.StartsWith(_prompts.Confirmations.Single(), "The extension \"Scripts\" wants to install the plugin plugin_lanterns into the project " + session.Name);

		_prompts.ConfirmAnswer = true;

		string installed = Ask("Install");

		StringAssert.StartsWith(installed, "Done plugin_lanterns True  | ");
		StringAssert.Contains(installed.Split('|')[1], "plugin_lanterns");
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
			StudioProblemList list = WpfTestHost.Await(studio.Problems.ReadAsync());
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
			StringAssert.EndsWith(shown, " caret 2:1", "The caret goes to the start of the place.");
			WpfTestHost.WaitUntil(() => Ask("Lines") is "1 to 3" or "2 to 3", "the lines of the short file on the screen");
			_ = Hear("active");
			Assert.AreEqual("Done TextRange { Start = TextPlace { Line = 1, Column = 1 }, End = TextPlace { Line = 1, Column = 1 } } NotPossible", Ask("ShowLine"));

			ProjectSessionViewModel front = _ide.Get<ShellViewModel>().ActiveSession!;

			Assert.AreSame(front.GetPage(ShellPageIds.Script), front.CurrentPage);

			_ = front.NavigateTo(ShellPageIds.Levels);
			WpfTestHost.WaitUntil(() => Ask("Lines") == "none", "the editor behind another page");
			_ = front.NavigateTo(ShellPageIds.Script);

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
	public void AnEditCanLeaveItsTextsUnsaved_SoTheUserDecides() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);
		string folder = session.Session.Project.ScriptDirectory;
		string before = File.ReadAllText(Path.Combine(folder, "English.txt"));

		Assert.AreEqual("Done | English.txt True", Ask("Draft"));
		Assert.AreEqual(before, File.ReadAllText(Path.Combine(folder, "English.txt")));
		Assert.IsTrue(File.Exists(Path.Combine(folder, "Fresh.txt")));
		_ = Hear("changed English.txt own");
	});

	[TestMethod]
	[Timeout(180000)]
	public void TheUserLooksAtAnEditFirst_AndChoosesWhatIsDone() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);
		string folder = session.Session.Project.ScriptDirectory;

		string TextOf(string file)
			=> File.ReadAllText(Path.Combine(folder, file));

		_reviews.Answer = static _ => false;
		Assert.AreEqual("Refused Declined  The proposed changes were rejected. | English.txt 0 1 True, Script.txt 0 1 True", Ask("Review"));
		Assert.AreEqual("Review the change of Scripts (extension)", _reviews.Shown.Single().Texts.Caption);
		Assert.AreEqual("The Tomb is a Temple now.", _reviews.Shown[0].Description);

		_reviews.Answer = static model =>
		{
			foreach (ChangeHunk hunk in model.Documents.Single(static document => document.DisplayPath == "English.txt").Hunks)
				hunk.IsAccepted = false;

			return true;
		};

		Assert.AreEqual("Done | English.txt 0 1 True, Script.txt 1 0 False", Ask("Review"));
		StringAssert.Contains(TextOf("Script.txt"), "the Tomb", "It is not saved.");
		_ = Hear("changed Script.txt own");

		_reviews.Answer = static model => model.IsSaving = true;
		Assert.AreEqual("Done | English.txt 1 0 True", Ask("Review"));
		StringAssert.Contains(TextOf("English.txt"), "the Temple");
		StringAssert.Contains(TextOf("Script.txt"), "the Tomb", "Nobody asked for this one now.");

		Assert.AreEqual("Unchanged |", Ask("Review"));
		Assert.AreEqual(3, _reviews.Shown.Count, "There is nothing to look at.");

		StringAssert.StartsWith(Ask("ReviewNew"), "Refused NotPossible 0 Only changes of a text can be shown before they are made, so Later.txt");
		Assert.AreEqual(3, _reviews.Shown.Count);
	});

	[TestMethod]
	[Timeout(180000)]
	public void NamedFilesAreChecked_AndThoseThatWereNotAreNamed() => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);

		// The compiler stops in the script that has no sections.
		File.WriteAllText(Path.Combine(session.Session.Project.ScriptDirectory, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n\r\n[Level]\r\nNoSuchCommand= 1\r\n");

		string answer = Ask("CheckFiles");

		StringAssert.StartsWith(answer, "Missing.txt NoSuchFile, English.txt StoppedAtError, Script.txt StoppedAtError | ");
		StringAssert.Contains(answer, "cript.txt 5 ");
		StringAssert.EndsWith(answer, " | True");
	});

	[TestMethod]
	[Timeout(180000)]
	public void ALuaScriptThatIsClosed_IsNamedAsNotChecked() => WpfTestHost.Run(() =>
	{
		_ = Open(EngineIds.Ten);

		// The main script is open since the start of the script editor.
		string answer = Ask("CheckFiles");

		StringAssert.Contains(answer, "Settings.lua NotOpen");
		Assert.IsFalse(answer.Contains("Gameflow.lua NotOpen", StringComparison.Ordinal), answer);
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

	[TestMethod]
	[Timeout(180000)]
	[DataRow(MessageBoxOutcome.No)]
	[DataRow(MessageBoxOutcome.Yes)]
	public void ADeleteThatIsAskedAbout_KeepsAnotherQuestionAwayUntilTheAnswer(MessageBoxOutcome answer) => WpfTestHost.Run(() =>
	{
		ProjectSessionViewModel session = Open(EngineIds.Trle);
		var project = new ProjectId(session.Session.Id);
		string extra = Path.Combine(session.Session.Project.ScriptDirectory, "Extra.txt");
		ScriptEdits edits = ActivatorUtilities.CreateInstance<ScriptEdits>(_ide.Provider, new ExtensionManifest("P.Tidy", "Tidy", "1.0", "P", "", "P.dll"));
		ScriptEditOutcome? other = null;

		File.WriteAllText(extra, "; extra");
		_questions.Answer = answer;
		_questions.BeforeBox = async () =>
		{
			_questions.BeforeBox = static () => Task.CompletedTask;
			other = await edits.DeleteAsync(project, "Extra.txt");
		};

		ScriptEditOutcome outcome = WpfTestHost.Await(edits.DeleteAsync(project, "Extra.txt"));

		Assert.AreEqual(answer == MessageBoxOutcome.Yes ? OutcomeKind.Done : OutcomeKind.Refused, outcome.Kind, outcome.Reason);
		Assert.AreEqual(RefusalKind.Busy, other!.Refusal);
		Assert.AreEqual(1, _questions.Asked.Count);
		Assert.IsNull(_ide.Get<ProjectOpening>().GetWindowReason());
		Assert.AreEqual(answer == MessageBoxOutcome.No, File.Exists(extra));
	});

	// Answers every question of the studio in the same way.
	private sealed class Questions : IMessageBoxService
	{
		public List<string> Asked { get; } = [];

		public MessageBoxOutcome Answer { get; set; } = MessageBoxOutcome.No;

		/// <summary>What happens after the question was asked and before its box is there.</summary>
		public Func<Task> BeforeBox { get; set; } = static () => Task.CompletedTask;

		public async Task<MessageBoxOutcome> ShowAsync(string message, string? caption = null, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None, CancellationToken cancellationToken = default)
		{
			Asked.Add(message);
			await BeforeBox();

			return Answer;
		}

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}

	private sealed class Reviews : IChangeReviewPrompt
	{
		public List<ChangeReviewModel> Shown { get; } = [];

		public Func<ChangeReviewModel, bool> Answer { get; set; } = static _ => true;

		public bool IsBlocked => false;

		public Task<bool> ShowAsync(ChangeReviewModel model, CancellationToken cancellationToken)
		{
			Shown.Add(model);

			return Task.FromResult(Answer(model));
		}
	}

	// Wine has no recycle bin.
	private sealed class DeletingBin : IRecycleBin
	{
		public bool HasBin { get; set; } = true;

		public bool CanRecycle(string path)
			=> HasBin;

		public void Move(string path)
			=> File.Delete(path);
	}
}
