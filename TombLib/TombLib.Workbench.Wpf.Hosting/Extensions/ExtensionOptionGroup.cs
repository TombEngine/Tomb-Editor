using System.Collections.Generic;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The options of one extension on the page of the extensions.
/// </summary>
/// <param name="Extension">The extension.</param>
/// <param name="Rows">Its options, in its order.</param>
public sealed record ExtensionOptionGroup(RunningExtension Extension, IReadOnlyList<ExtensionOptionRow> Rows)
{
    /// <summary>Gets the title of the group.</summary>
    public string Title => Extension.Manifest.Name;
}
