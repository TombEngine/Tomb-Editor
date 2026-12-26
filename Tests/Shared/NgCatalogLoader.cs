using System.IO;
using TombLib.NG;

namespace TestSupport;

/// <summary>
/// Loads the catalog of the extended trigger set once per test process, the way the editor does at startup.
/// </summary>
/// <remarks>
/// The catalog is global state that nothing unloads, and the validity check of a trigger reads it. A test that needs it goes through here, so the
/// results do not depend on which test ran first.
/// </remarks>
internal static class NgCatalogLoader
{
    private static readonly object s_lock = new();

    /// <summary>Loads the catalog from the folder of the repository unless it is loaded already.</summary>
    public static void EnsureLoaded()
    {
        lock (s_lock)
        {
            if (NgCatalog.Instance is not null)
                return;

            for (string? folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
            {
                string candidate = Path.Combine(folder, "TombLib", "TombLib", "Catalogs", "NgCatalog.xml");

                if (File.Exists(candidate))
                {
                    NgCatalog.LoadCatalog(candidate);
                    return;
                }
            }

            throw new AssertInconclusiveException("NgCatalog.xml was not found above the test folder.");
        }
    }
}
