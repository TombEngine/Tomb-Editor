using System.Collections.Generic;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Why an extension cannot use another one.
/// </summary>
/// <param name="Kind">The kind of the reason.</param>
/// <param name="Use">What the description file of the user asks for.</param>
/// <param name="Extensions">The giver, or none when it is missing. In a circle, all extensions of it. For a shared DLL with the same name, the giver and the other extension that has one.</param>
public sealed record ExtensionLinkProblem(ExtensionLinkProblemKind Kind, ExtensionUse Use, IReadOnlyList<FoundExtension> Extensions)
{
    /// <summary>Gets a value indicating whether the user does not start.</summary>
    public bool KeepsFromStarting => !Use.IsOptional;
}

/// <summary>
/// The kinds of reasons why an extension cannot use another one.
/// </summary>
public enum ExtensionLinkProblemKind
{
    /// <summary>The folder of the extensions has none with the id that is for the program.</summary>
    Missing,

    /// <summary>The user did not turn the giver on.</summary>
    TurnedOff,

    /// <summary>The giver has a lower version than the user asks for, or one that is no number.</summary>
    TooOld,

    /// <summary>The giver has a higher major version than the user asks for.</summary>
    TooNew,

    /// <summary>The giver has a problem of its own, or an extension that it needs has one.</summary>
    CannotStart,

    /// <summary>The giver failed while it started.</summary>
    Failed,

    /// <summary>The extensions need each other, so none of them can start before the others.</summary>
    Circle,

    /// <summary>The user itself, or another giver of it, shares a DLL with the same name, and only one of the two can be loaded for the user.</summary>
    SameLibrary,

    /// <summary>The giver works with the user too, itself or through others, and starts after it. Only an optional giver can be left out for this.</summary>
    StartsLater
}
