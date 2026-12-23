#nullable enable

namespace TombEditor.Commands.LevelBuild;

/// <summary>The kind of a line of the log of a compile.</summary>
public enum CompileLogKind
{
    /// <summary>A step of the compile or a note.</summary>
    Info,

    /// <summary>A problem that the compile went past: the level was written, but a part of it may be missing or wrong.</summary>
    Warning,

    /// <summary>A problem that stopped the compile, or kept it from starting.</summary>
    Error
}
