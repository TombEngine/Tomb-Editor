using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.Commands.LevelFiles;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Texturing;
using TombLib;
using TombLib.Extensions;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An object, a room or a part that shows a name or a file from elsewhere in the level is named as changed when the name or the file is another one.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelChangesTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFiles()
    {
        _folder = Directory.CreateTempSubdirectory("levelchanges").FullName;

        foreach (string folder in new[] { "One", "Two" })
        {
            Directory.CreateDirectory(PathOf(folder));

            foreach (string name in new[] { "a.png", "b.png" })
                ImageC.CreateNew(128, 64).SaveToFile(PathOf(Path.Combine(folder, name)));

            File.WriteAllText(PathOf(Path.Combine(folder, "stone.mtl")), "newmtl Stone\nmap_Kd a.png\n");

            foreach (string name in new[] { "stone.obj", "rock.obj" })
                File.WriteAllText(PathOf(Path.Combine(folder, name)), "mtllib stone.mtl\no Triangle\nusemtl Stone\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
        }
    }

    [TestCleanup]
    public void DeleteFiles()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow("extension")]
    [DataRow("undo")]
    [DataRow("window")]
    public void AnEventSetWithAnotherName_IsAChangeOfItsVolumes(string how)
    {
        using LevelEditRig rig = CreateRig();
        VolumeInstance volume = AddVolume(rig, "Hall");

        AddVolume(rig, "Cellar");

        LevelComparison before = LevelComparison.Read(rig);

        if (how == "window")
        {
            // The box writes the name, and the window tells it when it closes.
            volume.EventSet.Name = "Entry";
            rig.Workspace.Get<EventSetEditorLevel>().AnnounceEventSetsChange();
        }
        else
        {
            AssertDone(rig.Apply(new ChangeEventSet("Hall", new LevelEventSet(EventSetKind.Volume, "Entry"))));

            if (how == "undo")
            {
                before = LevelComparison.Read(rig);
                rig.Workspace.Undo.Undo();
            }
        }

        Assert.AreEqual(how == "undo" ? "Hall" : "Entry", volume.EventSet.Name);

        LevelChanges changes = before.AssertNamed(rig);

        AssertObjects(rig, changes, volume);
        Assert.AreEqual(LevelParts.EventSets | LevelParts.Objects, changes.Parts);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "On a sector")]
    [DataRow(true, DisplayName = "On an added face")]
    public void ATextureOfAnotherFile_IsAChangeOfTheRoomsAndTheAnimationsThatShowIt(bool isAdded)
    {
        using LevelEditRig rig = CreateRig();
        LevelTexture texture = AddTexture(rig, "a.png");

        Paint(rig.Hall, texture, isAdded);
        rig.Level.Settings.AnimatedTextureSets.Add(Animate(texture));

        LevelComparison before = LevelComparison.Read(rig);

        AssertDone(rig.Apply(new ReplaceLevelFile(LevelFileKind.Texture, PathOf("One/a.png"), PathOf("One/b.png"))));

        LevelChanges changes = before.AssertNamed(rig);

        CollectionAssert.AreEqual(new[] { rig.IdOf(rig.Hall) }, changes.Rooms.ToArray());
        Assert.IsTrue(changes.Parts.HasFlag(LevelParts.FaceTextures | LevelParts.AnimatedTextures | LevelParts.Files));
        Assert.IsFalse(changes.Parts.HasFlag(LevelParts.Objects));

        // The entry stays, without a file.
        before = LevelComparison.Read(rig);
        Assert.IsTrue(rig.Workspace.Get<LevelTextureFiles>().UnloadAll());
        CollectionAssert.AreEqual(new[] { rig.IdOf(rig.Hall) }, before.AssertNamed(rig).Rooms.ToArray());
    }

    [TestMethod]
    [DataRow(false, false, DisplayName = "By an extension")]
    [DataRow(true, false, DisplayName = "By hand")]
    [DataRow(false, true, DisplayName = "By an extension, on an added face")]
    [DataRow(true, true, DisplayName = "By hand, on an added face")]
    public void ATextureThatGoes_IsAChangeOfTheRoomsThatShowedIt(bool byHand, bool isAdded)
    {
        using LevelEditRig rig = CreateRig();
        LevelTexture texture = AddTexture(rig, "a.png");

        Paint(rig.Attic, texture, isAdded);
        rig.ChecksChanges = true;

        string level = rig.Save();
        LevelComparison before = LevelComparison.Read(rig);

        if (byHand)
            rig.Workspace.Get<LevelTextureFiles>().Remove(texture);
        else
            AssertDone(rig.Apply(new RemoveLevelFile(LevelFileKind.Texture, PathOf("One/a.png"))));

        CollectionAssert.AreEqual(new[] { rig.IdOf(rig.Attic) }, before.AssertNamed(rig).Rooms.ToArray());

        string after = rig.Save();

        before = LevelComparison.Read(rig);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(level, rig.Save());
        before.AssertNamed(rig);
        before = LevelComparison.Read(rig);
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(after, rig.Save());
        before.AssertNamed(rig);
    }

    [TestMethod]
    public void AModelOfAnotherFile_IsAChangeOfTheObjectsThatShowIt()
    {
        using LevelEditRig rig = CreateRig();
        ImportedGeometryInstance stone = AddModel(rig, "stone.obj");

        AddModel(rig, "rock.obj");

        LevelComparison before = LevelComparison.Read(rig);
        LevelSettings next = rig.Level.Settings.Clone();
        ImportedGeometry model = next.ImportedGeometries[0];

        next.ImportedGeometryUpdate(model, model.Info with { Path = Stored("rock.obj") });
        rig.Workspace.Undo.UpdateLevelSettingsWithUndo(next);

        Assert.AreEqual(Stored("rock.obj"), stone.Model.Info.Path);
        AssertObjects(rig, before.AssertNamed(rig), stone);
    }

    // What the editor writes in place and tells in few words, or in none.
    [TestMethod]
    public void WhatAWindowWritesInPlace_IsNamedWithItsPart()
    {
        using LevelEditRig rig = CreateRig();
        LevelTexture texture = AddTexture(rig, "a.png");

        rig.Level.Settings.AnimatedTextureSets.Add(Animate(texture));

        // The window of the animated textures only marks the level.
        AssertPart(LevelParts.AnimatedTextures, settings => settings.AnimatedTextureSets[0].Fps = 5.0f, rig.Workspace.Document.MarkChanged);

        // The event set editor has a box for the script of the level, which is a setting.
        AssertPart(LevelParts.Settings, settings => settings.TenLuaScriptFile = Stored("level.lua"), rig.Workspace.Get<EventSetEditorLevel>().AnnounceScriptChange);

        void AssertPart(LevelParts part, Action<LevelSettings> write, Action announce)
        {
            LevelComparison before = LevelComparison.Read(rig);

            write(rig.Level.Settings);
            announce();
            Assert.IsTrue(before.AssertNamed(rig).Parts.HasFlag(part));
        }
    }

    [TestMethod]
    public void AnotherGameFolder_IsAChangeOfAllThatLiesThere()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TR4);

        rig.Level.Settings.GameDirectory = PathOf("One");
        rig.Level.Settings.SkyTextureFilePath = LevelSettings.VariableCreate(VariableType.GameDirectory) + Path.DirectorySeparatorChar + "sky.raw";

        ImportedGeometryInstance stone = AddModel(rig, "stone.obj", VariableType.GameDirectory);
        LevelComparison before = LevelComparison.Read(rig);

        AssertDone(rig.Apply(new ChangeSetup(new LevelSetup { GameDirectory = new LevelPath(PathOf("Two")) })));

        LevelChanges changes = before.AssertNamed(rig);

        AssertObjects(rig, changes, stone);
        Assert.AreEqual(LevelParts.Settings | LevelParts.Files | LevelParts.Objects, changes.Parts);
    }

    [TestMethod]
    public void ASaveInAnotherFolder_IsAChangeOfTheFilesThatAreFoundThere()
    {
        using LevelEditRig rig = CreateRig();
        LevelFileServices files = rig.Workspace.Get<LevelFileServices>();

        files.WriteTo(PathOf("One/level.prj2"));
        Paint(rig.Hall, AddTexture(rig, "a.png"));

        ImportedGeometryInstance stone = AddModel(rig, "stone.obj");
        LevelComparison before = LevelComparison.Read(rig);
        long revision = rig.Extension.Revision;

        files.WriteTo(PathOf("One/level.prj2"));
        Assert.AreEqual(revision, rig.Extension.Revision, "The level is the same.");

        files.WriteTo(PathOf("Two/level.prj2"));

        LevelChanges changes = before.AssertNamed(rig);

        Assert.AreEqual(PathOf("Two/stone.obj"), rig.Extension.ReadAsync().Result!.Objects.Single(value => value.Id == rig.IdOf(stone)).GeometryFile);
        AssertObjects(rig, changes, stone);
        CollectionAssert.AreEqual(new[] { rig.IdOf(rig.Hall) }, changes.Rooms.ToArray());
        Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void AMovedObject_IsAllThatIsNamed()
    {
        using LevelEditRig rig = CreateRig();

        Paint(rig.Hall, AddTexture(rig, "a.png"));
        AddModel(rig, "stone.obj");
        AddVolume(rig, "Hall");
        rig.Level.Settings.AnimatedTextureSets.Add(Animate(rig.Level.Settings.Textures[0]));
        rig.Level.Settings.WadSoundPaths.Add(new WadSoundPath(PathOf("One")));
        rig.Level.Settings.SelectedSounds.AddRange([1, 2, 3]);

        LevelComparison before = LevelComparison.Read(rig);

        AssertDone(rig.Apply(new ChangeObject(rig.IdOf(rig.Wolf)) { RotationY = 45.0f }));

        LevelChanges changes = before.AssertNamed(rig);

        AssertObjects(rig, changes, rig.Wolf);
        Assert.AreEqual((LevelParts.Objects, 0), (changes.Parts, changes.Rooms.Count));
    }

    private static void AssertDone(LevelEditOutcome outcome)
        => Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

    private static void AssertObjects(LevelEditRig rig, LevelChanges changes, params ObjectInstance[] objects)
        => CollectionAssert.AreEquivalent(objects.Select(rig.IdOf).ToArray(), changes.Objects.ToArray());

    private LevelEditRig CreateRig(TRVersion.Game version = TRVersion.Game.TombEngine)
    {
        var rig = new LevelEditRig(version);

        rig.Level.Settings.LevelFilePath = PathOf("One/level.prj2");

        return rig;
    }

    private static VolumeInstance AddVolume(LevelEditRig rig, string name)
    {
        var set = new VolumeEventSet { Name = name };
        var volume = new BoxVolumeInstance { Position = new Vector3(2000.0f, 0.0f, 2000.0f), EventSet = set };

        rig.Level.Settings.VolumeEventSets.Add(set);
        rig.Hall.AddObject(rig.Level, volume);
        rig.Workspace.Document.MarkChanged();

        return volume;
    }

    private static LevelTexture AddTexture(LevelEditRig rig, string name)
    {
        var texture = new LevelTexture(rig.Level.Settings, Stored(name));

        rig.Level.Settings.Textures.Add(texture);
        rig.Workspace.Document.MarkChanged();

        return texture;
    }

    private static ImportedGeometryInstance AddModel(LevelEditRig rig, string name, VariableType folder = VariableType.LevelDirectory)
    {
        var model = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = model, Position = new Vector3(1536.0f, 0.0f, 1536.0f) };

        rig.Level.Settings.ImportedGeometryUpdate(model, new ImportedGeometryInfo(Stored(name, folder), IOSettingsPresets.GeometryImportSettingsPresets[0].Settings));
        rig.Level.Settings.ImportedGeometries.Add(model);
        rig.Hall.AddObject(rig.Level, instance);
        rig.Workspace.Document.MarkChanged();

        return instance;
    }

    private static void Paint(Room room, LevelTexture texture, bool isAdded = false)
    {
        var area = new TextureArea { Texture = texture, TexCoord1 = new(0.0f, 64.0f), TexCoord2 = new(64.0f, 64.0f), TexCoord3 = new(64.0f, 0.0f) };

        if (isAdded)
            room.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("marked.faces", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)], [new(0, 1, 2, 3)], [area]));
        else
            room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, area);

        room.BuildGeometry();
    }

    private static AnimatedTextureSet Animate(LevelTexture texture) => new()
    {
        Name = "Water",
        Frames = [new AnimatedTextureFrame { Texture = texture, TexCoord1 = new(0.0f, 64.0f), TexCoord2 = new(64.0f, 64.0f), TexCoord3 = new(64.0f, 0.0f) }]
    };

    private string PathOf(string name)
        => Path.GetFullPath(Path.Combine(_folder, name));

    private static string Stored(string name, VariableType folder = VariableType.LevelDirectory)
        => LevelSettings.VariableCreate(folder) + Path.DirectorySeparatorChar + name;
}
