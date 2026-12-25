using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombLib.AgentNotes;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Controls;

namespace TombLib.Workbench.Tests.Controls;

/// <summary>
/// The box of the notes for agents: what an empty box says, and how it follows the file on the disk.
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
            Assert.AreEqual("Your agent reads these notes before it builds. You can also ask it to write them for you.", Part<TextBlock>(box, "Intro").Text);

            box.Editor.Document.Insert(0, "Water is deadly.");
            WpfTestHost.Flush();

            Assert.IsFalse(Part<TextBlock>(box, "Hint").IsVisible);
            Assert.AreEqual("Water is deadly.", document.Text);
            Assert.IsTrue(document.HasChanges);
        });

    [TestMethod]
    public void ALevelAndAProjectHaveExamplesOfTheirOwn()
    {
        string ofLevel = string.Empty;
        string ofProject = string.Empty;

        Run(_level, (box, _) => ofLevel = Part<TextBlock>(box, "Hint").Text);
        Run(Path.Combine(_folder, "Game.trproj"), (box, _) => ofProject = Part<TextBlock>(box, "Hint").Text, AgentNotesOwner.Project);

        StringAssert.Contains(ofLevel, "The level starts");
        StringAssert.StartsWith(ofProject, "For example:");
        StringAssert.Contains(ofProject, "In every level");
    }

    [TestMethod]
    public void TheTextIsLargerThanTheTextsOfTheWindowUnlessTheOwnerGivesAFont()
        => Run(_level, static (box, _) =>
        {
            var intro = Part<TextBlock>(box, "Intro");
            var hint = Part<TextBlock>(box, "Hint");

            Assert.IsTrue(box.Editor.FontSize > intro.FontSize, $"{box.Editor.FontSize} against {intro.FontSize}");
            Assert.AreEqual(intro.FontFamily.Source, box.Editor.FontFamily.Source);

            double windowSize = intro.FontSize;

            box.EditorFontFamily = new FontFamily("Consolas");
            box.EditorFontSize = 20.0;
            WpfTestHost.Flush();

            Assert.AreEqual(("Consolas", 20.0), (box.Editor.FontFamily.Source, box.Editor.FontSize));
            Assert.AreEqual(("Consolas", 20.0), (hint.FontFamily.Source, hint.FontSize), "The examples look as the text will.");
            Assert.AreEqual(windowSize, intro.FontSize, "The texts around the box stay as they are.");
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

    [TestMethod]
    public void TabAndShiftTabLeaveTheBox()
        => WpfTestHost.Run(() =>
        {
            var document = new AgentNotesDocument(AgentNotesOwner.Level, _level);
            var before = new TextBox();
            var box = new AgentNotesBox { Document = document, Height = 200 };
            var after = new TextBox();
            var window = new Window { Content = new StackPanel { Children = { before, box, after } }, Width = 500, Height = 400, Left = -2000, Top = 0, ShowInTaskbar = false };

            window.Show();
            window.Activate();
            WpfTestHost.Flush();

            try
            {
                Assert.IsTrue(before.Focus());
                Assert.IsTrue(before.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                Assert.AreSame(box.Editor.TextArea, Keyboard.FocusedElement, "Tab goes into the text.");

                Assert.IsTrue(SyntheticKeyEvents.Press(box.Editor.TextArea, Key.Tab));
                Assert.AreSame(after, Keyboard.FocusedElement);

                Assert.IsTrue(after.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous)));
                Assert.AreSame(box.Editor.TextArea, Keyboard.FocusedElement, "Shift+Tab goes into the text.");

                Assert.IsTrue(SyntheticKeyEvents.Press(box.Editor.TextArea, Key.Tab, ModifierKeys.Shift));
                Assert.AreSame(before, Keyboard.FocusedElement);

                // While the box asks about the file, its two buttons are the stops before the text.
                document.Text = "Mine.";
                File.WriteAllText(_notes, "From the agent.");
                WpfTestHost.WaitUntil(() => Part<InfoBar>(box, "OutsideChangeBar").IsVisible, "the question");

                Assert.IsTrue(box.Editor.TextArea.Focus());
                Assert.IsTrue(SyntheticKeyEvents.Press(box.Editor.TextArea, Key.Tab, ModifierKeys.Shift));
                Assert.AreSame(Part<Button>(box, "LoadFileButton"), Keyboard.FocusedElement);
                Assert.AreEqual("Mine.", document.Text, "Tab writes nothing into the text.");
            }
            finally
            {
                window.Close();
                WpfTestHost.Flush();
            }
        });

    [TestMethod]
    public void AScreenReaderGetsTheNameAndTheHelpOfTheBoxFromTheTextThatHasTheFocus()
        => Run(_level, static (box, _) =>
        {
            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(box.Editor.TextArea);

            Assert.AreEqual("Notes for agents", peer.GetName());
            Assert.AreEqual("Your agent reads these notes before it builds. You can also ask it to write them for you.", peer.GetHelpText());
        });

    private static T Part<T>(AgentNotesBox box, string name)
        where T : FrameworkElement
        => (T)box.FindName(name);

    private static void Run(string ownerFile, Action<AgentNotesBox, AgentNotesDocument> body, AgentNotesOwner owner = AgentNotesOwner.Level)
        => WpfTestHost.Run(() =>
        {
            var document = new AgentNotesDocument(owner, ownerFile);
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
