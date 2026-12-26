using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using TestSupport;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.AnimatedTextures;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Commands.Texturing;

/// <summary>The window of the animated textures writes into the open level, so the level has to be saved when it changed the sets.</summary>
[TestClass]
[DoNotParallelize]
public class EditAnimationRangesTests
{
    [TestMethod]
    [DataRow(End.Ok, true, true)]
    [DataRow(End.X, true, true)]
    [DataRow(End.Cancel, true, false)]
    [DataRow(End.Ok, false, false)]
    public void AChangeThatIsKeptLeavesTheLevelUnsaved(End end, bool change, bool unsaved)
        => Run((rig, window, viewModel) =>
        {
            if (change)
                viewModel.Name = "Other name";

            Close(window, end);

            Assert.IsFalse(window.IsVisible);
            Assert.AreEqual(unsaved, rig.Workspace.Document.HasUnsavedChanges);
        });

    [TestMethod]
    public void TheLevelIsUnsavedAsSoonAsTheMainWindowIsUsedAgain()
        => Run((rig, window, viewModel) =>
        {
            viewModel.Name = "Other name";
            ActivateMainWindow();

            Assert.IsTrue(window.IsVisible);
            Assert.IsTrue(rig.Workspace.Document.HasUnsavedChanges, "The window can stay open while the editor closes.");

            // As after saving the level.
            rig.Workspace.Document.MarkSaved();
            ActivateMainWindow();
            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);

            Close(window, End.Cancel);
            Assert.IsTrue(rig.Workspace.Document.HasUnsavedChanges, "Cancel brings back what the saved file no longer has.");
        });

    [TestMethod]
    public void ALevelThatReplacesTheEditedOneIsNotMarked()
        => Run((rig, window, viewModel) =>
        {
            viewModel.Name = "Other name";
            rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));
            rig.Workspace.Document.MarkSaved();
            ShownView.Pump();

            Assert.IsFalse(window.IsVisible);
            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
        });

    public enum End
    {
        Ok,
        Cancel,
        X
    }

    private static void ActivateMainWindow()
    {
        // The activation of a window depends on the desktop, so its event is raised.
        typeof(Window).GetMethod("OnActivated", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(Application.Current.MainWindow, [EventArgs.Empty]);
        ShownView.Pump();
    }

    private static void Close(Window window, End end)
    {
        if (end is End.X)
        {
            window.Close();
        }
        else
        {
            Button button = ShownView.Find<Button>(window).First(button => end is End.Ok ? button.IsDefault : button.IsCancel);

            ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        }

        ShownView.Pump();
    }

    private static void Run(Action<SurfaceRig, Window, AnimatedTexturesWindowViewModel> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            using ServiceProvider provider = new ServiceCollection()
                .AddDialogHost(EditorDialogCatalog.Register)
                .AddSingleton<ILocalizationService>(static _ => new LocalizationService())
                .AddSingleton(scope.Messages)
                .BuildServiceProvider();

            ServiceLocator.Configure(provider);

            var set = new AnimatedTextureSet { Name = "Frames" };

            set.Frames.Add(new AnimatedTextureFrame { Texture = rig.Handles.Texture });
            rig.Workspace.Level.Settings.AnimatedTextureSets.Clear();
            rig.Workspace.Level.Settings.AnimatedTextureSets.Add(set);
            rig.Workspace.Document.MarkSaved();

            Window? mainWindow = Application.Current.MainWindow;

            using (new ShownView(new Grid(), width: 300.0, height: 200.0))
            {
                Application.Current.MainWindow = Application.Current.Windows.OfType<Window>().Last();

                try
                {
                    rig.Provider.GetRequiredService<AnimatedTexturesTool>().Open();
                    ShownView.Pump();

                    AnimatedTexturesWindow view = Application.Current.Windows.OfType<Window>().SelectMany(ShownView.Find<AnimatedTexturesWindow>).Single();
                    Window window = Window.GetWindow(view) ?? throw new InvalidOperationException("The view is shown.");

                    try
                    {
                        body(rig, window, (AnimatedTexturesWindowViewModel)view.DataContext);
                    }
                    finally
                    {
                        window.Close();
                        ShownView.Pump();
                    }
                }
                finally
                {
                    Application.Current.MainWindow = mainWindow;
                }
            }
        });
}
