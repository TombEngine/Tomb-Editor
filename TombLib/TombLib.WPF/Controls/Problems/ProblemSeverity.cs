#nullable enable

namespace TombLib.WPF.Controls.Problems;

/// <summary>How bad a problem of a list is.</summary>
public enum ProblemSeverity
{
    /// <summary>An error.</summary>
    Error,

    /// <summary>A warning.</summary>
    Warning,

    /// <summary>A message that asks for nothing.</summary>
    Information
}
