using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>What the animation editor saves, and what counts as a change after it.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorSaveTests
{
    [TestMethod]
    public void ANumberThatIsTypedAfterASave_IsAChangeAndAnUndoStepOfItsOwn()
        => StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(realDialogs: true);
            Wad2 wad = WadFixture.Create();
            host.Wads.Destination = wad;

            using EditorSession session = host.OpenEditor(new WadMoveableId(35));
            var viewModel = new AnimationEditorWindowViewModel(session, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Provider.GetRequiredService<IMessenger>());
            global::WadTool.AnimationEditor editor = viewModel.Editor;

            using var panel = new PanelRenderingAnimationEditor();

            viewModel.AttachControls(panel, new AnimationTrackBar(), new BezierCurveEditor());
            editor.CurrentAnim = editor.Animations[1];

            editor.UpdateTransform(0, Vector3.Zero, new Vector3(300.0f, 0.0f, 0.0f));
            Assert.IsTrue(viewModel.SaveCommand.CanExecute(null));

            viewModel.SaveCommand.Execute(null);
            Assert.IsFalse(viewModel.SaveCommand.CanExecute(null));

            editor.UpdateTransform(0, Vector3.Zero, new Vector3(302.0f, 0.0f, 0.0f));
            Assert.IsTrue(viewModel.SaveCommand.CanExecute(null), "The number is not saved yet.");

            using (var answer = new MessageBoxAnswer("Cancel"))
                Assert.IsFalse(viewModel.CanClose(), "Closing asks about the number.");

            editor.UndoManager.Undo();
            Assert.AreEqual(300.0f, editor.CurrentKeyFrame.Translations[0].X, "Undo goes back to what was saved.");

            viewModel.OnClosed();
        });
}
