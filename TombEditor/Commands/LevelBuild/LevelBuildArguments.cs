#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Commands.LevelBuild;

/// <summary>The arguments of <c>level.compile</c>.</summary>
/// <param name="WarningLimit">The most warnings of the compile that the answer lists.</param>
public sealed record CompileLevelArguments(
    [property: Description("The most warnings of the compile that the answer lists, from 0 to 200; 20 by default. The answer counts them all, and level.compile-log reads the rest.")] int WarningLimit = CompileLevelArguments.DefaultWarningLimit)
{
    /// <summary>The number of warnings that an answer lists when the arguments do not say.</summary>
    public const int DefaultWarningLimit = 20;

    /// <summary>The most warnings that one answer lists.</summary>
    public const int MaxWarningLimit = 200;
}

/// <summary>The arguments of <c>level.play</c>.</summary>
/// <param name="Preview">Whether the compile is the fast one of Build and play preview.</param>
/// <param name="WarningLimit">The most warnings of the compile that the answer lists.</param>
public sealed record PlayLevelArguments(
    [property: Description("Whether to compile fast, as Build and play preview does: the compile skips its slow steps, such as the high quality lighting of the rooms and some optimizations. False by default, as Build and play.")] bool Preview = false,
    [property: Description("The most warnings of the compile that the answer lists, from 0 to 200; 20 by default.")] int WarningLimit = CompileLevelArguments.DefaultWarningLimit);

/// <summary>The arguments of <c>level.compile-log</c>: the filters and the page.</summary>
/// <param name="Kinds">Only lines of these kinds, or <see langword="null"/> for every kind.</param>
/// <param name="Contains">Only lines that contain this text, or <see langword="null"/> for every line.</param>
/// <param name="Offset">How many matching lines to skip.</param>
/// <param name="Limit">The most lines to answer.</param>
public sealed record CompileLogArguments(
    [property: Description("Only lines of these kinds: info, warning or error. Without it every kind.")] IReadOnlyList<CompileLogKind>? Kinds = null,
    [property: Description("Only lines that contain this text, ignoring case, for example a room name or \"texture\". Without it every line.")] string? Contains = null,
    [property: Description("How many matching lines to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its lines.")] int Offset = 0,
    [property: Description("The most lines to answer, from 1 to 500; 100 by default.")] int Limit = CompileLogArguments.DefaultLimit)
{
    /// <summary>The number of lines that an answer holds when the arguments do not say.</summary>
    public const int DefaultLimit = 100;

    /// <summary>The most lines that one answer holds.</summary>
    public const int MaxLimit = 500;
}

/// <summary>The arguments of <c>level.check</c>: the checks to run, the filters and the page.</summary>
/// <param name="Checks">The ids of the checks to run, or <see langword="null"/> for every check.</param>
/// <param name="Room">Only findings in this room, or <see langword="null"/> for every room and the level.</param>
/// <param name="Severity">Only findings of this severity, or <see langword="null"/> for all.</param>
/// <param name="Offset">How many matching findings to skip.</param>
/// <param name="Limit">The most findings to answer.</param>
/// <param name="Rooms">Only findings in these rooms, instead of one room.</param>
public sealed record LevelCheckArguments(
    [property: Description("The ids of the checks to run, as the answer lists them (for example lara, portals, reachability, seams, untextured). Without it every check.")] IReadOnlyList<string>? Checks = null,
    [property: Description("Only findings in the room of this slot, as rooms.list numbers them. Without room and rooms the findings of every room and those of the level as a whole.")] int? Room = null,
    [property: Description("Only findings of this severity: error (the level does not play as built), warning (probably not as meant) or information (a fact that needs no change). Without it all.")] LevelFindingSeverity? Severity = null,
    [property: Description("How many matching findings to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its findings.")] int Offset = 0,
    [property: Description("The most findings to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit,
    [property: Description("Only findings in the rooms of these slots. Give room or rooms, not both.")] IReadOnlyList<int>? Rooms = null);
