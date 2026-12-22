using TestSupport;
using TombIDE.Agent;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The command reference of the projects bridge of TombIDE for agents: the committed file is what the catalog gives now, and every argument that may be null can be left out.
/// </summary>
[TestClass]
public class ProjectAgentReferenceTests
{
	[TestMethod]
	public void TheCommittedReferenceIsCurrent()
		=> AgentReferenceFiles.AssertCurrent(ProjectAgentReference.Create());

	[TestMethod]
	public void EveryArgumentThatMayBeNullCanBeLeftOut()
		=> AgentReferenceFiles.AssertEveryArgumentThatMayBeNullCanBeLeftOut(ProjectAgentReference.Create());
}
