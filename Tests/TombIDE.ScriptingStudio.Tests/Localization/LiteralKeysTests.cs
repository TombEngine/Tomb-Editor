using System.IO;
using System.Text.RegularExpressions;
using TombLib.WPF.Services;

namespace TombIDE.ScriptingStudio.Tests.Localization;

/// <summary>
/// The string table covers the studio: every key that a source file of the studio writes out in full has an entry in the English table. A key that the table lacks reads as the last
/// word of its path ("Started"), and the arguments of its format are lost.
/// </summary>
[TestClass]
public partial class LiteralKeysTests
{
	// A key as a string literal of C# ("~TombIDE.Build.Output.Started"), or as the argument of the Localize markup extension in XAML.
	[GeneratedRegex("\"(?<key>~TombIDE\\.[A-Za-z0-9_.]+)\"|Localize\\s+(?<key>~TombIDE\\.[A-Za-z0-9_.]+)", RegexOptions.CultureInvariant)]
	private static partial Regex KeyPattern();

	[TestInitialize]
	public void LoadTheTable()
		=> _ = TombLib.WPF.Localizer.Instance.LoadLanguage("en");

	[TestMethod]
	public void EveryKeyThatTheStudioWritesOut_HasAnEntryInTheEnglishTable()
	{
		string project = FindStudioProject();
		var localization = new LocalizationService();
		var missing = new SortedSet<string>(StringComparer.Ordinal);
		int found = 0;

		foreach (string file in Directory.EnumerateFiles(project, "*.*", SearchOption.AllDirectories).Where(static path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".xaml", StringComparison.Ordinal)))
		{
			if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
				continue;

			foreach (Match match in KeyPattern().Matches(File.ReadAllText(file)))
			{
				string key = match.Groups["key"].Value;

				// The start of a key that the code finishes at run time ("~TombIDE.Panes." + id) is no key.
				if (key.EndsWith('.'))
					continue;

				found++;

				if (localization.TryGet(key, out _))
					continue;

				// The key of a setting names a pair: the table holds its Title and its Description (the options pages and the settings file ask for them).
				if (key.StartsWith("~TombIDE.Settings.", StringComparison.Ordinal) && localization.TryGet(key + ".Title", out _))
					continue;

				missing.Add(key + "  (" + Path.GetFileName(file) + ")");
			}
		}

		Assert.IsTrue(found > 100, "The scan found the keys of the studio.");
		Assert.AreEqual(0, missing.Count, "Keys that TombIDE.json lacks: " + string.Join(", ", missing));
	}

	private static string FindStudioProject()
	{
		for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			string candidate = Path.Combine(directory.FullName, "TombIDE", "TombIDE.ScriptingStudio");

			if (File.Exists(Path.Combine(candidate, "TombIDE.ScriptingStudio.csproj")))
				return candidate;
		}

		throw new DirectoryNotFoundException("The source folder of the studio was not found above the test binaries.");
	}
}
