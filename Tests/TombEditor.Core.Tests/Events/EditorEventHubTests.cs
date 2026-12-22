using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Events;

namespace TombEditor.Tests.Events;

/// <summary>
/// The hub of the legacy events of the editor: its subscribers hear each event in the order in which they subscribed, and an event raised while one is heard reaches every
/// subscriber before the first one goes on, which is the order that the subscribers of the editor have always heard the events in.
/// </summary>
[TestClass]
public sealed class EditorEventHubTests
{
    [TestMethod]
    public void TheSubscribersHearAnEventInTheOrderInWhichTheySubscribed_AndANestedEventReachesThemAllBeforeTheOuterOneGoesOn()
    {
        using ServiceProvider services = new ServiceCollection().AddTombEditorEvents().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        var hub = services.GetRequiredService<IEditorEvents>();
        var heard = new List<string>();

        hub.Raised += change =>
        {
            heard.Add($"first {Name(change)}");

            if (change is OuterEvent)
                hub.Raise(new InnerEvent());
        };
        hub.Raised += change => heard.Add($"second {Name(change)}");

        hub.Raise(new OuterEvent());

        CollectionAssert.AreEqual(new[] { "first outer", "first inner", "second inner", "second outer" }, heard);
    }

    private static string Name(IEditorEvent change)
        => change is OuterEvent ? "outer" : "inner";

    private sealed class OuterEvent : IEditorEvent { }

    private sealed class InnerEvent : IEditorEvent { }
}
