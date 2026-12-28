using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Another extension that an extension works with, as the description file of the user names it.
/// </summary>
/// <param name="Id">The id of the giver.</param>
/// <param name="Version">The lowest version of the giver that fits: a major and a minor number. A giver of another major version does not fit.</param>
/// <param name="IsOptional">Whether the user starts without the giver too.</param>
public sealed record ExtensionUse(string Id, Version Version, bool IsOptional);
