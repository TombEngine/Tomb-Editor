using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Input;
using WadTool.Controls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Services;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The arrow keys of the animation editor: they go through a list that has the focus, and to the ends of the animation elsewhere.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorKeyTests
{
    [TestMethod]
    public void UpAndDownStayWithTheListThatHasTheFocus_AndGoToTheEndsFromTheTimeline()
    {
        Run((_, view, window) =>
        {
            ListBox animations = InputWindow.Find<ListBox>(view).Single(static list => list.Name == "animationList");

            InputWindow.Focus(InputWindow.Find<ListBoxItem>(animations).First());

            Assert.IsFalse(window.Press(Key.Down), "The list moves to the next animation.");
            Assert.IsFalse(window.Press(Key.Up));

            foreach (DataGrid bones in InputWindow.Find<DataGrid>(view).Where(static grid => grid.IsVisible && grid.Items.Count > 0))
            {
                InputWindow.Focus(InputWindow.Find<DataGridCell>(bones).First());

                Assert.IsFalse(window.Press(Key.Down), "The grid moves to the next row.");
            }

            InputWindow.Focus(InputWindow.Find<AnimationTrackBar>(view).First());

            Assert.IsTrue(window.Press(Key.Down));
            Assert.IsTrue(window.Press(Key.Up));
        });
    }

    [TestMethod]
    public void DeleteOnAnEntryOfTheOpenStateList_LeavesTheFrames()
    {
        Run((editor, view, window) =>
        {
            AnimationNode animation = editor.Editor.Animations.First(static node => node.DirectXAnimation.KeyFrames.Count > 1);
            editor.SelectedAnim = editor.Animations.Single(item => ReferenceEquals(item.Node, animation));

            var states = InputWindow.Find<SearchableComboBox>(view).Single(static list => list.Name == "stateCombo");
            states.ItemsSource = new[] { "Run", "Walk", "Jump" };
            states.IsDropDownOpen = true;
            InputWindow.Flush();

            // Tab goes from the search box to the entries.
            MethodInfo tab = typeof(SearchableComboBox).GetMethod("MoveFocusByTab", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("The method has another name.");

            for (int i = 0; i < 4 && Keyboard.FocusedElement is not ComboBoxItem; i++)
            {
                _ = tab.Invoke(states, [false]);
                InputWindow.Flush();
            }

            Assert.IsInstanceOfType(Keyboard.FocusedElement, typeof(ComboBoxItem));

            int frames = animation.DirectXAnimation.KeyFrames.Count;

            Assert.IsFalse(window.Press(Key.Delete));
            Assert.AreEqual(frames, animation.DirectXAnimation.KeyFrames.Count);
        });
    }

    [TestMethod]
    [DataRow("wheel over the timeline")]
    [DataRow("save")]
    [DataRow("another window")]
    public void ANumberThatIsStillTyped_StaysWithItsFrame(string way)
    {
        Run((editor, view, window) =>
        {
            AnimationNode animation = editor.Editor.Animations.First(static node => node.DirectXAnimation.KeyFrames.Count > 1);
            editor.SelectedAnim = editor.Animations.Single(item => ReferenceEquals(item.Node, animation));
            InputWindow.Flush();

            var frames = animation.DirectXAnimation.KeyFrames;
            float next = frames[1].Translations[0].X;
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();
            Assert.AreEqual(0, timeline.Value);

            InputWindow.Type(view, "TranslationX", "50");
            Assert.AreNotEqual(50.0f, frames[0].Translations[0].X, "The number is not taken over yet.");

            if (way == "wheel over the timeline")
            {
                timeline.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.MouseWheelEvent });
                Assert.AreEqual(1, timeline.Value);
            }
            else if (way == "save")
            {
                InputWindow.Hold(ModifierKeys.Control, () => Assert.IsTrue(window.Press(Key.S, ModifierKeys.Control)));
            }
            else
            {
                using var other = new InputWindow(new TextBox(), 100.0, 100.0);
            }

            Assert.AreEqual(50.0f, frames[0].Translations[0].X);
            Assert.AreEqual(next, frames[1].Translations[0].X);
        });
    }

    [TestMethod]
    public void TheFilter_KeepsTheCurrentAnimationTheSelectionAndTheTypedNumber()
    {
        Run((editor, view, _) =>
        {
            AnimationNode[] nodes = [.. editor.Editor.Animations];
            ListBox list = InputWindow.Find<ListBox>(view).Single(static list => list.Name == "animationList");
            SearchBox filter = InputWindow.Find<SearchBox>(view).Single(static box => box.Name == "filterBox");

            for (int i = 0; i < nodes.Length; i++)
                nodes[i].WadAnimation.Name = i == 1 ? "Second" : "Other";

            AnimationNode current = nodes[1];
            int frame = current.DirectXAnimation.KeyFrames.Count - 1;
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();

            editor.SelectedAnim = editor.Animations.Single(item => ReferenceEquals(item.Node, current));
            list.SelectedItems.Add(editor.Animations[0]);
            timeline.Value = frame;
            InputWindow.Flush();

            Apply("other");
            Assert.AreEqual(nodes.Length - 1, list.Items.Count);
            Assert.AreSame(current, editor.Editor.CurrentAnim, "The editor goes on with the animation that the filter hides.");
            Assert.AreEqual(frame, timeline.Value);
            Assert.AreEqual(0, list.SelectedItems.Count);

            // Nothing that the list shows is selected, so there is nothing to delete.
            editor.DeleteSelectedAnimationsCommand.Execute(null);
            Assert.AreEqual(nodes.Length, editor.Editor.Animations.Count);

            Apply("second");
            Assert.AreEqual(1, list.SelectedItems.Count);
            Assert.AreSame(current, (list.SelectedItem as AnimListItem)?.Node);

            Apply(string.Empty);
            CollectionAssert.AreEquivalent(new[] { nodes[0], current }, list.SelectedItems.Cast<AnimListItem>().Select(static item => item.Node).ToArray(), "Both rows are selected again.");
            Assert.AreSame(current, editor.Editor.CurrentAnim);
            Assert.AreEqual(frame, timeline.Value);

            // Enter only filters, and Down goes to the first match.
            Apply("other");
            InputWindow.Focus(filter);
            Assert.IsTrue(SyntheticKeyEvents.Press(filter, Key.Enter));
            Assert.AreSame(current, editor.Editor.CurrentAnim);
            Assert.IsTrue(SyntheticKeyEvents.Press(filter, Key.Down));
            InputWindow.Flush();
            Assert.AreSame(nodes[0], editor.Editor.CurrentAnim);
            Assert.IsTrue(list.IsKeyboardFocusWithin);

            void Apply(string text)
            {
                filter.Text = text;
                filter.ApplySearchText();
                InputWindow.Flush();
            }
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ClosingTheWindowWhileANumberIsTyped_AsksAboutThatNumber(bool savedBefore)
    {
        Run((editor, view, _) =>
        {
            AnimationNode animation = editor.Editor.Animations.First(static node => node.DirectXAnimation.KeyFrames.Count > 0);
            editor.SelectedAnim = editor.Animations.Single(item => ReferenceEquals(item.Node, animation));
            InputWindow.Flush();

            var frame = animation.DirectXAnimation.KeyFrames[0];

            if (savedBefore)
            {
                InputWindow.Type(view, "TranslationX", "40");
                TypedNumber.Commit();
                editor.SaveCommand.Execute(null);
            }

            InputWindow.Type(view, "TranslationX", "50");
            Assert.AreNotEqual(50.0f, frame.Translations[0].X, "The number is not taken over yet.");

            using var answer = new MessageBoxAnswer("Cancel");

            Assert.IsFalse(((IDialogViewModel)editor).CanClose(), "The user chose to go on.");
            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(50.0f, frame.Translations[0].X);
        });
    }

    private static void Run(Action<AnimationEditorWindowViewModel, AnimationEditorWindow, InputWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost(realDialogs: true);
            host.Wads.Destination = WadFixture.Create();
            using var session = host.OpenEditor(new WadMoveableId(35));
            var editor = new AnimationEditorWindowViewModel(session, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Provider.GetRequiredService<IMessenger>());
            var view = new AnimationEditorWindow();

            // A design time view has no model to pose.
            object panel = typeof(AnimationEditorWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
            typeof(PanelRenderingAnimationEditor).GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, new AnimationPose(editor.Editor.Moveable));
            view.DataContext = editor;

            using var window = new InputWindow(view, 1250.0, 900.0);

            body(editor, view, window);
        }));
    }
}
