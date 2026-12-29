using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The settings of the level that an edit changes, next to the level settings window.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelSetupEditsTests
{
    private static readonly Dictionary<string, (TRVersion.Game Version, LevelSetup Setup, Action<LevelSettingsWindowViewModel> ByHand)> s_pairs = new()
    {
        ["paths"] = (TRVersion.Game.TRNG, new()
        {
            GameDirectory = new("$(LevelDirectory)/Game"),
            GameExecutable = new("$(GameDirectory)/play.exe"),
            GameLevelFile = new("$(GameDirectory)/data/cave.tr4"),
            ScriptDirectory = new("$(LevelDirectory)/Script"),
            SampleFolders = [new("$(LevelDirectory)/Samples"), new("$(EditorDirectory)/More")],
        },
        static window =>
        {
            window.GameDirectory = "$(LevelDirectory)/Game";
            window.GameExecutableFilePath = "$(GameDirectory)/play.exe";
            window.GameLevelFilePath = "$(GameDirectory)/data/cave.tr4";
            window.ScriptDirectory = "$(LevelDirectory)/Script";
            window.SampleRows.Clear();
            window.SampleRows.Add(new(window.Settings, new("$(LevelDirectory)/Samples")));
            window.SampleRows.Add(new(window.Settings, new("$(EditorDirectory)/More")));
        }),
        ["build"] = (TRVersion.Game.TR4, new() { TexturePadding = 3, PacksTexturesTightly = true, RemapsAnimatedTextures = true, SampleRate = 11025, LightQuality = LevelLightQuality.High, AmbientLight = new Vector3(1), FindsSounds = false },
        static window =>
        {
            window.TexturePadding = 3;
            window.AgressiveTexturePacking = true;
            window.RemapAnimatedTextures = true;
            window.EnableCustomSampleRate = true;
            window.SelectedSampleRate = "11025";
            window.DefaultLightQualityIndex = 2;
            window.Settings.DefaultAmbientLight = new Vector3(1);
            window.AutoAssignSoundsIfNoSelection = false;
        }),
        ["merged static meshes"] = (TRVersion.Game.TombEngine, new() { MergedStatics = [new(LevelEditRig.BushSlot) { TintsAmbientLight = true }, new(LevelEditRig.TreeSlot)] },
        static window =>
        {
            foreach (LevelSettingsWindowViewModel.StaticMeshMergeRow row in window.StaticMeshMerges)
            {
                row.Merge = true;
                row.TintAsAmbient = row.MeshId == LevelEditRig.BushSlot;
            }
        }),
        ["Lara and weather"] = (TRVersion.Game.TR5, new() { LaraType = LevelLaraType.Divesuit, Weather = LevelWeather.Snow },
        static window =>
        {
            window.Tr5LaraType = Tr5LaraType.Divesuit;
            window.Tr5WeatherType = Tr5WeatherType.Snow;
        }),
        ["TRX"] = (TRVersion.Game.TR1X, new() { TextureDepth = LevelTextureDepth.Bit16, ConvertsFlybys = false, Movement = new() { StepHeight = 300, CanCrawl = true } },
        static window =>
        {
            window.SelectedTrxDepth = window.TrxTextureDepths[2];
            window.TrxConvertFlybysToCinematicFrames = false;
            window.PlayerMovement.StepHeight = 300;
            window.PlayerMovement.CanCrawl = true;
        }),
        ["engine"] = (TRVersion.Game.TR4, new() { Engine = "TombEngine", CompressesTextures = false }, static window =>
        {
            window.GameVersion = TRVersion.Game.TombEngine;
            window.CompressTextures = false;
        }),
        ["engine with script numbers"] = (TRVersion.Game.TR4, new() { Engine = "TRNG" }, static window => window.GameVersion = TRVersion.Game.TRNG)
    };

    [TestMethod]
    public void AnEditIsTheSameAsTheLevelSettingsWindow()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();

            foreach ((string name, var pair) in s_pairs)
            {
                using var edited = new LevelEditRig(pair.Version);
                using var worked = new LevelEditRig(pair.Version);
                string before = edited.Save();

                LevelEditOutcome outcome = edited.Apply(new ChangeSetup(pair.Setup));

                Assert.AreEqual(OutcomeKind.Done, outcome.Kind, $"{name}: {outcome.Reason}");

                using var window = worked.Workspace.MakeWindow<LevelSettingsWindowViewModel>();

                pair.ByHand(window);
                window.ApplyCommand.Execute(null);

                string after = edited.Save();

                Assert.AreNotEqual(before, after, name);
                Assert.AreEqual(worked.Save(), after, name);
                Assert.AreEqual(OutcomeKind.Unchanged, edited.Apply(new ChangeSetup(pair.Setup)).Kind, name);
                Assert.AreEqual("Tidy up", edited.Workspace.Undo.Bridge.NextUndoDescription, name);

                edited.Workspace.Undo.Undo();
                Assert.IsFalse(edited.Workspace.Undo.UndoPossible, name);
                Assert.AreEqual(before, edited.Save(), name + ", undone");

                edited.Workspace.Undo.Redo();
                Assert.AreEqual(after, edited.Save(), name + ", redone");
            }
        });

    [TestMethod]
    public void TheCompiledFileFollowsTheEngineUnlessTheChangeNamesIt()
    {
        using var rig = new LevelEditRig();

        rig.Level.Settings.GameLevelFilePath = "$(GameDirectory)/data/cave.tr4";
        rig.Apply(new ChangeSetup(new LevelSetup { Engine = "TR2" }));
        Assert.AreEqual("$(GameDirectory)/data/cave.tr2", rig.Extension.Read()!.Setup.GameLevelFile!.Text);

        rig.Apply(new ChangeSetup(new LevelSetup { Engine = "TR3", GameLevelFile = new("$(GameDirectory)/other.psx") }));
        Assert.AreEqual("$(GameDirectory)/other.psx", rig.Extension.Read()!.Setup.GameLevelFile!.Text);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR2X)]
    public void WhatWasReadIsNoChange(TRVersion.Game version)
    {
        using var rig = new LevelEditRig(version);

        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(new ChangeSetup(rig.Extension.Read()!.Setup)).Kind);
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        Assert.IsFalse(rig.Extension.Read()!.HasUnsavedChanges);
    }

    [TestMethod]
    public void WhatTheLevelCannotHaveIsRefusedAndNothingChanges()
    {
        using var rig = new LevelEditRig();
        string before = rig.Save();

        (string Why, LevelSetup Setup)[] refused =
        [
            ("There is no engine 'TR9'.", new() { Engine = "TR9" }),
            ("CompressesTextures", new() { CompressesTextures = true }),
            ("QuickStart", new() { Engine = "TombEngine", QuickStart = true }),
            ("LaraType", new() { LaraType = LevelLaraType.Catsuit }),
            ("TexturePadding has to be from 0 to 128", new() { TexturePadding = 129 }),
            ("11025, 22050, 44100, 48000", new() { SampleRate = 8000 }),
            ("from 0 to 2", new() { AmbientLight = new Vector3(1, float.NaN, 1) }),
            ("Default", new() { LightQuality = LevelLightQuality.Default }),
            ("cannot be below 0", new() { IncludedSounds = [4, -1] }),
            ("IncludedSounds names something twice: 4", new() { IncludedSounds = [4, 4] }),
            ("slot 99", new() { MergedStatics = [new(99)] }),
            ("MergedStatics names something twice: 3", new() { MergedStatics = [new(3), new(3)] }),
            ("climb height", new() { Movement = new() { StepHeight = 700, ClimbHeight = 500 } })
        ];

        foreach ((string why, LevelSetup setup) in refused)
        {
            LevelEditOutcome outcome = rig.Apply(new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 9 }, new ChangeSetup(setup));

            Assert.AreEqual((RefusalKind.NotPossible, 1), (outcome.Refusal, outcome.RefusedChange), why);
            StringAssert.Contains(outcome.Reason, why);
            Assert.AreEqual(before, rig.Save(), why);
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        Assert.AreEqual("The edit changes the settings of the level twice.", rig.Apply(new ChangeSetup(new()), new ChangeSetup(new())).Reason);
    }

    [TestMethod]
    public void SettingsAndObjectsAreOneStep()
    {
        using var rig = new LevelEditRig();
        string before = rig.Save();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeSetup(new() { TexturePadding = 1 }), new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 9 }).Kind);
        Assert.AreEqual((1, (short)9), (rig.Level.Settings.TexturePadding, rig.Wolf.Ocb));

        string after = rig.Save();

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(after, rig.Save());
    }
}
