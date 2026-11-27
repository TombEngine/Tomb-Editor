using Nickelony.Toolkit.Localization;
using System.Text.RegularExpressions;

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

	// A string literal that starts with the root of the file of the texts. A literal that ends with a dot is the start of a key that the code finishes; a file name is not a key.
	[GeneratedRegex("\"(?<key>TombIDE\\.[A-Za-z0-9_.]+)\"")]
	private static partial Regex KeyLiteral();
}
