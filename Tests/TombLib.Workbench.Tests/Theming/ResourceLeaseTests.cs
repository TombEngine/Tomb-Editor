using System.Windows;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The lease on a dictionary of resources (plan phase 10; phase 9 visual/iris review 9): what it wrote is put back, and only the keys of the dictionary itself count.
/// </summary>
[TestClass]
public class ResourceLeaseTests
{
    [TestMethod]
    public void ANewKey_IsRemoved_AndAnOldKeyIsWrittenAgain()
    {
        var resources = new ResourceDictionary { ["old"] = "before" };

        using (var lease = new ResourceLease(resources))
        {
            lease.Set("old", "during");
            lease.Set("new", "during");

            Assert.AreEqual("during", resources["old"]);
            Assert.AreEqual("during", resources["new"]);
        }

        Assert.AreEqual("before", resources["old"]);
        Assert.IsFalse(resources.Contains("new"));
    }

    [TestMethod]
    public void AKeyThatTheLeaseWroteTwice_GoesBackToTheValueBeforeTheFirstWrite()
    {
        var resources = new ResourceDictionary { ["key"] = "original" };

        using (var lease = new ResourceLease(resources))
        {
            lease.Set("key", "first");
            lease.Set("key", "second");
        }

        Assert.AreEqual("original", resources["key"]);
    }

    [TestMethod]
    public void AKeyOfAMergedDictionary_IsNotTheDictionarysToPutBack()
    {
        var merged = new ResourceDictionary { ["shared"] = "merged value" };
        var resources = new ResourceDictionary();

        resources.MergedDictionaries.Add(merged);

        using (var lease = new ResourceLease(resources))
            lease.Set("shared", "mine");

        Assert.IsFalse(resources.Keys.Cast<object>().Contains("shared"), "The key was not in the dictionary itself, so it is removed from it.");
        Assert.AreEqual("merged value", resources["shared"], "The merged dictionary answers again.");
    }

    [TestMethod]
    public void ACompositeLease_DisposesInTheOrderGiven()
    {
        var order = new List<string>();

        new CompositeLease(new Recorder("first", order), new Recorder("second", order)).Dispose();

        CollectionAssert.AreEqual(new[] { "first", "second" }, order);
    }

    private sealed class Recorder(string name, List<string> order) : IDisposable
    {
        public void Dispose()
            => order.Add(name);
    }
}
