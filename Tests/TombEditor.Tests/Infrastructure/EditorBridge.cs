using Microsoft.Extensions.DependencyInjection;
using System.Windows.Threading;
using TombEditor.Composition;
using TombEditor.Events;
using TombEditor.Features.ContextMenus;
using TombEditor.Features.DockableViews;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.Map2D;
using TombEditor.Sessions;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Infrastructure;

// Lets the tests that still make an editor use the helpers that take a workspace.
public sealed partial class Workspace
{
    private Workspace(Editor editor)
        => _services = new ServiceCollection()
            .AddSingleton(editor.Service<ILevelSessionHost>())
            .AddSingleton(editor.Service<ViewMessages>())
            .BuildServiceProvider();

    public static implicit operator Workspace(Editor editor)
        => new(editor);
}

internal static class EditorBridge
{
    public static T Attached<T>(this Editor editor, T map) where T : Panel2DMap
        => ((Workspace)editor).Attached(map);

    public static FlybyTimelineViewModel MakeFlybyTimeline(this Editor editor, FlybyPreviewController? preview = null)
        => ((Workspace)editor).MakeFlybyTimeline(preview);

    public static ViewportMenus MakeMenus(this Editor editor)
        => ((Workspace)editor).MakeMenus();

    public static T MakePanel<T>(this Editor editor, params object[] own) where T : class
        => ((Workspace)editor).MakePanel<T>(own);

    public static T MakeWindow<T>(this Editor editor, params object[] own) where T : class
        => ((Workspace)editor).MakeWindow<T>(own);

    public static T MakeTool<T>(this Editor editor, params object[] own) where T : class
        => ((Workspace)editor).MakeTool<T>(own);
}
