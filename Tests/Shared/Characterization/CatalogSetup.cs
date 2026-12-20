using System;
using System.IO;
using TombLib.Wad.Catalog;

namespace TestSupport;

/// <summary>
/// Loads the engine catalogs once per test process, the way the editors do at start-up.
/// </summary>
/// <remarks>
/// The catalogs are global state that nothing unloads, and much of the level and wad code reads them (object names, slot limits, room sizes, the
/// Tomb Engine slot mapping). Every test that needs them goes through here, so the results do not depend on which test ran first.
/// </remarks>
internal static class CatalogSetup
{
    private static readonly object s_lock = new();
    private static bool s_loaded;

    /// <summary>Loads the catalogs from the test output folder unless they are loaded already.</summary>
    public static void EnsureLoaded()
    {
        lock (s_lock)
        {
            if (s_loaded)
                return;

            TrCatalog.LoadCatalog(Path.Combine(AppContext.BaseDirectory, "Catalogs", "Engines"));
            s_loaded = true;
        }
    }
}
