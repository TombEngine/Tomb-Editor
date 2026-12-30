using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// What an extension has read or made of a wad, when something else happens before it changes the wad.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadWorkMeanwhileTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);

    [TestMethod]
    public async Task TwoExtensions_DoNotOverwriteEachOther()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        IWadEdits animator = scope.CreateEdits("Animator"), sculptor = scope.CreateEdits("Sculptor");
        OpenWads wads = CreateWads(scope);
        long revision = wads.GetRevision(WadPlace.Destination);
        IReadOnlyList<MoveableAnimation> animations = (await wads.ReadAnimationsAsync(WadPlace.Destination, s_moveable))!;
        IReadOnlyList<WadAnimatedTexture> textures = (await wads.ReadAnimatedTexturesAsync(WadPlace.Destination))!;
        byte[] before = WadBytes.Save(wad);

        Assert.AreEqual(OutcomeKind.Done, sculptor.Apply("Split", new EditAnimations(s_moveable, [new SplitAnimation(1, 2)])).Kind);
        byte[] split = WadBytes.Save(wad);

        // What was read before the split has the old links.
        foreach (WadChange late in new WadChange[]
        {
            new SetAnimations(s_moveable) { Changed = new Dictionary<int, MoveableAnimation> { [1] = animations[1] with { Name = "Late" } } }, new SetAnimatedTextures([.. textures, .. textures]), new ResizeObject(s_moveable, new Vector3(2)),
            new PackTextures([s_static]), new SetTextureMapping(s_static, TextureMapping.Pages), new CreateObject(new WadSlot(WadObjectKind.Static, 77))
        })
        {
            WadEditOutcome outcome = await animator.ApplyAsync(new WadEdit("Late", [late]) { ExpectedRevision = revision });

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Changed), (outcome.Kind, outcome.Refusal), late.ToString());
        }

        CollectionAssert.AreEqual(split, WadBytes.Save(wad));

        Assert.AreEqual(OutcomeKind.Done, animator.Apply("Resize", new ResizeObject(s_moveable, new Vector3(2))).Kind);
        Assert.AreEqual(OutcomeKind.Refused, (await sculptor.UndoOwnAsync()).Kind, "The newest step is of the other one.");
        Assert.AreEqual(OutcomeKind.Done, (await animator.UndoOwnAsync()).Kind);
        CollectionAssert.AreEqual(split, WadBytes.Save(wad));
        Assert.AreEqual(OutcomeKind.Done, (await sculptor.UndoOwnAsync()).Kind);
        CollectionAssert.AreEqual(before, WadBytes.Save(wad));
    }

    [TestMethod]
    public async Task AnotherWadThatOpensMeanwhile_IsNotTouched()
    {
        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Sculptor");
        OpenWads wads = CreateWads(scope);
        WadModels models = ActivatorUtilities.CreateInstance<WadModels>(scope.Services);
        long revision = wads.GetRevision(WadPlace.Destination);
        ExtensionMesh data = (await wads.ReadModelAsync(WadPlace.Destination, s_static))!.Parts[0].Mesh;
        Task<IReadOnlyList<IWadMesh>> making = models.CreateAsync([data with { Name = "Made" }]);

        Wad2 other = WadFixture.Create();
        other.GameVersion = TRVersion.Game.TombEngine;
        scope.Wads.Destination = other;
        byte[] before = WadBytes.Save(other);

        IWadMesh made = (await making)[0];
        WadEditOutcome late = await edits.ApplyAsync(new WadEdit("Late", [new SetStatic(s_static) { Mesh = made }]) { ExpectedRevision = revision });
        Assert.AreEqual(RefusalKind.Changed, late.Refusal);

        // Without the revision, the mesh itself tells that it is not for this wad.
        WadEditOutcome careless = edits.Apply("Careless", new EditAnimations(s_moveable, [new ReverseFrames(1)]), new SetStatic(s_static) { Mesh = made });
        Assert.AreEqual((RefusalKind.NotPossible, 1), (careless.Refusal, careless.RefusedChange));
        CollectionAssert.AreEqual(before, WadBytes.Save(other));
    }

    [TestMethod]
    public async Task ACanceledCall_ChangesNothing()
    {
        using ToolScope scope = Open();
        byte[] before = WadBytes.Save(scope.Wads.Destination);
        IWadEdits edits = scope.CreateEdits("Sculptor");
        OpenWads wads = CreateWads(scope);
        WadModels models = ActivatorUtilities.CreateInstance<WadModels>(scope.Services);
        var canceled = new CancellationToken(canceled: true);
        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".anim");

        foreach (WadChange change in new WadChange[] { new EditAnimations(s_moveable, [new MirrorFrames(0)]), new SetAnimatedTextures([]), new ResizeObject(s_static, new Vector3(2)), new PackTextures([s_static]) })
            await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => edits.ApplyAsync(new WadEdit("Never", [change]), canceled));

        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => wads.ReadAnimatedTexturesAsync(WadPlace.Destination, canceled));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => wads.ReadLuaPropertiesAsync(WadPlace.Destination, s_moveable, canceled));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => wads.FindProblemsAsync(WadPlace.Destination, cancellationToken: canceled));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => models.ReadAnimationsAsync(file, cancellationToken: canceled));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => models.ExportAnimationAsync(WadPlace.Destination, s_moveable, 0, file, canceled));

        Assert.IsFalse(File.Exists(file));
        CollectionAssert.AreEqual(before, WadBytes.Save(scope.Wads.Destination));
    }

    [TestMethod]
    public async Task ASkinNamesOnlyBonesThatAreThere()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        wad.GameVersion = TRVersion.Game.TombEngine;
        IWadEdits edits = scope.CreateEdits("Sculptor");
        WadModels models = ActivatorUtilities.CreateInstance<WadModels>(scope.Services);
        IReadOnlyList<IWadMesh> skins = await models.CreateAsync([CreateSkin(3), CreateSkin(4)]);
        byte[] before = WadBytes.Save(wad);

        WadEditOutcome wrong = edits.Apply("Skin", new SetMoveable(s_moveable) { Skin = skins[1] });
        Assert.AreEqual(RefusalKind.NotPossible, wrong.Refusal);
        StringAssert.Contains(wrong.Reason, "Bone = 4");
        CollectionAssert.AreEqual(before, WadBytes.Save(wad));

        Assert.AreEqual(OutcomeKind.Done, edits.Apply("Skin", new SetMoveable(s_moveable) { Skin = skins[0] }).Kind);

        static ExtensionMesh CreateSkin(int bone)
        {
            MeshCorner[] corners = [.. new Vector3[] { new(0, 0, 0), new(0, 0, 256), new(256, 0, 0) }.Select(place => new MeshCorner(place) { Weights = [new BoneWeight(0, 0.5f), new BoneWeight(bone, 0.5f)] })];

            return new ExtensionMesh(corners, [new MeshFace(0, 1, 2, null)]);
        }
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static OpenWads CreateWads(ToolScope scope)
        => ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());
}
