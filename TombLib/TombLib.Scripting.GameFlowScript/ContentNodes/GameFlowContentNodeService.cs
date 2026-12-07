using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Nickelony.CodeKit.Editor.Comments;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.GameFlowScript.Resources;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.GameFlowScript.Types;

namespace TombLib.Scripting.GameFlowScript.ContentNodes;

internal sealed class GameFlowContentNodeService
{
	private static readonly Regex LevelPropertyRegex = new(GameFlowPatterns.LevelProperty, RegexOptions.IgnoreCase);
	private readonly IGameFlowScriptLineService _lineService;

	public GameFlowContentNodeService(IGameFlowScriptLineService lineService)
	{
		ArgumentNullException.ThrowIfNull(lineService);
		_lineService = lineService;
	}

	public IReadOnlyList<GameFlowContentNodeGroup> GetNodeGroups(string content)
	{
		var source = new StringTextSnapshot(content ?? string.Empty);
		var sectionNodes = new List<GameFlowContentNode>();
		var levelNodes = new List<GameFlowContentNode>();

		foreach (ITextLine line in source.Lines)
		{
			string lineText = source.GetText(line.Offset, line.Length);

			GameFlowContentNode? sectionNode = GetSectionNode(lineText);

			if (sectionNode is GameFlowContentNode matchedSectionNode)
			{
				sectionNodes.Add(matchedSectionNode);
				continue;
			}

			GameFlowContentNode? levelNode = GetLevelNode(lineText);

			if (levelNode is GameFlowContentNode matchedLevelNode)
				levelNodes.Add(matchedLevelNode);
		}

		var groups = new List<GameFlowContentNodeGroup>(2);

		if (sectionNodes.Count > 0)
			groups.Add(new GameFlowContentNodeGroup("Sections", sectionNodes));

		if (levelNodes.Count > 0)
			groups.Add(new GameFlowContentNodeGroup("Levels", levelNodes));

		return groups;
	}

	private GameFlowContentNode? GetSectionNode(string lineText)
	{
		if (!_lineService.IsSectionHeaderLine(lineText))
			return null;

		string? headerText = _lineService.GetSectionHeaderText(lineText);

		if (string.IsNullOrWhiteSpace(headerText))
			return null;

		bool isLevelHeader = headerText.Equals("Level", StringComparison.OrdinalIgnoreCase);
		bool isEndHeader = headerText.Equals("END", StringComparison.OrdinalIgnoreCase);

		if (isLevelHeader || isEndHeader
			|| !GameFlowDefinitionCatalog.Sections.Any(x => x.Equals(headerText, StringComparison.OrdinalIgnoreCase)))
		{
			return null;
		}

		return new GameFlowContentNode(headerText, GameFlowObjectType.Section);
	}

	private static GameFlowContentNode? GetLevelNode(string lineText)
	{
		if (!LevelPropertyRegex.IsMatch(lineText))
			return null;

		string sanitizedLineText = CommentOperations.RemoveComments(lineText, new CommentSyntax("//", null, StringLiteralStyles.DoubleQuoted | StringLiteralStyles.TripleDoubleQuoted));
		string levelName = LevelPropertyRegex.Replace(sanitizedLineText, string.Empty);

		if (string.IsNullOrWhiteSpace(levelName))
			return null;

		return new GameFlowContentNode(levelName, GameFlowObjectType.Level);
	}
}

internal sealed class GameFlowContentNodeGroup(string header, IReadOnlyList<GameFlowContentNode> nodes)
{
	public string Header { get; } = header ?? string.Empty;
	public IReadOnlyList<GameFlowContentNode> Nodes { get; } = nodes ?? [];
}

internal readonly record struct GameFlowContentNode(string Text, GameFlowObjectType ObjectType);
