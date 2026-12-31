using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Undo;
using System.Numerics;
using TestSupport;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using WadTool.History;
using WadTool.Operations;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Operations;

/// <summary>The resize of an object of the destination wad: the factors count from the original size, one change is one step, and a refusal changes nothing.</summary>
[TestClass]
[DoNotParallelize]
public sealed class WadModelServiceTests
{
    private static readonly WadMoveableId s_lara = new(WadFixture.RichMoveableId);
    private static readonly WadStaticId s_static = new(5);

    private ToolScope _scope = null!;

    private Wad2 Wad => _scope.Wads.Destination;

    private UndoHistory History => WadHistory.Of(_scope.Workspace.Destination ?? throw new AssertFailedException("The scope has no destination.")).History;

    [TestInitialize]
    public void Initialize()
    {
        _scope = new ToolScope();
        _scope.Wads.Destination = WadFixture.Create();
    }

    [TestCleanup]
    public void Cleanup()
        => _scope.Dispose();

    [TestMethod]
    public void AResizeIsOneStep_AndFactorOneIsNone()
    {
        string before = WadTextDump.Dump(Wad);
        float height = Wad.Statics[s_static].Mesh.CalculateBoundingBox(Matrix4x4.Identity).Size.Y;

        Resize(s_static, Vector3.One);
        Assert.AreEqual(before, WadTextDump.Dump(Wad));
        Assert.AreEqual(0, History.UndoDescriptions.Count);

        Resize(s_static, new Vector3(1.0f, 2.0f, 1.0f));
        string after = WadTextDump.Dump(Wad);

        Assert.AreEqual(height * 2.0f, Wad.Statics[s_static].Mesh.CalculateBoundingBox(Matrix4x4.Identity).Size.Y);
        Assert.AreEqual(1, History.UndoDescriptions.Count);
        Assert.AreEqual(UndoOutcome.Applied, History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);
        Assert.AreEqual(before, WadTextDump.Dump(Wad));
        Assert.AreEqual(UndoOutcome.Applied, History.RedoAsync().AsTask().GetAwaiter().GetResult().Outcome);
        Assert.AreEqual(after, WadTextDump.Dump(Wad));
    }

    [TestMethod]
    public void WhatCannotBeResizedIsRefused()
    {
        string before = WadTextDump.Dump(Wad);

        Assert.ThrowsException<ArgumentException>(() => Resize(s_static, Vector3.Zero));
        Assert.ThrowsException<ArgumentException>(() => Resize(s_lara, new Vector3(100000.0f)));
        Assert.ThrowsException<ArgumentException>(() => Resize(new WadSpriteSequenceId(WadFixture.SpriteSequenceId), new Vector3(2.0f)));
        Assert.ThrowsException<ArgumentException>(() => Resize(new WadStaticId(999), new Vector3(2.0f)));
        Assert.AreEqual(before, WadTextDump.Dump(Wad));
        Assert.AreEqual(0, History.UndoDescriptions.Count);
    }

    [TestMethod]
    public void TheScaleIsRemembered_AndTheOriginalComesBack()
    {
        string before = WadTextDump.Dump(Wad);

        Assert.IsNull(ScaleFingerprint.GetNote(Wad.Moveables[s_lara]));

        Resize(s_lara, new Vector3(3.0f), movement: false);
        Resize(s_lara, new Vector3(2.0f));

        var note = ScaleFingerprint.GetNote(Wad.Moveables[s_lara]);
        string resized = WadTextDump.Dump(Wad);

        Assert.AreEqual(new Vector3(2.0f), note?.Factors, "The factors count from the original size.");

        Resize(s_lara, Vector3.One);

        Assert.IsNull(ScaleFingerprint.GetNote(Wad.Moveables[s_lara]));
        Assert.AreEqual(before, WadTextDump.Dump(Wad));

        _ = History.UndoAsync().AsTask().GetAwaiter().GetResult();

        Assert.AreEqual(resized, WadTextDump.Dump(Wad));
        Assert.AreEqual(note, ScaleFingerprint.GetNote(Wad.Moveables[s_lara]), "The undo brings the scale back too.");
    }

    private void Resize(IWadObjectId id, Vector3 factors, bool movement = true)
        => _scope.Services.GetRequiredService<WadModelService>().Resize(id, factors, movement);
}
