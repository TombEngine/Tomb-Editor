using IrisScript;
using System.IO;
using System.IO.Compression;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;

namespace TombIDE.ScriptingStudio.Tests.Building;

/// <summary>
/// A stock TRNG project analyzes with no warning at all (owner feedback F17): the preset has no Objects.h in its Engine folder, because NG Center kept its own beside the
/// compiler, so the studio names the stock file as the default header of the compiler; nothing is written into the project, and a header of the project wins.
/// </summary>
[TestClass]
public class StockProjectTests
{
	private static string PresetPath => Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", "TRNG.zip");

	private static string CreateStockProject()
	{
		string root = Path.Combine(Path.GetTempPath(), "TombIDE-stock-" + Guid.NewGuid().ToString("N"));

		ZipFile.ExtractToDirectory(PresetPath, root);
		ZipFile.ExtractToDirectory(Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Shared", "TR4-TRNG Shared Files.zip"), root, overwriteFiles: true);

		return root;
	}

	private static int CountProblems(AnalysisResult result)
		=> result.Diagnostics.Count(static diagnostic => diagnostic.IsError || diagnostic.IsWarning);

	private static string[] ListFiles(string root)
		=> [.. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(root, path)).Order(StringComparer.OrdinalIgnoreCase)];

	[TestMethod]
	public void TheStockTrngProject_HasNoObjectsHeader_AndStillAnalyzesWithoutAWarning()
	{
		string root = CreateStockProject();

		try
		{
			string engine = Path.Combine(root, "Engine");

			Assert.IsFalse(File.Exists(Path.Combine(engine, ObjectsHeader.FileName)), "The preset ships no Objects.h.");

			// The plugin deployment of the project manager copies the plugin DLLs into the engine folder.
			File.Copy(Path.Combine(root, "Plugins", "Plugin_Video", "Plugin_Video.dll"), Path.Combine(engine, "Plugin_Video.dll"), overwrite: true);

			IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(engine, Path.Combine(root, "Script"), Path.Combine(root, "Plugins"), AppContext.BaseDirectory);
			AnalysisResult result = new IrisScriptCompiler().Analyze(options);

			Assert.AreEqual(ObjectsHeader.GetStockPath(AppContext.BaseDirectory), options.DefaultObjectsHeaderPath, "The compiler is given the stock header as its default.");
			CompilerDiagnostic[] problems = [.. result.Diagnostics.Where(static diagnostic => diagnostic.IsError || diagnostic.IsWarning)];

			Assert.AreEqual(0, problems.Length, string.Join(Environment.NewLine, problems.Select(static diagnostic => diagnostic.Code + " " + diagnostic.Message)));
			Assert.IsFalse(result.Diagnostics.Any(static diagnostic => diagnostic.Code == "IRIS2006"), "No missing-header warning.");
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	[TestMethod]
	public void AStockProject_IsLeftAsItWasByTheAnalysisAndTheBuild_NoObjectsHeaderIsWrittenIntoIt()
	{
		string root = CreateStockProject();

		try
		{
			string engine = Path.Combine(root, "Engine");

			File.Copy(Path.Combine(root, "Plugins", "Plugin_Video", "Plugin_Video.dll"), Path.Combine(engine, "Plugin_Video.dll"), overwrite: true);

			string[] before = ListFiles(root);
			IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(engine, Path.Combine(root, "Script"), Path.Combine(root, "Plugins"), AppContext.BaseDirectory);
			var compiler = new IrisScriptCompiler();

			_ = compiler.Analyze(options);

			CollectionAssert.AreEqual(before, ListFiles(root), "The analysis writes nothing into the project.");

			_ = compiler.Compile(options);

			string[] added = [.. ListFiles(root).Except(before, StringComparer.OrdinalIgnoreCase)];

			Assert.IsFalse(added.Any(static path => path.EndsWith(ObjectsHeader.FileName, StringComparison.OrdinalIgnoreCase)), "The build created no Objects.h: " + string.Join(", ", added));
			Assert.IsFalse(File.Exists(Path.Combine(engine, ObjectsHeader.FileName)));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	[TestMethod]
	public void AHeaderOfTheProject_AlwaysWinsOverTheStockOne()
	{
		string root = CreateStockProject();

		try
		{
			string engine = Path.Combine(root, "Engine");
			string own = Path.Combine(engine, ObjectsHeader.FileName);

			File.Copy(Path.Combine(root, "Plugins", "Plugin_Video", "Plugin_Video.dll"), Path.Combine(engine, "Plugin_Video.dll"), overwrite: true);

			// A header that names no slot at all: if the stock header were read instead, the script would resolve its slot names as it does without a file of the project.
			File.WriteAllText(own, "// the project's own header\r\n");

			IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(engine, Path.Combine(root, "Script"), Path.Combine(root, "Plugins"), AppContext.BaseDirectory);
			AnalysisResult own1 = new IrisScriptCompiler().Analyze(options);
			AnalysisResult stock = new IrisScriptCompiler().Analyze(options with { DefaultObjectsHeaderPath = options.DefaultObjectsHeaderPath });

			Assert.AreEqual("// the project's own header\r\n", File.ReadAllText(own), "The file of the project is untouched.");
			Assert.AreEqual(own1.Diagnostics.Count, stock.Diagnostics.Count);
			Assert.IsFalse(own1.Diagnostics.Any(static diagnostic => diagnostic.Code == "IRIS2006"), "A header is there, so no missing-header warning.");
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}
}
