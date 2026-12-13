using System.IO;
using TombLib.Wad.Catalog;

namespace TombEditor.Tests;

/// <summary>
/// Loads the engine catalogs once per test process, the way the editor does at startup.
/// </summary>
/// <remarks>
/// The catalogs are global state that nothing unloads, and several commands read them (object names, slot limits,
/// room sizes). Every test that needs them goes through here, so the results do not depend on which test ran first.
/// </remarks>
internal static class EngineCatalog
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
