using Nickelony.Toolkit.Localization;
using System.Text.RegularExpressions;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Presentation.StartPage;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The texts of the new TombIDE against the real <c>TombIDE.json</c> (rewrite plan, step 4.1): every key that a view model, a service of the app or a view asks for is in the file. A
/// key that is missing shows on the screen as its last segment, and a view model double that echoes keys cannot tell.
/// </summary>
[TestClass]
public partial class LocalizationKeyTests
{
	private static readonly string[] s_sourceFolders = ["TombIDE.Presentation", "TombIDE.Wpf"];

	[TestMethod]
	public void EveryKeyThatTheCodeOfTheShellAsksFor_IsInTheLanguageFile()
	{
		Localizer localizer = EchoLocalizer.CreateReal();
		string[] keys = [.. SourceFiles("*.cs").SelectMany(static file => KeyLiteral().Matches(File.ReadAllText(file)).Select(static match => match.Groups["key"].Value)).Where(static key => !key.EndsWith('.') && !key.EndsWith(".exe", StringComparison.Ordinal))];

		Assert.IsTrue(keys.Length > 200, "The scan found only " + keys.Length + " keys.");

		KeyCheckReport report = LocalizationKeyCheck.Check(localizer, keys);

		Assert.AreEqual(string.Empty, string.Join(", ", report.Unresolved), "Keys that the code asks for and the language file does not have.");
	}

	[TestMethod]
	public void EveryKeyThatTheCodeBuildsFromAName_IsInTheLanguageFile()
	{
		// The literal scan skips a key that the code finishes at run time (a literal that ends with a dot), so every member that such a key can end with is checked here: a new member of
		// one of these sets that has no text would show only its name on the screen.
		using var parts = new ShellParts();

		string[] keys =
		[
			.. parts.Shell.Commands.Commands.SelectMany(static command => new[] { command.TitleKey, "TombIDE.Shell.Commands.Categories." + command.Category }),
			.. Enum.GetValues<DetectionIssue>().Where(static issue => issue != DetectionIssue.LevelsFolderNotFound).Select(static issue => "TombIDE.Shell.ImportProject.Issue." + issue),
			.. Enum.GetValues<ProjectCreationStep>().Select(static step => "TombIDE.Shell.NewProject.Progress." + step),
			.. Enum.GetValues<StartPageGroup>().Select(static group => "TombIDE.Shell.StartPage.Group." + group),
			.. Enum.GetValues<EngineUpdateStep>().Select(static step => "TombIDE.Shell.EngineUpdate.Step." + step),
			.. Enum.GetValues<EngineUpdateProblem>().Select(static problem => "TombIDE.Shell.EngineUpdate.Failed.Problem." + problem),
			.. Enum.GetValues<UpdateBlockerKind>().SelectMany(static kind => new[] { "TombIDE.Shell.EngineUpdate.Blocker." + kind, "TombIDE.Shell.EngineUpdate.BlockerShort." + kind }),
			.. Enum.GetValues<UpdateBlockReason>().Select(static reason => "TombIDE.Shell.EngineUpdate.Notice.Manual." + reason),
			.. new[] { LevelRenameEntries.Script, LevelRenameEntries.Language, LevelRenameEntries.Both }.Select(static entries => "TombIDE.Shell.Rename.Level.ScriptOption." + entries),
			.. EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects)
				.SelectMany(static engine => new[] { "TombIDE.Shell.NewProject.Engines." + engine.Id + ".Tagline", "TombIDE.Shell.NewProject.Engines." + engine.Id + ".About" })
		];

		KeyCheckReport report = LocalizationKeyCheck.Check(EchoLocalizer.CreateReal(), keys);

		Assert.AreEqual(string.Empty, string.Join(", ", report.Unresolved), "Keys that the code builds and the language file does not have.");
	}

	[TestMethod]
	public void EveryKeyThatTheGamePageBuildsFromADataValue_IsInTheLanguageFile()
	{
		// The Game page builds the texts of its states, problems and fixes from the values of the enums and from the slots of the engines, so a new member or a new slot needs its text.
		IEnumerable<ImageSlot> slots = [.. EngineCatalog.BuiltIn.Engines.SelectMany(static engine => engine.Images.Slots), SplashPicture.Slot];
		const string game = "TombIDE.Shell.Game.";
		string[] keys =
		[
			.. slots.Select(static slot => "TombIDE." + slot.LabelKey),
			.. slots.Select(static slot => game + "Status.NotSet." + slot.Id),
			.. new[] { ImageSlotStatus.Default, ImageSlotStatus.Custom }.Select(static status => game + "Status." + status),
			.. new[] { BlankKind.BlackPixel, BlankKind.BlackImage }.SelectMany(static kind => new[] { game + "Status.Blank." + kind, game + "Action.UseBlankTooltip." + kind }),
			.. new[] { "ChoosePicture", "ChangePicture", "ChangeLogo" }.SelectMany(static name => new[] { game + "Action." + name, game + "Action." + name + "Tooltip" }),
			.. Enum.GetValues<PreviewMode>().Select(static mode => game + "Mode." + mode),
			.. Enum.GetValues<ScreenFit>().Select(static fit => game + "Shape.Note." + fit),
			.. Enum.GetValues<ImageProblemKind>().SelectMany(static kind => new[] { game + "Problem." + kind + ".Subject", game + "Problem." + kind + ".Text" }),
			.. Enum.GetValues<ImageFixKind>().Select(static fix => game + "Fix." + fix),
			.. Enum.GetValues<ImageSlotProblem>().Select(static problem => game + "Slot.Error." + problem),
			.. Enum.GetValues<LauncherIconFailure>().Select(static failure => game + "Icon.Error." + failure),
			.. Enum.GetValues<ProjectChangeProblem>().Select(static problem => game + "Folder.Error." + problem),
			.. Enum.GetValues<ProjectFolderKind>().SelectMany(static kind => new[] { game + "Folder.Summary." + kind, game + "Folder.Done." + kind, game + "Folder.PickerTitle." + kind }),
			.. new[] { "Project", "Engine", "Script", "Levels", "Plugins", "Launcher" }.Select(static name => game + "Location." + name),
			.. Enum.GetValues<SplashAccent>().Select(static accent => game + "Splash.Accent." + accent),
			.. Enum.GetValues<SplashGradientFlow>().Select(static flow => game + "Splash.Flow." + flow),
			.. Enum.GetValues<SplashPreviewStatus>().Select(static status => game + "Splash.LivePreview." + status),
			.. new[] { "Title", "Guide", "Details" }.SelectMany(static part => new[] { "Project", "Icon", "Splash", "Images" }.Select(section => game + section + "." + part))
		];

		KeyCheckReport report = LocalizationKeyCheck.Check(EchoLocalizer.CreateReal(), keys);

		Assert.AreEqual(string.Empty, string.Join(", ", report.Unresolved), "Keys that the Game page builds and the language file does not have.");
	}

	[TestMethod]
	public void EveryKeyThatAViewAsksFor_IsInTheLanguageFile()
	{
		Localizer localizer = EchoLocalizer.CreateReal();
		string[] files = [.. SourceFiles("*.xaml")];
		string[] keys = [.. files.SelectMany(static file => LocalizationKeyCheck.FindKeysInXaml(File.ReadAllText(file)))];

		Assert.IsTrue(keys.Length > 50, "The scan found only " + keys.Length + " keys in " + files.Length + " files.");

		KeyCheckReport report = LocalizationKeyCheck.Check(localizer, keys);

		Assert.AreEqual(string.Empty, string.Join(", ", report.Unresolved), "Keys that the views ask for and the language file does not have.");
	}

	private static IEnumerable<string> SourceFiles(string pattern)
	{
		string root = Path.Combine(AppContext.BaseDirectory);

		for (DirectoryInfo? directory = new(root); directory is not null; directory = directory.Parent)
		{
			if (!File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
				continue;

			return s_sourceFolders.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(directory.FullName, "TombIDE", folder), pattern, SearchOption.AllDirectories))
				.Where(static file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
					&& !file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal));
		}

		throw new DirectoryNotFoundException("The repository root was not found above " + root);
	}

	// A string literal that starts with the root of the file of the texts, absolute (~) or not. A literal that ends with a dot is the start of a key that the code finishes; a file name is not a key.
	[GeneratedRegex("\"~?(?<key>TombIDE\\.[A-Za-z0-9_.]+)\"")]
	private static partial Regex KeyLiteral();
}
