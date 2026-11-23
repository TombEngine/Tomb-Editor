using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.IrisScript.Commands;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Types;

namespace TombLib.Scripting.IrisScript.ContentNodes;

internal sealed class IrisScriptContentNodeService
{
	private readonly IIrisScriptLineService _lineService;
	private readonly IrisScriptCommandCatalogService _commandCatalogService = new();

	public IrisScriptContentNodeService(IIrisScriptLineService lineService)
		=> _lineService = lineService;

	private static readonly Regex DefineCommandRegex = new(@"^\s*#define\s+(\w*)\s+(\w*)", RegexOptions.IgnoreCase);
	private static readonly Regex IncludeCommandRegex = new(@"^\s*#include\s+("".*"")", RegexOptions.IgnoreCase);
	private static readonly Regex NameCommandRegex = new(@"^\s*\bName\s*=\s*", RegexOptions.IgnoreCase);

	public IReadOnlyList<IrisScriptContentNodeGroup> GetNodeGroups(string content, string filter)
	{
		var source = new StringTextSnapshot(content ?? string.Empty);
		var sectionNodes = new List<IrisScriptContentNode>();
		var levelNodes = new List<IrisScriptContentNode>();
		var includeNodes = new List<IrisScriptContentNode>();
		var defineNodes = new List<IrisScriptContentNode>();

		foreach (ITextLine line in source.Lines)
		{
			string lineText = source.GetText(line.Offset, line.Length);

			IrisScriptContentNode? sectionNode = GetSectionNode(lineText, filter);

			if (sectionNode is IrisScriptContentNode matchedSectionNode)
			{
				sectionNodes.Add(matchedSectionNode);
				continue;
			}

			IrisScriptContentNode? levelNode = GetLevelNode(lineText, filter);

			if (levelNode is IrisScriptContentNode matchedLevelNode)
			{
				levelNodes.Add(matchedLevelNode);
				continue;
			}

			IrisScriptContentNode? includeNode = GetIncludeNode(lineText, filter);

			if (includeNode is IrisScriptContentNode matchedIncludeNode)
			{
				includeNodes.Add(matchedIncludeNode);
				continue;
			}

			IrisScriptContentNode? defineNode = GetDefineNode(lineText, filter);

			if (defineNode is IrisScriptContentNode matchedDefineNode)
				defineNodes.Add(matchedDefineNode);
		}

		var groups = new List<IrisScriptContentNodeGroup>(4);

		AddGroup(groups, "Sections", sectionNodes);
		AddGroup(groups, "Levels", levelNodes);
		AddGroup(groups, "Includes", includeNodes);
		AddGroup(groups, "Defines", defineNodes);

		return groups;
	}

	private static void AddGroup(List<IrisScriptContentNodeGroup> groups, string header, List<IrisScriptContentNode> nodes)
	{
		if (nodes.Count > 0)
			groups.Add(new IrisScriptContentNodeGroup(header, nodes));
	}

	private IrisScriptContentNode? GetSectionNode(string lineText, string filter)
	{
		if (!_lineService.IsSectionHeaderLine(lineText))
			return null;

		string? headerText = _lineService.GetSectionHeaderText(lineText);

		if (string.IsNullOrWhiteSpace(headerText))
			return null;

		bool isLevelHeader = headerText.Equals("Level", StringComparison.OrdinalIgnoreCase);

		if (isLevelHeader
			|| !_commandCatalogService.Sections.Any(x => x.Equals(headerText, StringComparison.OrdinalIgnoreCase))
			|| !headerText.Contains(filter, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		return new IrisScriptContentNode($"[{headerText}]", IrisScriptObjectType.Section);
	}

	private IrisScriptContentNode? GetLevelNode(string lineText, string filter)
	{
		if (!NameCommandRegex.IsMatch(lineText))
			return null;

		string sanitizedLineText = _lineService.RemoveComments(lineText);
		string levelName = NameCommandRegex.Replace(sanitizedLineText, string.Empty);

		if (string.IsNullOrWhiteSpace(levelName) || !levelName.Contains(filter, StringComparison.OrdinalIgnoreCase))
			return null;

		return new IrisScriptContentNode(levelName, IrisScriptObjectType.Level);
	}

	private static IrisScriptContentNode? GetIncludeNode(string lineText, string filter)
	{
		if (!IncludeCommandRegex.IsMatch(lineText))
			return null;

		string includeFileName = IncludeCommandRegex.Match(lineText).Groups[1].Value.Trim('"');

		if (string.IsNullOrWhiteSpace(includeFileName) || !includeFileName.Contains(filter, StringComparison.OrdinalIgnoreCase))
			return null;

		return new IrisScriptContentNode(includeFileName, IrisScriptObjectType.Include);
	}

	private static IrisScriptContentNode? GetDefineNode(string lineText, string filter)
	{
		if (!DefineCommandRegex.IsMatch(lineText))
			return null;

		string definedConstantName = DefineCommandRegex.Match(lineText).Groups[1].Value;

		if (string.IsNullOrWhiteSpace(definedConstantName) || !definedConstantName.Contains(filter, StringComparison.OrdinalIgnoreCase))
			return null;

		return new IrisScriptContentNode(definedConstantName, IrisScriptObjectType.Define);
	}
}

internal sealed class IrisScriptContentNodeGroup(string header, IReadOnlyList<IrisScriptContentNode> nodes)
{
	public string Header { get; } = header ?? string.Empty;
	public IReadOnlyList<IrisScriptContentNode> Nodes { get; } = nodes ?? [];
}

internal readonly record struct IrisScriptContentNode(string Text, IrisScriptObjectType ObjectType);
