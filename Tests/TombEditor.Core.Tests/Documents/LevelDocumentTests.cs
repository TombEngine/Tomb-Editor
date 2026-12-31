using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Documents;

/// <summary>
/// The level document of a level session: the unsaved flag is announced once per change, a change of the level marks the level and reaches the services of the session before
/// the other recipients, the apply of level settings announces each part that changed and a replaced settings object last, the step height follows the engine and the settings, and
/// a document whose session ended announces and applies nothing.
/// </summary>
[TestClass]
public sealed class LevelDocumentTests
{
    [TestMethod]
    public void TheUnsavedFlagIsAnnouncedOncePerChange_AndAnEqualMarkSendsNothing()
    {
        using var rig = new DocumentsRig();
        List<UnsavedChangesChangedMessage> changes = rig.Record<UnsavedChangesChangedMessage>();

        rig.Document.MarkSaved();
        rig.Document.MarkChanged();
        rig.Document.MarkChanged();
        rig.Document.MarkSaved();

        CollectionAssert.AreEqual(new[] { new UnsavedChangesChangedMessage(false, true), new UnsavedChangesChangedMessage(true, false) }, changes);
        Assert.IsFalse(rig.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void AChangeMarksTheLevelFirst_ThenReachesTheServicesOfTheSession_ThenTheOtherRecipients()
    {
        using var rig = new DocumentsRig();
        Room room = rig.Document.Level.Rooms[0];
        var heard = new List<string>();
        var session = new object();
        var view = new object();

        rig.Messenger.Register<object, UnsavedChangesChangedMessage>(view, (_, message) => heard.Add("unsaved " + message.Current));
        rig.Messenger.Register<object, RoomGeometryChangedMessage>(view, (_, _) => heard.Add("view"));
        rig.Messenger.RegisterInSession<object, RoomGeometryChangedMessage>(session, rig.Host.Current!, (_, _) => heard.Add("session"));

        rig.Document.Announce(new RoomGeometryChangedMessage(room));
        rig.Document.Announce(new RoomGeometryChangedMessage(room));

        CollectionAssert.AreEqual(new[] { "unsaved True", "session", "view", "session", "view" }, heard, "The level is marked once, and each change reaches the session first.");
        Assert.IsTrue(rig.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void AChangeFromAnotherThreadIsAnnouncedOnTheUiThread_BeforeItsCallerGoesOn()
    {
        using var uiThread = new UiThread();
        using var rig = new DocumentsRig(dispatcher: uiThread);
        var threads = new List<int>();
        var service = new object();
        var view = new object();

        rig.Messenger.RegisterInSession<object, RoomListChangedMessage>(service, rig.Host.Current!, (_, _) => threads.Add(Environment.CurrentManagedThreadId));
        rig.Messenger.Register<object, RoomListChangedMessage>(view, (_, _) => threads.Add(Environment.CurrentManagedThreadId));

        rig.Messenger.RegisterInSession<object, LevelFileNameChangedMessage>(service, rig.Host.Current!, (_, _) => threads.Add(Environment.CurrentManagedThreadId));
        rig.Messenger.Register<object, LevelFileNameChangedMessage>(view, (_, _) => threads.Add(Environment.CurrentManagedThreadId));
        rig.Document.AnnounceFileName();

        Assert.IsFalse(rig.Document.HasUnsavedChanges, "The name of the file is no part of the level.");

        rig.Document.AnnounceRoomListChange();

        CollectionAssert.AreEqual(new[] { uiThread.Id, uiThread.Id, uiThread.Id, uiThread.Id }, threads);

        uiThread.Invoke(rig.Document.AnnounceRoomListChange);

        Assert.AreEqual(6, threads.Count);
    }

    [TestMethod]
    public void AChangeReachesOnlyTheServicesOfItsOwnSession()
    {
        using var rig = new DocumentsRig();
        LevelSession first = rig.Host.Current!;
        int heardByFirst = 0;
        int heardBySecond = 0;
        var firstService = new object();
        var secondService = new object();

        rig.Messenger.RegisterInSession<object, RoomListChangedMessage>(firstService, first, (_, _) => heardByFirst++);

        LevelSession second = rig.Opener.Open(Level.CreateSimpleLevel());

        rig.Messenger.RegisterInSession<object, RoomListChangedMessage>(secondService, second, (_, _) => heardBySecond++);
        rig.Document.Announce(new RoomListChangedMessage());

        Assert.AreEqual(0, heardByFirst, "A service of another session hears nothing of this level.");
        Assert.AreEqual(1, heardBySecond);
    }

    [TestMethod]
    public void OnlyTheChangeNoticesOfTheLevelCanBeAnnounced_SoAMessageAboutTheDocumentOrTheStatisticsMarksNothing()
    {
        string[] changes = typeof(ILevelChange).Assembly.GetTypes()
            .Where(type => type.IsClass && typeof(ILevelChange).IsAssignableFrom(type))
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        CollectionAssert.AreEqual(new[]
        {
            "AnimatedTexturesChangedMessage", "BumpmapsChangedMessage", "EventSetsChangedMessage", "GameVersionChangedMessage",
            "LoadedImportedGeometriesChangedMessage", "LoadedScriptsChangedMessage", "LoadedSoundCatalogsChangedMessage", "LoadedTexturesChangedMessage",
            "LoadedWadsChangedMessage", "MergedStaticsChangedMessage", "ObjectChangedMessage", "RoomGeometryChangedMessage", "RoomListChangedMessage",
            "RoomPositionChangedMessage", "RoomPropertiesChangedMessage", "RoomSectorPropertiesChangedMessage", "RoomTextureChangedMessage", "TextureSoundsChangedMessage",
        }, changes);

        Type change = typeof(ILevelDocument).GetMethod(nameof(ILevelDocument.Announce))!.GetGenericArguments()[0];

        CollectionAssert.Contains(change.GetGenericParameterConstraints(), typeof(ILevelChange), "Announce takes only a change of the level.");
        Assert.IsFalse(typeof(ILevelChange).IsAssignableFrom(typeof(UnsavedChangesChangedMessage)));
        Assert.IsFalse(typeof(ILevelChange).IsAssignableFrom(typeof(TombEditor.Statistics.LevelStatisticsChangedMessage)));
    }

    [TestMethod]
    public void AnApplyAnnouncesOnlyWhatChanged_AndTheReplacedSettingsLast()
    {
        using var rig = new DocumentsRig();
        Level level = rig.Document.Level;
        LevelSettings previous = level.Settings;
        LevelSettings next = previous.Clone();
        List<object> messages = rig.RecordAll();

        next.GameVersion = TRVersion.Game.TombEngine;
        rig.Document.UpdateLevelSettings(next);

        Assert.AreEqual(4, messages.Count);

        var applied = (LevelSettingsAppliedMessage)messages[0];

        Assert.AreSame(previous, applied.Previous);
        Assert.AreSame(next, applied.Current);
        Assert.IsTrue(applied.Changes.GameVersion);
        Assert.IsFalse(applied.Changes.Wads || applied.Changes.Textures || applied.Changes.LevelFile, "Only the game version differs.");
        Assert.AreEqual(0, applied.ChangedObjects.Count);
        Assert.AreEqual(new UnsavedChangesChangedMessage(false, true), messages[1]);
        Assert.AreEqual(new GameVersionChangedMessage(), messages[2]);
        Assert.AreEqual(new LevelSettingsReplacedMessage(previous, next), messages[3]);
        Assert.AreSame(next, level.Settings);
    }

    [TestMethod]
    public void AnApplyThatChangesNothing_StillMarksTheLevelBeforeItAnnouncesTheReplacedSettings()
    {
        using var rig = new DocumentsRig();
        List<object> messages = rig.RecordAll();

        rig.Document.UpdateLevelSettings(rig.Document.Level.Settings.Clone());

        CollectionAssert.AreEqual(
            new[] { typeof(LevelSettingsAppliedMessage), typeof(UnsavedChangesChangedMessage), typeof(LevelSettingsReplacedMessage) },
            messages.Select(static message => message.GetType()).ToArray());
    }

    [TestMethod]
    public void AnApplyThatChangesEverything_AnnouncesThePartsInTheirOrder_ThenLightsTheRoomsAgain()
    {
        using var rig = new DocumentsRig();
        Level level = rig.Document.Level;
        var geometry = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = geometry };

        _ = rig.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, true).Result;
        rig.Modes.SwitchMode(EditorMode.Lighting);
        level.Settings.ImportedGeometries.Add(geometry);
        level.Rooms[0].AddObject(level, instance);

        LevelSettings next = level.Settings.Clone();

        next.ImportedGeometries.Clear();
        next.Textures.Add(new LevelTexture());
        next.Wads.Add(new ReferencedWad());
        next.SoundCatalogs.Add(new ReferencedSoundCatalog());
        next.AnimatedTextureSets.Add(new AnimatedTextureSet());
        next.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(7, merge: true, interpretShadesAsEffect: false, tintAsAmbient: false, clearShades: false, next));
        next.LevelFilePath = "C:\\Levels\\Other.prj2";
        next.GameVersion = TRVersion.Game.TombEngine;
        next.OverrideIndividualLightQualitySettings = true;

        List<object> messages = rig.RecordAll();

        rig.Document.UpdateLevelSettings(next);

        CollectionAssert.AreEqual(
            new[]
            {
                typeof(LevelSettingsAppliedMessage), typeof(UnsavedChangesChangedMessage), typeof(ObjectChangedMessage), typeof(LoadedImportedGeometriesChangedMessage),
                typeof(LoadedTexturesChangedMessage), typeof(LoadedWadsChangedMessage), typeof(LoadedSoundCatalogsChangedMessage), typeof(AnimatedTexturesChangedMessage),
                typeof(MergedStaticsChangedMessage), typeof(LevelFileNameChangedMessage), typeof(GameVersionChangedMessage), typeof(RoomsRelitMessage),
                typeof(LevelSettingsReplacedMessage)
            },
            messages.Select(static message => message.GetType()).ToArray());
        Assert.AreEqual(new ObjectChangedMessage(level.Rooms[0], instance, ObjectChangeType.Change), messages[2]);
        Assert.IsFalse(messages.OfType<LoadedImportedGeometriesChangedMessage>().Single().WatchFiles, "The watcher of the level files follows the applied settings by itself.");
    }

    [TestMethod]
    public void AnotherQualityOfTheLights_LeavesTheRoomsAsTheyAre_WhileTheLightPreviewIsOfLowQuality()
    {
        using var rig = new DocumentsRig();
        Room room = rig.Document.Level.Rooms[0];
        LevelSettings next = rig.Document.Level.Settings.Clone();

        _ = rig.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, false).Result;
        room.RebuildLighting(highQualityLighting: false);
        next.OverrideIndividualLightQualitySettings = true;
        rig.Document.UpdateLevelSettings(next);

        Assert.IsFalse(room.PendingRelight);
    }

    [TestMethod]
    public void AnApplyThatDropsImportedGeometry_NamesTheObjectsThatLostTheirModel_WhenTheLevelHasTheNewSettings()
    {
        using var rig = new DocumentsRig();
        Level level = rig.Document.Level;
        var geometry = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = geometry };
        LevelSettings? settingsSeen = null;

        level.Settings.ImportedGeometries.Add(geometry);
        level.Rooms[0].AddObject(level, instance);

        LevelSettings next = level.Settings.Clone();
        List<LevelSettingsAppliedMessage> applied = rig.Record<LevelSettingsAppliedMessage>();

        rig.Messenger.Register<DocumentsRig, LevelSettingsAppliedMessage>(rig, (_, _) => settingsSeen = level.Settings);
        next.ImportedGeometries.Clear();
        rig.Document.UpdateLevelSettings(next);

        Assert.AreEqual(1, applied.Count);
        Assert.IsTrue(applied[0].Changes.ImportedGeometries);
        CollectionAssert.AreEqual(new ObjectInstance[] { instance }, applied[0].ChangedObjects.ToArray());
        Assert.IsNull(instance.Model);
        Assert.AreSame(next, settingsSeen, "The level has the new settings when the apply is announced.");
    }

    [TestMethod]
    public void TheStepHeightOfTheSettings_AppliesToTombEngine_AndToOtherEnginesOnlyWhenTheSettingsSaySo()
    {
        using var rig = new DocumentsRig(Level.CreateSimpleLevel(TRVersion.Game.TR4));

        _ = rig.Settings.SetAsync(GeneralSettings.StepHeight, 64).Result;

        Assert.IsFalse(rig.Document.IsPreciseGeometryAllowed);
        Assert.AreEqual(Level.FullClickHeight, rig.Document.IncrementReference);

        _ = rig.Settings.SetAsync(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, true).Result;

        Assert.IsTrue(rig.Document.IsPreciseGeometryAllowed);
        Assert.AreEqual(64, rig.Document.IncrementReference);

        _ = rig.Settings.SetAsync(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, false).Result;
        _ = rig.Opener.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

        Assert.AreEqual(64, rig.Document.IncrementReference);
    }

    [TestMethod]
    public void ADocumentWhoseSessionEnded_AnnouncesNothing_AndAppliesNoSettings()
    {
        using var rig = new DocumentsRig();
        ILevelDocument ended = rig.Document;
        LevelSettings endedSettings = ended.Level.Settings;

        _ = rig.Opener.Open(Level.CreateSimpleLevel());

        List<object> messages = rig.RecordAll();
        List<RoomListChangedMessage> changes = rig.Record<RoomListChangedMessage>();

        ended.MarkChanged();
        ended.Announce(new RoomListChangedMessage());
        ended.UpdateLevelSettings(endedSettings.Clone());

        Assert.AreEqual(0, messages.Count);
        Assert.AreEqual(0, changes.Count);
        Assert.IsFalse(ended.HasUnsavedChanges);
        Assert.AreSame(endedSettings, ended.Level.Settings);
        Assert.AreNotSame(ended, rig.Host.Current!.Services.GetRequiredService<ILevelDocument>());
    }
}
