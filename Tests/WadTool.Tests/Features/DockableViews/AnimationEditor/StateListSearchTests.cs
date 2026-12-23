using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombLib.Wad;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.DockableViews.AnimationEditor;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests.Features.DockableViews.AnimationEditor;

/// <summary>The small list beside the state field fills the field and is empty again, so the same state can be searched for the next animation.</summary>
[TestClass]
[DoNotParallelize]
public sealed class StateListSearchTests
{
    [TestMethod]
    public void TheSameState_CanBeFoundForOneAnimationAfterTheOther()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();

            using EditorSession session = host.OpenEditor(new WadMoveableId(35));

            var model = new AnimationEditorWindowViewModel(
                session,
                host.Session.Configuration,
                host.Provider.GetRequiredService<IReferenceLevelService>(),
                host.Provider.GetRequiredService<IMessenger>());
            var editor = model.Editor;

            // The object of the fixture has no named states, and the field takes numbers too.
            string[] choices = ["11", "12", "13"];
            model.StateNameChoices.AddRange(choices);

            var panel = new CurrentAnimationPanel { DataContext = model };
            var window = new Window { Content = panel, Width = 500, Height = 400, Left = 20, Top = 20, WindowStartupLocation = WindowStartupLocation.Manual };

            window.Show();

            try
            {
                Settle();

                var list = (SearchableComboBox)panel.FindName("stateCombo");
                var changed = editor.Animations.Take(2).ToArray();

                Assert.AreEqual(2, changed.Length);

                foreach (var animation in changed)
                    animation.WadAnimation.StateId = 0;

                foreach (var animation in changed)
                {
                    editor.CurrentAnim = animation;
                    list.IsDropDownOpen = true;
                    Settle();
                    list.SearchText = choices[1];
                    list.FindNext();
                    list.IsDropDownOpen = false;
                    Settle();
                }

                CollectionAssert.AreEqual(new ushort[] { 12, 12 }, changed.Select(static animation => animation.WadAnimation.StateId).ToArray());
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}
