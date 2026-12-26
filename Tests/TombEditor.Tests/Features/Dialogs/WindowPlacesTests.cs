using System.Numerics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs.Wpf;
using TestSupport;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.ColorPicker;
using TombLib.WPF.Services;
using TombLib.WPF.ViewModels;

namespace TombEditor.Tests.Features.Dialogs;

/// <summary>The dialogs that keep their place between sessions give it to the store under their own key.</summary>
[TestClass]
[DoNotParallelize]
public class WindowPlacesTests
{
    [TestMethod]
    public void TheColorPickerKeepsItsPlace()
        => Run(static (_, store) =>
        {
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(CloseWindows));

            Assert.IsNull(new ColorPickerService(placements: store).PickColor(Vector3.One));
        },
        "ColorPicker");

    [TestMethod]
    public void AToolWindowKeepsItsPlace()
        => Run(static (host, store) =>
        {
            host.ShowTool(new InputBoxWindowViewModel("Title", "Label"), placement: new DialogPlacement(store, "Tool"));
            Infrastructure.ShownView.Pump();
            CloseWindows();
        },
        "Tool");

    private static void CloseWindows()
    {
        foreach (Window window in Application.Current.Windows.OfType<Window>().Where(static window => window.IsVisible).ToArray())
            window.Close();
    }

    private static void Run(Action<DialogHost, IWindowPlacementStore> show, string key)
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            IServiceProvider inner = ServiceLocator.Current ?? throw new InvalidOperationException("The scope gives the services.");
            var catalog = new DialogCatalog();
            var host = new DialogHost(catalog, new DialogService(catalog.Locator, DialogHost.OwnerResolver, DialogHost.ServiceOptions));

            ServiceLocator.Configure(new ServiceCollection()
                .AddSingleton(host)
                .AddSingleton(inner.GetRequiredService<TombLib.WPF.Services.Abstract.ILocalizationService>())
                .AddSingleton(scope.Messages)
                .BuildServiceProvider());

            var store = new RecordingStore();

            show(host, store);
            Infrastructure.ShownView.Pump();

            CollectionAssert.AreEqual(new[] { key }, store.Written.Distinct().ToArray());
        });

    private sealed class RecordingStore : IWindowPlacementStore
    {
        public List<string> Written { get; } = [];

        public StoredWindowPlacement Read(string key)
            => new(null, null, null);

        public void Write(string key, StoredWindowPlacement placement)
            => Written.Add(key);
    }
}
