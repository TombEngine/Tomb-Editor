using TombLib.Theming.Wpf;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The adapters that an application uses to keep the identity of its theme in its own settings.
/// </summary>
[TestClass]
public class ThemeSelectionStoreTests
{
    [TestMethod]
    public void InMemory_HoldsTheInitialIdentity_AndTheLastSavedOne()
    {
        var store = ThemeSelectionStore.InMemory("darkui.light");

        Assert.AreEqual("darkui.light", store.Load());

        store.SaveAsync("darkui.black").AsTask().GetAwaiter().GetResult();

        Assert.AreEqual("darkui.black", store.Load());
        Assert.IsNull(ThemeSelectionStore.InMemory().Load(), "a store that was never written to holds nothing");
    }

    [TestMethod]
    public void InMemory_ACancelledSave_WritesNothing()
    {
        var store = ThemeSelectionStore.InMemory("darkui.light");
        using var source = new CancellationTokenSource();

        source.Cancel();

        Assert.ThrowsException<OperationCanceledException>(() => store.SaveAsync("darkui.black", source.Token).AsTask().GetAwaiter().GetResult());
        Assert.AreEqual("darkui.light", store.Load());
    }

    [TestMethod]
    public void FromDelegates_ForwardsBothCallsToTheDelegates()
    {
        string? stored = "darkui.classic";
        CancellationToken seen = default;

        var store = ThemeSelectionStore.FromDelegates(
            () => stored,
            (id, token) =>
            {
                stored = id;
                seen = token;

                return ValueTask.CompletedTask;
            });

        using var source = new CancellationTokenSource();

        Assert.AreEqual("darkui.classic", store.Load());

        store.SaveAsync("darkui.dark", source.Token).AsTask().GetAwaiter().GetResult();

        Assert.AreEqual("darkui.dark", stored);
        Assert.AreEqual(source.Token, seen);
    }

    [TestMethod]
    public void FromDelegates_RejectsMissingDelegates()
    {
        Assert.ThrowsException<ArgumentNullException>(() => ThemeSelectionStore.FromDelegates(null!, (_, _) => ValueTask.CompletedTask));
        Assert.ThrowsException<ArgumentNullException>(() => ThemeSelectionStore.FromDelegates(() => null, null!));
    }
}
