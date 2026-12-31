#nullable enable

using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Rendering;

public static class WadObjectRenderHelper
{
    /// <summary>
    /// Applies optional skin substitute for moveables that need it.
    /// If the object is a WadMoveable and has a skin defined in TrCatalog,
    /// replaces dummy meshes with the skin's meshes.
    /// Returns the original object unchanged for non-moveables or when no skin is found.
    /// </summary>
    public static IWadObject GetRenderObject(IWadObject wadObject, LevelSettings settings)
    {
        if (wadObject is WadMoveable moveable)
        {
            var skinId = new WadMoveableId(TrCatalog.GetMoveableSkin(settings.GameVersion, moveable.Id.TypeId));
            var skin = settings.WadTryGetMoveable(skinId);

            if (skin is not null && skin != moveable)
                return moveable.ReplaceDummyMeshes(skin);
        }
        return wadObject;
    }
}
