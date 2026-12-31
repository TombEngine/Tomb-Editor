using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TestSupport;
using TombLib.Wad;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The animation editor closes while its commands window has open changes: none of them is lost without a question.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorClosingTests
{
    [TestMethod]
    public void OkSavesTheOpenChangesOfTheCommandsWindow_WithTheNumberThatIsStillTyped()
    {
        Run((_, editor, commands, wad) =>
        {
            int before = commands.Rows.Count;
            commands.AddRowCommand.Execute(null);
            Type(commands, "50");

            editor.OkCommand.Execute(null);
            editor.OnClosed();

            Assert.AreEqual(true, editor.DialogResult);
            Assert.AreEqual(before + 1, Saved(wad).Count);
            Assert.AreEqual(50, Saved(wad)[^1].Parameter1);
        });
    }

    [TestMethod]
    [DataRow("Yes")]
    [DataRow("No")]
    [DataRow("Cancel")]
    public void ClosingTheEditorAsksAboutTheCommandsFirst(string button)
    {
        Run((session, editor, commands, _) =>
        {
            List<WadAnimCommand> list = editor.Editor.CurrentAnim.WadAnimation.AnimCommands;
            int before = list.Count;
            commands.AddRowCommand.Execute(null);

            using var answer = new MessageBoxAnswer(button);

            // After Yes the animations have changes, which the editor asks about next. No other box may open.
            if (button == "Yes")
                Assert.IsTrue(commands.TryClose());
            else
                Assert.AreEqual(button == "No", editor.CanClose());

            InputWindow.Flush();
            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(button == "No" ? before : before + 1, list.Count);
            Assert.AreEqual(button == "Cancel", EditorToolWindows.Of(session).Find<AnimCommandsEditorWindowViewModel>() is not null, "An answered window is closed.");
        });
    }

    [TestMethod]
    public void ANumberThatIsStillTypedInTheCommandsWindow_CountsAsAChangeWhenItCloses()
    {
        Run((_, _, commands, _) =>
        {
            commands.AddRowCommand.Execute(null);
            commands.ApplyCommand.Execute(null);
            Type(commands, "50");

            using var answer = new MessageBoxAnswer("Yes");

            Assert.IsTrue(commands.CanClose());
            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(50, commands.Rows[^1].Command.Parameter1);
        });
    }

    private static List<WadAnimCommand> Saved(Wad2 wad)
        => wad.Moveables[new WadMoveableId(35)].Animations[1].AnimCommands;

    // The first box of a new command, which sets a position, is the X of that position.
    private static void Type(AnimCommandsEditorWindowViewModel commands, string text)
    {
        AnimCommandsEditorWindow view = Application.Current.Windows.OfType<Window>().SelectMany(InputWindow.Find<AnimCommandsEditorWindow>).Single(view => ReferenceEquals(view.DataContext, commands));

        commands.SelectedRow = commands.Rows[^1];
        InputWindow.Flush();
        InputWindow.Type(InputWindow.Find<NumericUpDown>(view).First(static box => box.IsVisible), text);
    }

    private static void Run(Action<EditorSession, AnimationEditorWindowViewModel, AnimCommandsEditorWindowViewModel, Wad2> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost(realDialogs: true);
            Wad2 wad = WadFixture.Create();
            host.Wads.Destination = wad;
            using EditorSession session = host.OpenEditor(new WadMoveableId(35));
            var editor = new AnimationEditorWindowViewModel(session, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Provider.GetRequiredService<IMessenger>());
            editor.Editor.CurrentAnim = editor.Editor.Animations[1];

            using var owner = new InputWindow(new System.Windows.Controls.Border(), 300.0, 200.0);
            editor.Dialogs.EditAnimCommands(null);
            InputWindow.Flush();

            body(session, editor, EditorToolWindows.Of(session).Find<AnimCommandsEditorWindowViewModel>()!, wad);
        }));
    }
}
