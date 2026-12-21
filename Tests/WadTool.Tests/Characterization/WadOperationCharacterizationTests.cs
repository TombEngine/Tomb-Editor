using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Notifications;
using WadTool.Operations;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Locks in what the main non-interactive wad operations of WadTool do to wad data. Every case starts from a fresh fixture
/// (<see cref="WadFixture"/>), runs one operation and compares <see cref="WadTextDump"/> with a golden in Goldens\. The operations that
/// need a dialog or a file picker are on the list of <see cref="WadActionsCoverageTests"/>, with the reason.
/// </summary>
[TestClass]
public class WadOperationCharacterizationTests
{
    private static List<IWadObjectId> Ids(params IWadObjectId[] ids) => [.. ids];

    private static WadMoveableId Mov(uint id) => new(id);

    private static WadStaticId Sta(uint id) => new(id);

    private static WadSpriteSequenceId Spr(uint id) => new(id);

    /// <summary>Starts a case: a fresh fixture is the destination wad.</summary>
    private static ToolScope Begin(bool withSource = false)
    {
        var scope = new ToolScope { Destination = WadFixture.Create() };

        if (withSource)
            scope.Source = WadFixture.CreateSource();

        return scope;
    }

    private static void Verify(string name, ToolScope scope, WadTextDump.DumpOptions? options = null)
        => WadGoldens.Verify(name, WadTextDump.Dump(scope.Destination, options));

    /// <summary>The options that print the key frames of the second animation of the rich moveable one by one.</summary>
    private static WadTextDump.DumpOptions PlainWalk()
    {
        var options = new WadTextDump.DumpOptions();
        options.PlainKeyFrames.Add((WadFixture.RichMoveableId, 1));
        return options;
    }

    [TestMethod]
    public void Fixture()
    {
        using var scope = Begin();
        Verify(nameof(Fixture), scope);
    }

    [TestMethod]
    public void Delete_Moveable()
    {
        // The delete command asks for a confirmation first and then runs the core of the removal (WadToolShell.RemoveObjects), which calls Wad2.Remove for each id.
        using var scope = Begin();
        WadObjectOperations.RemoveObjects(scope.Destination, [Mov(37)]);
        Verify(nameof(Delete_Moveable), scope);
    }

    [TestMethod]
    public void Delete_OneOfEveryKind()
    {
        using var scope = Begin();

        WadObjectOperations.RemoveObjects(scope.Destination, Ids(Mov(39), Sta(6), Spr(WadFixture.SpriteSequenceId)));

        Verify(nameof(Delete_OneOfEveryKind), scope);
    }

    [TestMethod]
    public void ChangeSlot_Moveable()
    {
        // WadActions.ChangeSlot asks for the slot and then calls Wad2.AssignNewId.
        using var scope = Begin();
        scope.Destination.AssignNewId(Mov(35), Mov(50));
        Verify(nameof(ChangeSlot_Moveable), scope);
    }

    [TestMethod]
    public void ChangeSlot_Static()
    {
        using var scope = Begin();
        scope.Destination.AssignNewId(Sta(5), Sta(15));
        Verify(nameof(ChangeSlot_Static), scope);
    }

    [TestMethod]
    public void ChangeSlot_SpriteSequence()
    {
        using var scope = Begin();
        scope.Destination.AssignNewId(Spr(WadFixture.SpriteSequenceId), Spr(20));
        Verify(nameof(ChangeSlot_SpriteSequence), scope);
    }

    [TestMethod]
    public void ChangeSlot_ToAnOccupiedSlotThrowsAndChangesNothing()
    {
        using var scope = Begin();
        string before = WadTextDump.Dump(scope.Destination);

        Assert.ThrowsException<ArgumentException>(() => scope.Destination.AssignNewId(Mov(35), Mov(37)));
        Assert.ThrowsException<KeyNotFoundException>(() => scope.Destination.AssignNewId(Mov(99), Mov(98)));

        Assert.AreEqual(before, WadTextDump.Dump(scope.Destination));
    }

    [TestMethod]
    public void CreateObject_Moveable()
    {
        // WadActions.CreateObject asks for the slot; then it gives a new moveable a "Root" bone with a fake cube mesh and adds it.
        using var scope = Begin();
        var moveable = new WadMoveable(new WadMoveableId());
        moveable.Bones.Add(new WadBone { Name = "Root", Mesh = WadPlaceholderMesh.Create("Root") });
        scope.Destination.Add(Mov(60), moveable);
        Verify(nameof(CreateObject_Moveable), scope);
    }

    [TestMethod]
    public void CreateObject_StaticAndSpriteSequence()
    {
        using var scope = Begin();
        scope.Destination.Add(Sta(61), new WadStatic(new WadStaticId()));
        scope.Destination.Add(Spr(62), new WadSpriteSequence(new WadSpriteSequenceId()));
        Verify(nameof(CreateObject_StaticAndSpriteSequence), scope);
    }

    [TestMethod]
    public void Add_CloneUnderANewId_WithinTheSameWad()
    {
        // The last step of WadActions.CopyObject, with the destination being the source: the object is cloned under the new id.
        // Wad2.Add stores the clone with the new Id and never changes the object that it is given, so the original keeps its key
        // and its Id (this was a bug: the original got the new Id and then disagreed with its key).
        using var scope = Begin();
        var wad = scope.Destination;
        wad.Add(Mov(70), wad.Moveables[Mov(35)]);
        wad.Add(Sta(71), wad.Statics[Sta(5)]);
        wad.Add(Spr(72), wad.SpriteSequences[Spr(WadFixture.SpriteSequenceId)]);

        // The clone is independent of the original: no shared moveable, bone, mesh or animation instance.
        var original = wad.Moveables[Mov(35)];
        var clone = wad.Moveables[Mov(70)];
        Assert.AreNotSame(original, clone);
        Assert.AreEqual(original.Bones.Count, clone.Bones.Count);

        for (int i = 0; i < original.Bones.Count; i++)
        {
            Assert.AreNotSame(original.Bones[i], clone.Bones[i]);
            Assert.AreNotSame(original.Bones[i].Mesh, clone.Bones[i].Mesh);
        }

        Assert.AreNotSame(original.Skin, clone.Skin);
        Assert.AreNotSame(original.Animations[0], clone.Animations[0]);
        Assert.AreNotSame(wad.Statics[Sta(5)].Mesh, wad.Statics[Sta(71)].Mesh);

        // The original keeps its key and its Id, the clone carries the new Id.
        Assert.AreEqual(Mov(35), original.Id);
        Assert.AreEqual(Mov(70), clone.Id);
        Assert.AreEqual(Sta(5), wad.Statics[Sta(5)].Id);
        Assert.AreEqual(Sta(71), wad.Statics[Sta(71)].Id);
        Assert.AreEqual(Spr(WadFixture.SpriteSequenceId), wad.SpriteSequences[Spr(WadFixture.SpriteSequenceId)].Id);
        Assert.AreEqual(Spr(72), wad.SpriteSequences[Spr(72)].Id);

        clone.Animations[0].Name = "Changed";
        Assert.AreEqual("Stand", original.Animations[0].Name);

        Verify(nameof(Add_CloneUnderANewId_WithinTheSameWad), scope);
    }

    [TestMethod]
    public void Add_FromAnotherWad_LeavesTheGivenObjectAlone()
    {
        using var scope = Begin(withSource: true);
        var given = scope.Source.Moveables[Mov(WadFixture.SourceMoveableId)];
        var givenStatic = scope.Source.Statics[Sta(WadFixture.SourceStaticId)];

        scope.Destination.Add(Mov(80), given);
        scope.Destination.Add(Sta(81), givenStatic);

        Assert.AreEqual(Mov(WadFixture.SourceMoveableId), given.Id);
        Assert.AreEqual(Sta(WadFixture.SourceStaticId), givenStatic.Id);
        Assert.AreEqual(Mov(80), scope.Destination.Moveables[Mov(80)].Id);
        Assert.AreEqual(Sta(81), scope.Destination.Statics[Sta(81)].Id);
        Assert.AreSame(given, scope.Source.Moveables[Mov(WadFixture.SourceMoveableId)]);
    }

    [TestMethod]
    public void AssignNewId_StoresTheObjectUnderItsNewKeyAndId()
    {
        using var scope = Begin();

        scope.Destination.AssignNewId(Mov(35), Mov(50));
        scope.Destination.AssignNewId(Spr(WadFixture.SpriteSequenceId), Spr(20));

        Assert.AreEqual(Mov(50), scope.Destination.Moveables[Mov(50)].Id);
        Assert.AreEqual(Spr(20), scope.Destination.SpriteSequences[Spr(20)].Id);
        Assert.IsFalse(scope.Destination.Moveables.ContainsKey(Mov(35)));
        Assert.IsFalse(scope.Destination.SpriteSequences.ContainsKey(Spr(WadFixture.SpriteSequenceId)));
    }

    [TestMethod]
    public void CopyObject_BetweenWads_NoCollision()
    {
        using var scope = Begin(withSource: true);
        var ids = Ids(Mov(WadFixture.SourceMoveableId), Sta(WadFixture.SourceStaticId), Spr(WadFixture.SourceSpriteSequenceId));

        var result = WadActions.CopyObject(scope.Tool, scope.Configuration, scope.Notifications, ids, alwaysChooseId: false, dialogs: new TestWadToolDialogs(), beforeChange: static () => { });

        Assert.IsNotNull(result);
        CollectionAssert.AreEqual(ids, result);
        Assert.IsTrue(scope.Messages.Contains("Info: Objects successfully copied."), string.Join("|", scope.Messages));
        Verify(nameof(CopyObject_BetweenWads_NoCollision), scope);
    }

    [TestMethod]
    public void CopyObject_BetweenWads_WithAutoConsolidate()
    {
        using var scope = Begin(withSource: true);
        scope.Configuration.Tool_AutoConsolidateTexturesOnCopy = true;
        var ids = Ids(Mov(WadFixture.SourceMoveableId), Sta(WadFixture.SourceStaticId));

        WadActions.CopyObject(scope.Tool, scope.Configuration, scope.Notifications, ids, alwaysChooseId: false, dialogs: new TestWadToolDialogs(), beforeChange: static () => { });

        Verify(nameof(CopyObject_BetweenWads_WithAutoConsolidate), scope);
    }

    [TestMethod]
    public void CopyObject_LeavesTheSourceUntouched()
    {
        using var scope = Begin(withSource: true);
        string before = WadTextDump.Dump(scope.Source);

        WadActions.CopyObject(scope.Tool, scope.Configuration, scope.Notifications, Ids(Mov(WadFixture.SourceMoveableId), Sta(WadFixture.SourceStaticId)), alwaysChooseId: false, dialogs: new TestWadToolDialogs(), beforeChange: static () => { });

        Assert.AreEqual(before, WadTextDump.Dump(scope.Source));
    }

    [TestMethod]
    public void ConvertLighting_ToVertexColors()
    {
        using var scope = Begin();
        scope.Shell.ConvertLighting(Ids(Mov(35), Sta(6)), WadMeshLightingType.VertexColors);
        Verify(nameof(ConvertLighting_ToVertexColors), scope);
    }

    [TestMethod]
    public void ConvertLighting_ToNormals()
    {
        using var scope = Begin();
        scope.Shell.ConvertLighting(Ids(Sta(5), Mov(39), Mov(37)), WadMeshLightingType.Normals);
        Verify(nameof(ConvertLighting_ToNormals), scope);
    }

    [TestMethod]
    public void ConvertUvMapping_ToUvMapped()
    {
        using var scope = Begin();
        scope.Shell.ConvertUvMapping(Ids(Mov(35), Sta(5)), uvMapped: true);
        Verify(nameof(ConvertUvMapping_ToUvMapped), scope);
    }

    [TestMethod]
    public void ConvertUvMapping_ToTiled()
    {
        using var scope = Begin();
        scope.Shell.ConvertUvMapping(Ids(Mov(35), Mov(39), Sta(5)), uvMapped: false);
        Verify(nameof(ConvertUvMapping_ToTiled), scope);
    }

    [TestMethod]
    public void ConsolidateTextures_SelectedObjects()
    {
        using var scope = Begin();
        scope.Shell.ConsolidateTextures(Ids(Mov(35), Mov(37), Sta(5)));
        Verify(nameof(ConsolidateTextures_SelectedObjects), scope);
    }

    [TestMethod]
    public void ConsolidateTextures_WithNothingSelectedChangesNothing()
    {
        using var scope = Begin();
        string before = WadTextDump.Dump(scope.Destination);
        int changes = scope.DestinationChanges;

        Assert.AreEqual(0, scope.Shell.ConsolidateTextures(Ids()), "Nothing was packed.");

        Assert.AreEqual(before, WadTextDump.Dump(scope.Destination));
        Assert.AreEqual(changes, scope.DestinationChanges, "The wad is not reported as changed.");
    }

    [TestMethod]
    public void AnimationEditor_OpenAndSaveWithoutAnEdit()
    {
        // The animation editor keeps the key frames as radians in its own animation and writes them back as degrees on save.
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Configuration, scope.Notifications, scope.Destination, Mov(35));

        Assert.IsTrue(editor.SaveChanges(null));

        Verify(nameof(AnimationEditor_OpenAndSaveWithoutAnEdit), scope);
    }

    [TestMethod]
    public void AnimationEditor_TransformOneFrame()
    {
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Configuration, scope.Notifications, scope.Destination, Mov(35));
        editor.CurrentAnim = editor.Animations[1];
        editor.CurrentFrameIndex = 2;
        editor.Selection = new VectorInt2(-1, -1);
        editor.TransformMode = AnimTransformMode.Simple;

        editor.UpdateTransform(1, new Vector3(0.5f, 0.25f, 0.125f), new Vector3(10, -20, 30));
        editor.SaveChanges(null);

        Verify(nameof(AnimationEditor_TransformOneFrame), scope, PlainWalk());
    }

    [TestMethod]
    public void AnimationEditor_TransformSelectionSmooth()
    {
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Configuration, scope.Notifications, scope.Destination, Mov(35));
        editor.CurrentAnim = editor.Animations[1];
        editor.CurrentFrameIndex = 3;
        editor.Selection = new VectorInt2(1, 4);
        editor.TransformMode = AnimTransformMode.Smooth;

        editor.UpdateTransform(2, new Vector3(-0.4f, 0.2f, 0.3f), new Vector3(5, 6, 7));
        editor.SaveChanges(null);

        Verify(nameof(AnimationEditor_TransformSelectionSmooth), scope, PlainWalk());
    }

    [TestMethod]
    public void AnimationXml_ExportAndImport()
    {
        using var scope = Begin();
        var moveable = scope.Destination.Moveables[Mov(35)];
        string path = Path.Combine(Path.GetTempPath(), "WadToolCharacterization-" + Guid.NewGuid().ToString("N") + ".anim");

        try
        {
            Assert.IsTrue(WadAnimationFiles.WriteXml(moveable.Animations[1], path));

            string xml = File.ReadAllText(path);
            var imported = WadActions.ImportAnimationFromXml(scope.Notifications, path);

            Assert.IsNotNull(imported);
            WadGoldens.Verify(nameof(AnimationXml_ExportAndImport),
                "-- exported xml --\n" + xml.Replace("\r\n", "\n") + "\n-- imported animation --\n" + WadTextDump.DumpAnimation(imported)
                + "\n-- original animation --\n" + WadTextDump.DumpAnimation(moveable.Animations[1]));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ConvertToTombEngine()
    {
        using var scope = Begin();

        var converted = WadEngineConversion.ToTombEngine(scope.Destination, TombEngineConverter.ReferenceWadPath);

        WadGoldens.Verify(nameof(ConvertToTombEngine), WadTextDump.Dump(converted));
    }

    [TestMethod]
    public void TextureAreas_KeepTheOrderOfThePolygons()
    {
        // The placeholder of the mesh import is the first area of MeshTexInfosUnique, so the order of WadMesh.TextureAreas matters.
        // It is a sequential query, so the order holds by construction; this case pins that down for any later change, for example
        // back to a parallel query, which a mesh with many distinct areas would shuffle.
        var texture = WadFixture.GradientTexture(256, 256);
        var mesh = new WadMesh();

        for (int i = 0; i < 4000; i++)
        {
            bool quad = i % 3 != 0;
            var area = new TextureArea
            {
                Texture = texture,
                TexCoord0 = new Vector2(i % 200, i / 200),
                TexCoord1 = new Vector2(i % 200 + 16, i / 200),
                TexCoord2 = new Vector2(i % 200 + 16, i / 200 + 16),
                TexCoord3 = quad ? new Vector2(i % 200, i / 200 + 16) : new Vector2(i % 200 + 16, i / 200 + 16)
            };

            mesh.Polys.Add(new WadPolygon { Shape = quad ? WadPolygonShape.Quad : WadPolygonShape.Triangle, Texture = area });
        }

        var expected = mesh.Polys.Select(p => p.Texture.GetCanonicalTexture(p.IsTriangle)).Distinct().ToList();
        Assert.IsTrue(expected.Count > 1000);

        for (int run = 0; run < 20; run++)
            CollectionAssert.AreEqual(expected, mesh.TextureAreas, "run " + run);
    }

    [TestMethod]
    public void MeshImport_PicksTheSamePlaceholderTextureEveryTime()
    {
        // The placeholder is the first area of the first polygon of the first mesh of the wad, every time.
        using var scope = Begin();
        var firstPolygon = scope.Destination.Moveables.Values.First().Meshes.First().Polys[0];
        var expected = firstPolygon.Texture.GetCanonicalTexture(firstPolygon.IsTriangle);

        Assert.AreEqual(expected, scope.Destination.MeshTexInfosUnique.FirstOrDefault());

        for (int run = 0; run < 20; run++)
            Assert.AreEqual(expected, scope.Destination.MeshTexInfosUnique.FirstOrDefault(), "run " + run);
    }

    [TestMethod]
    public void ImportMesh_ObjFileAsStatic()
    {
        // The static that a 3D file becomes through WadContentService.ImportStatic, the core of the static.import command: the import step of
        // WadActions.ImportMesh (WadMesh.ImportFromExternalModel with the untextured faces kept), the first free slot and boxes at the bounds of the mesh.
        // The preset keeps the scale of the file (1), so the case reads the same file as the import step at the default settings of the dialog: the
        // faces are untextured, so the V flip of the preset changes nothing.
        using var scope = Begin();
        string path = Path.Combine(Path.GetTempPath(), "WadToolCharacterization-" + Guid.NewGuid().ToString("N") + ".obj");

        File.WriteAllText(path,
            "o ImportedQuads\nv 0 0 0\nv 256 0 0\nv 256 256 0\nv 0 256 0\nv 0 0 256\nv 256 0 256\n" +
            "f 1 2 3 4\nf 1 2 6 5\nf 2 3 6\n");

        try
        {
            var expectedId = scope.Destination.GetFirstFreeStaticMesh();
            var id = scope.Content.ImportStatic(path, slot: null, preset: "Metasequoia MQO unscaled");

            Assert.AreEqual(expectedId, id, "The static takes the first free slot.");
            Verify(nameof(ImportMesh_ObjFileAsStatic), scope);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ConvertToTombEngine_SourceWadAfterwards()
    {
        // ConvertWad2ToTombEngine adds the sprite sequences of the source wad under their Tomb Engine slot. Wad2.Add stores a clone
        // with the new Id and leaves the object of the source wad alone, so each source object still agrees with its key.
        using var scope = Begin();

        var target = WadEngineConversion.ToTombEngine(scope.Destination, TombEngineConverter.ReferenceWadPath);

        foreach (var sequence in scope.Destination.SpriteSequences)
            Assert.AreEqual(sequence.Key, sequence.Value.Id);

        foreach (var sequence in target.SpriteSequences)
            Assert.AreEqual(sequence.Key, sequence.Value.Id);

        Assert.IsTrue(target.SpriteSequences.Count > 0);

        Verify(nameof(ConvertToTombEngine_SourceWadAfterwards), scope);
    }

    [TestMethod]
    public void AnimationEditor_TransformSelectionWithAQuaternion()
    {
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Configuration, scope.Notifications, scope.Destination, Mov(35));
        editor.CurrentAnim = editor.Animations[1];
        editor.CurrentFrameIndex = 1;
        editor.Selection = new VectorInt2(0, 2);
        editor.TransformMode = AnimTransformMode.Linear;

        editor.UpdateTransform(0, Quaternion.CreateFromYawPitchRoll(0.3f, -0.2f, 0.1f), new Vector3(-4, 8, -12));
        editor.SaveChanges(null);

        Verify(nameof(AnimationEditor_TransformSelectionWithAQuaternion), scope, PlainWalk());
    }

    [TestMethod]
    public void AnimationEditor_FrameCountsAndIntegrityCheck()
    {
        using var scope = Begin();
        var editorNotifications = new NotificationService();
        var editorMessages = new List<string>();
        editorNotifications.Posted += notification => editorMessages.Add(notification.Type + ": " + notification.Text);
        var editor = new AnimationEditor(scope.Tool, scope.Configuration, editorNotifications, scope.Destination, Mov(35));

        // Frame rate times (key frames - 1) plus one: Stand has 4 key frames at rate 2, Walk 6 at rate 1, Jump 3 at rate 3.
        Assert.AreEqual(7, editor.GetRealNumberOfFrames(0));
        Assert.AreEqual(6, editor.GetRealNumberOfFrames(1));
        Assert.AreEqual(7, editor.GetRealNumberOfFrames(2));
        Assert.AreEqual(-1, editor.GetRealNumberOfFrames(3));
        Assert.AreEqual(0, editor.GetRealNumberOfFrames());

        editor.CurrentAnim = editor.Animations[0];
        Assert.AreEqual(7, editor.GetRealNumberOfFrames());
        Assert.AreEqual(6, editor.GetRealFrameNumber(3));
        Assert.AreEqual(3, editor.GetRealFrameNumber(1, 2));

        Assert.IsTrue(editor.CheckAnimationIntegrity(editor.Animations[1].WadAnimation));
        Assert.IsTrue(editor.CheckAnimationIntegrity(null!));

        var broken = editor.Animations[1].WadAnimation.Clone();
        broken.NextAnimation = 9;
        Assert.IsFalse(editor.CheckAnimationIntegrity(broken));
        CollectionAssert.AreEqual(new[] { "Warning: Next animation field refers to non-existent animation." }, editorMessages, "The window of the editor shows what its checks find.");
        Assert.AreEqual(0, scope.Messages.Count, "The main window shows nothing of an editor.");
    }

    [TestMethod]
    public void AnimationEditor_ReplaceAnimCommands()
    {
        // Every command that matches the old one, frames not considered, is replaced by its own clone of the new one, and a
        // frame-based command keeps its frame, as in the Replace anim commands dialog. This was a bug: the clone was assigned to the
        // local variable of a lambda, so nothing was replaced. The animations that change are pushed to undo and reported.
        using var scope = Begin();
        var changeEvents = new List<WadToolClass.AnimationEditorAnimationChangedEvent>();

        scope.Tool.EditorEventRaised += editorEvent =>
        {
            if (editorEvent is WadToolClass.AnimationEditorAnimationChangedEvent changed)
                changeEvents.Add(changed);
        };

        var editor = new AnimationEditor(scope.Tool, scope.Configuration, scope.Notifications, scope.Destination, Mov(35));
        var commands = editor.Animations[1].WadAnimation.AnimCommands;
        var oldCommand = commands[1];
        var newCommand = new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 9, Parameter2 = 8, Parameter3 = 2 };

        // A command of another animation that matches the old one on another frame is replaced too.
        var twin = oldCommand.Clone();
        twin.Parameter1 = 7;
        var otherCommands = editor.Animations[2].WadAnimation.AnimCommands;
        otherCommands.Add(twin);

        var commandsBefore = commands.ToList();
        var otherCommandsBefore = otherCommands.ToList();

        int replaced = editor.ReplaceAnimCommands(oldCommand, newCommand);

        Assert.AreEqual(2, replaced);
        Assert.AreEqual(4, commands.Count);
        Assert.AreEqual(2, otherCommands.Count);

        // Only the matching commands changed; each other command is still the same instance.
        Assert.AreSame(commandsBefore[0], commands[0]);
        Assert.AreSame(commandsBefore[2], commands[2]);
        Assert.AreSame(commandsBefore[3], commands[3]);
        Assert.AreSame(otherCommandsBefore[0], otherCommands[0]);

        // The replacements are clones of the new command that keep the frame of the replaced one.
        Assert.AreNotSame(oldCommand, commands[1]);
        Assert.AreNotSame(newCommand, commands[1]);
        Assert.AreNotSame(newCommand, otherCommands[1]);
        Assert.AreNotSame(commands[1], otherCommands[1]);
        Assert.AreEqual(WadAnimCommandType.PlaySound, commands[1].Type);
        Assert.AreEqual(3, commands[1].Parameter1);
        Assert.AreEqual(8, commands[1].Parameter2);
        Assert.AreEqual(2, commands[1].Parameter3);
        Assert.AreEqual(7, otherCommands[1].Parameter1);
        Assert.AreEqual(8, otherCommands[1].Parameter2);
        Assert.AreEqual(2, otherCommands[1].Parameter3);

        // The editor was told about both animations, and the change can be undone.
        CollectionAssert.AreEqual(new[] { editor.Animations[1], editor.Animations[2] }, changeEvents.Select(e => e.Animation).ToList());
        Assert.IsTrue(changeEvents.All(e => !e.Focus));
        Assert.IsTrue(scope.Tool.UndoManager.UndoPossible);

        // Saving hands the replaced commands to the moveable of the wad.
        editor.SaveChanges(null);

        Verify(nameof(AnimationEditor_ReplaceAnimCommands), scope);

        scope.Tool.UndoManager.Undo();
        Assert.AreEqual(5, editor.Animations[1].WadAnimation.AnimCommands[1].Parameter2);
        Assert.AreEqual(3, editor.Animations[1].WadAnimation.AnimCommands[1].Parameter1);
        Assert.AreEqual(7, editor.Animations[2].WadAnimation.AnimCommands[1].Parameter1);
        Assert.AreEqual(5, editor.Animations[2].WadAnimation.AnimCommands[1].Parameter2);
    }
}
