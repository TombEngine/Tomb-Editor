using System.Collections.Generic;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The options of one extension on the page of the extensions.
/// </summary>
/// <param name="Extension">The extension.</param>
/// <param name="Form">Its options.</param>
public sealed record ExtensionOptionGroup(RunningExtension Extension, ExtensionOptionForm Form)
{
    /// <summary>Gets the rows of its options, in the order of the extension.</summary>
    public IReadOnlyList<ExtensionOptionRow> Rows => Form.Rows;
}
