using TombIDE.Agent;
using TombIDE.Core.Tests.GamePage;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.Tests.Infrastructure;
using TombLib.AgentGuides;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// An agent reads the guide on the engine of an open project, whole or one section, or the guide of another engine that it names; a section or an engine that there is not is refused with those that there are.
/// </summary>
[TestClass]
public class EngineGuideCommandTests
{
	[TestMethod]
	public void AProjectAnswersTheGuideOfItsEngine()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));

			using var runner = new AgentCommandRunner(new ProjectCommands(harness.Parts.Shell, null!, null!, null!, null!, null!, null!, null!));

			EngineGuideAnswer whole = WpfTestHost.Await(runner.ReadAsync<EngineGuideAnswer>(AgentCommandIds.GetEngineGuide, new EngineGuideArguments()));
			EngineGuideAnswer objects = WpfTestHost.Await(runner.ReadAsync<EngineGuideAnswer>(AgentCommandIds.GetEngineGuide, new EngineGuideArguments(Section: "objects")));

			Assert.IsTrue(whole.HasGuide);
			StringAssert.StartsWith(whole.Text, "# TRNG");
			StringAssert.StartsWith(objects.Text, "## Objects\n");
			StringAssert.Contains(WpfTestHost.Await(runner.RefusedAsync(AgentCommandIds.GetEngineGuide, new EngineGuideArguments(Section: "lua"))), "common-practice");

			EngineGuideAnswer other = WpfTestHost.Await(runner.ReadAsync<EngineGuideAnswer>(AgentCommandIds.GetEngineGuide, new EngineGuideArguments(Engine: "TR1X")));
			EngineGuideAnswer scripting = WpfTestHost.Await(runner.ReadAsync<EngineGuideAnswer>(AgentCommandIds.GetEngineGuide, new EngineGuideArguments(Scripting: true)));

			StringAssert.StartsWith(other.Text, "# TRX");
			StringAssert.StartsWith(scripting.Text, "# TRNG: scripting in depth");
			StringAssert.Contains(WpfTestHost.Await(runner.RefusedAsync(AgentCommandIds.GetEngineGuide, new EngineGuideArguments(Engine: "TR9"))), "TombEngine");
		});
	}
}
