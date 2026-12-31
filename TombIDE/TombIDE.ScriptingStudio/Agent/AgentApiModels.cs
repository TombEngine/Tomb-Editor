using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>The arguments of <c>api.read</c>.</summary>
/// <param name="Module">The module.</param>
/// <param name="StartLine">The first line to read.</param>
/// <param name="MaxLines">The most lines to read.</param>
internal sealed record ReadApiArguments(
	[property: Description("The name of the module, as api.list names it, such as Objects or Flow.")] string Module,
	[property: Description("The first line to read, counted from 0. 0 by default; pass nextLine of the page before to read on.")] int StartLine = 0,
	[property: Description("The most lines to read: 1 to 2000. 400 by default.")] int MaxLines = AgentApiCommands.DefaultPageLines);

/// <summary>The arguments of <c>api.search</c>.</summary>
/// <param name="Text">The text to find.</param>
/// <param name="Module">The module to search.</param>
/// <param name="MaxMatches">The most declarations to answer.</param>
internal sealed record SearchApiArguments(
	[property: Description("The text to find, such as a function, class or enum name (GetPosition, Moveable, ObjID) or a word of a description. The case of the letters does not count.")] string Text,
	[property: Description("The name of the module to search, as api.list names it. Empty searches every module.")] string? Module = null,
	[property: Description("The most declarations to answer: 1 to 100. 20 by default.")] int MaxMatches = AgentApiCommands.DefaultMatches);

/// <summary>One module of <c>api.list</c>.</summary>
/// <param name="Name">The name.</param>
/// <param name="Header">The first line.</param>
/// <param name="LineCount">The number of lines.</param>
internal sealed record ApiModuleEntry(
	[property: Description("The name of the module, which api.read and api.search take.")] string Name,
	[property: Description("The first line of the module, which names the API and its version (for example -- TEN 1.7 API).")] string Header,
	[property: Description("The number of lines of the module.")] int LineCount);

/// <summary>The answer of <c>api.list</c>.</summary>
/// <param name="Folders">The library folders.</param>
/// <param name="Modules">The modules.</param>
internal sealed record ApiListResult(
	[property: Description("The library folders that the reference is read from, relative to the script folder.")] IReadOnlyList<string> Folders,
	[property: Description("The modules, ordered by name.")] IReadOnlyList<ApiModuleEntry> Modules);

/// <summary>The answer of <c>api.read</c>.</summary>
/// <param name="Module">The module.</param>
/// <param name="Text">The lines.</param>
/// <param name="StartLine">The first line.</param>
/// <param name="LineCount">The number of lines.</param>
/// <param name="TotalLines">The number of lines of the module.</param>
/// <param name="NextLine">The first line of the next page.</param>
internal sealed record ApiPageResult(
	[property: Description("The name of the module.")] string Module,
	[property: Description("The lines of the page: declarations with their documentation, in the annotations of the language (LuaCATS for Lua: ---@param, ---@return, ---@class).")] string Text,
	[property: Description("The first line of the page, counted from 0.")] int StartLine,
	[property: Description("The number of lines of the page.")] int LineCount,
	[property: Description("The number of lines of the module.")] int TotalLines,
	[property: Description("The first line of the next page, or nothing when this page reaches the end of the module.")] int? NextLine);

/// <summary>One declaration of <c>api.search</c>.</summary>
/// <param name="Module">The module.</param>
/// <param name="Line">The first line.</param>
/// <param name="Text">The declaration.</param>
internal sealed record ApiMatch(
	[property: Description("The name of the module.")] string Module,
	[property: Description("The first line of the declaration in the module, counted from 0.")] int Line,
	[property: Description("The declaration with its documentation, its parameters and its return values.")] string Text);

/// <summary>The answer of <c>api.search</c>.</summary>
/// <param name="Matches">The declarations.</param>
/// <param name="HasMore">Whether more declarations match.</param>
internal sealed record ApiSearchAnswer(
	[property: Description("The declarations that hold the text, in the order of the modules and their lines.")] IReadOnlyList<ApiMatch> Matches,
	[property: Description("Whether more declarations match than are listed; search for a longer text or in one module.")] bool HasMore);
