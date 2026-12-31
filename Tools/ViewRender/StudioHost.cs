using System.IO;
using System.Windows;
using System.Windows.Threading;
using ViewRender.StudioViews;

namespace ViewRender;

/// <summary>
/// The Scripting Studio of the Ide host, composed once for the run on a scratch folder of the process, and the views of the studio scenes made from it (<see cref="StudioScenes"/>).
/// The studio is made when the first scene is asked for, so a run that draws no studio view never composes it.
/// </summary>
internal static class StudioHost
{
    private static StudioScenes? s_scenes;

    /// <summary>Tells whether a view has studio scenes, and which.</summary>
    /// <param name="typeName">The full name of the view type.</param>
    /// <returns>The names of its scenes, in the order of the studio list; none for a view that is drawn on its own.</returns>
    public static IEnumerable<string> ScenesOf(string typeName)
        => StudioScenes.Names.Where(name => name == typeName || name.StartsWith(typeName + "@", StringComparison.Ordinal));

    /// <summary>Makes a fresh copy of the view of a scene.</summary>
    /// <param name="scene">The name of the scene.</param>
    /// <param name="dataContext">Receives the type name of the data context of the view.</param>
    /// <returns>The view.</returns>
    public static FrameworkElement Create(string scene, out string dataContext)
    {
        if (s_scenes is null)
        {
            string scratch = Path.Combine(Path.GetTempPath(), "ViewRender-studio", TombIDE.Fixtures.FixtureWorkspace.Slot.ToString(System.Globalization.CultureInfo.InvariantCulture));

            // The studio posts its work to the synchronization context of the UI thread, which a thread that only runs the dispatcher has not installed yet.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));

            s_scenes = StudioScenes.Start(ViewModels.Services ?? throw new InvalidOperationException("The host has no services."), scratch, RenderHost.Await);
        }

        return s_scenes.Create(scene, out dataContext);
    }

    /// <summary>Ends the studio, if it was made.</summary>
    public static void Shutdown()
    {
        s_scenes?.Dispose();
        s_scenes = null;
    }
}
