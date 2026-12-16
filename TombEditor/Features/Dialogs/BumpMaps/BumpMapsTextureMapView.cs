#nullable enable

using System.Windows.Media;
using TombEditor.Controls;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.Dialogs.BumpMaps;

/// <summary>
/// Texture map specialization that overlays bump-mapping level tiles on top of the texture
/// and snaps selection to the bump-mapping granularity.
/// </summary>
public sealed class BumpMapsTextureMapView : GranularTextureMapView
{
    private static readonly Brush[] BumpBrushes = CreateBumpBrushes();

    protected override float Granularity => LevelTexture.BumpMappingGranularity;

    protected override int GetTileCountX(LevelTexture texture)
        => texture.BumpMappingWidth;

    protected override int GetTileCountY(LevelTexture texture)
        => texture.BumpMappingHeight;

    protected override Brush GetTile(LevelTexture texture, int x, int y, out string label)
    {
        BumpMappingLevel level = texture.GetBumpMapLevel(x, y);

        label = level.ToString();

        return BumpBrushes[(int)level];
    }

    private static Brush[] CreateBumpBrushes() => new Brush[]
    {
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(200, 160, 160, 160)), // 0: None
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(200, 235, 200, 120)), // 1: Level 1
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(200, 245, 180, 100)), // 2: Level 2
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(200, 255, 160, 80))   // 3: Level 3
    };
}
