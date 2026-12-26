#nullable enable

using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Lighting"/>, which the Lights group claims (<see cref="LightsCommandContributor"/>): the Add light commands of the menu. Each starts the
/// placement of a light of its kind under the mouse (<see cref="BeginPlacement"/>).
/// </summary>
internal static class LightInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Lighting"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("AddPointLight", "Add point light", CommandType.Lighting, args => BeginPlacement(args.Editor, LightType.Point));
        table.Add("AddShadow", "Add shadow", CommandType.Lighting, args => BeginPlacement(args.Editor, LightType.Shadow));
        table.Add("AddSunLight", "Add sun light", CommandType.Lighting, args => BeginPlacement(args.Editor, LightType.Sun));
        table.Add("AddSpotLight", "Add directional (spot) light", CommandType.Lighting, args => BeginPlacement(args.Editor, LightType.Spot));
        table.Add("AddEffectLight", "Add effect light", CommandType.Lighting, args => BeginPlacement(args.Editor, LightType.Effect));
        table.Add("AddFogBulb", "Add fog bulb", CommandType.Lighting, args => BeginPlacement(args.Editor, LightType.FogBulb));
    }

    /// <summary>Starts the placement mode for one light. The light has the color that was used last in the palette; a fog bulb of an engine that has no color for it is white.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="type">The type of the light.</param>
    public static void BeginPlacement(Editor editor, LightType type)
    {
        Vector3 color = type == LightType.FogBulb && !editor.Level.Settings.Engine.Lights.HasFogBulbColor ? Vector3.One : (Vector3)editor.LastUsedPaletteColor * 2.0f;

        editor.Action = new EditorActionPlace(false, (_, _) => new LightInstance(type) { Color = color });
    }
}
