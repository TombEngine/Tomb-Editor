using System.Numerics;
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

        editor.Level.Settings.Textures.Add(new LevelTexture());
        editor.Level.Settings.WadSoundPaths.Add(new WadSoundPath("Extra"));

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
        var events = new List<IEditorEvent>();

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
        var events = new List<IEditorEvent>();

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
    public void PastingObjectsPushesNothingForTheSettings()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var geometry = new ImportedGeometry();

        editor.Level.Settings.ImportedGeometries.Add(geometry);

        var instance = AddGeometryInstance(editor, room, geometry);

        editor.SelectedObject = instance;

        var clipboard = new ObjectClipboardData(editor);

        var pasted = clipboard.MergeGetSingleObject(editor);

        Assert.IsNotNull(pasted);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void PastingRoomsPushesNothingForTheSettings()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var texture = AddTexture(editor);

        PaintFace(editor.SelectedRoom, 2, 2, SectorFace.Floor, texture);
        editor.SelectRoom(editor.SelectedRoom);

        var clipboard = new RoomClipboardData(editor);

        clipboard.MergeInto(editor, new VectorInt2(20, 0));

        Assert.IsFalse(editor.UndoManager.UndoPossible);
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

        var viewModel = new LevelSettingsWindowViewModel(editor);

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
    {
        var area = new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(0.0f, 0.0f),
            TexCoord1 = new Vector2(1.0f, 0.0f),
            TexCoord2 = new Vector2(1.0f, 1.0f),
            TexCoord3 = new Vector2(0.0f, 1.0f)
        };

        room.Sectors[x, z].SetFaceTexture(face, area);
    }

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
