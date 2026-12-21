#nullable enable

using TombLib.LevelData;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Lighting"/>, which the Lights group claims (<see cref="LightsCommandContributor"/>): the Add light commands of the menu. Each starts the
/// placement of a light of its kind under the mouse, so its whole body is one call of <see cref="EditorActions.PlaceLight"/>.
/// </summary>
internal static class LightInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Lighting"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("AddPointLight", "Add point light", CommandType.Lighting, args => EditorActions.PlaceLight(LightType.Point));
        table.Add("AddShadow", "Add shadow", CommandType.Lighting, args => EditorActions.PlaceLight(LightType.Shadow));
        table.Add("AddSunLight", "Add sun light", CommandType.Lighting, args => EditorActions.PlaceLight(LightType.Sun));
        table.Add("AddSpotLight", "Add directional (spot) light", CommandType.Lighting, args => EditorActions.PlaceLight(LightType.Spot));
        table.Add("AddEffectLight", "Add effect light", CommandType.Lighting, args => EditorActions.PlaceLight(LightType.Effect));
        table.Add("AddFogBulb", "Add fog bulb", CommandType.Lighting, args => EditorActions.PlaceLight(LightType.FogBulb));
    }
}
