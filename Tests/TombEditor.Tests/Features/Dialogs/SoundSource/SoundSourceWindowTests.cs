using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs.SoundSource;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.SoundSource;

/// <summary>The list and the Play button of the sound source window.</summary>
[TestClass]
[DoNotParallelize]
public class SoundSourceWindowTests
{
    [TestMethod]
    public void ADoubleClickConfirmsOnASoundOnly()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = rig.Editor.MakeWindow<SoundSourceWindowViewModel>(rig.Handles.SoundSource);

            for (int index = 0; index < 60; index++)
                viewModel.Sounds.Add(new SoundEntry(new WadSoundInfo(500 + index), "Sound " + index));

            viewModel.SelectedSound = viewModel.Sounds[^1];

            var view = new SoundSourceWindow();

            using (new ShownView(view, viewModel, 420.0, 300.0))
            {
                var list = (ListBox)view.FindName("soundList");
                ScrollBar bar = ShownView.Find<ScrollBar>(list).First(static bar => bar.Orientation == Orientation.Vertical);

                ShownView.Click(ShownView.Find<RepeatButton>(bar).First(), clicks: 2);

                Assert.IsNull(viewModel.DialogResult, "The scroll bar is no sound.");

                ShownView.Click(ShownView.Find<ListBoxItem>(list).First(), clicks: 2);

                Assert.AreEqual(true, viewModel.DialogResult);
            }
        });

    [TestMethod]
    public void TheSearchShowsTheMatches_AndOkSavesTheSoundThatItHides()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = rig.Editor.MakeWindow<SoundSourceWindowViewModel>(rig.Handles.SoundSource);

            viewModel.Sounds.Clear();

            foreach ((int id, string name) in new[] { (501, "Wolf"), (502, "Bear"), (503, "Brown bear") })
                viewModel.Sounds.Add(new SoundEntry(new WadSoundInfo(id), name));

            viewModel.SelectedSound = viewModel.Sounds[0];

            var view = new SoundSourceWindow();

            using (new ShownView(view, viewModel, 420.0, 300.0))
            {
                var list = (ListBox)view.FindName("soundList");
                var search = (SearchBox)view.FindName("searchBox");

                Assert.AreSame(viewModel.Sounds[0], list.SelectedItem);

                search.Text = "bear";
                Assert.AreEqual(3, list.Items.Count, "The search waits for the end of the typing.");
                Assert.IsTrue(ShownView.Press(search, Key.Enter));
                CollectionAssert.AreEqual(new[] { viewModel.Sounds[1], viewModel.Sounds[2] }, list.Items);
                Assert.IsNull(list.SelectedItem);
                Assert.AreSame(viewModel.Sounds[0], viewModel.SelectedSound);
                Assert.IsNull(viewModel.DialogResult, "Enter only searches.");

                Assert.IsTrue(ShownView.Press(search, Key.Escape));
                Assert.AreEqual(3, list.Items.Count);
                Assert.AreSame(viewModel.Sounds[0], list.SelectedItem);

                search.Text = "bear";
                search.ApplySearchText();
                viewModel.ConfirmCommand.Execute(null);
                Assert.AreEqual(501, rig.Handles.SoundSource.SoundId, "OK saves the sound that the search hides.");
            }
        });

    [TestMethod]
    public void DownInTheSearchGoesToTheFirstMatch()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = rig.Editor.MakeWindow<SoundSourceWindowViewModel>(rig.Handles.SoundSource);

            viewModel.Sounds.Clear();
            viewModel.Sounds.Add(new SoundEntry(new WadSoundInfo(501), "Wolf"));
            viewModel.Sounds.Add(new SoundEntry(new WadSoundInfo(502), "Bear"));
            viewModel.SelectedSound = viewModel.Sounds[0];

            var view = new SoundSourceWindow();

            using (new ShownView(view, viewModel, 420.0, 300.0))
            {
                var search = (SearchBox)view.FindName("searchBox");

                ShownView.Focus(search);
                search.Text = "bear";
                Assert.IsTrue(ShownView.Press(search, Key.Down));
                Assert.AreSame(viewModel.Sounds[1], viewModel.SelectedSound);
                Assert.IsTrue(((ListBox)view.FindName("soundList")).IsKeyboardFocusWithin);
            }
        });

    [TestMethod]
    public void PlayTellsThatTheSoundIsMissing()
    {
        using var scope = new DialogServiceScope();
        using Editor editor = Undo.UndoTestSupport.CreateEditor();
        var viewModel = editor.MakeWindow<SoundSourceWindowViewModel>(new SoundSourceInstance { SoundId = 1234 });

        Assert.IsNull(viewModel.SelectedSound);
        Assert.IsTrue(viewModel.PlayCommand.CanExecute(null));

        viewModel.PlayCommand.Execute(null);

        Assert.AreEqual(1, Mock.Get(scope.Messages).Invocations.Count(static call => call.Method.Name == nameof(IMessageService.ShowInformation)));
    }

    [TestMethod]
    public void PlayHasNothingToDoWithoutASound()
    {
        using var scope = new DialogServiceScope();
        using Editor editor = Undo.UndoTestSupport.CreateEditor();
        var viewModel = editor.MakeWindow<SoundSourceWindowViewModel>(new SoundSourceInstance { SoundId = -1 });

        Assert.IsFalse(viewModel.PlayCommand.CanExecute(null));
    }
}
