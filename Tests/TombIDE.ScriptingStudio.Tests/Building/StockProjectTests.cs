using IrisScript;
using System.IO;
using System.IO.Compression;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;

namespace TombIDE.ScriptingStudio.Tests.Building;

/// <summary>
/// A stock TRNG project analyzes with no warning at all (owner feedback F17): the preset has no Objects.h in its Engine folder, because NG Center kept its own beside the
/// compiler, so the studio gives the project the stock file and the compiler finds it.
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

			Assert.IsTrue(File.Exists(Path.Combine(engine, ObjectsHeader.FileName)), "The project got the stock header.");
			CompilerDiagnostic[] problems = [.. result.Diagnostics.Where(static diagnostic => diagnostic.IsError || diagnostic.IsWarning)];

			Assert.AreEqual(0, problems.Length, string.Join(Environment.NewLine, problems.Select(static diagnostic => diagnostic.Code + " " + diagnostic.Message)));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	[TestMethod]
	public void AHeaderOfTheProject_IsNeverReplaced()
	{
		string root = CreateStockProject();

		try
		{
			string engine = Path.Combine(root, "Engine");
			string own = Path.Combine(engine, ObjectsHeader.FileName);

			File.WriteAllText(own, "// the project's own header");

			Assert.IsFalse(ObjectsHeader.EnsureInEngineFolder(engine, AppContext.BaseDirectory));
			Assert.AreEqual("// the project's own header", File.ReadAllText(own));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}
}
