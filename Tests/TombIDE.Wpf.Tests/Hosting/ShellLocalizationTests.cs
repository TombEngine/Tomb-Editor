using TombIDE.Wpf.Hosting;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The localizer of the shell over a folder of languages: a language that the folder lacks leaves the shell with the strings of English, not with the last segment of every key.
/// </summary>
[TestClass]
public class ShellLocalizationTests
{
	private string _folder = null!;

	[TestInitialize]
	public void CreateFolder()
	{
		_folder = Directory.CreateTempSubdirectory("tide-localization-").FullName;

		_ = Directory.CreateDirectory(Path.Combine(_folder, "en"));
		File.WriteAllText(Path.Combine(_folder, "en", "TombIDE.json"), """{ "Greeting": "Hello" }""");
	}

	[TestCleanup]
	public void DeleteFolder()
		=> Directory.Delete(_folder, recursive: true);

	[TestMethod]
	public void ALanguageWithoutFilesShowsEnglish()
	{
		var localizer = ShellLocalization.Create(_folder, "xx");

		Assert.AreEqual("Hello", localizer["TombIDE.Greeting"], "The localizer loads the fallback language itself when the first language is missing.");
	}

	[TestMethod]
	public void ALanguageOfTheFolderIsLoaded()
	{
		_ = Directory.CreateDirectory(Path.Combine(_folder, "de"));
		File.WriteAllText(Path.Combine(_folder, "de", "TombIDE.json"), """{ "Greeting": "Hallo" }""");

		var localizer = ShellLocalization.Create(_folder, "de");

		Assert.AreEqual("Hallo", localizer["TombIDE.Greeting"]);
	}
}
