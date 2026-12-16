using System;
using System.IO;
using TombLib.Wad.Catalog;

namespace WadTool.Tests.Characterization;

/// <summary>Loads the object catalog once per process, the way the editors do at start-up (the Tomb Engine slot mapping depends on it).</summary>
internal static class CatalogSetup
{
    private static readonly object s_lock = new();
    private static bool s_loaded;

    public static void Ensure()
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
