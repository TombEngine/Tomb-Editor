using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

[TestClass]
public class AgentAllowRuleTests
{
    [TestMethod]
    public void NoneAllowsNothing()
    {
        Assert.IsFalse(AgentAllowRule.None.Allows(Command("doc.read")));
        Assert.AreEqual(0, AgentAllowRule.None.CommandIds.Count);
    }

    [TestMethod]
    public void AllowsTheListedIdsExactlyAndNothingElse()
    {
        var rule = new AgentAllowRule(["doc.read", "build.run"]);

        Assert.IsTrue(rule.Allows(Command("doc.read")));
        Assert.IsTrue(rule.Allows(Command("build.run")));
        Assert.IsFalse(rule.Allows(Command("doc.readAll")), "An id is not a prefix: nothing is allowed by pattern.");
        Assert.IsFalse(rule.Allows(Command("doc")), "A shorter id is another command.");
        Assert.IsFalse(rule.Allows(Command("DOC.READ")), "Ids compare exactly.");
        Assert.IsFalse(rule.Allows(Command("file.delete")));
    }

    [TestMethod]
    public void TheCommandsThatControlTheBridgeCanNeverBeAllowed()
    {
        ArgumentException refused = Assert.ThrowsException<ArgumentException>(() => new AgentAllowRule(["doc.read", "agent.stop"]));

        StringAssert.Contains(refused.Message, "agent.stop");
        Assert.ThrowsException<ArgumentException>(() => AgentAllowRule.None.With(["agent.start"]));
    }

    [TestMethod]
    public void AnInvalidIdIsRefusedInsteadOfBeingIgnored()
    {
        Assert.ThrowsException<ArgumentException>(() => new AgentAllowRule(["not a valid id"]));
        Assert.ThrowsException<ArgumentException>(() => new AgentAllowRule([string.Empty]));
    }

    [TestMethod]
    public void WithAddsToACopyAndLeavesTheOriginal()
    {
        var first = new AgentAllowRule(["doc.read"]);
        AgentAllowRule second = first.With(["build.run"]);

        Assert.IsFalse(first.Allows(Command("build.run")));
        Assert.IsTrue(second.Allows(Command("doc.read")));
        Assert.IsTrue(second.Allows(Command("build.run")));
    }

    private static CommandDescriptor Command(string id)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) => Task.CompletedTask);
}
