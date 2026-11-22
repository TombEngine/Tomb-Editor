using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TombLib.Scripting.Building;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

// The plugin scripts of a TombIDE project live in its plugins folder, not in the engine folder. A workspace that does not carry the folder
// makes every plugin constant unknown, and the host that builds the workspace from its project (the studio's ScriptWorkspaceFactory, phase 5)
// must set ScriptWorkspace.PluginsFolder; these tests pin that the folder reaches the compiler through every consumer.
[TestClass]
public class NgScripterPluginsFolderTests
{
	private const string Script = NgProjectFixture.ValidScript + "Snow= PLUGIN_DEMO_FLAG\r\n";
	private const string PluginScript = "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40\r\n<END>\r\n";

	private sealed class NoProgress : IProgress<ScriptBuildOutputLine>
	{
		public void Report(ScriptBuildOutputLine value)
		{ }
	}

	private static ScriptWorkspace CreateWorkspace(NgProjectFixture project, bool withPluginsFolder)
	{
		string plugins = Path.Combine(project.Root, "Plugins", "Demo");

		Directory.CreateDirectory(plugins);
		File.WriteAllText(Path.Combine(plugins, "Plugin_Demo.script"), PluginScript);

		return project.CreateWorkspace() with { PluginsFolder = withPluginsFolder ? Path.Combine(project.Root, "Plugins") : null };
	}

	private static async Task<ScriptBuildResult> BuildAsync(ScriptWorkspace workspace)
		=> await new NgScripterBuilder(workspace).BuildAsync(new ScriptBuildRequest(new BuilderBinding(ClassicScriptIds.NgScripterBuilder, ["*.txt"])), new NoProgress(), CancellationToken.None);

	[TestMethod]
	public async Task Build_WithThePluginsFolderOfTheProject_FindsThePluginsOfTheProject()
	{
		using var project = new NgProjectFixture();

		project.WriteScript(Script);

		ScriptBuildResult result = await BuildAsync(CreateWorkspace(project, withPluginsFolder: true));

		string messages = string.Join(Environment.NewLine, result.Problems.Select(problem => problem.Message));

		// The compiler knows the constant: it only asks for the Plugin= line that declares its plugin.
		StringAssert.Contains(messages, "is a constant of the plugin Plugin_Demo");
		StringAssert.DoesNotMatch(messages, new System.Text.RegularExpressions.Regex("neither a number nor a known name"));
	}

	[TestMethod]
	public async Task Build_WithoutThePluginsFolder_LosesThePluginConstants()
	{
		using var project = new NgProjectFixture();

		project.WriteScript(Script);

		ScriptBuildResult result = await BuildAsync(CreateWorkspace(project, withPluginsFolder: false));

		string messages = string.Join(Environment.NewLine, result.Problems.Select(problem => problem.Message));

		StringAssert.Contains(messages, "PLUGIN_DEMO_FLAG is neither a number nor a known name");
	}

	[TestMethod]
	public void Options_OfTheBuilderTheDiagnosticsAndTheEditor_ShareThePluginsFolder()
	{
		using var project = new NgProjectFixture();
		ScriptWorkspace workspace = CreateWorkspace(project, withPluginsFolder: true);
		LanguageBindingContext binding = LanguageBindingContext.Create(workspace, workspace.Profile.Languages[0], new ClassicScriptOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);

		string expected = Path.Combine(project.Root, "Plugins");

		// The builder and the diagnostics source read the workspace; the editor features of the binding read the binding context.
		Assert.AreEqual(expected, NgScripterOptionsBuilder.Create(workspace).PluginDirectory);
		Assert.AreEqual(expected, NgScripterOptionsBuilder.Create(binding).PluginDirectory);
	}
}
