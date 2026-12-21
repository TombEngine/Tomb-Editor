#nullable enable

namespace TombEditor.Commands.LevelSetup;

/// <summary>A kind of file of the level that <c>resources.reload</c> reads again, as one of the reload commands of the menus does.</summary>
public enum ReloadedResource
{
    /// <summary>The wads, as Reload all wads of the Items menu reads them.</summary>
    Wads,

    /// <summary>The sound catalogs, as Reload all sound catalogs of the Items menu reads them.</summary>
    SoundCatalogs,

    /// <summary>The level textures, as Reload all textures of the Textures menu reads them.</summary>
    Textures
}
