using TestSupport;
using TombIDE.Agent;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The command reference of the projects bridge of TombIDE for agents: the committed file is what the catalog gives now.
/// </summary>
[TestClass]
public class ProjectAgentReferenceTests
{
	[TestMethod]
	public void TheCommittedReferenceIsCurrent()
		=> AgentReferenceFiles.AssertCurrent(ProjectAgentReference.Create());
}
