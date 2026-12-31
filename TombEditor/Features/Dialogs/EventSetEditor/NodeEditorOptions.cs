#nullable enable

using System;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Dialogs.EventSetEditor
{
    /// <summary>Node editor layout settings taken from the settings of the editor.</summary>
    /// <param name="GridSize">Number of grid cells along each canvas axis.</param>
    /// <param name="GridStep">Size of one grid cell in pixels.</param>
    /// <param name="DefaultNodeWidth">Width of newly created nodes.</param>
    /// <param name="LinksAsRopes">Draw links as curves instead of straight ribbons.</param>
    /// <param name="ShowGrips">Draw a grip strip on the side of every node.</param>
    public sealed record NodeEditorOptions(int GridSize, double GridStep, int DefaultNodeWidth, bool LinksAsRopes, bool ShowGrips)
    {
        public double CanvasExtent => GridSize * GridStep;

        public static NodeEditorOptions FromSettings(ISettings settings) => new(
            Math.Max(settings.Get(NodeEditorSettings.Size), 16),
            Math.Max(settings.Get(NodeEditorSettings.GridStep), 1),
            settings.Get(NodeEditorSettings.DefaultNodeWidth),
            settings.Get(NodeEditorSettings.LinksAsRopes),
            settings.Get(NodeEditorSettings.ShowGrips));
    }
}
