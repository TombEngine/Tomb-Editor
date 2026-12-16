#nullable enable

using System.Windows.Media;
using TombEditor.Controls;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.Dialogs.FootStepSounds;

/// <summary>
/// Texture map specialization that overlays foot-step sound tiles on top of the texture and
/// snaps selection to the foot-step-sound granularity. Free-corner editing is disabled.
/// </summary>
public sealed class FootStepSoundsTextureMapView : GranularTextureMapView
{
    private const byte BrushAlpha = 212;
    private static readonly Brush[] SoundBrushes = CreateSoundBrushes();

    public FootStepSoundsTextureMapView()
    {
        _allowFreeCornerEdit = false;
    }

    protected override float Granularity => LevelTexture.FootStepSoundGranularity;

    protected override int GetTileCountX(LevelTexture texture)
        => texture.FootStepSoundWidth;

    protected override int GetTileCountY(LevelTexture texture)
        => texture.FootStepSoundHeight;

    protected override Brush GetTile(LevelTexture texture, int x, int y, out string label)
    {
        TextureFootStep.Type sound = texture.GetFootStepSound(x, y);

        label = sound.ToString().SplitCamelcase();

        return SoundBrushes[(int)sound];
    }

    private static Brush[] CreateSoundBrushes() => new Brush[]
    {
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 255, 188, 143)), // Mud
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 220, 224, 250)), // Snow
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 190, 190, 10)),  // Sand
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 128, 128, 128)), // Gravel
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 140, 170, 250)), // Ice
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 40, 80, 230)),   // Water
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 160, 160, 170)), // Stone
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 222, 184, 135)), // Wood
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 190, 180, 180)), // Metal
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 244, 164, 96)),  // Marble
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 34, 139, 34)),   // Grass
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 112, 128, 144)), // Concrete
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 111, 92, 67)),   // Old Wood
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 205, 133, 63)),  // Old Metal
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 114, 222, 231)), // Custom 1
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 139, 113, 255)), // Custom 2
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 240, 128, 164)), // Custom 3
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 249, 74, 92)),   // Custom 4
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 238, 139, 91)),  // Custom 5
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 114, 216, 129)), // Custom 6
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 88, 241, 169)),  // Custom 7
        BrushHelpers.CreateFrozenBrush(Color.FromArgb(BrushAlpha, 170, 80, 169))   // Custom 8
    };
}
