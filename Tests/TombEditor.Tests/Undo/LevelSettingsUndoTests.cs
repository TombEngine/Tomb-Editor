using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.LevelSettings;
using TombLib;
using TombLib.LevelData;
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
        using var editor = UndoTestSupport.CreateEditor();
        var ambient = new Vector3(0.5f, 0.25f, 0.125f);

        string before = Describe(editor.Level.Settings);

        var settings = editor.Level.Settings.Clone();

        settings.FastMode = true;
        settings.TenLuaScriptFile = "Scripts/Other.lua";
        settings.DefaultAmbientLight = ambient;
        settings.SelectedSounds.Add(42);

        editor.UpdateLevelSettingsWithUndo(settings);

        string after = Describe(editor.Level.Settings);

        Assert.AreNotEqual(before, after);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, Describe(editor.Level.Settings));
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(after, Describe(editor.Level.Settings));
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void ApplyingEqualSettingsPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();

        AddEveryKindOfSetting(editor);

        editor.UpdateLevelSettingsWithUndo(editor.Level.Settings.Clone());

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void GameVersionChangeUndoesAndRaisesTheEvent()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var versionEvents = 0;
        var settings = editor.Level.Settings.Clone();

        settings.GameVersion = TRVersion.Game.TR4;
        editor.UpdateLevelSettingsWithUndo(settings);
        editor.EditorEventRaised += eventObject => versionEvents += eventObject is Editor.GameVersionChangedEvent ? 1 : 0;

        editor.UndoManager.Undo();

        Assert.AreEqual(TRVersion.Game.TombEngine, editor.Level.Settings.GameVersion);
        Assert.AreEqual(1, versionEvents);

        editor.UndoManager.Redo();

        Assert.AreEqual(TRVersion.Game.TR4, editor.Level.Settings.GameVersion);
        Assert.AreEqual(2, versionEvents);
    }

    [TestMethod]
    public void AChangeToAnEngineWithScriptIds_GivesTheObjectsTheIdsThatTheyLack()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR4);
        Room room = editor.SelectedRoom;
        PositionAndScriptBasedObjectInstance[] objects = [new CameraInstance(), new SinkInstance { ScriptId = 0 }, new CameraInstance()];

        foreach (PositionAndScriptBasedObjectInstance instance in objects)
            room.AddObject(editor.Level, instance);

        string Ids() => string.Join(", ", objects.Select(static instance => instance.ScriptId?.ToString() ?? "none"));

        LevelSettings settings = editor.Level.Settings.Clone();
        settings.GameVersion = TRVersion.Game.TRNG;
        editor.UpdateLevelSettingsWithUndo(settings);

        Assert.AreEqual("1, 0, 2", Ids(), "An ID that an object has already stays.");

        editor.UndoManager.Undo();

        Assert.AreEqual((TRVersion.Game.TR4, "none, 0, none"), (editor.Level.Settings.GameVersion, Ids()));
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The change is one step.");

        editor.UndoManager.Redo();

        Assert.AreEqual((TRVersion.Game.TRNG, "1, 0, 2"), (editor.Level.Settings.GameVersion, Ids()));

        settings = editor.Level.Settings.Clone();
        settings.GameVersion = TRVersion.Game.TR4;
        editor.UpdateLevelSettingsWithUndo(settings);

        Assert.AreEqual("1, 0, 2", Ids(), "The way back takes no ID.");
    }

    [TestMethod]
    public void AChangeToAnEngineWithScriptIds_TellsWhichObjectsGotNone_WhenTheIdsRunOut()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR4);
        int places = editor.Level.GlobalScriptingIdsTable.Length;

        for (int index = 0; index < places + 2; index++)
            editor.SelectedRoom.AddObject(editor.Level, new CameraInstance());

        var events = new EditorEventLog();
        editor.EditorEventRaised += events.Add;

        LevelSettings settings = editor.Level.Settings.Clone();
        settings.GameVersion = TRVersion.Game.TRNG;
        editor.UpdateLevelSettingsWithUndo(settings);

        Assert.AreEqual(2, editor.SelectedRoom.Objects.OfType<CameraInstance>().Count(static camera => camera.ScriptId is null));
        StringAssert.Contains(events.OfType<Editor.MessageEvent>().Single().Message, "2 objects got none");
    }

    [TestMethod]
    public void RemovedTextureComesBackWithItsFaces()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var texture = AddTexture(editor);
        var kept = AddTexture(editor);

        PaintFace(room, 2, 2, SectorFace.Floor, texture);
        PaintFace(room, 3, 2, SectorFace.Ceiling, texture);
        PaintFace(room, 4, 2, SectorFace.Floor, kept);

        var before = Describe(editor.Level, room);
        var events = new EditorEventLog();

        RemoveTexture(editor, texture);

        var after = Describe(editor.Level, room);

        Assert.IsNull(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsNull(room.Sectors[3, 2].GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.AreSame(kept, room.Sectors[4, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(editor.Level.Settings.Textures.Any(item => ReferenceEquals(item, texture)));

        editor.EditorEventRaised += events.Add;
        editor.UndoManager.Undo();

        Assert.AreEqual(before, Describe(editor.Level, room));
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(texture, room.Sectors[3, 2].GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.IsTrue(editor.Level.Settings.Textures.Any(item => ReferenceEquals(item, texture)));
        Assert.IsTrue(events.OfType<Editor.LoadedTexturesChangedEvent>().Any());
        Assert.IsTrue(events.OfType<Editor.RoomTextureChangedEvent>().Any(changed => changed.Room == room));

        editor.UndoManager.Redo();

        Assert.AreEqual(after, Describe(editor.Level, room));

        // The redo made the same destruction again, so it can be undone again.
        editor.UndoManager.Undo();

        Assert.AreEqual(before, Describe(editor.Level, room));
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void EditedTextureGetsItsOldValuesBack()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var texture = AddTexture(editor);

        texture.BumpPath = "old.png";

        var settings = editor.Level.Settings.Clone();

        settings.Textures[0].BumpPath = "new.png";
        editor.UpdateLevelSettingsWithUndo(settings);

        // The live texture object keeps its identity and takes the values of the new settings.
        Assert.AreSame(texture, editor.Level.Settings.Textures[0]);
        Assert.AreEqual("new.png", texture.BumpPath);

        editor.UndoManager.Undo();

        Assert.AreSame(texture, editor.Level.Settings.Textures[0]);
        Assert.AreEqual("old.png", texture.BumpPath);
    }

    [TestMethod]
    public void OlderGeometryEntryStaysValidAfterTheTextureComesBack()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var texture = AddTexture(editor);
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        PaintFace(room, 2, 2, SectorFace.Floor, texture);
        PaintFace(room, 3, 3, SectorFace.Floor, texture);

        // An older step that holds the textured sectors, and the action it protects.
        editor.UndoManager.PushGeometryChanged(room);
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        RemoveTexture(editor, texture);

        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(texture, room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void RemovedImportedGeometryComesBackWithItsInstances()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var geometry = new ImportedGeometry();
        var other = new ImportedGeometry();

        editor.Level.Settings.ImportedGeometries.Add(geometry);
        editor.Level.Settings.ImportedGeometries.Add(other);

        var using1 = AddGeometryInstance(editor, room, geometry);
        var using2 = AddGeometryInstance(editor, room, geometry);
        var unrelated = AddGeometryInstance(editor, room, other);
        var events = new EditorEventLog();

        var settings = editor.Level.Settings.Clone();

        settings.ImportedGeometries.RemoveAll(item => item.UniqueID == geometry.UniqueID);
        editor.UpdateLevelSettingsWithUndo(settings);

        Assert.IsNull(using1.Model);
        Assert.IsNull(using2.Model);
        Assert.AreSame(other, unrelated.Model);

        editor.EditorEventRaised += events.Add;
        editor.UndoManager.Undo();

        Assert.AreSame(geometry, using1.Model);
        Assert.AreSame(geometry, using2.Model);
        Assert.AreSame(other, unrelated.Model);
        Assert.IsTrue(editor.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, geometry)));
        Assert.IsTrue(editor.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, other)));
        Assert.IsTrue(events.OfType<Editor.LoadedImportedGeometriesChangedEvent>().Any());
        Assert.AreEqual(2, events.OfType<Editor.ObjectChangedEvent>().Count(changed => changed.Object == using1 || changed.Object == using2));

        editor.UndoManager.Redo();

        Assert.IsNull(using1.Model);
        Assert.IsNull(using2.Model);
        Assert.AreSame(other, unrelated.Model);

        editor.UndoManager.Undo();

        Assert.AreSame(geometry, using1.Model);
        Assert.AreSame(geometry, using2.Model);
    }

    [TestMethod]
    public void OlderGeometryInstanceEntryStaysValid()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var geometry = new ImportedGeometry();

        editor.Level.Settings.ImportedGeometries.Add(geometry);

        var instance = AddGeometryInstance(editor, room, geometry);
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        // An older step that holds the instance and its model.
        editor.UndoManager.PushObjectPropertyChanged(instance);
        instance.Scale = 2.0f;

        var settings = editor.Level.Settings.Clone();

        settings.ImportedGeometries.Clear();
        editor.UpdateLevelSettingsWithUndo(settings);

        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(geometry, instance.Model);
        Assert.AreEqual(1.0f, instance.Scale);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void CompanionStepsAreUndoneWithTheSettings()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var oldGeometry = new ImportedGeometry();
        var newGeometry = new ImportedGeometry();

        editor.Level.Settings.ImportedGeometries.Add(oldGeometry);

        var instance = AddGeometryInstance(editor, room, oldGeometry);
        var companion = new ChangeObjectPropertyUndoInstance(editor.UndoManager, instance);
        var settings = editor.Level.Settings.Clone();

        // What the imported geometry dialog does: it adds a model, assigns it and applies the settings.
        settings.ImportedGeometries.Add(newGeometry);
        instance.Model = newGeometry;
        editor.UpdateLevelSettingsWithUndo(settings, companion);

        editor.UndoManager.Undo();

        Assert.AreSame(oldGeometry, instance.Model);
        Assert.IsFalse(editor.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, newGeometry)));
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.AreSame(newGeometry, instance.Model);
        Assert.IsTrue(editor.Level.Settings.ImportedGeometries.Any(item => ReferenceEquals(item, newGeometry)));
    }

    [TestMethod]
    public void ResourcesAddedAfterTheStepSurviveItsUndo()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var removed = AddTexture(editor);
        var changed = editor.Level.Settings.Clone();

        changed.FastMode = true;
        changed.Textures.Clear();
        editor.UpdateLevelSettingsWithUndo(changed);

        // Pasting adds resources without an undo step. Undoing the older step must not remove them again.
        var pasted = new LevelTexture();

        editor.Level.Settings.Textures.Add(pasted);
        PaintFace(room, 2, 2, SectorFace.Floor, pasted);

        editor.UndoManager.Undo();

        Assert.IsFalse(editor.Level.Settings.FastMode);
        Assert.IsTrue(editor.Level.Settings.Textures.Any(item => ReferenceEquals(item, removed)));
        Assert.IsTrue(editor.Level.Settings.Textures.Any(item => ReferenceEquals(item, pasted)));
        Assert.AreSame(pasted, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void ValuesThatOtherPartsOwnSurviveTheUndo()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var settings = editor.Level.Settings.Clone();

        settings.FastMode = true;
        editor.UpdateLevelSettingsWithUndo(settings);

        editor.Level.Settings.LevelFilePath = "Saved.prj2";
        editor.Level.Settings.Favorites.Add("Favorite");
        editor.Level.Settings.GlobalEventSets.Add(new GlobalEventSet { Name = "Set" });

        editor.UndoManager.Undo();

        Assert.IsFalse(editor.Level.Settings.FastMode);
        Assert.AreEqual("Saved.prj2", editor.Level.Settings.LevelFilePath);
        Assert.IsTrue(editor.Level.Settings.Favorites.Contains("Favorite"));
        Assert.AreEqual(1, editor.Level.Settings.GlobalEventSets.Count);
    }

    [TestMethod]
    public void PlainUpdatePushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var texture = AddTexture(editor);
        var settings = editor.Level.Settings.Clone();

        settings.FastMode = true;
        settings.Textures.Clear();
        editor.UpdateLevelSettings(settings);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.Level.Settings.Textures.Contains(texture));
    }

    [TestMethod]
    public void APastedObject_TakesItsImportedGeometryAwayWithIt()
    {
        ObjectClipboardData clipboard;

        using (var source = UndoTestSupport.CreateEditor())
        {
            var geometry = new ImportedGeometry();

            source.Level.Settings.ImportedGeometries.Add(geometry);
            source.SelectedObject = AddGeometryInstance(source, source.SelectedRoom, geometry);
            clipboard = new ObjectClipboardData(source);
        }

        using var target = UndoTestSupport.CreateEditor();

        // A look at the clipboard, which tells whether the user has to choose a place.
        Assert.IsNotNull(clipboard.MergeGetSingleObject(target, mergeSettings: false));
        Assert.AreEqual(0, target.Level.Settings.ImportedGeometries.Count);
        Assert.IsFalse(target.UndoManager.UndoPossible);

        ObjectPlacement.Place(target, new EditorActionPlace(false, (_, _) => clipboard.MergeGetSingleObject(target)), target.SelectedRoom, new VectorInt2(3, 3));

        AssertPasted(1);
        target.UndoManager.Undo();
        AssertPasted(0);
        Assert.IsFalse(target.UndoManager.UndoPossible);
        target.UndoManager.Redo();
        AssertPasted(1);

        void AssertPasted(int count)
        {
            Assert.AreEqual(count, target.Level.Settings.ImportedGeometries.Count);
            Assert.AreEqual(count, target.SelectedRoom.Objects.OfType<ImportedGeometryInstance>().Count(instance => instance.Model == target.Level.Settings.ImportedGeometries[0]));
        }
    }

    [TestMethod]
    public void PastedRooms_TakeTheirTexturesAndEventSetsAwayWithThem()
    {
        RoomClipboardData clipboard;

        using (var source = UndoTestSupport.CreateEditor())
        {
            var texture = AddTexture(source);

            PaintFace(source.SelectedRoom, 2, 2, SectorFace.Floor, texture);

            var events = new VolumeEventSet { Name = "Pasted set" };

            source.Level.Settings.VolumeEventSets.Add(events);
            _ = source.SelectedRoom.AddObject(source.Level, new BoxVolumeInstance { EventSet = events });
            source.SelectRoom(source.SelectedRoom);
            clipboard = new RoomClipboardData(source);
        }

        using var target = UndoTestSupport.CreateEditor();

        clipboard.MergeInto(target, new VectorInt2(20, 0));

        AssertPasted(1);
        target.UndoManager.Undo();
        AssertPasted(0);
        Assert.IsFalse(target.UndoManager.UndoPossible);
        target.UndoManager.Redo();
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

        using (var source = UndoTestSupport.CreateEditor())
        {
            VolumeEventSet events = CreateSet("close");
            var volume = new BoxVolumeInstance { EventSet = events };

            source.Level.Settings.VolumeEventSets.Add(events);
            _ = source.SelectedRoom.AddObject(source.Level, volume);
            source.SelectRoom(source.SelectedRoom);
            rooms = new RoomClipboardData(source);
            source.SelectedObject = volume;
            objects = new ObjectClipboardData(source);
        }

        using var target = UndoTestSupport.CreateEditor();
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
                _ = rooms.MergeInto(target, new VectorInt2(x, 0));
            else
                _ = target.SelectedRoom.AddObject(target.Level, objects.MergeGetSingleObject(target));
        }
    }

    [TestMethod]
    public void EditsMadeElsewhereSurviveTheUndo()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var texture = AddTexture(editor);

        editor.Level.Settings.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "Water", Frames = [new AnimatedTextureFrame { Texture = texture }] });

        var viewModel = new LevelSettingsWindowViewModel(editor);

        viewModel.TenLuaScriptFile = "Scripts/Changed.lua";
        viewModel.OkCommand.Execute(null);

        // The animated texture window edits the sets in place, the texture map menu sets the default texture, the material menu adds
        // merge entries and the compiler adds sounds.
        var live = editor.Level.Settings;

        live.AnimatedTextureSets[0].Fps = 30.0f;
        live.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "Lava" });
        live.DefaultTexture = TextureAreaOf(live.Textures[0]);
        live.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(9, true, false, true, false, live));
        live.SelectedSounds.Add(99);

        editor.UndoManager.Undo();

        Assert.AreNotEqual("Scripts/Changed.lua", editor.Level.Settings.TenLuaScriptFile);
        AssertOutsideEditsSurvive(editor.Level.Settings);

        editor.UndoManager.Redo();

        Assert.AreEqual("Scripts/Changed.lua", editor.Level.Settings.TenLuaScriptFile);
        AssertOutsideEditsSurvive(editor.Level.Settings);
    }

    [TestMethod]
    public void AnimatedTextureFramesComeBackWithTheRemovedTexture()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var removed = AddTexture(editor);
        var kept = AddTexture(editor);

        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Both", removed, kept));
        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Only", removed));
        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Kept", kept));

        RemoveTexture(editor, removed);

        Assert.AreEqual("Both:K|Kept:K", DescribeAnimatedSets(editor.Level.Settings, removed, kept));

        editor.UndoManager.Undo();

        Assert.AreEqual("Both:RK|Only:R|Kept:K", DescribeAnimatedSets(editor.Level.Settings, removed, kept));

        editor.UndoManager.Redo();

        Assert.AreEqual("Both:K|Kept:K", DescribeAnimatedSets(editor.Level.Settings, removed, kept));

        // The animated texture window edits a set after the removal. The undo keeps that edit and still puts the frames back.
        editor.Level.Settings.AnimatedTextureSets[0].Fps = 30.0f;
        editor.UndoManager.Undo();

        Assert.AreEqual("Both:RK|Only:R|Kept:K", DescribeAnimatedSets(editor.Level.Settings, removed, kept));
        Assert.AreEqual(30.0f, editor.Level.Settings.AnimatedTextureSets[0].Fps);
    }

    [TestMethod]
    public void RedoAfterAnEditDoesNotBringBackFramesOfTheRemovedTexture()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var removed = AddTexture(editor);
        var kept = AddTexture(editor);

        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Both", removed, kept));
        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Only", removed));

        RemoveTexture(editor, removed);
        editor.UndoManager.Undo();

        // The animated texture window edits a set, which is no undo step. The redo keeps the live sets and strips the texture again.
        editor.Level.Settings.AnimatedTextureSets[0].Fps = 30.0f;
        editor.UndoManager.Redo();

        Assert.AreEqual("Both:K", DescribeAnimatedSets(editor.Level.Settings, removed, kept));
        Assert.AreEqual(30.0f, editor.Level.Settings.AnimatedTextureSets[0].Fps);
        AssertNoFrameOfAMissingTexture(editor.Level.Settings);
    }

    [TestMethod]
    public void NoFrameEverReferencesAMissingTextureThroughUndoAndRedoWithEdits()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var removed = AddTexture(editor);
        var kept = AddTexture(editor);

        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Both", removed, kept));
        editor.Level.Settings.AnimatedTextureSets.Add(CreateAnimatedSet("Only", removed));

        RemoveTexture(editor, removed);

        for (int round = 0; round < 3; round++)
        {
            editor.UndoManager.Undo();
            AssertNoFrameOfAMissingTexture(editor.Level.Settings);

            // An edit between the steps makes the next restore keep the live sets.
            if (round != 1)
                editor.Level.Settings.AnimatedTextureSets[0].Fps = 30.0f + round;

            editor.UndoManager.Redo();
            AssertNoFrameOfAMissingTexture(editor.Level.Settings);
            Assert.AreEqual("Both:K", DescribeAnimatedSets(editor.Level.Settings, removed, kept));
        }

        editor.UndoManager.Undo();

        Assert.AreEqual("Both:RK|Only:R", DescribeAnimatedSets(editor.Level.Settings, removed, kept));
        AssertNoFrameOfAMissingTexture(editor.Level.Settings);
    }

    [TestMethod]
    public void KeptValuesAreReportedWhenNothingElseWasRestored()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var events = new EditorEventLog();
        var settings = editor.Level.Settings.Clone();

        settings.TenLuaScriptFile = "Scripts/Step.lua";
        editor.UpdateLevelSettingsWithUndo(settings);

        // Something else changes the same value afterwards.
        editor.Level.Settings.TenLuaScriptFile = "Scripts/Elsewhere.lua";
        editor.EditorEventRaised += events.Add;
        editor.UndoManager.Undo();

        Assert.AreEqual("Scripts/Elsewhere.lua", editor.Level.Settings.TenLuaScriptFile);
        Assert.AreEqual(1, events.OfType<Editor.MessageEvent>().Count(message => message.Message.Contains("changed elsewhere")));
    }

    [TestMethod]
    public void KeptValuesAreNotReportedWhenOtherValuesWereRestored()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var events = new EditorEventLog();
        var settings = editor.Level.Settings.Clone();

        settings.TenLuaScriptFile = "Scripts/Step.lua";
        settings.FastMode = true;
        editor.UpdateLevelSettingsWithUndo(settings);

        editor.Level.Settings.TenLuaScriptFile = "Scripts/Elsewhere.lua";
        editor.EditorEventRaised += events.Add;
        editor.UndoManager.Undo();

        Assert.AreEqual("Scripts/Elsewhere.lua", editor.Level.Settings.TenLuaScriptFile);
        Assert.IsFalse(editor.Level.Settings.FastMode);
        Assert.AreEqual(0, events.OfType<Editor.MessageEvent>().Count());
    }

    [TestMethod]
    public void OriginalResourceComesBackWhenItWasRemovedWithoutAStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var texture = AddTexture(editor);

        texture.BumpPath = "old.png";

        var settings = editor.Level.Settings.Clone();

        settings.Textures[0].BumpPath = "new.png";
        editor.UpdateLevelSettingsWithUndo(settings);

        // RemoveTexture and RemoveWads have no undo step. Older entries still hold the original object.
        editor.Level.Settings.Textures.Remove(texture);

        editor.UndoManager.Undo();

        Assert.AreEqual(1, editor.Level.Settings.Textures.Count);
        Assert.AreSame(texture, editor.Level.Settings.Textures[0]);
        Assert.AreEqual("old.png", texture.BumpPath);
    }

    [TestMethod]
    public void RestoredResourcesKeepTheirPlaceInTheList()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var wads = new[] { new ReferencedWad(), new ReferencedWad(), new ReferencedWad() };
        var textures = new[] { AddTexture(editor), AddTexture(editor), AddTexture(editor) };

        editor.Level.Settings.Wads.AddRange(wads);

        var settings = editor.Level.Settings.Clone();

        settings.Wads.RemoveAt(1);
        settings.Textures.RemoveAt(0);
        editor.UpdateLevelSettingsWithUndo(settings);

        // A resource that arrives later is appended.
        var later = AddTexture(editor);

        editor.UndoManager.Undo();

        CollectionAssert.AreEqual(wads, editor.Level.Settings.Wads, ReferenceComparer.Instance);
        CollectionAssert.AreEqual(new[] { textures[0], textures[1], textures[2], later }, editor.Level.Settings.Textures, ReferenceComparer.Instance);
    }

    [TestMethod]
    public void CompanionStepIsPushedWhenTheSettingsDidNotChange()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var first = new ImportedGeometry();
        var second = new ImportedGeometry();

        editor.Level.Settings.ImportedGeometries.Add(first);
        editor.Level.Settings.ImportedGeometries.Add(second);

        var instance = AddGeometryInstance(editor, room, first);
        var companion = new ChangeObjectPropertyUndoInstance(editor.UndoManager, instance);

        // The dialog picks a model that is loaded already, so the settings stay as they are.
        instance.Model = second;
        instance.LightingModel = ImportedGeometryLightingModel.VertexColors;
        instance.Hidden = true;
        instance.SharpEdges = true;
        instance.UseAlphaTestInsteadOfAlphaBlend = true;
        editor.UpdateLevelSettingsWithUndo(editor.Level.Settings.Clone(), companion);

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreSame(first, instance.Model);
        Assert.AreEqual(ImportedGeometryLightingModel.CalculateFromLightsInRoom, instance.LightingModel);
        Assert.IsFalse(instance.Hidden);
        Assert.IsFalse(instance.SharpEdges);
        Assert.IsFalse(instance.UseAlphaTestInsteadOfAlphaBlend);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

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
        using var editor = UndoTestSupport.CreateEditor();

        editor.Level.Settings.SelectedSounds.Add(7);
        AddEveryKindOfSetting(editor);

        // The window keeps only the merge entries of static meshes that a wad holds.
        editor.Level.Settings.AutoStaticMeshMerges.Clear();

        var viewModel = new LevelSettingsWindowViewModel(editor);

        // Apply and OK without a change push nothing, whatever the level holds.
        viewModel.ApplyCommand.Execute(null);

        Assert.IsFalse(editor.UndoManager.UndoPossible);

        viewModel.TenLuaScriptFile = "Scripts/Applied.lua";
        viewModel.ApplyCommand.Execute(null);

        Assert.AreEqual("Scripts/Applied.lua", editor.Level.Settings.TenLuaScriptFile);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        // Apply again without a change and then change once more: only the change makes a step.
        viewModel.ApplyCommand.Execute(null);

        Assert.AreEqual(1, CountUndoSteps(editor));

        viewModel.TenLuaScriptFile = "Scripts/Confirmed.lua";
        viewModel.OkCommand.Execute(null);

        Assert.AreEqual(2, CountUndoSteps(editor));
        Assert.AreEqual("Scripts/Confirmed.lua", editor.Level.Settings.TenLuaScriptFile);

        editor.UndoManager.Undo();

        Assert.AreEqual("Scripts/Applied.lua", editor.Level.Settings.TenLuaScriptFile);

        editor.UndoManager.Undo();

        Assert.AreNotEqual("Scripts/Applied.lua", editor.Level.Settings.TenLuaScriptFile);
        CollectionAssert.AreEqual(new[] { 7 }, editor.Level.Settings.SelectedSounds);
    }

    [TestMethod]
    public void SettingsWindowKeepsItsOwnSettingsAfterApply()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = new LevelSettingsWindowViewModel(editor);

        viewModel.TenLuaScriptFile = "Scripts/Applied.lua";
        viewModel.ApplyCommand.Execute(null);

        // Edits after Apply reach the level only with the next Apply, because Apply passes a copy.
        viewModel.TenLuaScriptFile = "Scripts/Later.lua";

        Assert.AreEqual("Scripts/Applied.lua", editor.Level.Settings.TenLuaScriptFile);

        viewModel.ApplyCommand.Execute(null);

        Assert.AreEqual("Scripts/Later.lua", editor.Level.Settings.TenLuaScriptFile);

        editor.UndoManager.Undo();

        Assert.AreEqual("Scripts/Applied.lua", editor.Level.Settings.TenLuaScriptFile);
    }

    // A wad, a sound catalog, an animated texture set, an automatic merge entry, a default texture and sound paths, so that the
    // comparison of every kind of setting is part of the test.
    private static void AddEveryKindOfSetting(Editor editor)
    {
        var settings = editor.Level.Settings;
        var texture = AddTexture(editor);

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

    private static int CountUndoSteps(Editor editor)
    {
        int steps = 0;

        while (editor.UndoManager.UndoPossible)
        {
            editor.UndoManager.Undo();
            steps++;
        }

        while (editor.UndoManager.RedoPossible)
            editor.UndoManager.Redo();

        return steps;
    }

    private static void RemoveTexture(Editor editor, LevelTexture texture)
    {
        var settings = editor.Level.Settings.Clone();

        settings.Textures.RemoveAll(item => item.UniqueID == texture.UniqueID);
        editor.UpdateLevelSettingsWithUndo(settings);
    }

    private static LevelTexture AddTexture(Editor editor)
    {
        var texture = new LevelTexture();

        editor.Level.Settings.Textures.Add(texture);
        return texture;
    }

    private static ImportedGeometryInstance AddGeometryInstance(Editor editor, Room room, ImportedGeometry geometry)
    {
        var instance = new ImportedGeometryInstance { Model = geometry };

        room.AddObject(editor.Level, instance);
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
