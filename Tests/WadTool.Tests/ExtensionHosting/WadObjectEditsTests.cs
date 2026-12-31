using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Documents;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.History;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Characterization;
using WadTool.Tests.Features.Dialogs.SkeletonEditor;
using WadTool.Tests.Infrastructure;
using WadChange = WadTool.Extensions.WadChange;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The values, sprites, bones and animations that an extension reads from the objects of a wad and changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadObjectEditsTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_freeStatic = new(WadObjectKind.Static, 40);
    private static readonly WadSlot s_sprites = new(WadObjectKind.SpriteSequence, WadFixture.SpriteSequenceId);
    private static readonly WadSlot s_freeSprites = new(WadObjectKind.SpriteSequence, 40);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);
    private static readonly WadSlot s_freeMoveable = new(WadObjectKind.Moveable, 40);

    private readonly string _folder = Directory.CreateTempSubdirectory("wad-objects-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task WhatIsReadAndPutBack_ChangesNothing()
    {
        using ToolScope scope = Open();
        OpenWads wads = CreateWads(scope);
        Wad2 wad = scope.Wads.Destination;

        // What an old wad can have, but no editor offers.
        WadAnimation odd = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[0];
        odd.StateChanges.Add(new WadStateChange { StateId = 4 });
        odd.StateChanges.Add(new WadStateChange { StateId = 5, Dispatches = { new WadAnimDispatch(60000, 1, 2, 3) } });
        odd.StateChanges.Add(new WadStateChange { StateId = 5, Dispatches = { new WadAnimDispatch(1, 1, 2, 3) } });
        odd.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.KillEntity, Parameter1 = 9 });
        odd.AnimCommands.Add(new WadAnimCommand { Type = (WadAnimCommandType)12, Parameter1 = 1, Parameter2 = 2, Parameter3 = 3 });
        odd.KeyFrames[1].Angles.RemoveAt(3);
        odd.EndFrame = 50000;

        StaticValues values = (await wads.ReadStaticAsync(WadPlace.Destination, s_static))!;
        IReadOnlyList<SpriteImage> sprites = (await wads.ReadSpritesAsync(WadPlace.Destination, s_sprites))!;
        IReadOnlyList<SkeletonBone> bones = (await wads.ReadSkeletonAsync(WadPlace.Destination, s_moveable))!;
        IReadOnlyList<MoveableAnimation> animations = (await wads.ReadAnimationsAsync(WadPlace.Destination, s_moveable))!;
        string before = WadTextDump.Dump(wad);

        WadEditOutcome outcome = scope.CreateEdits("Reader").Apply(
            "Put back",
            new SetStatic(s_static) { Shatters = values.Shatters, ShatterSound = values.ShatterSound, Flags = values.Flags, CollisionBox = values.CollisionBox, VisibilityBox = values.VisibilityBox },
            new SetSprites(s_sprites, sprites),
            new SetMoveable(s_moveable) { Bones = bones },
            new SetAnimations(s_moveable) { Changed = Number(animations) });

        // The boxes of the fixture have their heights the wrong way round for the games, which any edit of them puts right.
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(0.0f, wad.Statics[new WadStaticId(5)].CollisionBox.Minimum.Y);
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        outcome = scope.CreateEdits("Reader").Apply(
            "Put back",
            new SetStatic(s_static) { Shatters = values.Shatters, ShatterSound = values.ShatterSound, Flags = values.Flags },
            new SetSprites(s_sprites, sprites),
            new SetMoveable(s_moveable) { Bones = bones },
            new SetAnimations(s_moveable) { Changed = Number(animations) });

        Assert.AreEqual(OutcomeKind.Unchanged, outcome.Kind, outcome.Reason);
        Assert.AreEqual(before, WadTextDump.Dump(wad));
        Assert.AreEqual((new Vector3(-256, -768, -256), new Vector3(256, 0, 256)), (values.CollisionBox.Lowest, values.CollisionBox.Highest));
        Assert.AreEqual(2, values.Lights.Count);
        Assert.AreEqual((BoneLink.Pop, 3, "ArmRight"), (bones[3].Link, bones[3].Origin, bones[3].Name));
        Assert.AreEqual(new UnknownCommand(12, 1, 2, 3), animations[0].Commands[^1]);
        Assert.IsNull(await wads.ReadStaticAsync(WadPlace.Destination, s_moveable));
        Assert.IsNull(await wads.ReadSpritesAsync(WadPlace.Destination, s_freeSprites));
        Assert.IsNull(await wads.ReadSkeletonAsync(WadPlace.Destination, s_static));
        Assert.IsNull(await wads.ReadAnimationsAsync(WadPlace.Source, s_moveable));
    }

    [TestMethod]
    public void AStaticThatIsPlacedAndLit_IsAsFromTheStaticEditor()
    {
        var scale = new Vector3(2.0f, 1.5f, 2.0f);
        var position = new Vector3(0.0f, -64.0f, 32.0f);
        string byHand = string.Empty;

        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = CreateWad(TRVersion.Game.TombEngine);
            WadStatic item = host.Wads.Destination.Statics[new WadStaticId(5)];

            var editor = new StaticEditorWindowViewModel(host.OpenEditor(item.Id), host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, item);
            var view = new StaticEditorWindow { DataContext = editor };
            var panel = (PanelRenderingStaticEditor)typeof(StaticEditorWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
            using var window = new InputWindow(view, 1000.0, 765.0);

            (panel.StaticScale, panel.StaticRotation, panel.StaticPosition) = (scale, new Vector3(0.0f, MathF.PI / 6.0f, 0.0f), position);
            editor.CalculateVisibilityBoxCommand.Execute(null);
            editor.ColBoxMaxY = 900;
            editor.ColBoxMinX = -300;
            editor.Shatter = false;
            editor.Ambient = 90;
            editor.SaveCommand.Execute(null);

            byHand = WadTextDump.Dump(host.Wads.Destination);
        }));

        using var scope = new ToolScope { Wads = { Destination = CreateWad(TRVersion.Game.TombEngine) } };
        string before = WadTextDump.Dump(scope.Wads.Destination);

        WadEditOutcome outcome = scope.CreateEdits("Placer").Apply("Place", new SetStatic(s_static)
        {
            Placement = new MeshPlacement { Scale = scale, Rotation = new Vector3(0.0f, 30.0f, 0.0f), Position = position },
            FitBoxes = true,
            CollisionBox = new WadBox(new Vector3(-300, -768, -256), new Vector3(256, 900, 256)),
            Shatters = false,
            AmbientLight = 90
        });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(byHand, WadTextDump.Dump(scope.Wads.Destination));
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(scope.Wads.Destination));
    }

    [TestMethod]
    public void PaintedShadesStay_WhenTheAmbientLightChangesWithoutThem()
    {
        using ToolScope kept = Open(), lit = Open();

        foreach (ToolScope scope in new[] { kept, lit })
        {
            WadMesh mesh = scope.Wads.Destination.Statics[new WadStaticId(5)].Mesh;

            mesh.LightingType = WadMeshLightingType.VertexColors;
            mesh.VertexColors = [.. mesh.VertexPositions.Select(static (_, index) => new Vector3(0.1f * (index % 7)))];
        }

        WadStatic old = kept.Wads.Destination.Statics[new WadStaticId(5)];
        string before = WadTextDump.Dump(kept.Wads.Destination);
        var change = new SetStatic(s_static) { AmbientLight = 80, Lights = [new StaticLight(new Vector3(0, 500, 0), 4, 1)] };

        WadEditOutcome outcome = kept.CreateEdits("Painter").Apply("Ambient light", change with { KeepColors = true });
        WadStatic edited = kept.Wads.Destination.Statics[new WadStaticId(5)];

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((80, 1), (edited.AmbientLight, edited.Lights.Count));
        CollectionAssert.AreEqual(old.Mesh.VertexColors, edited.Mesh.VertexColors);
        UndoRedo.AssertExact(kept, before);

        Assert.AreEqual(OutcomeKind.Done, lit.CreateEdits("Painter").Apply("Ambient light", change).Kind);
        CollectionAssert.AreNotEqual(old.Mesh.VertexColors, lit.Wads.Destination.Statics[new WadStaticId(5)].Mesh.VertexColors, "The present behavior stays.");
        Assert.AreEqual(OutcomeKind.Unchanged, lit.CreateEdits("Painter").Apply("Nothing", new SetStatic(s_static) { KeepColors = true }).Kind);
    }

    [TestMethod]
    public void SpritesAreAsFromTheSpriteEditor()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string file = Path.Combine(_folder, "Sprite.png");
        var picture = new ExtensionPicture(2, 2, new byte[] { 10, 20, 30, 255, 1, 2, 3, 0, 40, 50, 60, 255, 70, 80, 90, 255 });
        WadSpriteSequence old = wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)];
        IReadOnlyList<SpriteImage> sprites = CreateWads(scope).ReadSpritesAsync(WadPlace.Destination, s_sprites).GetAwaiter().GetResult()!;
        string before = WadTextDump.Dump(wad);

        WadMeshWriter.CreateImage(picture).SaveToFile(file);

        WadSprite byHand = WadSpriteEdits.Load(file, SpriteAlignment.New);

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply(
            "Add", new SetSprites(s_sprites, [sprites[1], new SpriteImage(picture)]), new SetSprites(s_freeSprites, [new SpriteImage(picture) { Edges = new SpriteEdges(-1, -20, 3, 4) }]));

        WadSprite added = wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites[1];

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((byHand.Texture, byHand.Alignment), (added.Texture, added.Alignment));
        CollectionAssert.AreEqual(byHand.Texture.Image.ToByteArray(), added.Texture.Image.ToByteArray());
        Assert.AreEqual(new ColorC(0, 0, 0, 0), added.Texture.Image.GetPixel(1, 0));
        Assert.AreSame(old.Sprites[1].Texture, wad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites[0].Texture);
        Assert.AreEqual((-1, 4), (wad.SpriteSequences[new WadSpriteSequenceId(40)].Sprites[0].Alignment.Start.X, wad.SpriteSequences[new WadSpriteSequenceId(40)].Sprites[0].Alignment.End.Y));
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public async Task ASkeletonThatIsRebuilt_IsAsFromTheSkeletonEditor()
    {
        string byHand = string.Empty;
        WadMesh mesh = WadFixture.Mesh("Extra", 6, WadFixture.Create().Moveables[new WadMoveableId(37)].Bones[0].Mesh.Polys[0].Texture.Texture as WadTexture ?? throw new InvalidOperationException(), 4, WadMeshLightingType.Normals);

        SkeletonEditorRig.Run((host, editor, panel) =>
        {
            SkeletonEditorRig.Select(editor, panel.Skeleton[1]);
            editor.MoveBoneDownCommand.Execute(null);
            SkeletonEditorRig.Delete(editor, panel.Skeleton[3]);
            SkeletonEditorRig.Select(editor, panel.Skeleton[0]);
            host.Editors.ChosenMesh = mesh.Clone();
            editor.AddChildBoneFromWad2Command.Execute(null);

            using (var answer = new MessageBoxAnswer("Yes"))
                editor.CancelCommand.Execute(null);

            byHand = WadTextDump.Dump(host.Wads.Destination);
        }, change: AddSkin);

        Wad2 wad = WadFixture.Create();
        wad.Moveables[SkeletonEditorRig.ChainId].Bones.ForEach(static bone => bone.OpCode = WadLinkOpcode.NotUseStack);
        AddSkin(wad);

        using var scope = new ToolScope { Wads = { Destination = wad } };
        string before = WadTextDump.Dump(wad);
        IReadOnlyList<SkeletonBone> bones = (await CreateWads(scope).ReadSkeletonAsync(WadPlace.Destination, s_moveable))!;
        IReadOnlyList<IWadMesh> meshes = await CreateModels(scope).CreateAsync([WadModelReader.ReadMesh(mesh)]);

        WadEditOutcome outcome = scope.CreateEdits("Rigger").Apply(
            "Rebuild", new SetMoveable(s_moveable) { Bones = [bones[0], new SkeletonBone("Bone_Extra", Vector3.Zero) { Mesh = meshes[0] }, bones[2], bones[1]] });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(0, outcome.Warnings.Count);
        Assert.AreEqual(byHand, WadTextDump.Dump(wad));
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        static void AddSkin(Wad2 wad)
        {
            WadMoveable moveable = wad.Moveables[SkeletonEditorRig.ChainId];

            moveable.Skin = WadFixture.Mesh("Skin", 8, (WadTexture)moveable.Bones[0].Mesh.Polys[0].Texture.Texture, 9, WadMeshLightingType.Normals, skinned: true);
        }
    }

    [TestMethod]
    public async Task MeshesThatOutgrowTheBoxes_AndATreeInPieces_AreTold()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        WadMoveable moveable = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];

        foreach (WadAnimation animation in moveable.Animations)
        {
            var boxes = WadAnimationPoses.CalculateBoxes(wad, moveable, animation.KeyFrames, null);

            for (int i = 0; i < boxes.Count; i++)
                animation.KeyFrames[i].BoundingBox = boxes[i];
        }

        IReadOnlyList<SkeletonBone> bones = (await CreateWads(scope).ReadSkeletonAsync(WadPlace.Destination, s_moveable))!;
        ExtensionMesh data = WadModelReader.ReadMesh(moveable.Bones[0].Mesh);
        IReadOnlyList<IWadMesh> meshes = await CreateModels(scope).CreateAsync([data, data with { Corners = [.. data.Corners.Select(static corner => corner with { Position = corner.Position * 5.0f })] }]);
        IWadEdits edits = scope.CreateEdits("Modeler");

        Assert.AreEqual(0, edits.Apply("Same", new SetMoveable(s_moveable) { Bones = [bones[0] with { Mesh = meshes[0] }, .. bones.Skip(1)] }).Warnings.Count);

        WadEditOutcome outcome = edits.Apply("Larger", new SetMoveable(s_moveable) { Bones = [bones[0] with { Mesh = meshes[1] }, .. bones.Skip(1)] });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        StringAssert.Contains(outcome.Warnings.Single(), "collision boxes");

        // New boxes in the same edit are the ones that count.
        Undo(scope);

        IReadOnlyList<MoveableAnimation> animations = (await CreateWads(scope).ReadAnimationsAsync(WadPlace.Destination, s_moveable))!;
        var none = new SetAnimations(s_moveable) { Changed = Number([.. animations.Select(static animation => animation with { Frames = [.. animation.Frames.Select(static frame => frame with { CollisionBox = default })] })]) };

        Assert.AreEqual(0, edits.Apply("Larger", new SetMoveable(s_moveable) { Bones = [bones[0] with { Mesh = meshes[1] }, .. bones.Skip(1)] }, none).Warnings.Count);

        outcome = edits.Apply("Cut", new SetMoveable(s_moveable) { Bones = [.. bones.Take(3), bones[3] with { Link = BoneLink.Pop }, new SkeletonBone("Lost", Vector3.Zero) { Link = BoneLink.Read, Mesh = meshes[0] }, new SkeletonBone("Lost", Vector3.Zero) { Link = BoneLink.Pop, Mesh = meshes[0] }, new SkeletonBone("Lost", Vector3.Zero) { Link = BoneLink.Pop, Mesh = meshes[0] }] });
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        StringAssert.Contains(outcome.Warnings.Single(), "more POP than PUSH");
    }

    [TestMethod]
    public async Task AnimationsAreChangedAddedAndDeleted_InOneStep()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string before = WadTextDump.Dump(wad);
        IReadOnlyList<MoveableAnimation> animations = (await CreateWads(scope).ReadAnimationsAsync(WadPlace.Destination, s_moveable))!;
        MoveableAnimation walk = animations[1];

        MoveableAnimation changed = walk with
        {
            Frames = [.. walk.Frames.Take(3).Select(static frame => frame with { Rotations = [.. frame.Rotations.Select(static turn => turn + new Vector3(0, 370, 0))] })],
            EndFrame = null,
            FrameRate = 4,
            StateChanges = [new AnimationStateChange(7, 0, 8, 2, 1), new AnimationStateChange(8, 0, 1, 3, 0), new AnimationStateChange(7, 2, 3, 0, 5) { NextLastFrame = 6 }],
            Commands = [new SoundCommand(2, 11) { Surroundings = SoundSurroundings.Water }, new EffectCommand(3, 4) { Foot = EffectFoot.Right }, new MoveCommand(1, -2, 3)]
        };

        WadEditOutcome outcome = scope.CreateEdits("Animator").Apply(
            "Retime", new SetAnimations(s_moveable) { Changed = new Dictionary<int, MoveableAnimation> { [1] = changed }, Added = [walk with { Name = "Copy", NextAnimation = 3 }], Deleted = [0] });

        List<WadAnimation> result = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations;

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        CollectionAssert.AreEqual(new[] { "Walk", "Jump", "Copy" }, result.ConvertAll(static animation => animation.Name));
        Assert.AreEqual((4, 8, 3), (result[0].FrameRate, result[0].EndFrame, result[0].KeyFrames.Count));
        Assert.AreEqual((1, 0, 2), (result[0].NextAnimation, result[1].NextAnimation, result[2].NextAnimation), "The links follow the animations; one to the deleted animation stays.");
        CollectionAssert.AreEqual(new[] { (7, 2), (8, 1) }, result[0].StateChanges.ConvertAll(static change => ((int)change.StateId, change.Dispatches.Count)));
        Assert.AreEqual((1, 1, 1), (result[0].StateChanges[0].Dispatches[0].NextAnimation, result[0].StateChanges[0].Dispatches[0].NextHighFrame, result[0].StateChanges[0].Dispatches[0].NextLowFrame));
        Assert.AreEqual(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 2, Parameter2 = 11, Parameter3 = (short)WadSoundEnvironmentType.Water }, result[0].AnimCommands[0]);
        Assert.AreEqual(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 3, Parameter2 = 4, Parameter3 = (short)WadFootstepFlipeffectCondition.RightFoot }, result[0].AnimCommands[1]);

        float turned = walk.Frames[0].Rotations[0].Y + 370.0f;
        Assert.AreEqual(turned - (MathF.Floor(turned / 360.0f) * 360.0f), result[0].KeyFrames[0].Angles[0].Rotations.Y, 0.001f);

        string after = WadTextDump.Dump(wad);
        Undo(scope);
        Assert.AreEqual(before, WadTextDump.Dump(wad));
        _ = WadHistory.Of(scope.Workspace.Destination!).History.RedoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(after, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public async Task ANewMoveable_IsMadeWithSkinAndAnimations_AndSurvivesTheFile()
    {
        using var scope = new ToolScope { Wads = { Destination = CreateWad(TRVersion.Game.TombEngine) } };
        Wad2 wad = scope.Wads.Destination;
        var corners = new[] { Vector3.Zero, new Vector3(0, 0, 256), new Vector3(256, 0, 0) }.Select(static place => new MeshCorner(place) { Weights = [new BoneWeight(1, 1.0f)] });
        IReadOnlyList<IWadMesh> meshes = await CreateModels(scope).CreateAsync([new ExtensionMesh([.. corners], [new MeshFace(0, 1, 2)]) { Name = "Sail" }]);
        var still = new MoveableFrame(Vector3.Zero, [Vector3.Zero, new Vector3(0, 90, 0)]) { CollisionBox = new WadBox(new Vector3(-10), new Vector3(10)) };

        WadEditOutcome outcome = scope.CreateEdits("Importer").Apply(
            "Import",
            new SetAnimations(s_freeMoveable) { Added = [new MoveableAnimation("Turn", [still, still]) { FrameRate = 5, Commands = [new JumpToFrameCommand(2)], RootMotion = RootMotion.MoveX | RootMotion.TurnY, BlendFrames = 3 }] },
            new SetMoveable(s_freeMoveable) { Bones = [new SkeletonBone("Root", Vector3.Zero) { Mesh = meshes[0] }, new SkeletonBone("Top", new Vector3(0, 100.7f, 0)) { Mesh = meshes[0] }], Skin = meshes[0] });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

        string file = Path.Combine(_folder, "New.wad2");
        Wad2Writer.SaveToFile(wad, file);

        WadMoveable moveable = Wad2Loader.LoadFromFile(file, true).Moveables[new WadMoveableId(40)];

        Assert.AreEqual((2, 5, 3), (moveable.Bones.Count, moveable.Animations[0].EndFrame, moveable.Animations[0].BlendFrameCount));
        Assert.AreEqual(new Vector3(0, 100, 0), moveable.Bones[1].Translation);
        Assert.AreEqual(1, moveable.Skin!.VertexWeights[0].Index[0]);
        Assert.AreEqual(new Vector3(0, 90, 0), moveable.Animations[0].KeyFrames[1].Angles[1].Rotations);
        Assert.AreEqual(WadAnimRootMotionFlags.TranslationX | WadAnimRootMotionFlags.RotationY, moveable.Animations[0].RootMotion.Flags);
        Undo(scope);
        Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(40)));
    }

    [TestMethod]
    public async Task AValueThatTheEditorsDoNotTake_IsRefusedAndNothingIsDone()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        OpenWads wads = CreateWads(scope);
        IWadEdits edits = scope.CreateEdits("Careless");
        IReadOnlyList<SkeletonBone> bones = (await wads.ReadSkeletonAsync(WadPlace.Destination, s_moveable))!;
        MoveableAnimation walk = (await wads.ReadAnimationsAsync(WadPlace.Destination, s_moveable))![1];
        IWadMesh mesh = (await CreateModels(scope).CreateAsync([new ExtensionMesh([], [])]))[0];
        ExtensionPicture picture = (await wads.ReadSpritesAsync(WadPlace.Destination, s_sprites))![0].Picture;
        string before = WadTextDump.Dump(wad);

        wad.Statics[new WadStaticId(5)].Shatter = false;
        before = WadTextDump.Dump(wad);

        (WadChange Change, string Reason)[] wrong =
        [
            (new SetStatic(s_static) { AmbientLight = 256 }, "AmbientLight = 256"),
            (new SetStatic(s_static) { Shatters = true }, "The engine of the wad does not have this: Shatters."),
            (new SetStatic(s_static) { Flags = 40000 }, "Flags = 40000"),
            (new SetStatic(s_static) { Lights = [new StaticLight(Vector3.Zero, -1, 0)] }, "Radius = -1"),
            (new SetStatic(s_static) { Placement = new MeshPlacement { Scale = new Vector3(1, 0, 1) } }, "Scale = "),
            (new SetStatic(s_static) { CollisionBox = new WadBox(Vector3.Zero, new Vector3(float.NaN)) }, "CollisionBox = "),
            (new SetSprites(s_static, []), "is for another kind of object."),
            (new SetSprites(s_sprites, [new SpriteImage(picture) { Edges = new SpriteEdges(0, 0, 40000, 0) }]), "Right = 40000"),
            (new SetMoveable(s_freeMoveable), "a new moveable needs bones."),
            (new SetMoveable(s_moveable) { Bones = [] }, "Bones = 0"),
            (new SetMoveable(s_moveable) { Bones = [bones[0], bones[0]] }, "Origin = 0"),
            (new SetMoveable(s_moveable) { Bones = [bones[0] with { Origin = 4 }] }, "Origin = 4"),
            (new SetMoveable(s_moveable) { Bones = [.. bones, new SkeletonBone("New", Vector3.Zero)] }, "Mesh = New"),
            (new SetMoveable(s_moveable) { Bones = [bones[0] with { Offset = new Vector3(40000, 0, 0) }, .. bones.Skip(1)] }, "Offset = 40000"),
            (new SetMoveable(s_moveable) { Skin = mesh }, "The engine of the wad does not have this: Skin."),
            (new SetAnimations(s_freeMoveable) { Added = [walk] }, "has no object in the slot"),
            (new SetAnimations(s_moveable) { Deleted = [3] }, "The moveable has no animation 3."),
            (new SetAnimations(s_moveable) { Deleted = [1, 1] }, "the animation 1 twice."),
            (Change(walk with { FrameRate = 0 }), "FrameRate = 0"),
            (Change(walk with { EndFrame = -1 }), "EndFrame = -1"),
            (Change(walk with { StartSpeed = float.PositiveInfinity }), "StartSpeed = "),
            (Change(walk with { Frames = [new MoveableFrame(Vector3.Zero, [Vector3.Zero])] }), "Rotations.Count = 1"),
            (Change(walk with { StateChanges = [new AnimationStateChange(1, 0, 40000, 0, 0)] }), "LastFrame = 40000"),
            (Change(walk with { Commands = [new JumpToFrameCommand(1)] }), "Commands = "),
            (Change(walk with { Commands = [new SoundCommand(1, 1) { Surroundings = SoundSurroundings.Quicksand }] }), "Surroundings = Quicksand"),
            (Change(walk with { Commands = [new SoundCommand(-1, 1)] }), "Frame = -1"),
            (Change(walk with { Commands = [new UnknownCommand(20, 0, 0, 0)] }), "Commands = ")
        ];

        foreach ((WadChange change, string reason) in wrong)
        {
            WadEditOutcome outcome = edits.Apply("Wrong", new SetStatic(new WadSlot(WadObjectKind.Static, 6)) { Flags = 9 }, change);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 1), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), $"{change}: {outcome.Reason}");
            StringAssert.Contains(outcome.Reason, reason);
            Assert.AreEqual(before, WadTextDump.Dump(wad), change.ToString());
        }

        Assert.AreEqual(0, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count);

        static SetAnimations Change(MoveableAnimation animation)
            => new(s_moveable) { Changed = new Dictionary<int, MoveableAnimation> { [1] = animation } };
    }

    [TestMethod]
    public async Task OnlyAnotherAreaOfThePictures_IsAChange()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        ExtensionMesh mesh = (await CreateWads(scope).ReadModelAsync(WadPlace.Destination, s_static))!.Parts[0].Mesh;
        ExtensionMesh wide = mesh with { Faces = [.. mesh.Faces.Select(static face => face with { Texture = face.Texture! with { Area = new PictureArea(Vector2.Zero, new Vector2(33, 21)) } })] };

        IReadOnlyList<IWadMesh> made = await CreateModels(scope).CreateAsync([wide]);
        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("Widen", new SetStatic(s_static) { Mesh = made[0], KeepBoxes = true });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsTrue(wad.Statics[new WadStaticId(5)].Mesh.Polys.All(static polygon => polygon.Texture.ParentArea.End == new Vector2(33, 21)));
    }

    [TestMethod]
    public async Task ACommandThatTheMoveableHas_CanBeAddedAgain()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination = CreateWad(TRVersion.Game.TombEngine);
        List<WadAnimation> present = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations;
        var step = new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 3, Parameter2 = 32, Parameter3 = (short)WadFootstepFlipeffectCondition.LeftFoot };

        present[0].AnimCommands.Add(step);

        MoveableAnimation walk = (await CreateWads(scope).ReadAnimationsAsync(WadPlace.Destination, s_moveable))![0];
        WadEditOutcome outcome = scope.CreateEdits("Animator").Apply("Add", new SetAnimations(s_moveable) { Added = [walk] });
        WadAnimation added = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[^1];

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        CollectionAssert.AreEqual(present[0].AnimCommands, added.AnimCommands);
        Assert.AreNotSame(present[0].AnimCommands[^1], added.AnimCommands[^1]);

        WadEditOutcome other = scope.CreateEdits("Animator").Apply(
            "Another", new SetAnimations(s_moveable) { Added = [walk with { Commands = [new EffectCommand(4, 32) { Foot = EffectFoot.Left }] }] });

        Assert.AreEqual(RefusalKind.NotPossible, other.Refusal, "TombEngine has no feet of its own.");
    }

    [TestMethod]
    public void LightingAndLightsInOneEdit_AreAsOneAfterTheOther()
    {
        using ToolScope together = Open(), apart = Open();
        var slot = new WadSlot(WadObjectKind.Static, 6);
        var lights = new SetStatic(slot) { Lights = [new StaticLight(new Vector3(0, 500, 0), 4, 1)], AmbientLight = 40 };
        var lighting = new SetLighting(slot, WadLighting.VertexColors);

        Assert.AreEqual(OutcomeKind.Done, together.CreateEdits("Lamp").Apply("Light", lights, lighting).Kind);

        foreach (WadChange change in new WadChange[] { lighting, lights })
            Assert.AreEqual(OutcomeKind.Done, apart.CreateEdits("Lamp").Apply("Light", change).Kind);

        CollectionAssert.AreEqual(WadBytes.Save(apart.Wads.Destination), WadBytes.Save(together.Wads.Destination));
    }

    [TestMethod]
    public void WhileAnEditorIsOpen_NoObjectChanges()
    {
        using ToolScope scope = Open();

        using (EditorSession session = scope.OpenEditor(new WadMoveableId(WadFixture.RichMoveableId)))
        {
            WadEditOutcome outcome = scope.CreateEdits("Animator").Apply("Delete", new SetAnimations(s_moveable) { Deleted = [0] });

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Busy), (outcome.Kind, outcome.Refusal));
        }

        Assert.AreEqual(OutcomeKind.Done, scope.CreateEdits("Animator").Apply("Delete", new SetAnimations(s_moveable) { Deleted = [0] }).Kind);
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static Wad2 CreateWad(TRVersion.Game version)
    {
        Wad2 wad = WadFixture.Create();
        wad.GameVersion = version;

        return wad;
    }

    private static OpenWads CreateWads(ToolScope scope)
        => ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());

    private static WadModels CreateModels(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadModels>(scope.Services);

    private static Dictionary<int, MoveableAnimation> Number(IReadOnlyList<MoveableAnimation> animations)
        => animations.Select(static (animation, number) => (animation, number)).ToDictionary(static item => item.number, static item => item.animation);

    private static void Undo(ToolScope scope)
        => _ = WadHistory.Of(scope.Workspace.Destination!).History.UndoAsync().AsTask().GetAwaiter().GetResult();
}
