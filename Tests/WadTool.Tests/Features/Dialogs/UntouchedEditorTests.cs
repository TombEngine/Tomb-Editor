using Microsoft.Extensions.DependencyInjection;
using System;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombLib;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Features.Dialogs.SpriteSequenceEditor;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs;

/// <summary>
/// An editor that opens and closes without an edit asks nothing, although its view can write the values of its fields back when it opens, for example rounded to what a field shows.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class UntouchedEditorTests
{
    [TestMethod]
    public void TheStaticEditorAsksNothing()
        => AssertAsksNothing(static host =>
        {
            var original = host.Wads.Destination!.Statics[new WadStaticId(5)];
            var viewModel = new StaticEditorWindowViewModel(host.OpenEditor(original.Id), host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, original);

            return (viewModel, new StaticEditorWindow());
        });

    [TestMethod]
    public void TheSkeletonEditorAsksNothing()
        => AssertAsksNothing(static host => (new SkeletonEditorWindowViewModel(host.OpenEditor(new WadMoveableId(35)), host.Session.Configuration, host.Editors), new SkeletonEditorWindow()));

    [TestMethod]
    public void TheSpriteEditorAsksNothing()
        => AssertAsksNothing(static host =>
        {
            var sequence = host.Wads.Destination!.SpriteSequences.Values.First();
            var target = (WadObjectTarget)host.OpenEditor(sequence.Id).Target;

            return (new SpriteSequenceEditorWindowViewModel(target, sequence, new LocalizationService()), new SpriteSequenceEditorWindow());
        });

    private static void AssertAsksNothing(Func<WadToolTestHost, (DialogViewModel ViewModel, FrameworkElement View)> open)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            // Values that no field shows whole.
            wad.Statics[new WadStaticId(5)].CollisionBox = new BoundingBox(new Vector3(-128.123456f, 40000.5f, -64.3f), new Vector3(128.7f, 0.00001f, 64.9f));
            wad.Statics[new WadStaticId(5)].Lights.Add(new WadLight(new Vector3(1.23456f, 2.0f, 3.0f), 4.123456f, 0.123456f));
            wad.Moveables[new WadMoveableId(35)].Bones[0].Translation = new Vector3(0.123456f, 40000.5f, -3.7f);
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            // A design time view starts no rendering device.
            LicenseContext previous = LicenseManager.CurrentContext;
            LicenseManager.CurrentContext = new DesigntimeLicenseContext();
            Window? window = null;

            try
            {
                var (viewModel, view) = open(host);
                view.DataContext = viewModel;
                window = new Window { Content = view, Width = 1000.0, Height = 700.0, Left = -10000.0, Top = -10000.0, ShowActivated = false, ShowInTaskbar = false };
                window.Show();
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

                using var answer = new MessageBoxAnswer("Cancel");

                Assert.IsTrue(viewModel.CanClose());
                Assert.IsNull(answer.Text);
            }
            finally
            {
                window?.Close();
                LicenseManager.CurrentContext = previous;
            }
        });
    }
}
