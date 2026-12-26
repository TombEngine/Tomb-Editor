using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The count of what the user is doing that an agent must not interrupt: nested scopes of the user keep the count until the outermost one ends, the run of an agent is not counted,
/// and a wait for the user ends when the last scope does.
/// </summary>
[TestClass]
public class UserRunActivityTests
{
    private static readonly CommandDescriptor s_action = CommandDescriptor.CreateWithoutResult("object.remove", CommandKind.Action, (_, _) => Task.CompletedTask);

    [TestMethod]
    public void NestedScopesOfTheUserKeepTheUserBusyUntilTheOutermostEnds_AndTheWaitEndsWithIt()
    {
        var activity = new UserRunActivity();

        Assert.IsFalse(activity.IsUserRunInProgress);
        Assert.IsTrue(activity.WhenIdleAsync(CancellationToken.None).IsCompleted, "Nothing is in progress.");

        Task idle;

        using (activity.BeginUserRun())
        {
            Assert.IsTrue(activity.IsUserRunInProgress);

            using (activity.Begin(s_action))
                Assert.IsTrue(activity.IsUserRunInProgress);

            idle = activity.WhenIdleAsync(CancellationToken.None);

            Assert.IsTrue(activity.IsUserRunInProgress, "The inner scope ended, the outer one has not.");
            Assert.IsFalse(idle.IsCompleted);
        }

        Assert.IsFalse(activity.IsUserRunInProgress);
        Assert.IsTrue(idle.Wait(TimeSpan.FromSeconds(5)), "The wait ends with the last scope.");
    }

    [TestMethod]
    public void TheRunOfAnAgentIsNotCounted_AndAScopeEndsOnlyOnce()
    {
        var activity = new UserRunActivity();

        using (AgentRunOrigin.BeginAgentRun())
            Assert.IsNull(activity.Begin(s_action), "An agent never blocks itself.");

        IDisposable outer = activity.BeginUserRun();
        IDisposable inner = activity.BeginUserRun();

        inner.Dispose();
        inner.Dispose();

        Assert.IsTrue(activity.IsUserRunInProgress, "A second dispose of the inner scope does not end the outer one.");

        outer.Dispose();

        Assert.IsFalse(activity.IsUserRunInProgress);
    }
}
