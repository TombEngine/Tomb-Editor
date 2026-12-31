using System.Windows.Threading;
using TombEditor.Composition;
using TombEditor.Features.ContextMenus;
using TombEditor.Features.DockableViews;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.Map2D;
using TombEditor.Sessions;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Gives the panels of the main window the services of a workspace, as the main window does with those of the program.</summary>
internal static class TestPanels
{
    /// <summary>Gets what attaches panels to a workspace.</summary>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <returns>What attaches panels.</returns>
    public static DockPanels Of(Workspace workspace)
        => new(new Services(workspace.Get<LevelSession>().Services));

    /// <summary>Gets what attaches panels to a workspace, with another way to open windows.</summary>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <param name="actions">What the panels ask of the window.</param>
    /// <returns>What attaches panels.</returns>
    public static DockPanels Of(Workspace workspace, IPanelActions actions)
        => new(new Services(workspace.Get<LevelSession>().Services), actions);

    /// <summary>Attaches a 2D map, which shows the level of the editor from now on.</summary>
    /// <typeparam name="T">The type of the map.</typeparam>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <param name="map">The map.</param>
    /// <returns>The map.</returns>
    public static T Attached<T>(this Workspace workspace, T map) where T : Panel2DMap
    {
        Of(workspace).Attach(map);

        return map;
    }

    /// <summary>Makes the view model of the flyby timeline, on the thread of the test.</summary>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <param name="preview">Plays the sequence, or <see langword="null"/> for one that only the timeline knows.</param>
    /// <returns>The view model.</returns>
    public static FlybyTimelineViewModel MakeFlybyTimeline(this Workspace workspace, FlybyPreviewController? preview = null)
        => Of(workspace).CreateFlybyTimeline(preview ?? workspace.MakePanel<FlybyPreviewController>(), Dispatcher.CurrentDispatcher);

    /// <summary>Makes the menus of the 3D view.</summary>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <returns>The menus.</returns>
    public static ViewportMenus MakeMenus(this Workspace workspace)
        => Of(workspace).CreateMenus();

    /// <summary>Makes a part of a panel, such as its view model.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <param name="own">The services of the test, in place of the ones of the editor.</param>
    /// <returns>The part.</returns>
    public static T MakePanel<T>(this Workspace workspace, params object[] own) where T : class
        => Of(workspace).Create<T>(own);

    // An editor that is made without services has a container with its state only; the texts and the windows are in the container of the test.
    private sealed class Services(IServiceProvider state) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => state.GetService(serviceType) ?? ServiceLocator.Current?.GetService(serviceType);
    }
}
