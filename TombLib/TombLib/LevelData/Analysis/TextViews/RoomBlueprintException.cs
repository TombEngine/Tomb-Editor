#nullable enable

using System;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>A blueprint that cannot be read or built, with the line and the column of the text where the problem is.</summary>
public sealed class RoomBlueprintException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="RoomBlueprintException"/> class.</summary>
    /// <param name="line">The line of the problem, counted from 1.</param>
    /// <param name="column">The column of the problem, counted from 1.</param>
    /// <param name="reason">What is wrong and how to write it instead.</param>
    public RoomBlueprintException(int line, int column, string reason)
        : base($"Line {line}, column {column}: {reason}")
    {
        Line = line;
        Column = column;
        Reason = reason;
    }

    /// <summary>Gets the line of the problem, counted from 1.</summary>
    public int Line { get; }

    /// <summary>Gets the column of the problem, counted from 1.</summary>
    public int Column { get; }

    /// <summary>Gets what is wrong, without the place.</summary>
    public string Reason { get; }
}
