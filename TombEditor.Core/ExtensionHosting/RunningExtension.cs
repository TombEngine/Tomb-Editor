using System.Collections.Generic;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// An extension that was started.
/// </summary>
/// <param name="Manifest">What its description file says.</param>
/// <param name="Commands">The commands that it added, in its order.</param>
public sealed record RunningExtension(ExtensionManifest Manifest, IReadOnlyList<ExtensionCommand> Commands);
