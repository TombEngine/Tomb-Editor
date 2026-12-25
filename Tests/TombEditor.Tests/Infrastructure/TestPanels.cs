using TombEditor.Composition;
using TombEditor.Sessions;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Gives the panels of the main window the services of the editor of a test, as the main window does with those of the program.</summary>
internal static class TestPanels
{
    /// <summary>Gets what attaches panels to an editor.</summary>
    /// <param name="editor">The editor, which has a level open.</param>
    /// <returns>What attaches panels.</returns>
    public static DockPanels Of(Editor editor)
        => new(new Services(editor.Service<LevelSession>().Services), editor);

    /// <summary>Makes a part of a panel, such as its view model.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="editor">The editor, which has a level open.</param>
    /// <param name="own">The services of the test, in place of the ones of the editor.</param>
    /// <returns>The part.</returns>
    public static T MakePanel<T>(this Editor editor, params object[] own) where T : class
        => Of(editor).Create<T>(own);

    // An editor that is made without services has a container with its state only; the texts and the windows are in the container of the test.
    private sealed class Services(IServiceProvider state) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => state.GetService(serviceType) ?? ServiceLocator.Current?.GetService(serviceType);
    }
}
