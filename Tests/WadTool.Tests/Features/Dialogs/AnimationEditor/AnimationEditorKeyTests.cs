using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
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

    private static void Run(Action<AnimationEditorWindowViewModel, AnimationEditorWindow, InputWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost();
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
