#nullable enable
using System.Windows.Controls;
using TombEditor.Modes;
using TombEditor.Settings;
using TombLib.Workbench.Settings;
using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of the grid paint tool, with the sizes of its block.</summary>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="settings">The settings of the editor.</param>
internal sealed class GridPaintWpfContextMenu(IModeService modes, ISettings settings)
{
    public ContextMenu Create()
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Grid Paint (2x2)", "Toolbox/GridPaint2x2",
            () => SwitchGridPaintTool(PaintGridSize.Grid2x2)));
        menu.Items.Add(Item("Grid Paint (3x3)", "Toolbox/GridPaint3x3",
            () => SwitchGridPaintTool(PaintGridSize.Grid3x3)));
        menu.Items.Add(Item("Grid Paint (4x4)", "Toolbox/GridPaint4x4",
            () => SwitchGridPaintTool(PaintGridSize.Grid4x4)));

        bool countsWallPieces = settings.Get(UiStateSettings.GridPaintCountsWallPieces);

        menu.Items.Add(Sep());
        menu.Items.Add(Item("Count wall pieces as rows", null,
            () => _ = settings.SetAsync(UiStateSettings.GridPaintCountsWallPieces, !countsWallPieces),
            isChecked: countsWallPieces));

        return menu;
    }

    private void SwitchGridPaintTool(PaintGridSize size)
    {
        modes.SelectTool(new EditorTool
        {
            Tool            = EditorToolType.GridPaint,
            TextureUVFixer  = modes.Tool.TextureUVFixer,
            GridSize        = size,
        });
    }
}
