using SoundTool.Extensions;

namespace SoundTool.Tests;

/// <summary>
/// Reads the open catalog on the thread of the window, where the content is there at once.
/// </summary>
internal static class CatalogReading
{
    public static SoundCatalog Read(this IOpenCatalog catalog)
        => catalog.ReadAsync().GetAwaiter().GetResult();
}
