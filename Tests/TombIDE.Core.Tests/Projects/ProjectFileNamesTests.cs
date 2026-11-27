using TombIDE.Core.Projects.Persistence;
using TombIDE.Fixtures;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// The file name of a project file (plan step 1.5): any project name gives a file name that Windows accepts, on its own and with the extension.
/// </summary>
[TestClass]
public class ProjectFileNamesTests
{
	[TestMethod]
	[DataRow("Salt Marsh", "Salt Marsh")]
	[DataRow("  Salt Marsh  ", "Salt Marsh")]
	[DataRow("Salt.Marsh", "Salt.Marsh")]
	[DataRow(".hidden", ".hidden")]
	[DataRow("A-B_C (2) [x] {y} #1 & 2 ; ! + = , ' @ % ^ ~ `", "A-B_C (2) [x] {y} #1 & 2 ; ! + = , ' @ % ^ ~ `")]
	public void ANameThatIsFineStaysAsItIs(string name, string expected)
	{
		Assert.AreEqual(expected, ProjectFileNames.Sanitize(name));
	}

	[TestMethod]
	[DataRow("a<b", "a_b")]
	[DataRow("a>b", "a_b")]
	[DataRow("a:b", "a_b")]
	[DataRow("a\"b", "a_b")]
	[DataRow("a/b", "a_b")]
	[DataRow("a\\b", "a_b")]
	[DataRow("a|b", "a_b")]
	[DataRow("a?b", "a_b")]
	[DataRow("a*b", "a_b")]
	[DataRow("My: Game?", "My_ Game_")]
	[DataRow("C:\\Games\\Mine", "C__Games_Mine")]
	[DataRow("../../escape", ".._.._escape")]
	[DataRow("a\tb", "a_b")]
	[DataRow("a\r\nb", "a__b")]
	[DataRow("a\0b", "a_b")]
	public void ACharacterThatAFileNameCannotHaveIsReplaced(string name, string expected)
	{
		Assert.AreEqual(expected, ProjectFileNames.Sanitize(name));
	}

	[TestMethod]
	[DataRow("trailing dot.", "trailing dot")]
	[DataRow("trailing dots...", "trailing dots")]
	[DataRow("trailing space ", "trailing space")]
	[DataRow("trailing . . ", "trailing")]
	[DataRow("  .  ", "Project")]
	[DataRow(".", "Project")]
	[DataRow("..", "Project")]
	[DataRow("...", "Project")]
	[DataRow("", "Project")]
	[DataRow("   ", "Project")]
	[DataRow("???", "___")]
	public void BlanksAndDotsAtTheEndsAreRemovedAndNothingUsableGivesTheFallbackName(string name, string expected)
	{
		Assert.AreEqual(expected, ProjectFileNames.Sanitize(name));
	}

	[TestMethod]
	[DataRow("CON")]
	[DataRow("con")]
	[DataRow("Con")]
	[DataRow("PRN")]
	[DataRow("AUX")]
	[DataRow("NUL")]
	[DataRow("COM0")]
	[DataRow("COM1")]
	[DataRow("COM9")]
	[DataRow("LPT0")]
	[DataRow("LPT1")]
	[DataRow("lpt9")]
	[DataRow("CONIN$")]
	[DataRow("CONOUT$")]
	[DataRow("NUL.txt")]
	[DataRow("con.foo.bar")]
	[DataRow("CON ")]
	[DataRow("CON .txt")]
	[DataRow("CON...")]
	public void TheNameOfADeviceGetsAnUnderscoreInFront(string name)
	{
		string sanitized = ProjectFileNames.Sanitize(name);

		Assert.IsTrue(sanitized.StartsWith('_'), name + " gave " + sanitized);
		Assert.AreEqual(sanitized, ProjectFileNames.Sanitize(sanitized), "Idempotent");
	}

	[TestMethod]
	public void TheDevicesWithASuperscriptDigitAreReservedToo()
	{
		string[] names = ["COM" + (char)0x00B9, "COM" + (char)0x00B2, "COM" + (char)0x00B3, "LPT" + (char)0x00B9, "LPT" + (char)0x00B2, "LPT" + (char)0x00B3];

		foreach (string name in names)
			Assert.AreEqual("_" + name, ProjectFileNames.Sanitize(name));
	}

	[TestMethod]
	[DataRow("CONSOLE")]
	[DataRow("COM10")]
	[DataRow("COMX")]
	[DataRow("NULL")]
	[DataRow("AUXILIARY")]
	[DataRow("My CON")]
	[DataRow("PRN2")]
	[DataRow("LPT")]
	public void ANameThatOnlyStartsLikeADeviceIsNotChanged(string name)
	{
		Assert.AreEqual(name, ProjectFileNames.Sanitize(name));
	}

	[TestMethod]
	public void ALetterThatIsNotAsciiIsKept()
	{
		string name = "Caf" + (char)0x00E9 + " " + (char)0x043F + (char)0x0440 + (char)0x043E + (char)0x0435 + (char)0x043A + (char)0x0442;

		Assert.AreEqual(name, ProjectFileNames.Sanitize(name));
	}

	[TestMethod]
	public void ControlAndFormatCharactersAreReplacedWhateverTheirKind()
	{
		// A right-to-left override can make the end of a name read backwards, a zero-width space is invisible, DEL and NEL are control characters.
		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0x202E + "b"));
		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0x200B + "b"));
		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0x7F + "b"));
		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0x85 + "b"));
		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0x2028 + "b"));
	}

	[TestMethod]
	public void ALoneSurrogateIsReplacedAndAPairIsKept()
	{
		string pair = char.ConvertFromUtf32(0x1F333);

		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0xD800 + "b"));
		Assert.AreEqual("a_b", ProjectFileNames.Sanitize("a" + (char)0xDC00 + "b"));
		Assert.AreEqual("a" + pair + "b", ProjectFileNames.Sanitize("a" + pair + "b"));
	}

	[TestMethod]
	public void ALongNameIsShortenedWithoutCuttingASurrogatePairInHalf()
	{
		Assert.AreEqual(new string('a', ProjectFileNames.MaxLength), ProjectFileNames.Sanitize(new string('a', 300)));

		string pair = char.ConvertFromUtf32(0x1F333);
		string name = new string('a', ProjectFileNames.MaxLength - 1) + pair + "tail";
		string sanitized = ProjectFileNames.Sanitize(name);

		Assert.AreEqual(new string('a', ProjectFileNames.MaxLength - 1), sanitized);
		Assert.IsFalse(sanitized.Any(char.IsSurrogate));

		// The end after shortening is trimmed again.
		Assert.AreEqual(new string('a', ProjectFileNames.MaxLength - 2), ProjectFileNames.Sanitize(new string('a', ProjectFileNames.MaxLength - 2) + ".. tail"));
	}

	[TestMethod]
	public void SanitizingTwiceChangesNothing()
	{
		string[] names = ["CON", "NUL.txt", "a:b", "  x  ", "...", "", new string('b', 150), "con" + new string('.', 130) + "x", "Caf" + (char)0x00E9 + "?", "a. . .", "x" + (char)0xA0, "..a" + (char)0xA0 + ".."];

		foreach (string name in names)
		{
			string once = ProjectFileNames.Sanitize(name);

			Assert.AreEqual(once, ProjectFileNames.Sanitize(once), "[" + name + "]");
			Assert.IsTrue(once.Length <= ProjectFileNames.MaxLength, "[" + name + "]");
		}
	}

	[TestMethod]
	public void TheFileNameIsTheSanitizedNameWithTheProjectExtension()
	{
		Assert.AreEqual("Salt Marsh.trproj", ProjectFileNames.FileNameFor("Salt Marsh"));
		Assert.AreEqual("My_ Game_.trproj", ProjectFileNames.FileNameFor("My: Game?"));
		Assert.AreEqual("_NUL.trproj", ProjectFileNames.FileNameFor("NUL"));
		Assert.AreEqual("Project.trproj", ProjectFileNames.FileNameFor("..."));
	}

	[TestMethod]
	public void EveryNameThatIsSanitizedIsAFileNameThatTheSystemCreates()
	{
		string[] names =
		[
			"CON", "PRN", "AUX", "NUL", "COM1", "LPT1", "COM" + (char)0x00B9, "con.txt", "NUL.trproj", "a<b>c:d\"e/f\\g|h?i*j", "...", "", "  ", "trailing.", "trailing ",
			new string('z', 400), "con" + new string('.', 130) + "x", "x" + (char)0x202E + "y", "tree" + char.ConvertFromUtf32(0x1F333), "Caf" + (char)0x00E9
		];

		using var workspace = new FixtureWorkspace();

		foreach (string name in names)
		{
			string fileName = ProjectFileNames.FileNameFor(name);
			string path = Path.Combine(workspace.Root, fileName);

			Assert.AreEqual(fileName, Path.GetFileName(path), "[" + name + "]");
			Assert.IsTrue(fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, "[" + name + "]");

			File.WriteAllText(path, "x");

			Assert.IsTrue(File.Exists(path), "[" + name + "]");
			Assert.AreEqual(fileName, Path.GetFileName(Directory.GetFiles(workspace.Root, fileName).Single()), "[" + name + "]: the file has the name that was asked for");

			File.Delete(path);
		}
	}

	[TestMethod]
	[DataRow("Tomb: The \"Sequel\" <1>", "Tomb The Sequel 1")]
	[DataRow("a|b*c?d", "abcd")]
	[DataRow("Plain Name", "Plain Name")]
	public void TheCharactersThatAFileCannotHaveAreRemovedWithoutAReplacement(string name, string expected)
		=> Assert.AreEqual(expected, ProjectFileNames.RemoveInvalidCharacters(name));
}
