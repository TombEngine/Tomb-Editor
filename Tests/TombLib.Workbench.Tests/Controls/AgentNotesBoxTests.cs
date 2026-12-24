using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DarkUI.WPF.CustomControls;
using TombLib.AgentNotes;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Controls;

namespace TombLib.Workbench.Tests.Controls;

/// <summary>
/// The box of the notes for AI agents: what an empty box says, and how it follows the file on the disk.
/// </summary>
[TestClass]
public class AgentNotesBoxTests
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

        File.WriteAllText(_level, string.Empty);
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void AnEmptyBoxShowsExamplesUntilSomethingIsWritten()
        => Run(_level, static (box, document) =>
        {
            Assert.IsTrue(Part<TextBlock>(box, "Hint").IsVisible);
            StringAssert.StartsWith(Part<TextBlock>(box, "Hint").Text, "For example:");
            Assert.IsFalse(box.Editor.IsReadOnly);
            Assert.IsTrue(box.Editor.WordWrap);
            Assert.IsFalse(box.Editor.ShowLineNumbers);
            Assert.AreEqual("Your AI agent reads these notes before it builds. You can also ask it to write them for you.", Part<TextBlock>(box, "Intro").Text);

            box.Editor.Document.Insert(0, "Water is deadly.");
            WpfTestHost.Flush();

            Assert.IsFalse(Part<TextBlock>(box, "Hint").IsVisible);
            Assert.AreEqual("Water is deadly.", document.Text);
            Assert.IsTrue(document.HasChanges);
        });

    [TestMethod]
    public void ALevelThatWasNeverSavedCannotHaveNotes()
        => Run(string.Empty, static (box, _) =>
        {
            Assert.IsTrue(box.Editor.IsReadOnly);
            Assert.IsTrue(Part<TextBlock>(box, "Hint").IsVisible);
            Assert.AreEqual("Save the level first. Its notes are kept in a file beside it.", Part<TextBlock>(box, "Hint").Text);
        });

    [TestMethod]
    public void ANewTextOnTheDiskComesIntoTheBox()
        => Run(_level, (box, document) =>
        {
            File.WriteAllText(_notes, "From the agent.");

            WpfTestHost.WaitUntil(() => box.Editor.Text == "From the agent.", "the text of the file");

            Assert.IsFalse(Part<InfoBar>(box, "OutsideChangeBar").IsVisible);
            Assert.IsFalse(document.HasChanges);
            Assert.IsFalse(box.Editor.CanUndo, "undo must not bring back the text before it");
        });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnOutsideChangeBesideTheTextOfTheUserAsks(bool keep)
        => Run(_level, (box, document) =>
        {
            box.Editor.Document.Insert(0, "Mine.");
            File.WriteAllText(_notes, "From the agent.");

            WpfTestHost.WaitUntil(() => Part<InfoBar>(box, "OutsideChangeBar").IsVisible, "the question");

            Assert.AreEqual("Mine.", box.Editor.Text);

            Part<Button>(box, keep ? "KeepTextButton" : "LoadFileButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            WpfTestHost.Flush();

            Assert.IsFalse(Part<InfoBar>(box, "OutsideChangeBar").IsVisible);
            Assert.AreEqual(keep ? "Mine." : "From the agent.", box.Editor.Text);
            Assert.AreEqual(keep, document.HasChanges);
        });

    [TestMethod]
    public void TheBoxTellsWhoElseUsesTheFile()
    {
        Run(_level, static (box, _) =>
        {
            Assert.IsFalse(Part<TextBlock>(box, "SharedWithLevels").IsVisible);
            Assert.IsFalse(Part<TextBlock>(box, "SharedWithProject").IsVisible);
        });

        File.WriteAllText(Path.Combine(_folder, "Other.prj2"), string.Empty);
        File.WriteAllText(Path.Combine(_folder, "Game.trproj"), "{}");

        Run(_level, static (box, _) =>
        {
            Assert.IsTrue(Part<TextBlock>(box, "SharedWithLevels").IsVisible);
            Assert.IsTrue(Part<TextBlock>(box, "SharedWithProject").IsVisible);
        });
    }

    [TestMethod]
    public void AFileThatCannotBeReadIsNamedAndNotEdited()
    {
        File.WriteAllText(_notes, new string('a', AgentNotesFile.MaxFileSize + 1));

        Run(_level, static (box, _) =>
        {
            Assert.IsTrue(Part<InfoBar>(box, "ProblemBar").IsVisible);
            Assert.AreEqual("AGENTS.md is larger than 1024 KB.", Part<InfoBar>(box, "ProblemBar").Message);
            Assert.IsTrue(box.Editor.IsReadOnly);
        });
    }

    private static T Part<T>(AgentNotesBox box, string name)
        where T : FrameworkElement
        => (T)box.FindName(name);

    private static void Run(string level, Action<AgentNotesBox, AgentNotesDocument> body)
        => WpfTestHost.Run(() =>
        {
            var document = new AgentNotesDocument(AgentNotesOwner.Level, level);
            var box = new AgentNotesBox { Document = document };
            var window = new Window { Content = box, Width = 500, Height = 400, Left = -2000, Top = 0, ShowActivated = false, ShowInTaskbar = false };

            window.Show();
            WpfTestHost.Flush();

            try
            {
                body(box, document);
            }
            finally
            {
                window.Close();
                WpfTestHost.Flush();
            }
        });
}
