using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace SoundTool.Tests;

/// <summary>Protects sound catalog editing and pending-change decisions during WPF command execution.</summary>
[TestClass]
public class CatalogEditingTests
{
    [TestMethod]
    public void CancelledSavePreventsNewAndClose()
    {
        var context = new EditorContext();
        var original = context.AddSound(7);
        context.Messages.Answer = 1;

        context.ViewModel.New();

        Assert.AreEqual(1, context.ViewModel.Sounds.Count);
        Assert.AreSame(original, context.ViewModel.SelectedSound);
        Assert.IsFalse(context.ViewModel.CanClose());
        Assert.IsTrue(context.ViewModel.Title.EndsWith("*", StringComparison.Ordinal));
        Assert.AreEqual(2, context.Dialogs.SaveRequests);
    }

    [TestMethod]
    public void CancelledSavePreventsOpeningAnotherCatalog()
    {
        var context = new EditorContext();
        var original = context.AddSound(7);
        context.Messages.Answer = 1;

        context.ViewModel.Open();

        Assert.AreEqual(0, context.Dialogs.OpenRequests);
        Assert.AreEqual(1, context.ViewModel.Sounds.Count);
        Assert.AreSame(original, context.ViewModel.SelectedSound);
        Assert.AreEqual(1, context.Dialogs.SaveRequests);
    }

    [TestMethod]
    public void FailedSavePreservesTheCurrentCatalog()
    {
        var context = new EditorContext();
        var original = context.AddSound(7);
        context.Messages.Answer = 1;
        context.Dialogs.SavePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "catalog.xml");

        context.ViewModel.New();

        Assert.AreEqual(1, context.Messages.Errors.Count);
        Assert.AreEqual(1, context.ViewModel.Sounds.Count);
        Assert.AreSame(original, context.ViewModel.SelectedSound);
        Assert.IsTrue(context.ViewModel.Title.EndsWith("*", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ResetPreservesTheSoundIdentityAndSamples()
    {
        var context = new EditorContext();
        var original = context.AddSound(42);
        original.Name = "CUSTOM_SOUND";
        original.Volume = 23;
        original.RandomizePitch = true;
        original.Samples.Add(new SampleViewModel("custom.wav"));

        context.ViewModel.Reset();

        var reset = context.ViewModel.SelectedSound ?? throw new AssertFailedException("Reset did not select the updated sound.");
        Assert.AreEqual(42, reset.Id);
        Assert.AreEqual("CUSTOM_SOUND", reset.Name);
        Assert.AreEqual("custom.wav", reset.Samples[0].FileName);
        Assert.AreEqual(100, reset.Volume);
        Assert.IsFalse(reset.RandomizePitch);
        Assert.AreEqual(1, context.ViewModel.Sounds.Count);
    }

    [TestMethod]
    public void ChangeIdRenumbersTheSelectedSound_KeepsItSelected_AndUndoGivesTheOldIdBack()
    {
        var context = new EditorContext();
        var sound = context.AddSound(1);
        sound.Name = "LARA_PICKUP";
        sound.Samples.Add(new SampleViewModel("pickup.wav"));
        context.Dialogs.Prompts.Enqueue("2");

        context.ViewModel.ChangeId();

        var renumbered = context.ViewModel.SelectedSound ?? throw new AssertFailedException("The renumbered sound is not selected.");
        Assert.AreEqual(2, renumbered.Id);
        Assert.AreEqual("LARA_PICKUP", renumbered.Name, "The sound keeps its properties.");
        Assert.AreEqual("pickup.wav", renumbered.Samples[0].FileName, "The sound keeps its samples.");
        Assert.AreEqual(1, context.ViewModel.Sounds.Count);
        Assert.AreEqual(0, context.Messages.Information.Count, string.Join(" | ", context.Messages.Information));

        _ = context.History.UndoAsync().AsTask().GetAwaiter().GetResult();

        Assert.AreEqual(1, context.ViewModel.Sounds.Single().Id, "The change of the id is one step of the history.");
    }

    [TestMethod]
    public void ChangeIdToTheIdOfAnotherSoundIsRefusedWithAMessageThatNamesThatSound()
    {
        var context = new EditorContext();
        var other = context.AddSound(3);
        other.Name = "LARA_JUMP";
        var sound = context.AddSound(4);
        context.Dialogs.Prompts.Enqueue("3");

        context.ViewModel.ChangeId();

        Assert.AreEqual(4, sound.Id, "The sound keeps its id.");
        Assert.AreEqual(3, other.Id);
        Assert.AreSame(sound, context.ViewModel.SelectedSound, "The selection stays on the sound whose id was to change.");
        Assert.AreEqual(1, context.Messages.Information.Count);
        StringAssert.Contains(context.Messages.Information[0], "3");
        StringAssert.Contains(context.Messages.Information[0], "LARA_JUMP", "The message names the sound that has the id.");
    }

    [TestMethod]
    public void ChangeIdRefusesAnIdThatIsNotANonNegativeNumber_AndACancelChangesNothing()
    {
        var context = new EditorContext();
        var sound = context.AddSound(6);
        context.Dialogs.Prompts.Enqueue("-1");
        context.Dialogs.Prompts.Enqueue("six");
        context.Dialogs.Prompts.Enqueue(null);

        context.ViewModel.ChangeId();
        context.ViewModel.ChangeId();
        context.ViewModel.ChangeId();

        Assert.AreEqual(6, sound.Id);
        Assert.AreSame(sound, context.ViewModel.SelectedSound);
        Assert.AreEqual(2, context.Messages.Information.Count, "Each refused id is told; a cancel is not.");
    }

    [TestMethod]
    public void SearchWrapsToTheFirstSoundAndMatchesIds()
    {
        var context = new EditorContext();
        var first = context.AddSound(10);
        first.Name = "FIRST_SOUND";
        var second = context.AddSound(20);
        context.AddSound(30);
        context.ViewModel.SearchText = "first";

        context.ViewModel.FindNext();

        Assert.AreSame(first, context.ViewModel.SelectedSound);
        context.ViewModel.SearchText = "20";
        context.ViewModel.FindNext();
        Assert.AreSame(second, context.ViewModel.SelectedSound);
    }

    [TestMethod]
    public void ResolvedSamplePathsDoNotMarkTheSoundChanged()
    {
        var sound = new SoundInfoViewModel(new WadSoundInfo(12));
        var sample = new SampleViewModel("sample.wav");
        sound.Samples.Add(sample);
        int changes = 0;
        sound.Changed += (_, _) => changes++;

        sample.ResolvedPath = @"C:\Samples\sample.wav";

        Assert.AreEqual(0, changes);
        sample.FileName = "renamed.wav";
        Assert.AreEqual(1, changes);
        Assert.AreEqual("renamed.wav", sound.ToSound().Samples[0].FileName);
    }

    [TestMethod]
    public void NewSoundUsesTheLegacyDefaultsAndSelectsTheNewEntry()
    {
        var context = new EditorContext();

        var sound = context.AddSound(5);

        Assert.AreEqual("NEW_SOUND", sound.Name);
        Assert.AreEqual(100, sound.Volume);
        Assert.AreEqual(10, sound.RangeInSectors);
        Assert.AreEqual(100, sound.Chance);
        Assert.IsTrue(context.ViewModel.Title.EndsWith("*", StringComparison.Ordinal));
    }

    [TestMethod]
    public void IndexAllAndUnindexAllMarkTheCatalogChanged()
    {
        var context = new EditorContext();
        var first = context.AddSound(1);
        var second = context.AddSound(2);
        first.Indexed = false;
        second.Indexed = false;

        context.ViewModel.IncludeAll();

        Assert.IsTrue(first.Indexed);
        Assert.IsTrue(second.Indexed);

        context.ViewModel.ExcludeAll();

        Assert.IsFalse(first.Indexed);
        Assert.IsFalse(second.Indexed);
    }

    [TestMethod]
    public void DeleteRemovesTheSelectedSoundsAndSelectsTheFirstRemaining()
    {
        var context = new EditorContext();
        var first = context.AddSound(1);
        var second = context.AddSound(2);
        context.ViewModel.SelectedSounds = [second];
        context.ViewModel.SelectedSound = second;

        context.ViewModel.DeleteSounds();

        Assert.AreEqual(1, context.ViewModel.Sounds.Count);
        Assert.AreSame(first, context.ViewModel.SelectedSound);
    }

    [TestMethod]
    [DataRow(new[] { 2 }, 3)]
    [DataRow(new[] { 2, 3 }, 5)]
    [DataRow(new[] { 5 }, 3)]
    [DataRow(new[] { 1, 2, 3, 5 }, null)]
    public void DeleteSelectsTheSoundThatTakesThePlaceInTheListOfIds(int[] deleted, int? expected)
    {
        var context = new EditorContext();

        foreach (int id in (int[])[5, 1, 3, 2])
            _ = context.AddSound(id);

        context.ViewModel.SelectedSounds = [.. context.ViewModel.Sounds.Where(sound => deleted.Contains(sound.Id))];
        context.ViewModel.SelectedSound = context.ViewModel.Sounds.Single(sound => sound.Id == deleted[0]);

        context.ViewModel.DeleteSounds();

        Assert.AreEqual(expected, context.ViewModel.SelectedSound?.Id);
    }

    [TestMethod]
    public void DeleteFollowsTheOrderThatTheUserSees()
    {
        var context = new EditorContext();
        var first = context.AddSound(1);
        var second = context.AddSound(2);
        _ = context.AddSound(3);
        context.ViewModel.GetShownSounds = () => context.ViewModel.Sounds.OrderByDescending(static sound => sound.Id);
        context.ViewModel.SelectedSounds = [second];
        context.ViewModel.SelectedSound = second;

        context.ViewModel.DeleteSounds();

        Assert.AreSame(first, context.ViewModel.SelectedSound);
    }

    [TestMethod]
    public void PlaybackModesExposeLegacyNamesAndHints()
    {
        Assert.AreEqual(4, LoopBehaviourOption.All.Count);
        Assert.AreEqual("Loop", LoopBehaviourOption.All[3].Name);
        Assert.AreEqual("Play in any case", LoopBehaviourOption.GetHint(WadSoundLoopBehaviour.None));
        Assert.AreEqual("Ignore if already playing", LoopBehaviourOption.GetHint(WadSoundLoopBehaviour.OneShotWait));
        Assert.AreEqual("Rewind if already playing", LoopBehaviourOption.GetHint(WadSoundLoopBehaviour.OneShotRewound));
        Assert.AreEqual("Loop until stopped by engine", LoopBehaviourOption.GetHint(WadSoundLoopBehaviour.Looped));
    }

    [TestMethod]
    public void ChangingThePlaybackModeUpdatesTheHint()
    {
        var sound = new SoundInfoViewModel(new WadSoundInfo(3));
        var changed = new List<string?>();
        sound.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sound.LoopBehaviour = WadSoundLoopBehaviour.OneShotRewound;

        CollectionAssert.Contains(changed, nameof(SoundInfoViewModel.LoopBehaviourHint));
        Assert.AreEqual("Rewind if already playing", sound.LoopBehaviourHint);
    }
    [TestMethod]
    public void BuiltMainSfxCanBeUnpackedBackToTheSampleFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "soundtool-sfx-" + Guid.NewGuid().ToString("N"));
        string samples = Path.Combine(root, "samples");
        string unpacked = Path.Combine(root, "unpacked");
        string sfx = Path.Combine(root, "MAIN.SFX");
        Directory.CreateDirectory(samples);
        Directory.CreateDirectory(unpacked);

        try
        {
            File.WriteAllBytes(Path.Combine(samples, "one.wav"), CreateWave(200));
            File.WriteAllBytes(Path.Combine(samples, "two.wav"), CreateWave(300));

            var context = new EditorContext();
            var first = context.AddSound(0);
            first.Indexed = true;
            first.Samples.Add(new SampleViewModel("one.wav"));
            var second = context.AddSound(1);
            second.Indexed = true;
            second.Samples.Add(new SampleViewModel("two.wav"));

            context.Dialogs.FolderPath = samples;
            context.Dialogs.SavePath = sfx;
            context.ViewModel.BuildTr2();

            Assert.AreEqual(0, context.Messages.Errors.Count, string.Join(" | ", context.Messages.Errors));
            Assert.IsTrue(File.Exists(sfx), "MAIN.SFX was not written.");
            Assert.IsTrue(new FileInfo(sfx).Length > 0);

            context.Dialogs.OpenPath = sfx;
            context.Dialogs.FolderPath = unpacked;
            context.ViewModel.Unpack();

            Assert.AreEqual(0, context.Messages.Errors.Count, string.Join(" | ", context.Messages.Errors));
            Assert.IsTrue(File.Exists(Path.Combine(unpacked, "one.wav")), "one.wav was not unpacked.");
            Assert.IsTrue(File.Exists(Path.Combine(unpacked, "two.wav")), "two.wav was not unpacked.");
            Assert.IsTrue(context.Messages.Information.Exists(message => message.Contains("Extracted 2 samples in 2 sound infos")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void UnpackRejectsSampleNamesThatEscapeTheDestinationFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "soundtool-sfx-" + Guid.NewGuid().ToString("N"));
        string unpacked = Path.Combine(root, "unpacked");
        string sfx = Path.Combine(root, "MAIN.SFX");
        Directory.CreateDirectory(unpacked);

        try
        {
            File.WriteAllBytes(sfx, CreateWave(100));

            var context = new EditorContext();
            var sound = context.AddSound(0);
            sound.Indexed = true;
            sound.Samples.Add(new SampleViewModel(@"..\escape.wav"));

            context.Dialogs.OpenPath = sfx;
            context.Dialogs.FolderPath = unpacked;
            context.ViewModel.Unpack();

            Assert.IsFalse(File.Exists(Path.Combine(root, "escape.wav")));
            Assert.AreEqual(1, context.Messages.Errors.Count);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static byte[] CreateWave(int dataLength)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
        writer.Write(36 + dataLength);
        writer.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(22050);
        writer.Write(44100);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
        writer.Write(dataLength);
        writer.Write(new byte[dataLength]);
        return stream.ToArray();
    }
    private sealed class EditorContext
    {
        public MainViewModel ViewModel { get; }
        public TestDialogs Dialogs { get; } = new();
        public TestMessages Messages { get; } = new();
        public UndoHistory History { get; } = new UndoTracker().CreateHistory("catalog");

        public EditorContext() => ViewModel = new MainViewModel(new MemorySoundToolSettings(), Dialogs, Messages, new FakeSoundClipboard(), new FakeSoundPlayer(), History, new LocalizationService(CreateEnglish()));

        // The texts in English, loaded here so that a message reads the same whichever test of the process ran first.
        private static AppLocalization CreateEnglish()
        {
            var localizer = AppLocalization.CreateLocalizer(AppLocalization.FindFolder());

            Assert.IsTrue(localizer.LoadLanguage("en"), "The English texts were not found.");

            return new AppLocalization(localizer);
        }

        public SoundInfoViewModel AddSound(int id)
        {
            Dialogs.Prompts.Enqueue(id.ToString());
            ViewModel.AddSound();
            return ViewModel.SelectedSound ?? throw new AssertFailedException("The added sound was not selected.");
        }
    }
}
