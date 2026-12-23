using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
            var viewModel = new SoundSourceWindowViewModel(rig.Handles.SoundSource, rig.Editor);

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
    public void PlayTellsThatTheSoundIsMissing()
    {
        using var scope = new DialogServiceScope();
        using Editor editor = Undo.UndoTestSupport.CreateEditor();
        var viewModel = new SoundSourceWindowViewModel(new SoundSourceInstance { SoundId = 1234 }, editor);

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
        var viewModel = new SoundSourceWindowViewModel(new SoundSourceInstance { SoundId = -1 }, editor);

        Assert.IsFalse(viewModel.PlayCommand.CanExecute(null));
    }
}
