using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.WadValidation;

[TestClass]
public sealed class WadValidatorTests
{
    private const uint MoveableId = 37;
    private const uint StaticId = 6;

    [TestMethod]
    public void WadThatTheGameTakesAsItIsHasNoProblems()
    {
        var wad = CleanWad(TRVersion.Game.TR4);

        Assert.AreEqual(0, WadValidator.Validate(wad).Count);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void AStaticThatReachesFurtherThanTheLevelFileHoldsIsAnError(TRVersion.Game version)
    {
        var wad = CleanWad(version);

        wad.Statics[new WadStaticId(StaticId)].VisibilityBox = new BoundingBox(new Vector3(39936, 500, 0), new Vector3(99328, 0, 100));

        var problem = WadValidator.Validate(wad).Single(static problem => problem.Object is WadStaticId);

        Assert.AreEqual((WadProblemKind.ReachTooFar, WadProblemSeverity.Error), (problem.Kind, problem.Severity));
        StringAssert.Contains(problem.Message, "99328 units");
    }

    [TestMethod]
    public void OnlyTheClassicFilesLimitTheReachOfAMoveable()
    {
        Assert.AreEqual(1, Count(TRVersion.Game.TR4));
        Assert.AreEqual(0, Count(TRVersion.Game.TombEngine));

        static int Count(TRVersion.Game version)
        {
            var wad = CleanWad(version);

            wad.Moveables[new WadMoveableId(MoveableId)].Animations[0].KeyFrames[0].BoundingBox = new BoundingBox(new Vector3(0), new Vector3(40000));

            return WadValidator.Validate(wad).Count(static problem => problem.Kind == WadProblemKind.ReachTooFar);
        }
    }

    [TestMethod]
    public void BrokenAnimationLinksAndFramesAreErrorsOfTheirAnimation()
    {
        var wad = CleanWad(TRVersion.Game.TR4);
        var moveable = wad.Moveables[new WadMoveableId(MoveableId)];
        var first = moveable.Animations[0];
        var second = WadFixture.Animation("Second", frameRate: 1, state: 1, keyFrames: 3, boneCount: 2, nextAnimation: 0, nextFrame: 12);
        moveable.Animations.Add(second);

        first.EndFrame = 10;
        first.NextAnimation = 5;

        var change = new WadStateChange { StateId = 1 };
        change.Dispatches.Add(new WadAnimDispatch(0, 2, 7, 0));
        change.Dispatches.Add(new WadAnimDispatch(2, 1, 0, 0));
        change.Dispatches.Add(new WadAnimDispatch(0, 9, 0, 12));
        second.StateChanges.Add(change);

        var problems = WadValidator.Validate(wad);

        CollectionAssert.AreEqual(
            new[]
            {
                (WadProblemKind.EndFramePastFrames, 0, (int?)null),
                (WadProblemKind.NextAnimationMissing, 0, null),
                (WadProblemKind.NextFramePastEnd, 1, null),
                (WadProblemKind.StateChangeNextAnimationMissing, 1, 0),
                (WadProblemKind.StateChangeLowFrameAfterHighFrame, 1, 1),
                (WadProblemKind.StateChangeFramesPastAnimation, 1, 2),
                (WadProblemKind.StateChangeNextFramePastEnd, 1, 2)
            },
            problems.Select(problem => (problem.Kind, problem.Animation ?? -1, problem.StateChange)).ToArray());
        Assert.IsTrue(problems.All(problem => problem.Severity == WadProblemSeverity.Error && problem.Object.Equals(moveable.Id)));
    }

    [TestMethod]
    public void AnimationWithoutKeyFramesIsOneErrorAndNotAlsoAFrameRangeError()
    {
        var wad = CleanWad(TRVersion.Game.TR4);
        var animation = wad.Moveables[new WadMoveableId(MoveableId)].Animations[0];
        animation.KeyFrames.Clear();

        var problems = WadValidator.Validate(wad);

        Assert.AreEqual(WadProblemKind.NoKeyFrames, problems.Single().Kind);
    }

    [TestMethod]
    public void KeyFramesForAnotherSkeletonAreListedInOneProblem()
    {
        var wad = CleanWad(TRVersion.Game.TR4);
        var animation = wad.Moveables[new WadMoveableId(MoveableId)].Animations[0];
        animation.KeyFrames[0].Angles.RemoveAt(1);
        animation.KeyFrames[2].Angles.Add(new WadKeyFrameRotation());

        var problem = WadValidator.Validate(wad).Single();

        Assert.AreEqual(WadProblemKind.KeyFrameBoneCount, problem.Kind);
        Assert.AreEqual(0, problem.Animation);
        CollectionAssert.AreEqual(new[] { 0, 2 }, problem.KeyFrames.ToArray());
    }

    [TestMethod]
    public void KeyFrameLongerThanAClassicFrameFailsOnlyTheClassicGames()
    {
        // Every bone turns about all three axes, so each rotation takes two words: 9 + 2 * 124 = 257 words, past the 255 of a classic frame.
        var tr4 = WadWith(TRVersion.Game.TR4, ManyBoneMoveable(124));
        var shorter = WadWith(TRVersion.Game.TR4, ManyBoneMoveable(123));
        var tombEngine = WadWith(TRVersion.Game.TombEngine, ManyBoneMoveable(124));

        var problem = WadValidator.Validate(tr4).Single();

        Assert.AreEqual(WadProblemKind.FrameTooLarge, problem.Kind);
        Assert.AreEqual(WadProblemSeverity.Error, problem.Severity);
        StringAssert.Contains(problem.Message, "257");
        Assert.AreEqual(0, WadValidator.Validate(shorter).Count);
        Assert.IsFalse(WadValidator.Validate(tombEngine).Any(found => found.Kind == WadProblemKind.FrameTooLarge));
    }

    [TestMethod]
    public void TombEngineCommandIsAWarningOnlyInTheClassicGames()
    {
        var tr4 = CleanWad(TRVersion.Game.TR4);
        var tombEngine = CleanWad(TRVersion.Game.TombEngine);

        foreach (var wad in new[] { tr4, tombEngine })
        {
            var commands = wad.Moveables[new WadMoveableId(MoveableId)].Animations[0].AnimCommands;
            commands.Add(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 1, Parameter2 = 3 });
            commands.Add(new WadAnimCommand { Type = WadAnimCommandType.DisableInterpolation, Parameter1 = 1 });
        }

        var problem = WadValidator.Validate(tr4).Single();

        Assert.AreEqual(WadProblemKind.CommandNotInGame, problem.Kind);
        Assert.AreEqual(WadProblemSeverity.Warning, problem.Severity);
        Assert.AreEqual(0, problem.Animation);
        Assert.AreEqual(1, problem.Command);
        Assert.IsFalse(WadValidator.Validate(tombEngine).Any(found => found.Kind == WadProblemKind.CommandNotInGame));
    }

    [TestMethod]
    public void MeshLightingThatTheCompilerReplacesIsAWarningOfItsBone()
    {
        var wad = CleanWad(TRVersion.Game.TR4);
        var moveable = wad.Moveables[new WadMoveableId(MoveableId)];
        moveable.Bones[0].Mesh.VertexNormals.Clear();

        var colored = moveable.Bones[1].Mesh;
        colored.LightingType = WadMeshLightingType.VertexColors;
        colored.VertexColors.RemoveAt(0);

        var problems = WadValidator.Validate(wad);

        CollectionAssert.AreEqual(
            new[]
            {
                (WadProblemKind.MeshWithoutNormals, (int?)0),
                (WadProblemKind.MeshWithoutVertexColors, 1),
                (WadProblemKind.ShineOnVertexColors, 1)
            },
            problems.Select(problem => (problem.Kind, problem.Bone)).ToArray());
        Assert.IsTrue(problems.All(problem => problem.Severity == WadProblemSeverity.Warning));
        CollectionAssert.AreEqual(new[] { 1, 2 }, problems[2].Faces.ToArray());
    }

    [TestMethod]
    public void TombEngineRecalculatesNormalsThatDoNotMatchTheVertices()
    {
        var wad = CleanWad(TRVersion.Game.TombEngine);
        var mesh = wad.Statics[new WadStaticId(StaticId)].Mesh;
        mesh.LightingType = WadMeshLightingType.VertexColors;
        mesh.VertexNormals.RemoveAt(0);

        var problem = WadValidator.Validate(wad, [new WadStaticId(StaticId)]).Single();

        Assert.AreEqual(WadProblemKind.MeshWithoutNormals, problem.Kind);
        Assert.IsNull(problem.Bone);
    }

    [TestMethod]
    public void FaceTextureWiderThanAClassicPageIsAnErrorOnlyInTheClassicGames()
    {
        var tr4 = CleanWad(TRVersion.Game.TR4);
        var tombEngine = CleanWad(TRVersion.Game.TombEngine);

        foreach (var wad in new[] { tr4, tombEngine })
        {
            var mesh = wad.Statics[new WadStaticId(StaticId)].Mesh;
            var texture = WadFixture.GradientTexture(512, 32);
            var polygon = mesh.Polys[0];
            polygon.Texture = new TextureArea
            {
                Texture = texture,
                TexCoord0 = new Vector2(0, 0),
                TexCoord1 = new Vector2(300, 0),
                TexCoord2 = new Vector2(300, 32),
                TexCoord3 = new Vector2(0, 32)
            };
            mesh.Polys[0] = polygon;
        }

        var problem = WadValidator.Validate(tr4).Single();

        Assert.AreEqual(WadProblemKind.FaceTextureTooLarge, problem.Kind);
        Assert.AreEqual(new WadStaticId(StaticId), problem.Object);
        CollectionAssert.AreEqual(new[] { 0 }, problem.Faces.ToArray());
        Assert.IsFalse(WadValidator.Validate(tombEngine).Any(found => found.Kind == WadProblemKind.FaceTextureTooLarge));
    }

    [TestMethod]
    public void SpriteLargerThanTheGamePacksIsAnError()
    {
        var tr4 = CleanWad(TRVersion.Game.TR4);
        var tombEngine = CleanWad(TRVersion.Game.TombEngine);

        foreach (var wad in new[] { tr4, tombEngine })
            wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites.Add(WadFixture.Sprite(300, 16, 4));

        var problem = WadValidator.Validate(tr4).Single();

        Assert.AreEqual(WadProblemKind.SpriteTooLarge, problem.Kind);
        Assert.AreEqual(1, problem.Sprite);
        Assert.AreEqual(256, WadValidator.MaxSpriteSize(TRVersion.Game.TR4));
        Assert.IsTrue(WadValidator.MaxSpriteSize(TRVersion.Game.TombEngine) > 300);
        Assert.IsFalse(WadValidator.Validate(tombEngine).Any(found => found.Kind == WadProblemKind.SpriteTooLarge));
    }

    [TestMethod]
    public void SlotThatTheGameDoesNotHaveIsAnError()
    {
        var wad = CleanWad(TRVersion.Game.TR4);
        var texture = WadFixture.GradientTexture(32, 32);
        wad.Moveables.Add(new WadMoveableId(4000), WadFixture.SimpleMoveable(4000, texture, texture));

        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(4001));
        sequence.Sprites.Add(WadFixture.Sprite(16, 16, 1));
        wad.SpriteSequences.Add(sequence.Id, sequence);

        var problems = WadValidator.Validate(wad);

        CollectionAssert.AreEqual(
            new IWadObjectId[] { new WadMoveableId(4000), new WadSpriteSequenceId(4001) },
            problems.Select(problem => problem.Object).ToArray());
        Assert.IsTrue(problems.All(problem => problem.Kind == WadProblemKind.UnknownSlot && problem.Severity == WadProblemSeverity.Error));
    }

    [TestMethod]
    public void OnlyTheNamedObjectsAreChecked()
    {
        var wad = CleanWad(TRVersion.Game.TR4);
        wad.Moveables[new WadMoveableId(MoveableId)].Animations[0].NextAnimation = 3;
        wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites.Add(WadFixture.Sprite(300, 16, 4));

        var sprites = WadValidator.Validate(wad, [new WadSpriteSequenceId(WadFixture.SpriteSequenceId), new WadMoveableId(9)]);
        var all = WadValidator.Validate(wad);

        Assert.AreEqual(WadProblemKind.SpriteTooLarge, sprites.Single().Kind);
        CollectionAssert.AreEqual(new[] { WadProblemKind.NextAnimationMissing, WadProblemKind.SpriteTooLarge }, all.Select(problem => problem.Kind).ToArray());
    }

    // A moveable, a static lit by its normals and a sprite sequence that the game version takes as they are.
    private static Wad2 CleanWad(TRVersion.Game version)
    {
        var first = WadFixture.GradientTexture(64, 64);
        var second = WadFixture.CheckerTexture(32, 32);
        var wad = WadWith(version, WadFixture.SimpleMoveable(MoveableId, first, second));

        wad.Statics.Add(new WadStaticId(StaticId), WadFixture.Static(StaticId, second, WadMeshLightingType.Normals));

        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(WadFixture.SpriteSequenceId));
        sequence.Sprites.Add(WadFixture.Sprite(16, 16, 1));
        wad.SpriteSequences.Add(sequence.Id, sequence);

        return wad;
    }

    private static Wad2 WadWith(TRVersion.Game version, WadMoveable moveable)
    {
        var wad = new Wad2 { GameVersion = version };
        wad.Moveables.Add(moveable.Id, moveable);
        return wad;
    }

    private static WadMoveable ManyBoneMoveable(int bones)
    {
        var moveable = new WadMoveable(new WadMoveableId(MoveableId));

        for (int bone = 0; bone < bones; bone++)
            moveable.Bones.Add(new WadBone { Name = "Bone" + bone });

        moveable.Animations.Add(WadFixture.Animation("Pose", frameRate: 1, state: 0, keyFrames: 2, boneCount: bones, nextAnimation: 0, nextFrame: 0));
        return moveable;
    }
}
