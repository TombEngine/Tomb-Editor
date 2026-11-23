using TombIDE.Shared.SharedClasses;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The command line that shows a folder in the file explorer (plan phase 10; phase 9 review finding 16): the path is quoted, and a backslash at its end never meets the closing quote.
/// </summary>
[TestClass]
public class ExplorerArgumentsTests
{
	[TestMethod]
	[DataRow(@"C:\Projects\My Game", "\"C:\\Projects\\My Game\"")]
	[DataRow(@"C:\Projects\My Game\", "\"C:\\Projects\\My Game\"")]
	[DataRow(@"C:\Projects\a,b", "\"C:\\Projects\\a,b\"")]
	[DataRow(@"C:\", "\"C:\\\\\"")]
	public void ThePathIsQuoted_AndATrailingBackslashIsTrimmedOrDoubled(string path, string expected)
		=> Assert.AreEqual(expected, SharedMethods.FormatExplorerArguments(path));
}
