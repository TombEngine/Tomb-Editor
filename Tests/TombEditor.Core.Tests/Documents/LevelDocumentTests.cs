using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Documents;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Documents;

/// <summary>
/// The level document of a level session: the unsaved flag is announced once per change, the apply of level settings announces what changed before it marks the level and
/// announces a replaced settings object last, the step height follows the engine and the settings, and a document whose session ended announces and applies nothing.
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
    public void AnApplyAnnouncesWhatChanged_ThenMarksTheLevel_ThenAnnouncesTheReplacedSettingsLast()
    {
        using var rig = new DocumentsRig();
        Level level = rig.Document.Level;
        LevelSettings previous = level.Settings;
        LevelSettings next = previous.Clone();
        List<object> messages = rig.RecordAll();

        next.GameVersion = TRVersion.Game.TombEngine;
        rig.Document.UpdateLevelSettings(next);

        Assert.AreEqual(3, messages.Count);

        var applied = (LevelSettingsAppliedMessage)messages[0];

        Assert.AreSame(previous, applied.Previous);
        Assert.AreSame(next, applied.Current);
        Assert.IsTrue(applied.Changes.GameVersion);
        Assert.IsFalse(applied.Changes.Wads || applied.Changes.Textures || applied.Changes.LevelFile, "Only the game version differs.");
        Assert.AreEqual(0, applied.ChangedObjects.Count);
        Assert.AreEqual(new UnsavedChangesChangedMessage(false, true), messages[1]);
        Assert.AreEqual(new LevelSettingsReplacedMessage(previous, next), messages[2]);
        Assert.AreSame(next, level.Settings);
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

        ended.MarkChanged();
        ended.UpdateLevelSettings(endedSettings.Clone());

        Assert.AreEqual(0, messages.Count);
        Assert.IsFalse(ended.HasUnsavedChanges);
        Assert.AreSame(endedSettings, ended.Level.Settings);
        Assert.AreNotSame(ended, rig.Host.Current!.Services.GetRequiredService<ILevelDocument>());
    }
}
