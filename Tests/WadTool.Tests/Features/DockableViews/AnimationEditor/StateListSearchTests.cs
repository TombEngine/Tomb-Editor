using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using TestSupport;
using TombLib.Wad;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.DockableViews.AnimationEditor;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests.Features.DockableViews.AnimationEditor;

/// <summary>
/// The small list beside the state field fills the field and is empty again, so the same state can be searched for the next animation. The wheel over it steps through the states.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class StateListSearchTests
{
    // The object of the fixture has no named states, and the field takes numbers too.
    private static readonly string[] s_choices = ["11", "12", "13"];

    [TestMethod]
    public void TheSameState_CanBeFoundForOneAnimationAfterTheOther()
        => Run((model, list) =>
        {
            var editor = model.Editor;
            var changed = editor.Animations.Take(2).ToArray();

            Assert.AreEqual(2, changed.Length);

            foreach (var animation in changed)
                animation.WadAnimation.StateId = 0;

            foreach (var animation in changed)
            {
                editor.CurrentAnim = animation;
                list.TakeMatch(s_choices[1]);
            }

            CollectionAssert.AreEqual(new ushort[] { 12, 12 }, changed.Select(static animation => animation.WadAnimation.StateId).ToArray());
        });

    [TestMethod]
    public void TheSmallTurnsOfATouchpad_StepTheStateOnceTheyAreANotch()
        => Run((model, list) =>
        {
            void Turn(int delta)
                => list.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent });

            model.Parameters.StateNames.AddRange(s_choices);
            model.Editor.CurrentAnim = model.Editor.Animations[0];
            model.Editor.CurrentAnim.WadAnimation.StateId = 11;
            model.Parameters.StateIdText = "11";

            Turn(-120);
            Assert.AreEqual(12, model.Editor.CurrentAnim.WadAnimation.StateId);

            for (int i = 0; i < 7; i++)
                Turn(15);

            Assert.AreEqual(12, model.Editor.CurrentAnim.WadAnimation.StateId);

            Turn(15);
            Assert.AreEqual(11, model.Editor.CurrentAnim.WadAnimation.StateId);
        });

    private static void Run(Action<AnimationEditorWindowViewModel, SearchableComboBox> body)
        => StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();

            using EditorSession session = host.OpenEditor(new WadMoveableId(35));

            var model = new AnimationEditorWindowViewModel(
                session,
                host.Session.Configuration,
                host.Provider.GetRequiredService<IReferenceLevelService>(),
                host.Provider.GetRequiredService<IMessenger>());

            model.Parameters.StateNameChoices.AddRange(s_choices);

            var panel = new CurrentAnimationPanel { DataContext = model };
            var window = new Window { Content = panel, Width = 500, Height = 400, Left = 20, Top = 20, WindowStartupLocation = WindowStartupLocation.Manual };

            window.Show();

            try
            {
                Settle();
                body(model, (SearchableComboBox)panel.FindName("stateCombo"));
            }
            finally
            {
                window.Close();
            }
        });

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}
