using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.IO.Compression;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Building;

/// <summary>
/// The Build command, build on save and the problems and output they write, on a TRNG project made from the
/// shipped preset and the real IrisScript compiler.
/// </summary>
[TestClass]
public class BuildTests
{
	private static string PresetPath => Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", "TRNG.zip");

	private static Task<StudioHarness> StartAsync(Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: static studio => ZipFile.ExtractToDirectory(PresetPath, studio.Root),
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua));
				configure?.Invoke(services);
			});

	private static string ScriptDat(StudioHarness studio)
		=> Path.Combine(studio.Root, "Engine", "Script.dat");

	private static Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id)).ContinueWith(static task => task.Result.Outcome, TaskScheduler.FromCurrentSynchronizationContext());

	[TestMethod]
	public void TheBuildCommand_WritesTheScript_AndTheOutputAndTheStatusShowTheRun() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var build = studio.Services.GetRequiredService<BuildService>();
		var output = studio.Services.GetRequiredService<OutputService>();

		Assert.IsFalse(File.Exists(ScriptDat(studio)));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, "build.run"));
		await build.WaitAsync();

		Assert.IsTrue(File.Exists(ScriptDat(studio)), string.Join(" | ", output.Lines.Select(static line => line.Text)));
		Assert.AreEqual(BuildState.Succeeded, build.State);
		Assert.IsTrue(output.Lines.Any(static line => line.Text.StartsWith("Build succeeded", StringComparison.Ordinal)));
	});

	[TestMethod]
	public void ABuildThatTheShellRefuses_WritesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RefusingLink { Refusal = "The engine is being updated." };

		await using StudioHarness studio = await StartAsync(static services => services.AddSingleton(StudioShellHosting.Shell));

		studio.Services.GetRequiredService<ProjectScope>().AttachShell(link);

		var build = studio.Services.GetRequiredService<BuildService>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		Assert.AreEqual("The engine is being updated.", build.GetRefusal());
		Assert.IsNull(await build.BuildAsync());
		Assert.IsNull(await build.BuildOnSaveAsync(build.GetBuildOnSaveBuilders(script), script));
		Assert.AreEqual(BuildState.Idle, build.State);
		Assert.IsFalse(File.Exists(ScriptDat(studio)));

		link.Refusal = null;

		Assert.IsNotNull(await build.BuildAsync());
		Assert.IsTrue(File.Exists(ScriptDat(studio)));
	});

	private sealed class RefusingLink : IScriptingStudioShellLink
	{
		public string? Refusal { get; set; }

		public void OpenQuickPick(string text)
		{ }

		public void ReportPlace(StudioPlace place)
		{ }

		public string? RefuseBuild()
			=> Refusal;
	}

	[TestMethod]
	public void AfterABuild_TheOutputIsShown_UnlessTheUserTurnedThatOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var build = studio.Services.GetRequiredService<BuildService>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		// The default (the option Show Logs After Build of WinForms is on): a build that worked shows the output.
		dock.Presenter.HidePanel(StudioPaneIds.Output);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, "build.run"));
		await build.WaitAsync();

		Assert.AreEqual(BuildState.Succeeded, build.State);
		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Output), "The output is shown after a build.");

		// Turned off: a build that worked leaves the pane closed.
		_ = await settings.SetAsync(StudioSettings.BuildShowOutput, false);
		dock.Presenter.HidePanel(StudioPaneIds.Output);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, "build.run"));
		await build.WaitAsync();

		Assert.AreEqual(BuildState.Succeeded, build.State);
		Assert.IsFalse(dock.Presenter.IsPanelVisible(StudioPaneIds.Output), "The user asked not to see it.");
	});

	[TestMethod]
	public void AFailedBuild_ShowsTheOutput_EvenWhenTheUserTurnedThatOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var build = studio.Services.GetRequiredService<BuildService>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		// The option is off and the script has an error: the errors must not hide in the Problems list with no sign that the build ran.
		_ = await settings.SetAsync(StudioSettings.BuildShowOutput, false);
		File.AppendAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "\r\n[Level]\r\nNotACommand=1\r\n");
		dock.Presenter.HidePanel(StudioPaneIds.Output);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, "build.run"));
		await build.WaitAsync();

		Assert.AreEqual(BuildState.Failed, build.State);
		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Output), "A failed build shows the output whatever the option says.");
	});

	[TestMethod]
	public void TheBuild_BringsTheOutputToTheFront_WithoutTakingTheFocus() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var build = studio.Services.GetRequiredService<BuildService>();
		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		// The Problems and the Compiler Output are tabs of one group; the Problems are in front when the build starts.
		dock.Presenter.ShowPanel(StudioPaneIds.Output);
		dock.Presenter.ShowPanel(StudioPaneIds.Problems);
		_ = dock.SelectPane(StudioPaneIds.Problems);

		LayoutAnchorable output = dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static candidate => candidate.ContentId == StudioPaneIds.Output);

		Assert.IsFalse(output.IsSelected, "The output is behind the problems.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, "build.run"));
		await build.WaitAsync();

		Assert.IsTrue(output.IsSelected, "The build brings the output to the front.");
		Assert.IsFalse(output.IsActive, "The editor keeps the focus.");
	});

	[TestMethod]
	public void TheOutputOfABuild_BelongsToThatBuild_HasTheTimedHeader_AndLinksTheErrorToItsLineAndTheScriptDatToItsFolder() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string original = File.ReadAllText(script);

		File.AppendAllText(script, "\r\n[Level]\r\nNotACommand=1\r\n");

		var build = studio.Services.GetRequiredService<BuildService>();
		var output = studio.Services.GetRequiredService<OutputService>();

		_ = await build.BuildAsync();

		// The header is the localized text with the time of the build, not the last word of its key.
		Assert.IsTrue(output.Lines[0].IsSeparator);
		Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(output.Lines[0].Text, @"^-- Build started at .*\d.* --$"), output.Lines[0].Text);

		// The error of the compiler links to its file and its line: the text only has the bare name of the file.
		OutputLine error = output.Lines.First(static line => line.Severity == Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error && line.Target is not null);

		Assert.AreEqual(script, error.Target!.DocumentUri.LocalPath, ignoreCase: true);
		Assert.IsNotNull(error.Target.Position);
		StringAssert.Contains(error.Text.Substring(error.LinkStart, error.LinkLength), "Script.txt");

		int earlierLines = output.Lines.Count;

		// The next build starts the output again.
		File.WriteAllText(script, original);

		BuildOutcome? second = await build.BuildAsync();

		Assert.IsTrue(second!.Succeeded, string.Join(" | ", output.Lines.Select(static line => line.Text)));
		Assert.IsTrue(output.Lines[0].IsSeparator);
		Assert.IsFalse(output.Lines.Any(static line => line.Severity == Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error), "The errors of the earlier build are gone.");
		Assert.AreEqual(1, output.Lines.Count(static line => line.IsSeparator));
		Assert.IsTrue(earlierLines > 0);

		// The file that the build produced is shown in its folder: it is a binary, never a document.
		OutputLine published = output.Lines.Single(static line => line.Text.StartsWith("Published ", StringComparison.Ordinal) && line.Text.EndsWith("Script.dat", StringComparison.OrdinalIgnoreCase));

		Assert.IsNull(published.Target);
		Assert.AreEqual(ScriptDat(studio), published.RevealPath, ignoreCase: true);
		Assert.IsTrue(published.HasLink);
	});

	[TestMethod]
	public void ABuildWithAnError_FailsWithoutADialog_AndTheProblemIsInTheList() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		File.AppendAllText(script, "\r\n[Level]\r\nNotACommand=1\r\n");

		var build = studio.Services.GetRequiredService<BuildService>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();

		BuildOutcome? outcome = await build.BuildAsync();

		Assert.IsNotNull(outcome);
		Assert.IsFalse(outcome.Succeeded);
		Assert.AreEqual(BuildState.Failed, build.State);
		Assert.IsTrue(problems.Tracker.TotalCounts.Errors > 0, "The error of the build is in the problems of the project.");
	});

	[TestMethod]
	public void BuildOnSave_BuildsAfterAUserSave_AndNeverAfterAnAutosaveOrAnAutomationSave() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		var onSave = studio.Services.GetRequiredService<BuildOnSaveService>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		// Off by default.
		Assert.IsFalse(onSave.BuildsOnSave(script, DocumentSaveOrigin.User));

		_ = await settings.SetAsync(IrisScriptSettings.BuildOnSave, true);
		await WpfTestHost.WaitUntilAsync(() => onSave.BuildsOnSave(script, DocumentSaveOrigin.User), "the setting is on");

		Assert.IsFalse(onSave.BuildsOnSave(script, DocumentSaveOrigin.Autosave), "An autosave never builds.");
		Assert.IsFalse(onSave.BuildsOnSave(script, DocumentSaveOrigin.Automation), "An automation save never builds.");
		Assert.IsFalse(onSave.BuildsOnSave(Path.Combine(studio.Root, "Notes.md"), DocumentSaveOrigin.User), "A file no language owns triggers nothing.");

		// A real user save builds, once.
		DocumentUri uri = documents.Layout.Groups.SelectMany(static group => group.Tabs).First().DocumentUri;
		var view = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		view.Editor.Document.Insert(0, "; touched\r\n");

		var build = studio.Services.GetRequiredService<BuildService>();
		var runs = 0;

		build.Finished += (_, _) => runs++;

		Assert.IsTrue((await documents.SaveAsync(uri, DocumentSaveOrigin.User)).Succeeded);
		Assert.IsTrue(onSave.HasPending, "The save is collected for the build.");
		await WpfTestHost.WaitUntilAsync(() => runs == 1, "one build follows the save", 30000);
		Assert.IsTrue(File.Exists(ScriptDat(studio)));
		Assert.IsFalse(onSave.HasPending);

		// An autosave of the same document collects nothing, so no build follows (no waiting for a build that must not come).
		view.Editor.Document.Insert(0, "; again\r\n");
		// The editor of the document may still be publishing the user save when the typing starts again, and an autosave of text that an editor holds back answers "held back"
		// (the failure showed under load only): settle the views, and ask once more as
		// ApplyEditAsync does, which is also what the autosave timer does on its next tick.
		await documents.SettleViewsAsync();

		DocumentSessionSaveResult autosave = await documents.SaveAsync(uri, DocumentSaveOrigin.Autosave);

		if (autosave.Outcome == DocumentSessionSaveOutcome.HeldBack)
		{
			await documents.SettleViewsAsync();
			autosave = await documents.SaveAsync(uri, DocumentSaveOrigin.Autosave);
		}

		Assert.IsTrue(autosave.Succeeded, $"{autosave.Outcome}: {autosave.Reason}");
		Assert.IsFalse(onSave.HasPending, "An autosave never builds.");
		Assert.AreEqual(1, runs);
	});

	[TestMethod]
	public void WhileTheOldCompilerIsSelected_BuildOnSaveIsOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();
		var onSave = studio.Services.GetRequiredService<BuildOnSaveService>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		_ = await settings.SetAsync(IrisScriptSettings.BuildOnSave, true);
		await WpfTestHost.WaitUntilAsync(() => onSave.BuildsOnSave(script, DocumentSaveOrigin.User), "build on save is on");

		_ = await settings.SetAsync(IrisScriptSettings.UseNgCenter, true);
		await WpfTestHost.WaitUntilAsync(() => !onSave.BuildsOnSave(script, DocumentSaveOrigin.User), "NG_Center is selected");
	});

	[TestMethod]
	public void ATr4Project_BuildsInProcess_AndBuildsOnSaveLikeATrngProject() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => ZipFile.ExtractToDirectory(Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", "TR4.zip"), studio.Root),
			configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.Tr4)));

		var build = studio.Services.GetRequiredService<BuildService>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		var onSave = studio.Services.GetRequiredService<BuildOnSaveService>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		Assert.IsFalse(File.Exists(ScriptDat(studio)));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, "build.run"));
		await build.WaitAsync();

		Assert.AreEqual(BuildState.Succeeded, build.State, "The TR4 build runs in process, with no DOSBox.");
		Assert.IsTrue(File.Exists(ScriptDat(studio)));

		_ = await settings.SetAsync(IrisScriptSettings.BuildOnSave, true);
		await WpfTestHost.WaitUntilAsync(() => onSave.BuildsOnSave(script, DocumentSaveOrigin.User), "build on save is on for TR4");
	});

	[TestMethod]
	public void AProfileWithoutABuilder_HasNoBuildCommand() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.TwoLuaBindings)));

		Assert.IsFalse(studio.Provider.GetRequiredService<CommandHost>().CanRun("build.run"));
		Assert.IsNull(await studio.Services.GetRequiredService<BuildService>().BuildAsync());
	});
}
