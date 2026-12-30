using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class LevelSettingsUndoTests
{
    [TestMethod]
    public void NonDestructiveChangeUndoesAndRedoes()
    {
        using var workspace = Workspace.Create();
        var ambient = new Vector3(0.5f, 0.25f, 0.125f);

        string before = Describe(workspace.Level.Settings);

        var settings = workspace.Level.Settings.Clone();

        settings.FastMode = true;
        settings.TenLuaScriptFile = "Scripts/Other.lua";
        settings.DefaultAmbientLight = ambient;
        settings.SelectedSounds.Add(42);

        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        string after = Describe(workspace.Level.Settings);

        Assert.AreNotEqual(before, after);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(before, Describe(workspace.Level.Settings));
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(after, Describe(workspace.Level.Settings));
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void ApplyingEqualSettingsPushesNothing()
    {
        using var workspace = Workspace.Create();

        AddEveryKindOfSetting(workspace);

        workspace.Undo.UpdateLevelSettingsWithUndo(workspace.Level.Settings.Clone());

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void GameVersionChangeUndoesAndRaisesTheEvent()
    {
        using var workspace = Workspace.Create();
        var versionEvents = 0;
        var settings = workspace.Level.Settings.Clone();

        settings.GameVersion = TRVersion.Game.TR4;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);
        workspace.Hear(eventObject => versionEvents += eventObject is GameVersionChangedMessage ? 1 : 0);

        workspace.Undo.Undo();

        Assert.AreEqual(TRVersion.Game.TombEngine, workspace.Level.Settings.GameVersion);
        Assert.AreEqual(1, versionEvents);

        workspace.Undo.Redo();

        Assert.AreEqual(TRVersion.Game.TR4, workspace.Level.Settings.GameVersion);
        Assert.AreEqual(2, versionEvents);
    }

    [TestMethod]
    public void AChangeToAnEngineWithScriptIds_GivesTheObjectsTheIdsThatTheyLack()
    {
        using var workspace = Workspace.Create(TRVersion.Game.TR4);
        Room room = workspace.Room;
        PositionAndScriptBasedObjectInstance[] objects = [new CameraInstance(), new SinkInstance { ScriptId = 0 }, new CameraInstance()];

        foreach (PositionAndScriptBasedObjectInstance instance in objects)
            room.AddObject(workspace.Level, instance);

        string Ids() => string.Join(", ", objects.Select(static instance => instance.ScriptId?.ToString() ?? "none"));

        LevelSettings settings = workspace.Level.Settings.Clone();
        settings.GameVersion = TRVersion.Game.TRNG;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        Assert.AreEqual("1, 0, 2", Ids(), "An ID that an object has already stays.");

        workspace.Undo.Undo();

        Assert.AreEqual((TRVersion.Game.TR4, "none, 0, none"), (workspace.Level.Settings.GameVersion, Ids()));
        Assert.IsFalse(workspace.Undo.UndoPossible, "The change is one step.");

        workspace.Undo.Redo();

        Assert.AreEqual((TRVersion.Game.TRNG, "1, 0, 2"), (workspace.Level.Settings.GameVersion, Ids()));

        settings = workspace.Level.Settings.Clone();
        settings.GameVersion = TRVersion.Game.TR4;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        Assert.AreEqual("1, 0, 2", Ids(), "The way back takes no ID.");
    }

    [TestMethod]
    public void AChangeToAnEngineWithScriptIds_TellsWhichObjectsGotNone_WhenTheIdsRunOut()
    {
        using var workspace = Workspace.Create(TRVersion.Game.TR4);
        int places = workspace.Level.GlobalScriptingIdsTable.Length;

        for (int index = 0; index < places + 2; index++)
            workspace.Room.AddObject(workspace.Level, new CameraInstance());

        var events = new MessageLog(workspace);

        LevelSettings settings = workspace.Level.Settings.Clone();
        settings.GameVersion = TRVersion.Game.TRNG;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        Assert.AreEqual(2, workspace.Room.Objects.OfType<CameraInstance>().Count(static camera => camera.ScriptId is null));
        StringAssert.Contains(events.OfType<NotificationPostedMessage>().Single().Text, "2 objects got none");
    }

    [TestMethod]
    public void RemovedTextureComesBackWithItsFaces()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var texture = AddTexture(workspace);
        var kept = AddTexture(workspace);

        PaintFace(room, 2, 2, SectorFace.Floor, texture);
        PaintFace(room, 3, 2, SectorFace.Ceiling, texture);
        PaintFace(room, 4, 2, SectorFace.Floor, kept);

        var before = Describe(workspace.Level, room);

        RemoveTexture(workspace, texture);

        var after = Describe(workspace.Level, room);

        Assert.IsNull(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsNull(room.Sectors[3, 2].GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.AreSame(kept, room.Sectors[4, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(workspace.Level.Settings.Textures.Any(item => ReferenceEquals(item, texture)));

        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        Assert.AreEqual(before, Describe(workspace.Level, room));
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(texture, room.Sectors[3, 2].GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.IsTrue(workspace.Level.Settings.Textures.Any(item => ReferenceEquals(item, texture)));
        Assert.IsTrue(events.OfType<LoadedTexturesChangedMessage>().Any());
        Assert.IsTrue(events.OfType<RoomTextureChangedMessage>().Any(changed => changed.Room == room));

        workspace.Undo.Redo();

        Assert.AreEqual(after, Describe(workspace.Level, room));

        // The redo made the same destruction again, so it can be undone again.
        workspace.Undo.Undo();

        Assert.AreEqual(before, Describe(workspace.Level, room));
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
    }

    // Added faces that were changed after the step stay as they are.
    [TestMethod]
    public void RemovedTextureComesBackWithItsAddedFaces()
    {
        using var workspace = Workspace.Create();
        var texture = AddTexture(workspace);
        var looks = workspace.Room.Sectors[2, 2].Looks;
        var changed = workspace.Room.Sectors[3, 2].Looks;
        var area = new TextureArea { Texture = texture, TexCoord1 = new Vector2(16.0f, 0.0f), TexCoord2 = new Vector2(16.0f, 16.0f) };
        var group = new AddedFaceGroup("test", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 1024)], [new(0, 1, 2)], [area]);
        var other = new AddedFaceGroup("test", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 512), new(512, 512)], [new(0, 1, 2)]);

        looks.AddFaces(group);
        changed.AddFaces(group);

        RemoveTexture(workspace, texture);

        Assert.IsTrue(looks.AddedFaces.Single().Textures.IsEmpty);

        changed.AddFaces(other);
        workspace.Undo.Undo();

        Assert.AreSame(group, looks.AddedFaces.Single());
        Assert.AreSame(other, changed.AddedFaces.Single());
    }

    [TestMethod]
    public void EditedTextureGetsItsOldValuesBack()
    {
        using var workspace = Workspace.Create();
        var texture = AddTexture(workspace);

        texture.BumpPath = "old.png";

        var settings = workspace.Level.Settings.Clone();

        settings.Textures[0].BumpPath = "new.png";
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        // The live texture object keeps its identity and takes the values of the new settings.
        Assert.AreSame(texture, workspace.Level.Settings.Textures[0]);
        Assert.AreEqual("new.png", texture.BumpPath);

        workspace.Undo.Undo();

        Assert.AreSame(texture, workspace.Level.Settings.Textures[0]);
        Assert.AreEqual("old.png", texture.BumpPath);
    }

    [TestMethod]
    public void OlderGeometryEntryStaysValidAfterTheTextureComesBack()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var texture = AddTexture(workspace);
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        PaintFace(room, 2, 2, SectorFace.Floor, texture);
        PaintFace(room, 3, 3, SectorFace.Floor, texture);

        // An older step that holds the textured sectors, and the action it protects.
        workspace.Undo.PushGeometryChanged(room);
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        RemoveTexture(workspace, texture);

        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(texture, room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void RemovedImportedGeometryComesBackWithItsInstances()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var geometry = new ImportedGeometry();
        var other = new ImportedGeometry();

        workspace.Level.Settings.ImportedGeometries.Add(geometry);
        workspace.Level.Settings.ImportedGeometries.Add(other);

        var using1 = AddGeometryInstance(workspace, room, geometry);
        var using2 = AddGeometryInstance(workspace, room, geometry);
        var unrelated = AddGeometryInstance(workspace, room, other);

        var settings = workspace.Level.Settings.Clone();

        settings.ImportedGeometries.RemoveAll(item => item.UniqueID == geometry.UniqueID);
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        Assert.IsNull(using1.Model);
        Assert.IsNull(using2.Model);
        Assert.AreSame(other, unrelated.Model);

        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        Assert.AreSame(geometry, using1.Model);
        Assert.AreSame(geometry, using2.Model);
        Assert.AreSame(other, unrelated.Model);
        Assert.IsTrue(workspace.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, geometry)));
        Assert.IsTrue(workspace.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, other)));
        Assert.IsTrue(events.OfType<LoadedImportedGeometriesChangedMessage>().Any());
        Assert.AreEqual(2, events.OfType<ObjectChangedMessage>().Count(changed => changed.Object == using1 || changed.Object == using2));

        workspace.Undo.Redo();

        Assert.IsNull(using1.Model);
        Assert.IsNull(using2.Model);
        Assert.AreSame(other, unrelated.Model);

        workspace.Undo.Undo();

        Assert.AreSame(geometry, using1.Model);
        Assert.AreSame(geometry, using2.Model);
    }

    [TestMethod]
    public void OlderGeometryInstanceEntryStaysValid()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var geometry = new ImportedGeometry();

        workspace.Level.Settings.ImportedGeometries.Add(geometry);

        var instance = AddGeometryInstance(workspace, room, geometry);
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        // An older step that holds the instance and its model.
        workspace.Undo.PushObjectPropertyChanged(instance);
        instance.Scale = 2.0f;

        var settings = workspace.Level.Settings.Clone();

        settings.ImportedGeometries.Clear();
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(geometry, instance.Model);
        Assert.AreEqual(1.0f, instance.Scale);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void CompanionStepsAreUndoneWithTheSettings()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var oldGeometry = new ImportedGeometry();
        var newGeometry = new ImportedGeometry();

        workspace.Level.Settings.ImportedGeometries.Add(oldGeometry);

        var instance = AddGeometryInstance(workspace, room, oldGeometry);
        var companion = new ChangeObjectPropertyUndoInstance(workspace.Undo, instance);
        var settings = workspace.Level.Settings.Clone();

        // What the imported geometry dialog does: it adds a model, assigns it and applies the settings.
        settings.ImportedGeometries.Add(newGeometry);
        instance.Model = newGeometry;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings, companion);

        workspace.Undo.Undo();

        Assert.AreSame(oldGeometry, instance.Model);
        Assert.IsFalse(workspace.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, newGeometry)));
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreSame(newGeometry, instance.Model);
        Assert.IsTrue(workspace.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, newGeometry)));
    }

    [TestMethod]
    public void ResourcesAddedAfterTheStepSurviveItsUndo()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var removed = AddTexture(workspace);
        var changed = workspace.Level.Settings.Clone();

        changed.FastMode = true;
        changed.Textures.Clear();
        workspace.Undo.UpdateLevelSettingsWithUndo(changed);

        // Pasting adds resources without an undo step. Undoing the older step must not remove them again.
        var pasted = new LevelTexture();

        workspace.Level.Settings.Textures.Add(pasted);
        PaintFace(room, 2, 2, SectorFace.Floor, pasted);

        workspace.Undo.Undo();

        Assert.IsFalse(workspace.Level.Settings.FastMode);
        Assert.IsTrue(workspace.Level.Settings.Textures.Any(item => ReferenceEquals(item, removed)));
        Assert.IsTrue(workspace.Level.Settings.Textures.Any(item => ReferenceEquals(item, pasted)));
        Assert.AreSame(pasted, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void ValuesThatOtherPartsOwnSurviveTheUndo()
    {
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings.Clone();

        settings.FastMode = true;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        workspace.Level.Settings.LevelFilePath = "Saved.prj2";
        workspace.Level.Settings.Favorites.Add("Favorite");
        workspace.Level.Settings.GlobalEventSets.Add(new GlobalEventSet { Name = "Set" });

        workspace.Undo.Undo();

        Assert.IsFalse(workspace.Level.Settings.FastMode);
        Assert.AreEqual("Saved.prj2", workspace.Level.Settings.LevelFilePath);
        Assert.IsTrue(workspace.Level.Settings.Favorites.Contains("Favorite"));
        Assert.AreEqual(1, workspace.Level.Settings.GlobalEventSets.Count);
    }

    [TestMethod]
    public void PlainUpdatePushesNothing()
    {
        using var workspace = Workspace.Create();
        var texture = AddTexture(workspace);
        var settings = workspace.Level.Settings.Clone();

        settings.FastMode = true;
        settings.Textures.Clear();
        workspace.Document.UpdateLevelSettings(settings);

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Level.Settings.Textures.Contains(texture));
    }

    [TestMethod]
    public void APastedObject_TakesItsImportedGeometryAwayWithIt()
    {
        ObjectClipboardData clipboard;

        using (var source = Workspace.Create())
        {
            var geometry = new ImportedGeometry();

            source.Level.Settings.ImportedGeometries.Add(geometry);
            source.Selection.SelectObject(AddGeometryInstance(source, source.Room, geometry));
            clipboard = source.Get<LevelClipboard>().Copy(source.Selected<ObjectInstance>());
        }

        using var target = Workspace.Create();

        // A look at the clipboard, which tells whether the user has to choose a place.
        Assert.IsNotNull(target.Get<LevelClipboard>().MakeObject(clipboard, mergeSettings: false));
        Assert.AreEqual(0, target.Level.Settings.ImportedGeometries.Count);
        Assert.IsFalse(target.Undo.UndoPossible);

        target.Get<ObjectPlacement>().Place(new EditorActionPlace(false, (_, _) => target.Get<LevelClipboard>().MakeObject(clipboard) ?? throw new AssertFailedException("The clipboard makes no object.")), target.Room, new VectorInt2(3, 3));

        AssertPasted(1);
        target.Undo.Undo();
        AssertPasted(0);
        Assert.IsFalse(target.Undo.UndoPossible);
        target.Undo.Redo();
        AssertPasted(1);

        void AssertPasted(int count)
        {
            Assert.AreEqual(count, target.Level.Settings.ImportedGeometries.Count);
            Assert.AreEqual(count, target.Room.Objects.OfType<ImportedGeometryInstance>().Count(instance => instance.Model == target.Level.Settings.ImportedGeometries[0]));
        }
    }

    [TestMethod]
    public void PastedRooms_TakeTheirTexturesAndEventSetsAwayWithThem()
    {
        RoomClipboardData clipboard;

        using (var source = Workspace.Create())
        {
            var texture = AddTexture(source);

            PaintFace(source.Room, 2, 2, SectorFace.Floor, texture);

            var events = new VolumeEventSet { Name = "Pasted set" };

            source.Level.Settings.VolumeEventSets.Add(events);
            _ = source.Room.AddObject(source.Level, new BoxVolumeInstance { EventSet = events });
            source.Get<RoomNavigation>().SelectRoom(source.Room);
            clipboard = source.Get<LevelClipboard>().CopyRooms();
        }

        using var target = Workspace.Create();

        target.Get<LevelClipboard>().AddRooms(clipboard, new VectorInt2(20, 0));

        AssertPasted(1);
        target.Undo.Undo();
        AssertPasted(0);
        Assert.IsFalse(target.Undo.UndoPossible);
        target.Undo.Redo();
        AssertPasted(1);

        void AssertPasted(int count)
        {
            Assert.AreEqual(1 + count, target.Level.ExistingRooms.Count);
            Assert.AreEqual(count, target.Level.Settings.Textures.Count);
            Assert.AreEqual(count, target.Level.Settings.VolumeEventSets.Count);
        }
    }

    /// <summary>Nodes find an event set by its name, so a different one of the same name needs another; the second paste finds the copy of the first.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PastedVolumesWithAnotherEventSetOfTheSameName_GetACopyOnce(bool pasteRoom)
    {
        RoomClipboardData rooms;
        ObjectClipboardData objects;

        using (var source = Workspace.Create())
        {
            VolumeEventSet events = CreateSet("close");
            var volume = new BoxVolumeInstance { EventSet = events };

            source.Level.Settings.VolumeEventSets.Add(events);
            _ = source.Room.AddObject(source.Level, volume);
            source.Get<RoomNavigation>().SelectRoom(source.Room);
            rooms = source.Get<LevelClipboard>().CopyRooms();
            objects = new ObjectClipboardData(source.Level, volume);
        }

        using var target = Workspace.Create();
        List<EventSet> sets = target.Level.Settings.VolumeEventSets;

        sets.Add(CreateSet("open"));
        PasteOnce(20);
        PasteOnce(40);

        CollectionAssert.AreEqual(new[] { "Door", "Door (copy)" }, sets.Select(static set => set.Name).ToArray());
        Assert.AreEqual(2, target.Level.GetAllObjects().OfType<VolumeInstance>().Count(volume => volume.EventSet == sets[1]));

        static VolumeEventSet CreateSet(string function)
        {
            var set = new VolumeEventSet { Name = "Door" };
            set.Events[EventType.OnVolumeEnter].Function = function;

            return set;
        }

        void PasteOnce(int x)
        {
            if (pasteRoom)
                target.Get<LevelClipboard>().AddRooms(rooms, new VectorInt2(x, 0));
            else
                _ = target.Room.AddObject(target.Level, target.Get<LevelClipboard>().MakeObject(objects));
        }
    }

    [TestMethod]
    public void EditsMadeElsewhereSurviveTheUndo()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var texture = AddTexture(workspace);

        workspace.Level.Settings.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "Water", Frames = [new AnimatedTextureFrame { Texture = texture }] });

        var viewModel = workspace.MakeWindow<LevelSettingsWindowViewModel>();

        viewModel.TenLuaScriptFile = "Scripts/Changed.lua";
        viewModel.OkCommand.Execute(null);

        // The animated texture window edits the sets in place, the texture map menu sets the default texture, the material menu adds
        // merge entries and the compiler adds sounds.
        var live = workspace.Level.Settings;

        live.AnimatedTextureSets[0].Fps = 30.0f;
        live.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "Lava" });
        live.DefaultTexture = TextureAreaOf(live.Textures[0]);
        live.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(9, true, false, true, false, live));
        live.SelectedSounds.Add(99);

        workspace.Undo.Undo();

        Assert.AreNotEqual("Scripts/Changed.lua", workspace.Level.Settings.TenLuaScriptFile);
        AssertOutsideEditsSurvive(workspace.Level.Settings);

        workspace.Undo.Redo();

        Assert.AreEqual("Scripts/Changed.lua", workspace.Level.Settings.TenLuaScriptFile);
        AssertOutsideEditsSurvive(workspace.Level.Settings);
    }

    [TestMethod]
    public void AnimatedTextureFramesComeBackWithTheRemovedTexture()
    {
        using var workspace = Workspace.Create();
        var removed = AddTexture(workspace);
        var kept = AddTexture(workspace);

        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Both", removed, kept));
        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Only", removed));
        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Kept", kept));

        RemoveTexture(workspace, removed);

        Assert.AreEqual("Both:K|Kept:K", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));

        workspace.Undo.Undo();

        Assert.AreEqual("Both:RK|Only:R|Kept:K", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));

        workspace.Undo.Redo();

        Assert.AreEqual("Both:K|Kept:K", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));

        // The animated texture window edits a set after the removal. The undo keeps that edit and still puts the frames back.
        workspace.Level.Settings.AnimatedTextureSets[0].Fps = 30.0f;
        workspace.Undo.Undo();

        Assert.AreEqual("Both:RK|Only:R|Kept:K", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));
        Assert.AreEqual(30.0f, workspace.Level.Settings.AnimatedTextureSets[0].Fps);
    }

    [TestMethod]
    public void RedoAfterAnEditDoesNotBringBackFramesOfTheRemovedTexture()
    {
        using var workspace = Workspace.Create();
        var removed = AddTexture(workspace);
        var kept = AddTexture(workspace);

        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Both", removed, kept));
        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Only", removed));

        RemoveTexture(workspace, removed);
        workspace.Undo.Undo();

        // The animated texture window edits a set, which is no undo step. The redo keeps the live sets and strips the texture again.
        workspace.Level.Settings.AnimatedTextureSets[0].Fps = 30.0f;
        workspace.Undo.Redo();

        Assert.AreEqual("Both:K", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));
        Assert.AreEqual(30.0f, workspace.Level.Settings.AnimatedTextureSets[0].Fps);
        AssertNoFrameOfAMissingTexture(workspace.Level.Settings);
    }

    [TestMethod]
    public void NoFrameEverReferencesAMissingTextureThroughUndoAndRedoWithEdits()
    {
        using var workspace = Workspace.Create();
        var removed = AddTexture(workspace);
        var kept = AddTexture(workspace);

        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Both", removed, kept));
        workspace.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Only", removed));

        RemoveTexture(workspace, removed);

        for (int round = 0; round < 3; round++)
        {
            workspace.Undo.Undo();
            AssertNoFrameOfAMissingTexture(workspace.Level.Settings);

            // An edit between the steps makes the next restore keep the live sets.
            if (round != 1)
                workspace.Level.Settings.AnimatedTextureSets[0].Fps = 30.0f + round;

            workspace.Undo.Redo();
            AssertNoFrameOfAMissingTexture(workspace.Level.Settings);
            Assert.AreEqual("Both:K", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));
        }

        workspace.Undo.Undo();

        Assert.AreEqual("Both:RK|Only:R", DescribeAnimatedSets(workspace.Level.Settings, removed, kept));
        AssertNoFrameOfAMissingTexture(workspace.Level.Settings);
    }

    [TestMethod]
    public void KeptValuesAreReportedWhenNothingElseWasRestored()
    {
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings.Clone();

        settings.TenLuaScriptFile = "Scripts/Step.lua";
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        // Something else changes the same value afterwards.
        workspace.Level.Settings.TenLuaScriptFile = "Scripts/Elsewhere.lua";
        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        Assert.AreEqual("Scripts/Elsewhere.lua", workspace.Level.Settings.TenLuaScriptFile);
        Assert.AreEqual(1, events.OfType<NotificationPostedMessage>().Count(message => message.Text.Contains("changed elsewhere")));
    }

    [TestMethod]
    public void KeptValuesAreNotReportedWhenOtherValuesWereRestored()
    {
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings.Clone();

        settings.TenLuaScriptFile = "Scripts/Step.lua";
        settings.FastMode = true;
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        workspace.Level.Settings.TenLuaScriptFile = "Scripts/Elsewhere.lua";
        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        Assert.AreEqual("Scripts/Elsewhere.lua", workspace.Level.Settings.TenLuaScriptFile);
        Assert.IsFalse(workspace.Level.Settings.FastMode);
        Assert.AreEqual(0, events.OfType<NotificationPostedMessage>().Count());
    }

    [TestMethod]
    public void OriginalResourceComesBackWhenItWasRemovedWithoutAStep()
    {
        using var workspace = Workspace.Create();
        var texture = AddTexture(workspace);

        texture.BumpPath = "old.png";

        var settings = workspace.Level.Settings.Clone();

        settings.Textures[0].BumpPath = "new.png";
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        // RemoveTexture and RemoveWads have no undo step. Older entries still hold the original object.
        workspace.Level.Settings.Textures.Remove(texture);

        workspace.Undo.Undo();

        Assert.AreEqual(1, workspace.Level.Settings.Textures.Count);
        Assert.AreSame(texture, workspace.Level.Settings.Textures[0]);
        Assert.AreEqual("old.png", texture.BumpPath);
    }

    [TestMethod]
    public void RestoredResourcesKeepTheirPlaceInTheList()
    {
        using var workspace = Workspace.Create();
        var wads = new[] { new ReferencedWad(), new ReferencedWad(), new ReferencedWad() };
        var textures = new[] { AddTexture(workspace), AddTexture(workspace), AddTexture(workspace) };

        workspace.Level.Settings.Wads.AddRange(wads);

        var settings = workspace.Level.Settings.Clone();

        settings.Wads.RemoveAt(1);
        settings.Textures.RemoveAt(0);
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);

        // A resource that arrives later is appended.
        var later = AddTexture(workspace);

        workspace.Undo.Undo();

        CollectionAssert.AreEqual(wads, workspace.Level.Settings.Wads, ReferenceComparer.Instance);
        CollectionAssert.AreEqual(new[] { textures[0], textures[1], textures[2], later }, workspace.Level.Settings.Textures, ReferenceComparer.Instance);
    }

    [TestMethod]
    public void CompanionStepIsPushedWhenTheSettingsDidNotChange()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var first = new ImportedGeometry();
        var second = new ImportedGeometry();

        workspace.Level.Settings.ImportedGeometries.Add(first);
        workspace.Level.Settings.ImportedGeometries.Add(second);

        var instance = AddGeometryInstance(workspace, room, first);
        var companion = new ChangeObjectPropertyUndoInstance(workspace.Undo, instance);

        // The dialog picks a model that is loaded already, so the settings stay as they are.
        instance.Model = second;
        instance.LightingModel = ImportedGeometryLightingModel.VertexColors;
        instance.Hidden = true;
        instance.SharpEdges = true;
        instance.UseAlphaTestInsteadOfAlphaBlend = true;
        workspace.Undo.UpdateLevelSettingsWithUndo(workspace.Level.Settings.Clone(), companion);

        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreSame(first, instance.Model);
        Assert.AreEqual(ImportedGeometryLightingModel.CalculateFromLightsInRoom, instance.LightingModel);
        Assert.IsFalse(instance.Hidden);
        Assert.IsFalse(instance.SharpEdges);
        Assert.IsFalse(instance.UseAlphaTestInsteadOfAlphaBlend);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreSame(second, instance.Model);
        Assert.AreEqual(ImportedGeometryLightingModel.VertexColors, instance.LightingModel);
        Assert.IsTrue(instance.Hidden);
        Assert.IsTrue(instance.SharpEdges);
        Assert.IsTrue(instance.UseAlphaTestInsteadOfAlphaBlend);
    }

    private static void AssertNoFrameOfAMissingTexture(LevelSettings settings)
    {
        foreach (var frame in settings.AnimatedTextureSets.SelectMany(set => set.Frames))
            Assert.IsTrue(settings.Textures.Any(texture => ReferenceEquals(texture, frame.Texture)), "A frame references a texture that is not in the settings.");
    }

    private static void AssertOutsideEditsSurvive(LevelSettings settings)
    {
        Assert.AreEqual(2, settings.AnimatedTextureSets.Count);
        Assert.AreEqual(30.0f, settings.AnimatedTextureSets[0].Fps);
        Assert.AreSame(settings.Textures[0], settings.DefaultTexture.Texture);
        Assert.AreEqual(1, settings.AutoStaticMeshMerges.Count);
        CollectionAssert.AreEqual(new[] { 99 }, settings.SelectedSounds);
    }

    private static AnimatedTextureSet CreateAnimatedSet(string name, params LevelTexture[] textures)
        => new() { Name = name, Frames = [.. textures.Select(texture => new AnimatedTextureFrame { Texture = texture })] };

    // For example "Both:RK|Kept:K": the sets in order with the frames of the removed (R) and kept (K) texture.
    private static string DescribeAnimatedSets(LevelSettings settings, LevelTexture removed, LevelTexture kept)
        => string.Join("|", settings.AnimatedTextureSets.Select(set => set.Name + ":" +
            string.Concat(set.Frames.Select(frame => ReferenceEquals(frame.Texture, removed) ? 'R' : ReferenceEquals(frame.Texture, kept) ? 'K' : '?'))));

    private sealed class ReferenceComparer : System.Collections.IComparer
    {
        public static ReferenceComparer Instance { get; } = new();

        public int Compare(object? x, object? y)
        {
            return ReferenceEquals(x, y) ? 0 : 1;
        }
    }

    [TestMethod]
    public void SettingsCloneDoesNotShareTheSelectedSounds()
    {
        var settings = new LevelSettings();

        settings.SelectedSounds.Add(1);

        var clone = settings.Clone();

        clone.SelectedSounds.Add(2);

        CollectionAssert.AreEqual(new[] { 1 }, settings.SelectedSounds);
    }

    [TestMethod]
    public void SettingsWindowApplyAndOkAreUndoable()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();

        workspace.Level.Settings.SelectedSounds.Add(7);
        AddEveryKindOfSetting(workspace);

        // The window keeps only the merge entries of static meshes that a wad holds.
        workspace.Level.Settings.AutoStaticMeshMerges.Clear();

        var viewModel = workspace.MakeWindow<LevelSettingsWindowViewModel>();

        // Apply and OK without a change push nothing, whatever the level holds.
        viewModel.ApplyCommand.Execute(null);

        Assert.IsFalse(workspace.Undo.UndoPossible);

        viewModel.TenLuaScriptFile = "Scripts/Applied.lua";
        viewModel.ApplyCommand.Execute(null);

        Assert.AreEqual("Scripts/Applied.lua", workspace.Level.Settings.TenLuaScriptFile);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        // Apply again without a change and then change once more: only the change makes a step.
        viewModel.ApplyCommand.Execute(null);

        Assert.AreEqual(1, CountUndoSteps(workspace));

        viewModel.TenLuaScriptFile = "Scripts/Confirmed.lua";
        viewModel.OkCommand.Execute(null);

        Assert.AreEqual(2, CountUndoSteps(workspace));
        Assert.AreEqual("Scripts/Confirmed.lua", workspace.Level.Settings.TenLuaScriptFile);

        workspace.Undo.Undo();

        Assert.AreEqual("Scripts/Applied.lua", workspace.Level.Settings.TenLuaScriptFile);

        workspace.Undo.Undo();

        Assert.AreNotEqual("Scripts/Applied.lua", workspace.Level.Settings.TenLuaScriptFile);
        CollectionAssert.AreEqual(new[] { 7 }, workspace.Level.Settings.SelectedSounds);
    }

    [TestMethod]
    public void SettingsWindowKeepsItsOwnSettingsAfterApply()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakeWindow<LevelSettingsWindowViewModel>();

        viewModel.TenLuaScriptFile = "Scripts/Applied.lua";
        viewModel.ApplyCommand.Execute(null);

        // Edits after Apply reach the level only with the next Apply, because Apply passes a copy.
        viewModel.TenLuaScriptFile = "Scripts/Later.lua";

        Assert.AreEqual("Scripts/Applied.lua", workspace.Level.Settings.TenLuaScriptFile);

        viewModel.ApplyCommand.Execute(null);

        Assert.AreEqual("Scripts/Later.lua", workspace.Level.Settings.TenLuaScriptFile);

        workspace.Undo.Undo();

        Assert.AreEqual("Scripts/Applied.lua", workspace.Level.Settings.TenLuaScriptFile);
    }

    // A wad, a sound catalog, an animated texture set, an automatic merge entry, a default texture and sound paths, so that the
    // comparison of every kind of setting is part of the test.
    private static void AddEveryKindOfSetting(Workspace workspace)
    {
        var settings = workspace.Level.Settings;
        var texture = AddTexture(workspace);

        settings.Wads.Add(new ReferencedWad());
        settings.SoundCatalogs.Add(new ReferencedSoundCatalog());
        settings.ImportedGeometries.Add(new ImportedGeometry());
        settings.WadSoundPaths.Add(new WadSoundPath("Extra"));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(5, true, false, true, false, settings));
        settings.DefaultTexture = TextureAreaOf(texture);
        settings.AnimatedTextureSets.Add(new AnimatedTextureSet
        {
            Name = "Water",
            Frames = [new AnimatedTextureFrame { Texture = texture, TexCoord1 = new Vector2(1.0f, 0.0f), Repeat = 2 }]
        });
    }

    private static int CountUndoSteps(Workspace workspace)
    {
        int steps = 0;

        while (workspace.Undo.UndoPossible)
        {
            workspace.Undo.Undo();
            steps++;
        }

        while (workspace.Undo.RedoPossible)
            workspace.Undo.Redo();

        return steps;
    }

    private static void RemoveTexture(Workspace workspace, LevelTexture texture)
    {
        var settings = workspace.Level.Settings.Clone();

        settings.Textures.RemoveAll(item => item.UniqueID == texture.UniqueID);
        workspace.Undo.UpdateLevelSettingsWithUndo(settings);
    }

    private static LevelTexture AddTexture(Workspace workspace)
    {
        var texture = new LevelTexture();

        workspace.Level.Settings.Textures.Add(texture);
        return texture;
    }

    private static ImportedGeometryInstance AddGeometryInstance(Workspace workspace, Room room, ImportedGeometry geometry)
    {
        var instance = new ImportedGeometryInstance { Model = geometry };

        room.AddObject(workspace.Level, instance);
        return instance;
    }

    private static void PaintFace(Room room, int x, int z, SectorFace face, Texture texture)
        => room.Sectors[x, z].SetFaceTexture(face, TextureAreaOf(texture));

    private static TextureArea TextureAreaOf(Texture texture)
        => new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(0.0f, 0.0f),
            TexCoord1 = new Vector2(1.0f, 0.0f),
            TexCoord2 = new Vector2(1.0f, 1.0f),
            TexCoord3 = new Vector2(0.0f, 1.0f)
        };

    private static string Describe(LevelSettings settings)
        => $"{settings.GameVersion}|{settings.FastMode}|{settings.TenLuaScriptFile}|{settings.DefaultAmbientLight}|{string.Join(",", settings.SelectedSounds)}|" +
           $"{settings.Textures.Count}|{settings.ImportedGeometries.Count}";

    private static string Describe(Level level, Room room)
    {
        var faces = new List<string>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (var (face, area) in room.Sectors[x, z].GetFaceTextures().OrderBy(pair => pair.Key))
                    faces.Add($"{x},{z},{face}:{level.Settings.Textures.FindIndex(texture => ReferenceEquals(texture, area.Texture))}");
            }
        }

        return Describe(level.Settings) + "|" + string.Join(";", faces);
    }
}
