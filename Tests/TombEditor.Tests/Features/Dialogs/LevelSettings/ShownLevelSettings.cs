using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The window of the level settings, as the editor opens it, for a level of its own.</summary>
internal static class ShownLevelSettings
{
    /// <summary>Opens the window on an STA thread, runs the test and closes the window. The answer to every question is yes.</summary>
    /// <param name="body">The test.</param>
    /// <param name="prepare">Changes the level before the window opens.</param>
    public static void Run(Action<LevelSettingsWindow, LevelSettingsWindowViewModel, Editor> body, Action<Editor>? prepare = null)
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using Editor editor = UndoTestSupport.CreateEditor();

            Mock.Get(scope.Messages).SetReturnsDefault(true);
            prepare?.Invoke(editor);

            using ServiceProvider provider = new ServiceCollection().AddDialogHost(EditorDialogCatalog.Register).BuildServiceProvider();
            var viewModel = editor.MakeWindow<LevelSettingsWindowViewModel>();

            provider.GetRequiredService<DialogHost>().ShowTool(viewModel);
            ShownView.Pump();

            LevelSettingsWindow view = Application.Current.Windows.OfType<Window>().SelectMany(ShownView.Find<LevelSettingsWindow>).Single();

            try
            {
                body(view, viewModel, editor);
            }
            finally
            {
                Window.GetWindow(view)?.Close();
                ShownView.Pump();
            }
        });

    /// <summary>Shows the page that holds an element.</summary>
    /// <typeparam name="T">The type of the element.</typeparam>
    /// <param name="view">The window.</param>
    /// <param name="match">Which element of the type.</param>
    /// <returns>The element, on the page that is shown now.</returns>
    public static T Show<T>(LevelSettingsWindow view, Func<T, bool> match) where T : FrameworkElement
    {
        System.Windows.Controls.TabControl tabs = ShownView.Find<System.Windows.Controls.TabControl>(view).First();

        for (int index = 0; index < tabs.Items.Count; index++)
        {
            tabs.SelectedIndex = index;
            ShownView.Pump();

            if (ShownView.Find<T>(view).FirstOrDefault(element => element.IsVisible && match(element)) is { } found)
                return found;
        }

        throw new AssertFailedException("No page shows the element.");
    }
}
