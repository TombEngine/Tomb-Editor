using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Services;
using WadTool.Controls;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Dialogs.AnimatedTextures;

/// <summary>The list of the frames in the animated textures window of an open wad.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimatedTexturesGridTests
{
    [TestMethod]
    public void TheTextureOfAFrameIsPickedInItsCell()
        => StaUiThread.Run(() =>
        {
            IServiceProvider? previous = ServiceLocator.Current;
            using var host = new WadToolTestHost();

            ServiceLocator.Configure(host.Provider);
            host.Wads.Destination = WadFixture.Create();

            WadSession session = host.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
            WadTexture other = WadFixture.CheckerTexture(24, 40);
            using var context = new WadToolAnimatedTexturesContext(session, host.Provider.GetRequiredService<IMessenger>(), [other]);
            var viewModel = new AnimatedTexturesWindowViewModel(context, new WpfAnimatedTextureMapView(session.Wad, new Configuration()));
            var view = new AnimatedTexturesWindow { DataContext = viewModel };
            var window = new Window { Content = view, Width = 1000.0, Height = 700.0, Left = 20.0, Top = 20.0 };

            window.Show();
            window.Activate();
            Flush();

            try
            {
                DataGrid grid = Find<DataGrid>(view).Single();

                grid.CurrentCell = new DataGridCellInfo(viewModel.Frames[0], grid.Columns[2]);
                _ = grid.Focus();

                Assert.IsTrue(grid.BeginEdit());
                Flush();

                ComboBox textures = Find<ComboBox>(grid).Single();

                Assert.IsTrue(textures.IsVisible);
                CollectionAssert.Contains(textures.Items, other);
                textures.SelectedItem = other;

                Assert.IsTrue(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));

                Assert.AreSame(other, session.Wad.AnimatedTextureSets[0].Frames[0].Texture);
            }
            finally
            {
                window.Close();

                // Configure takes no null, and a later test must not find the disposed container.
                typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, previous);
            }
        });

    private static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);

            if (child is T found)
                yield return found;

            foreach (T inner in Find<T>(child))
                yield return inner;
        }
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}
