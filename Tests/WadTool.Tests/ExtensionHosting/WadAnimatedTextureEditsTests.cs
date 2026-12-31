using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Services;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The animated textures that an extension reads from a wad and changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadAnimatedTextureEditsTests
{
    [TestMethod]
    public async Task AnimatedTexturesAreAddedChangedAndRemoved_AsInTheWindow()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        WadAnimatedTexture water = (await ReadAsync(scope))[0];
        string before = WadTextDump.Dump(wad);

        Assert.AreEqual(("FixtureWater", AnimatedTextureKind.Frames, 8.0f, 2, 2), (water.Name, water.Kind, water.FramesPerSecond, water.Rotation, water.Frames.Count));
        Assert.AreEqual((32, new Vector2(16, 0), 2), (water.Frames[0].Picture.Width, water.Frames[0].Corner2, water.Frames[0].Repeat));

        var lava = new WadAnimatedTexture([.. water.Frames.Reverse()]) { Name = "Lava", FramesPerSecond = 12.5f };
        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("Animate", new SetAnimatedTextures([water with { Kind = AnimatedTextureKind.Rotate, Name = string.Empty }, lava]));

        using ToolScope byHand = Open();
        Wad2 other = byHand.Wads.Destination;

        AnimatedTextureChanges.Run(byHand.Workspace.Destination!, () =>
        {
            AnimatedTextureSet first = other.AnimatedTextureSets[0];

            other.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "Lava", Fps = 12.5f, Frames = [first.Frames[1].Clone(), first.Frames[0].Clone()] });
            (first.AnimationType, first.Name) = (AnimatedTextureAnimationType.UVRotate, null);
        });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(WadTextDump.Dump(other), WadTextDump.Dump(wad));
        CollectionAssert.AreEqual(WadBytes.Save(other), WadBytes.Save(wad));
        Assert.AreEqual(3, wad.MeshTexturesUnique.Count, "The frames show the textures that the wad has.");

        UndoRedo.AssertExact(scope, before);

        outcome = scope.CreateEdits("Painter").Apply("Remove", new SetAnimatedTextures([]));
        Assert.AreEqual((OutcomeKind.Done, 0), (outcome.Kind, wad.AnimatedTextureSets.Count));
    }

    [TestMethod]
    public async Task WhatStaysIsNotCheckedAgain()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        AnimatedTextureSet odd = wad.AnimatedTextureSets[0];
        (odd.Fps, odd.TenUvRotateSpeed, odd.Name) = (0.0f, 500.0f, null);
        wad.AnimatedTextureSets.Add(new AnimatedTextureSet());

        IReadOnlyList<WadAnimatedTexture> textures = await ReadAsync(scope);
        string before = WadTextDump.Dump(wad);

        Assert.AreEqual(OutcomeKind.Unchanged, scope.CreateEdits("Reader").Apply("Put back", new SetAnimatedTextures(textures)).Kind);
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        Assert.AreEqual(OutcomeKind.Done, scope.CreateEdits("Reader").Apply("Swap", new SetAnimatedTextures([textures[1], textures[0]])).Kind);
        Assert.AreSame(odd, wad.AnimatedTextureSets[1]);
    }

    [TestMethod]
    public void AFrameBringsItsPicture_AndSurvivesTheFile()
    {
        using ToolScope scope = Open();
        ExtensionPicture picture = CreatePicture(40, 10);

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("Animate", new SetAnimatedTextures([new WadAnimatedTexture([Frame(picture, 0), Frame(CreatePicture(40, 10), 20)])]));
        Wad2 saved = WadBytes.Load(WadBytes.Save(scope.Wads.Destination));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((1, 4), (scope.Wads.Destination.AnimatedTextureSets[0].Frames.Select(static frame => frame.Texture).Distinct().Count(), scope.Wads.Destination.MeshTexturesUnique.Count));
        Assert.AreEqual(40, saved.AnimatedTextureSets[0].Frames[1].Texture!.Image.Width);
    }

    [TestMethod]
    public void AWrongAnimatedTexture_IsRefusedAndNothingIsDone()
    {
        using ToolScope scope = Open();
        string before = WadTextDump.Dump(scope.Wads.Destination);
        WadAnimatedFrame frame = Frame(CreatePicture(40, 10), 0);
        var good = new WadAnimatedTexture([frame]);

        (WadAnimatedTexture Texture, string Reason)[] wrong =
        [
            (good with { Kind = AnimatedTextureKind.RiverRotate }, "Kind = RiverRotate"),
            (good with { Kind = (AnimatedTextureKind)50 }, "Kind = 50"),
            (new WadAnimatedTexture([]), "from 1 to 256 frames"),
            (good with { FramesPerSecond = 0 }, "at most 120"),
            (good with { Rotation = 65 }, "from -64 to 64"),
            (good with { Direction = float.NaN }, "from -360 to 360"),
            (new WadAnimatedTexture([frame with { Repeat = 256 }]), "from 1 to 255"),
            (new WadAnimatedTexture([frame with { Corner3 = new Vector2(41, 0) }]), "Corner = "),
            (new WadAnimatedTexture([frame with { Corner3 = new Vector2(float.NaN, 0) }]), "Corner = "),
            (new WadAnimatedTexture([new WadAnimatedFrame(frame.Picture, default, default, default, default)]), "Size = ")
        ];

        foreach ((WadAnimatedTexture texture, string reason) in wrong)
        {
            WadEditOutcome outcome = scope.CreateEdits("Careless").Apply("Wrong", new DeleteObject(new WadSlot(WadObjectKind.Static, 5)), new SetAnimatedTextures([good, texture]));

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 1), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), outcome.Reason);
            StringAssert.Contains(outcome.Reason, reason);
            Assert.AreEqual(before, WadTextDump.Dump(scope.Wads.Destination));
        }

        Assert.AreEqual(1, scope.CreateEdits("Careless").Apply("Twice", new SetAnimatedTextures([good]), new SetAnimatedTextures([good])).RefusedChange);
        Assert.AreEqual(0, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count);
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static async Task<IReadOnlyList<WadAnimatedTexture>> ReadAsync(ToolScope scope)
        => (await ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices()).ReadAnimatedTexturesAsync(WadPlace.Destination))!;

    private static ExtensionPicture CreatePicture(int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)200);

        return new ExtensionPicture(width, height, pixels);
    }

    private static WadAnimatedFrame Frame(ExtensionPicture picture, float x)
        => new(picture, new Vector2(x, 10), new Vector2(x, 0), new Vector2(x + 10, 0), new Vector2(x + 10, 10));
}
