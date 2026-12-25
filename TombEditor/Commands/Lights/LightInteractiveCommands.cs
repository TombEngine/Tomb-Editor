#nullable enable

using System.Numerics;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Lighting"/>, which the Lights group claims (<see cref="LightsCommandContributor"/>): the Add light commands of the menu. Each starts the
/// placement of a light of its kind under the mouse (<see cref="BeginPlacement"/>).
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="picks">What the user picked: the texture, the items, the bookmark and the color.</param>
internal sealed class LightInteractiveCommands(LevelSession session, IModeService modes, IPickService picks)
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Lighting"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    public static void AddTo(InteractiveCommandTable commands)
    {
        InteractiveCommandTable<LightInteractiveCommands> table = commands.For<LightInteractiveCommands>();

        table.Add("AddPointLight", "Add point light", CommandType.Lighting, static (lights, _) => lights.BeginPlacement(LightType.Point));
        table.Add("AddShadow", "Add shadow", CommandType.Lighting, static (lights, _) => lights.BeginPlacement(LightType.Shadow));
        table.Add("AddSunLight", "Add sun light", CommandType.Lighting, static (lights, _) => lights.BeginPlacement(LightType.Sun));
        table.Add("AddSpotLight", "Add directional (spot) light", CommandType.Lighting, static (lights, _) => lights.BeginPlacement(LightType.Spot));
        table.Add("AddEffectLight", "Add effect light", CommandType.Lighting, static (lights, _) => lights.BeginPlacement(LightType.Effect));
        table.Add("AddFogBulb", "Add fog bulb", CommandType.Lighting, static (lights, _) => lights.BeginPlacement(LightType.FogBulb));
    }

    /// <summary>Starts the placement mode for one light. The light has the color that was used last in the palette; a fog bulb of an engine that has no color for it is white.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="type">The type of the light.</param>
    public static void BeginPlacement(Editor editor, LightType type)
        => For(editor).BeginPlacement(type);

    /// <summary>Starts the placement mode for one light. The light has the color that was used last in the palette; a fog bulb of an engine that has no color for it is white.</summary>
    /// <param name="type">The type of the light.</param>
    public void BeginPlacement(LightType type)
    {
        Vector3 color = type == LightType.FogBulb && !session.Level.Settings.Engine.Lights.HasFogBulbColor ? Vector3.One : (Vector3)picks.PaletteColor * 2.0f;

        modes.SetAction(new EditorActionPlace(false, (_, _) => new LightInstance(type) { Color = color }));
    }

    // For the callers that still have the editor and not the services of the session.
    private static LightInteractiveCommands For(Editor editor)
        => editor.Service<LightInteractiveCommands>();
}
