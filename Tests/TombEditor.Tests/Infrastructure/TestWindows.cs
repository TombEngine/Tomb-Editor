using TombEditor.Composition;
using TombEditor.Controls;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Makes the view models of the windows with the services of a workspace, as the commands do.</summary>
internal static class TestWindows
{
    /// <summary>Makes the view model of a window of the open level.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <param name="own">What the window edits, and the services of the test in place of the ones of the editor.</param>
    /// <returns>The view model.</returns>
    public static T MakeWindow<T>(this Workspace workspace, params object[] own) where T : class
        => workspace.Get<LevelWindows>().Create<T>(own);

    /// <summary>Makes the view model of a window that stays open while other levels are opened, or a part of it.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="workspace">The workspace, which has a level open.</param>
    /// <param name="own">The services of the test, in place of the ones of the editor.</param>
    /// <returns>The view model.</returns>
    public static T MakeTool<T>(this Workspace workspace, params object[] own) where T : class
        => workspace.Get<ToolWindows>().Create<T>(own);

    /// <summary>Lets a texture map read the settings and the level of a workspace, as the window around it does.</summary>
    /// <typeparam name="T">The type of the map.</typeparam>
    /// <param name="map">The map.</param>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The map.</returns>
    public static T Reading<T>(this T map, Workspace workspace) where T : WpfTextureMapView
    {
        map.Attach(workspace.Get<TextureMapSource>());

        return map;
    }
}
