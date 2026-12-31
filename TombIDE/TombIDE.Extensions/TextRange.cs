using System;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// A place in a text.
/// </summary>
/// <param name="Line">The line, from 1.</param>
/// <param name="Column">The column, from 1. It counts the characters before the place, so the place at the end of a line has one column more than the line has characters, and a tab is one character.</param>
public readonly record struct TextPlace(int Line, int Column) : IComparable<TextPlace>
{
	/// <inheritdoc/>
	public int CompareTo(TextPlace other)
		=> (Line, Column).CompareTo((other.Line, other.Column));
}

/// <summary>
/// A part of a text.
/// </summary>
/// <param name="Start">The place of its first character.</param>
/// <param name="End">The place after its last character. It is <paramref name="Start"/> for a place between two characters.</param>
public readonly record struct TextRange(TextPlace Start, TextPlace End);

/// <summary>
/// Whole lines of a text that follow each other.
/// </summary>
/// <param name="First">The first line, from 1.</param>
/// <param name="Last">The last line, which belongs to them.</param>
[Experimental(ExperimentalTypes.Projects)]
public readonly record struct LineRange(int First, int Last);
