using Nickelony.Toolkit.LocalPaths;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;

namespace TombLib.Scripting.Tests.Requests;

/// <summary>
/// Tests that the public request constructors validate offsets and expose the
/// supplied values.
/// </summary>
[TestClass]
public class TextRequestValidationTests
{
    // ---------------------------------------------------------------------------
    // HoverRequest
    // ---------------------------------------------------------------------------

    [TestMethod]
    public void HoverRequest_NegativeOffset_Throws()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(() => new HoverRequest(DocumentUri.Untitled("test"), "text", -1));

    [TestMethod]
    public void HoverRequest_OffsetBeyondTextLength_Throws()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(() => new HoverRequest(DocumentUri.Untitled("test"), "text", 5));

    [TestMethod]
    public void HoverRequest_OffsetAtTextLength_IsValid()
    {
        var request = new HoverRequest(DocumentUri.Untitled("test"), "text", 4);

        Assert.AreEqual("text", request.DocumentText);
        Assert.AreEqual(4, request.HoveredOffset);
    }

    [TestMethod]
    public void HoverRequest_EqualRequests_AreEqual()
    {
        var first = new HoverRequest(DocumentUri.Untitled("test"), "text", 2);
        var second = new HoverRequest(DocumentUri.Untitled("test"), "text", 2);

        Assert.AreEqual(first, second);
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
    }

    [TestMethod]
    public void HoverRequest_DifferentOffset_AreNotEqual()
    {
        var first = new HoverRequest(DocumentUri.Untitled("test"), "text", 2);
        var second = new HoverRequest(DocumentUri.Untitled("test"), "text", 3);

        Assert.AreNotEqual(first, second);
    }

    // ---------------------------------------------------------------------------
    // SignatureHelpRequest
    // ---------------------------------------------------------------------------

    [TestMethod]
    public void SignatureHelpRequest_NegativeOffset_Throws()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(() => new SignatureHelpRequest(DocumentUri.Untitled("test"), "text", -1));

    [TestMethod]
    public void SignatureHelpRequest_OffsetBeyondTextLength_Throws()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(() => new SignatureHelpRequest(DocumentUri.Untitled("test"), "text", 5));

    [TestMethod]
    public void SignatureHelpRequest_OffsetAtTextLength_IsValid()
    {
        var request = new SignatureHelpRequest(DocumentUri.Untitled("test"), "text", 4);

        Assert.AreEqual(4, request.CaretOffset);
    }

    // ---------------------------------------------------------------------------
    // DiagnosticsRequest
    // ---------------------------------------------------------------------------

    [TestMethod]
    public void DiagnosticsRequest_ValidConstruction_ExposesDocumentText()
    {
        var request = new DiagnosticsRequest(DocumentUri.Untitled("test"), "text");

        Assert.AreEqual("text", request.DocumentText);
    }

    // ---------------------------------------------------------------------------
    // DefinitionRequest
    // ---------------------------------------------------------------------------

    [TestMethod]
    public void DefinitionRequest_DefaultDiscriminator_IsNull()
    {
        var request = new DefinitionRequest(DocumentUri.Untitled("test"), "text", "Level");

        Assert.IsNull(request.Discriminator);
    }

    [TestMethod]
    public void DefinitionRequest_Discriminator_PassesThrough()
    {
        DefinitionDiscriminator discriminator = new TestDiscriminator();
        var request = new DefinitionRequest(DocumentUri.Untitled("test"), "text", "Level", discriminator);

        Assert.AreSame(discriminator, request.Discriminator);
    }

    private sealed record TestDiscriminator : DefinitionDiscriminator;
}
