using System.Windows;
using TombEditor.Composition;
using TombEditor.Features.DockableViews.ImportedGeometryBrowser;
using TombEditor.Features.DockableViews.ItemBrowser;
using TombEditor.Features.DockableViews.ItemPropertiesPanel;
using TombEditor.Features.DockableViews.LightingPanel;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Features.DockableViews.RoomsPanel;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Features.LevelProblems;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Features.Panel3D.ToolPalette;

namespace ViewRender;

/// <summary>
/// Gives the panels of the main window of Tomb Editor the services of the level of the host, as the main window does.
/// </summary>
internal static class EditorPanels
{
    /// <summary>Attaches a panel to the level of the host; another view stays as it is.</summary>
    /// <param name="view">The view.</param>
    public static void Attach(FrameworkElement view)
    {
        if (RenderHost.LevelServices is not { } level)
            return;

        var panels = new DockPanels(new Services(level));

        switch (view)
        {
            case SectorOptionsView panel: panels.Attach(panel); break;
            case RoomsView panel: panels.Attach(panel); break;
            case RoomOptionsView panel: panels.Attach(panel); break;
            case ItemBrowserView panel: panels.Attach(panel); break;
            case ImportedGeometryBrowserView panel: panels.Attach(panel); break;
            case TriggerListView panel: panels.Attach(panel); break;
            case ObjectListView panel: panels.Attach(panel); break;
            case LightingView panel: panels.Attach(panel); break;
            case PaletteView panel: panels.Attach(panel); break;
            case TexturePanelView panel: panels.Attach(panel); break;
            case ItemPropertiesView panel: panels.Attach(panel); break;
            case LevelProblemsView panel: panels.Attach(panel); break;
            case ToolboxView panel: panels.Attach(panel); break;
            case ObjectBrushToolboxView panel: panels.Attach(panel); break;
            case ResourcePreviewView preview: preview.DataContext = panels.Create<ResourcePreviewViewModel>(false); break;
        }
    }

    // The texts and the windows are in the container of the host, the state is in the one of the level.
    private sealed class Services(IServiceProvider state) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => state.GetService(serviceType) ?? ViewModels.Services?.GetService(serviceType);
    }
}
