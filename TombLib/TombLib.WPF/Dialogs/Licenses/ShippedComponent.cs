#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using TombLib.Updates;

namespace TombLib.WPF.Dialogs.Licenses;

/// <summary>A component of other authors that the suite ships: one entry of <c>Licenses/components.json</c>.</summary>
public sealed record ShippedComponent
{
    /// <summary>Gets the name; for a NuGet package, the name of the package.</summary>
    public required string Name { get; init; }

    /// <summary>Gets where the component is in the suite.</summary>
    public required ShippedComponentKind Kind { get; init; }

    /// <summary>
    /// Gets the names under which a <c>*.deps.json</c> file lists the component, when it is not <see cref="Name"/>. A name that ends with <c>*</c> stands for every name that starts so.
    /// </summary>
    public IReadOnlyList<string> Packages { get; init; } = [];

    /// <summary>Gets the version, or <see langword="null"/> for a NuGet package: its project file or <c>Directory.Build.props</c> holds it.</summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the version of the package whose license somebody read, for a package that says nothing about its license that a test can compare: only an address, or nothing at all.
    /// A new version of such a package fails a test until somebody reads its license again.
    /// </summary>
    public string? CheckedVersion { get; init; }

    /// <summary>Gets the SPDX id of the license, its name when it has no id, or <see langword="null"/> when no source states one.</summary>
    public string? License { get; init; }

    /// <summary>Gets the copyright lines as the authors wrote them.</summary>
    public IReadOnlyList<string> Copyright { get; init; } = [];

    /// <summary>Gets the address of the project, or <see langword="null"/> when none is known.</summary>
    public string? Link { get; init; }

    /// <summary>Gets the files beside <c>components.json</c> that hold the full text of the license and the notices that come with it.</summary>
    public IReadOnlyList<string> Texts { get; init; } = [];

    /// <summary>Gets the programs that use the component, by the names of their executables without <c>.exe</c>.</summary>
    public required IReadOnlyList<string> UsedBy { get; init; }

    /// <summary>
    /// Gets the shared library of the suite that also brings the component into the folder of programs that do not use it, or <see langword="null"/> when every program that has it uses it.
    /// </summary>
    public string? BroughtBy { get; init; }

    /// <summary>Gets where the component is, in Markdown, or <see langword="null"/>. The developers read it in <c>ExternalResources.md</c>.</summary>
    public string? Note { get; init; }

    /// <summary>Gets <see cref="Link"/> as an address that a browser opens, or <see langword="null"/> when it is missing or anything else than an http or https address.</summary>
    [JsonIgnore]
    public Uri? WebAddress
        => Uri.TryCreate(Link, UriKind.Absolute, out Uri? address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) ? address : null;

    /// <summary>Tells whether a program uses the component.</summary>
    /// <param name="app">The program.</param>
    /// <returns><see langword="true"/> when <see cref="UsedBy"/> names it.</returns>
    public bool IsUsedBy(SuiteApp app)
        => UsedBy.Contains(Path.GetFileNameWithoutExtension(app.ExecutableName), StringComparer.Ordinal);

    /// <summary>Tells whether the component is the package of a name.</summary>
    /// <param name="package">The name in a <c>*.deps.json</c> file.</param>
    /// <returns><see langword="true"/> when <see cref="Packages"/>, or <see cref="Name"/> when that is empty, names it.</returns>
    public bool IsPackage(string package)
    {
        if (Kind is not ShippedComponentKind.Package)
            return false;

        if (Packages.Count == 0)
            return string.Equals(Name, package, StringComparison.OrdinalIgnoreCase);

        return Packages.Any(name => name.EndsWith('*')
            ? package.StartsWith(name[..^1], StringComparison.OrdinalIgnoreCase)
            : string.Equals(name, package, StringComparison.OrdinalIgnoreCase));
    }
}
