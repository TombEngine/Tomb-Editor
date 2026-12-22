using System.Collections.Generic;

namespace TombLib.Scripting.Reference;

/// <summary>One file of an <see cref="ApiReference"/>.</summary>
/// <param name="Name">The path of the file below its library folder, without the extension, with <c>/</c> between folders.</param>
/// <param name="FilePath">The full path of the file.</param>
public sealed record ApiModule(string Name, string FilePath);

/// <summary>A page of the lines of a module.</summary>
/// <param name="Module">The name of the module.</param>
/// <param name="Text">The lines of the page, joined with line feeds.</param>
/// <param name="StartLine">The first line of the page, counted from 0.</param>
/// <param name="LineCount">The number of lines of the page.</param>
/// <param name="TotalLines">The number of lines of the module.</param>
/// <param name="NextLine">The first line of the next page, or <see langword="null"/> when the page reaches the end.</param>
public sealed record ApiPage(string Module, string Text, int StartLine, int LineCount, int TotalLines, int? NextLine);

/// <summary>A block of a module that a search found: a declaration with its documentation.</summary>
/// <param name="Module">The name of the module.</param>
/// <param name="Line">The first line of the block, counted from 0.</param>
/// <param name="Text">The lines of the block, joined with line feeds.</param>
public sealed record ApiBlock(string Module, int Line, string Text);

/// <summary>What a search of an <see cref="ApiReference"/> found.</summary>
/// <param name="Blocks">The blocks, in the order of the modules and of their lines.</param>
/// <param name="HasMore">Whether more blocks match than the answer holds.</param>
public sealed record ApiSearchResult(IReadOnlyList<ApiBlock> Blocks, bool HasMore);
