using System.IO;
using System.Windows.Controls;
using Moq;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Controls;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>
/// The page "AI agents" of the level settings: the notes are written with OK and Apply, dropped with Cancel, and never replace what something else wrote without a question.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelSettingsAgentsPageTests
{
    private string _folder = string.Empty;
    private string _level = string.Empty;
    private string _notes = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Directory.CreateTempSubdirectory("te-notes-").FullName;
        _level = Path.Combine(_folder, "Level.prj2");
        _notes = Path.Combine(_folder, "AGENTS.md");
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheWindowWritesTheNotesOnlyWhenTheUserAppliesIt(bool apply)
        => RunSaved((view, viewModel) =>
        {
            ShownLevelSettings.Show<AgentNotesBox>(view, static _ => true).Editor.Document.Insert(0, "Water is deadly.");

            Assert.IsFalse(File.Exists(_notes), "nothing is written while the user types");

            if (apply)
                viewModel.OkCommand.Execute(null);
            else
                viewModel.CancelCommand.Execute(null);

            Assert.AreEqual(apply ? "Water is deadly." : null, File.Exists(_notes) ? File.ReadAllText(_notes) : null);
        });

    [TestMethod]
    public void ApplyWritesTheNotesAndTheWindowGoesOn()
        => RunSaved((view, viewModel) =>
        {
            AgentNotesBox box = ShownLevelSettings.Show<AgentNotesBox>(view, static _ => true);

            box.Editor.Document.Insert(0, "One.");
            viewModel.ApplyCommand.Execute(null);
            box.Editor.Document.Insert(4, " Two.");
            viewModel.ApplyCommand.Execute(null);

            Assert.AreEqual("One. Two.", File.ReadAllText(_notes));
        });

    [TestMethod]
    public void SettingsWithoutNotesMakeNoFile()
        => RunSaved((_, viewModel) =>
        {
            viewModel.OkCommand.Execute(null);

            Assert.IsFalse(File.Exists(_notes));
        });

    [TestMethod]
    public void NotesThatAnAgentWritesWhileThePageIsOpenComeIntoTheBox()
        => RunSaved((view, viewModel) =>
        {
            AgentNotesBox box = ShownLevelSettings.Show<AgentNotesBox>(view, static _ => true);

            File.WriteAllText(_notes, "From the agent.");
            WaitUntil(() => box.Editor.Text == "From the agent.");

            viewModel.OkCommand.Execute(null);

            Assert.AreEqual("From the agent.", File.ReadAllText(_notes));
        });

    [TestMethod]
    public void ALevelThatWasNeverSavedSaysThatItHasNoFolder()
        => ShownLevelSettings.Run(static (view, viewModel, _) =>
        {
            AgentNotesBox box = ShownLevelSettings.Show<AgentNotesBox>(view, static _ => true);

            Assert.IsTrue(box.Editor.IsReadOnly);
            Assert.IsTrue(ShownView.Find<TextBlock>(box).Any(static text => text.IsVisible && text.Text.StartsWith("Save the level first.", StringComparison.Ordinal)));
            Assert.IsTrue(viewModel.Notes.TrySave());
        }, static editor => editor.Level.Settings.LevelFilePath = null);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnOutsideChangeIsReplacedOnlyWhenTheUserSaysSo(bool replace)
    {
        File.WriteAllText(_level, string.Empty);

        Mock<IMessageService> messages = Answering(replace);
        var notes = new LevelNotesViewModel(_level, messages.Object, Localization());

        notes.Document.Text = "Mine.";
        File.WriteAllText(_notes, "From the agent.");

        Assert.AreEqual(replace, notes.TrySave());
        Assert.AreEqual(replace ? "Mine." : "From the agent.", File.ReadAllText(_notes));
        Assert.AreEqual("Mine.", notes.Document.Text);
        messages.Verify(static service => service.ShowConfirmation(It.Is<string>(text => text.StartsWith("The notes for AI agents changed on disk")), "Notes for AI agents", (bool?)false, true), Times.Once);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void NotesThatCannotBeWrittenDoNotHoldTheOtherSettingsBack(bool goOn)
    {
        File.WriteAllText(_level, string.Empty);
        File.WriteAllText(_notes, "Old.");
        File.SetAttributes(_notes, FileAttributes.ReadOnly);

        try
        {
            Mock<IMessageService> messages = Answering(goOn);
            var notes = new LevelNotesViewModel(_level, messages.Object, Localization());

            notes.Document.Text = "New.";

            Assert.AreEqual(goOn, notes.TrySave());
            Assert.AreEqual("Old.", File.ReadAllText(_notes));
            messages.Verify(static service => service.ShowConfirmation(It.Is<string>(text => text.Contains("could not be saved")), "Notes for AI agents", (bool?)false, false), Times.Once);
        }
        finally
        {
            File.SetAttributes(_notes, FileAttributes.Normal);
        }
    }

    private void RunSaved(Action<LevelSettingsWindow, LevelSettingsWindowViewModel> body)
        => ShownLevelSettings.Run((view, viewModel, _) => body(view, viewModel), editor =>
        {
            File.WriteAllText(_level, string.Empty);
            editor.Level.Settings.LevelFilePath = _level;
        });

    private static Mock<IMessageService> Answering(bool answer)
    {
        var messages = new Mock<IMessageService>();

        messages.SetReturnsDefault(answer);

        return messages;
    }

    // The keys of the window are found by the name of its view model.
    private static ILocalizationService Localization()
    {
        var window = (System.ComponentModel.INotifyPropertyChanged)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(LevelSettingsWindowViewModel));

        return new LocalizationService(AppLocalization.CreateEnglish()).WithKeysFor(window);
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        while (!condition())
        {
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(10), "The box did not follow the file.");
            ShownView.Pump();
            Thread.Sleep(10);
        }
    }
}
