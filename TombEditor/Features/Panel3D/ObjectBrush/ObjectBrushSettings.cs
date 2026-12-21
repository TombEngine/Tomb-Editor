#nullable enable

using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>
/// The values of the object brush, as the settings hold them (<see cref="UiStateSettings"/>).
/// </summary>
internal sealed record ObjectBrushSettings(
    ObjectBrushShape Shape,
    float Radius,
    float Density,
    float Rotation,
    float ScaleMin,
    float ScaleMax,
    bool RandomizeRotation,
    bool FollowMouseDirection,
    bool Orthogonal,
    bool RandomizeScale,
    bool PlaceInAdjacentRooms,
    bool FitToGround,
    bool AlignToGrid,
    bool ShowTextures)
{
    /// <summary>
    /// Reads the values of the object brush.
    /// </summary>
    /// <param name="settings">The settings of the editor.</param>
    /// <returns>The values as they are now.</returns>
    public static ObjectBrushSettings Read(ISettings settings) => new(
        settings.Get(UiStateSettings.ObjectBrushShape),
        settings.Get(UiStateSettings.ObjectBrushRadius),
        settings.Get(UiStateSettings.ObjectBrushDensity),
        settings.Get(UiStateSettings.ObjectBrushRotation),
        settings.Get(UiStateSettings.ObjectBrushScaleMin),
        settings.Get(UiStateSettings.ObjectBrushScaleMax),
        settings.Get(UiStateSettings.ObjectBrushRandomizeRotation),
        settings.Get(UiStateSettings.ObjectBrushFollowMouseDirection),
        settings.Get(UiStateSettings.ObjectBrushOrthogonal),
        settings.Get(UiStateSettings.ObjectBrushRandomizeScale),
        settings.Get(UiStateSettings.ObjectBrushPlaceInAdjacentRooms),
        settings.Get(UiStateSettings.ObjectBrushFitToGround),
        settings.Get(UiStateSettings.ObjectBrushAlignToGrid),
        settings.Get(UiStateSettings.ObjectBrushShowTextures));
}
