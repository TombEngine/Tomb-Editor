namespace TombEditor.Tests;

/// <summary>
/// The view that carries out the requests of a request service: the last one attached, and an earlier attachment that ends leaves the later view in place.
/// </summary>
[TestClass]
public sealed class RequestTargetTests
{
    [TestMethod]
    public void TheLastViewAttachedCarriesOutTheRequests_UntilItsOwnAttachmentEnds()
    {
        var target = new RequestTarget<object>();
        object first = new();
        object second = new();

        IDisposable firstAttachment = target.Attach(first);
        IDisposable secondAttachment = target.Attach(second);

        firstAttachment.Dispose();

        Assert.AreSame(second, target.Current, "An earlier view that goes away leaves the later one attached.");

        secondAttachment.Dispose();

        Assert.IsNull(target.Current);
    }
}
