using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.GeometryIO;
using TombLib.Utils;
using TombLib.Wad;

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

    private static void Verify(string name, ToolScope scope)
        => Golden.AssertMatches(name, WadTextDump.Dump(scope.Destination));

    [TestMethod]
    public void Fixture()
    {
        using var scope = Begin();
        Verify(nameof(Fixture), scope);
    }

    [TestMethod]
    public void Delete_Moveable()
    {
        // WadActions.DeleteObjects asks for a confirmation first and then calls Wad2.Remove for each id.
        using var scope = Begin();
        scope.Destination.Remove(Mov(37));
        Verify(nameof(Delete_Moveable), scope);
    }

    [TestMethod]
    public void Delete_OneOfEveryKind()
    {
        using var scope = Begin();

        foreach (var id in Ids(Mov(39), Sta(6), Spr(WadFixture.SpriteSequenceId)))
            scope.Destination.Remove(id);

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
        moveable.Bones.Add(new WadBone { Name = "Root", Mesh = WadActions.CreateFakeMesh("Root") });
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
        using var scope = Begin();
        var wad = scope.Destination;
        wad.Add(Mov(70), wad.Moveables[Mov(35)]);
        wad.Add(Sta(71), wad.Statics[Sta(5)]);
        wad.Add(Spr(72), wad.SpriteSequences[Spr(WadFixture.SpriteSequenceId)]);

        // The clone is independent of the original.
        wad.Moveables[Mov(70)].Animations[0].Name = "Changed";
        Assert.AreEqual("Stand", wad.Moveables[Mov(35)].Animations[0].Name);

        Verify(nameof(Add_CloneUnderANewId_WithinTheSameWad), scope);
    }

    [TestMethod]
    public void CopyObject_BetweenWads_NoCollision()
    {
        using var scope = Begin(withSource: true);
        var ids = Ids(Mov(WadFixture.SourceMoveableId), Sta(WadFixture.SourceStaticId), Spr(WadFixture.SourceSpriteSequenceId));

        var result = WadActions.CopyObject(scope.Tool, null!, ids, alwaysChooseId: false);

        Assert.IsNotNull(result);
        CollectionAssert.AreEqual(ids, result);
        Assert.IsTrue(scope.Messages.Contains("Info: Objects successfully copied."), string.Join("|", scope.Messages));
        Verify(nameof(CopyObject_BetweenWads_NoCollision), scope);
    }

    [TestMethod]
    public void CopyObject_BetweenWads_WithAutoConsolidate()
    {
        using var scope = Begin(withSource: true);
        scope.Tool.Configuration.Tool_AutoConsolidateTexturesOnCopy = true;
        var ids = Ids(Mov(WadFixture.SourceMoveableId), Sta(WadFixture.SourceStaticId));

        WadActions.CopyObject(scope.Tool, null!, ids, alwaysChooseId: false);

        Verify(nameof(CopyObject_BetweenWads_WithAutoConsolidate), scope);
    }

    [TestMethod]
    public void CopyObject_LeavesTheSourceUntouched()
    {
        using var scope = Begin(withSource: true);
        string before = WadTextDump.Dump(scope.Source);

        WadActions.CopyObject(scope.Tool, null!, Ids(Mov(WadFixture.SourceMoveableId), Sta(WadFixture.SourceStaticId)), alwaysChooseId: false);

        Assert.AreEqual(before, WadTextDump.Dump(scope.Source));
    }

    [TestMethod]
    public void ConvertLighting_ToVertexColors()
    {
        using var scope = Begin();
        WadActions.ConvertSelectedObjectLighting(scope.Tool, null!, Ids(Mov(35), Sta(6)), WadMeshLightingType.VertexColors);
        Verify(nameof(ConvertLighting_ToVertexColors), scope);
    }

    [TestMethod]
    public void ConvertLighting_ToNormals()
    {
        using var scope = Begin();
        WadActions.ConvertSelectedObjectLighting(scope.Tool, null!, Ids(Sta(5), Mov(39), Mov(37)), WadMeshLightingType.Normals);
        Verify(nameof(ConvertLighting_ToNormals), scope);
    }

    [TestMethod]
    public void ConvertUvMapping_ToUvMapped()
    {
        using var scope = Begin();
        WadActions.ConvertSelectedObjectUVMapping(scope.Tool, null!, Ids(Mov(35), Sta(5)), uvMapped: true);
        Verify(nameof(ConvertUvMapping_ToUvMapped), scope);
    }

    [TestMethod]
    public void ConvertUvMapping_ToTiled()
    {
        using var scope = Begin();
        WadActions.ConvertSelectedObjectUVMapping(scope.Tool, null!, Ids(Mov(35), Mov(39), Sta(5)), uvMapped: false);
        Verify(nameof(ConvertUvMapping_ToTiled), scope);
    }

    [TestMethod]
    public void ConsolidateTextures_SelectedObjects()
    {
        using var scope = Begin();
        WadActions.ConsolidateSelectedObjectTextures(scope.Tool, null!, Ids(Mov(35), Mov(37), Sta(5)));
        Verify(nameof(ConsolidateTextures_SelectedObjects), scope);
    }

    [TestMethod]
    public void ConsolidateTextures_WithNothingSelectedChangesNothing()
    {
        using var scope = Begin();
        string before = WadTextDump.Dump(scope.Destination);

        WadActions.ConsolidateSelectedObjectTextures(scope.Tool, null!, Ids());

        Assert.AreEqual(before, WadTextDump.Dump(scope.Destination));
    }

    [TestMethod]
    public void AnimationEditor_OpenAndSaveWithoutAnEdit()
    {
        // The animation editor keeps the key frames as radians in its own animation and writes them back as degrees on save.
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Destination, Mov(35));

        Assert.IsTrue(editor.SaveChanges(null));

        Verify(nameof(AnimationEditor_OpenAndSaveWithoutAnEdit), scope);
    }

    [TestMethod]
    public void AnimationEditor_TransformOneFrame()
    {
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Destination, Mov(35));
        editor.CurrentAnim = editor.Animations[1];
        editor.CurrentFrameIndex = 2;
        editor.Selection = new VectorInt2(-1, -1);
        editor.TransformMode = AnimTransformMode.Simple;

        editor.UpdateTransform(1, new Vector3(0.5f, 0.25f, 0.125f), new Vector3(10, -20, 30));
        editor.SaveChanges(null);

        Verify(nameof(AnimationEditor_TransformOneFrame), scope);
    }

    [TestMethod]
    public void AnimationEditor_TransformSelectionSmooth()
    {
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Destination, Mov(35));
        editor.CurrentAnim = editor.Animations[1];
        editor.CurrentFrameIndex = 3;
        editor.Selection = new VectorInt2(1, 4);
        editor.TransformMode = AnimTransformMode.Smooth;

        editor.UpdateTransform(2, new Vector3(-0.4f, 0.2f, 0.3f), new Vector3(5, 6, 7));
        editor.SaveChanges(null);

        Verify(nameof(AnimationEditor_TransformSelectionSmooth), scope);
    }

    [TestMethod]
    public void AnimationXml_ExportAndImport()
    {
        using var scope = Begin();
        var moveable = scope.Destination.Moveables[Mov(35)];
        string path = Path.Combine(Path.GetTempPath(), "WadToolCharacterization-" + Guid.NewGuid().ToString("N") + ".anim");

        try
        {
            Assert.IsTrue(WadActions.ExportAnimationToXml(moveable, moveable.Animations[1], path));

            string xml = File.ReadAllText(path);
            var imported = WadActions.ImportAnimationFromXml(scope.Tool, path);

            Assert.IsNotNull(imported);
            Golden.AssertMatches(nameof(AnimationXml_ExportAndImport),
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

        var converted = WadActions.ConvertWad2ToTombEngine(scope.Tool, null!, scope.Destination);

        Golden.AssertMatches(nameof(ConvertToTombEngine), WadTextDump.Dump(converted));
    }

    [TestMethod]
    public void ImportMesh_ObjFileAsStatic()
    {
        // The import step of WadActions.ImportModelAsStaticMesh and ImportMesh, without the file picker and the settings dialog.
        using var scope = Begin();
        string path = Path.Combine(Path.GetTempPath(), "WadToolCharacterization-" + Guid.NewGuid().ToString("N") + ".obj");

        File.WriteAllText(path,
            "o ImportedQuads\nv 0 0 0\nv 256 0 0\nv 256 256 0\nv 0 256 0\nv 0 0 256\nv 256 0 256\n" +
            "f 1 2 3 4\nf 1 2 6 5\nf 2 3 6\n");

        try
        {
            var settings = new IOGeometrySettings { ProcessUntexturedGeometry = true };
            // The real operations pass MeshTexInfosUnique.FirstOrDefault() as the texture of untextured faces. That list comes from
            // WadMesh.TextureAreas, which collects with AsParallel() and so has no stable order. A fixed texture area keeps the case stable.
            var placeholder = scope.Destination.Moveables[Mov(35)].Bones[0].Mesh.Polys[0].Texture;
            var mesh = WadMesh.ImportFromExternalModel(path, settings, placeholder);
            Assert.IsNotNull(mesh);

            var @static = new WadStatic(scope.Destination.GetFirstFreeStaticMesh()) { Mesh = mesh };
            @static.VisibilityBox = @static.Mesh.BoundingBox;
            @static.CollisionBox = @static.Mesh.BoundingBox;
            scope.Destination.Statics.Add(@static.Id, @static);

            Verify(nameof(ImportMesh_ObjFileAsStatic), scope);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
