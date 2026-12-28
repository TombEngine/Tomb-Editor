namespace TombLib.Extensions.Hosting;

/// <summary>
/// Whether an extension is there for those that use it.
/// </summary>
public enum ExtensionState
{
    /// <summary>The user did not turn it on.</summary>
    TurnedOff,

    /// <summary>It is turned on.</summary>
    TurnedOn,

    /// <summary>It failed while it started, and was turned off.</summary>
    Failed
}
