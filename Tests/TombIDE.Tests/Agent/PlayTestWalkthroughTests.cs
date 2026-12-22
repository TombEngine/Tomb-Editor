using Nickelony.Toolkit.Commands;
using System.Text.Json;
using TestSupport;
using TombIDE.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The play test of <c>docs/first-level-walkthrough.md</c>, which an agent runs through the projects server of TombIDE: every call is a command on the list of the
/// projects, goes to the tool of its kind, is marked as asking exactly when Auto mode asks about it, and gives arguments that the command takes. The calls of the
/// document that go to Tomb Editor are checked by the tests of Tomb Editor.
/// </summary>
[TestClass]
public class PlayTestWalkthroughTests
{
	// The word that the document writes on the calls of the projects server.
	private const string ProjectsServer = "projects";

	// The placeholders of the document that the play test uses.
	private static readonly Dictionary<string, string> s_placeholders = new(StringComparer.Ordinal)
	{
		["level folder"] = "<level folder>"
	};

	[TestMethod]
	public void EveryCallOfThePlayTestIsACommandOfTheProjects_OfTheKindOfItsTool_WithArgumentsItTakes_AndTheCallsThatAutoAsksAboutAreMarked()
	{
		using var host = new CommandHost();

		// Making the descriptors reads none of the services, as in the test of the list of the projects.
		_ = host.Register(new ProjectCommands(null!, null!, null!, null!, null!, null!, null!, null!));
		_ = host.Register(new LevelCommands(null!, null!, null!, null!, null!, null!));
		_ = host.Register(new LevelEditorCommands(null!, null!, null!));
		_ = host.Register(new PluginCommands(null!, null!, null!));
		_ = host.Register(new PlayCommands(null!, null!, null!, null!, null!, null!, null!, TimeProvider.System));

		AgentWalkthrough walkthrough = AgentWalkthrough.Read(Path.Combine(RepositoryLocator.FindRoot(), "docs", "first-level-walkthrough.md"));
		IReadOnlyList<WalkthroughCall> calls = walkthrough.CallsOf(ProjectsServer);

		Assert.IsTrue(calls.Count > 0, "The document has a play test through TombIDE.");

		foreach (WalkthroughCall call in calls)
		{
			Assert.IsTrue(ProjectAgentDefinition.CommandIds.Contains(call.Id), call.Where + " is a command that an agent reaches through the projects server.");
			Assert.AreEqual(ProjectAgentDefinition.OffByDefault.Contains(call.Id), call.Asks, call.Where + " is marked as asking exactly when Auto mode asks about it.");
			Assert.IsTrue(host.Catalog.TryGetDescriptor(call.Id, out CommandDescriptor? descriptor), call.Where + " is registered.");
			Assert.AreEqual(descriptor.Kind == CommandKind.Query, call.IsQuery, call.Where + " reads state through query_command and changes it through run_command.");
			Assert.IsNull(call.AnswerText, call.Where + ": no test runs the play test, so the document shows no answer of it that could drift.");

			using var arguments = JsonDocument.Parse(call.ReadArguments(s_placeholders) ?? "{}");
			IReadOnlyList<string> problems = JsonSchemaCheck.FindProblems(descriptor.ParameterSchema, arguments.RootElement, partial: false);

			Assert.AreEqual(0, problems.Count, call.Where + ": " + string.Join(" ", problems));
		}
	}
}
