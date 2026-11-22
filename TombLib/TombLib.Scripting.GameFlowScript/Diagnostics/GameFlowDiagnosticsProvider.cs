using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.GameFlowScript.Services;

namespace TombLib.Scripting.GameFlowScript.Diagnostics;

/// <summary>
/// Detects errors in a GameFlow script: unknown keywords, block sections that are not closed or closed twice, and level references that
/// cannot work (a level without a name, two levels with the same name).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>
/// A statement is a line that starts with a keyword and a colon. A keyword that is no section, property, special property or constant of the
/// definition catalog is a warning, since the catalog may lag behind a newer engine.
/// </description></item>
/// <item><description>
/// The block sections (<c>OPTIONS</c>, <c>TITLE</c>, <c>FRONTEND</c>, <c>GYM</c>, <c>LEVEL</c>, <c>SEQUENCE</c>, <c>DEMOLEVEL</c>) end with <c>END:</c>. An <c>END:</c>
/// without an open section, a block that starts while another is open, and a block that is open at the end of the file are errors.
/// </description></item>
/// <item><description>
/// The name of a level is what the language file and the level automation refer to, so a <c>LEVEL:</c> without a name is an error and a
/// name that an earlier level has already is a warning.
/// </description></item>
/// </list>
/// </remarks>
public sealed class GameFlowDiagnosticsProvider : IDiagnosticsProvider
{
	private const string Source = "GameFlow";

	private static readonly Regex s_statementRegex = new(@"^\s*(?<keyword>[A-Za-z_][A-Za-z0-9_]*)\s*:(?<value>.*)$", RegexOptions.Compiled);

	private readonly IGameFlowScriptLineService _lineService;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowDiagnosticsProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service that removes comments before a line is read.</param>
	public GameFlowDiagnosticsProvider(IGameFlowScriptLineService lineService)
		=> _lineService = lineService;

	/// <inheritdoc/>
	public Task<IReadOnlyList<Diagnostic>> GetDiagnosticsAsync(DiagnosticsRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult(GetDiagnostics(request));
	}

	/// <inheritdoc/>
	public IReadOnlyList<Diagnostic> GetDiagnostics(DiagnosticsRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		var snapshot = new StringTextSnapshot(request.DocumentText);
		var diagnostics = new List<Diagnostic>();
		var levelNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

		string? openSection = null;
		ITextLine? openLine = null;

		foreach (ITextLine line in snapshot.Lines)
		{
			string lineText = snapshot.GetText(line.Offset, line.Length);
			Match statement = s_statementRegex.Match(_lineService.RemoveComments(lineText));

			if (!statement.Success)
				continue;

			string keyword = statement.Groups["keyword"].Value;
			var keywordRange = new TextRange(line.Offset + statement.Groups["keyword"].Index, keyword.Length);

			if (!IsKnownKeyword(keyword))
			{
				diagnostics.Add(Create(DiagnosticSeverity.Warning, $"Unknown keyword '{keyword}'.", keywordRange));
			}
			else if (keyword.Equals(GameFlowSections.End, StringComparison.OrdinalIgnoreCase))
			{
				if (openSection is null)
					diagnostics.Add(Create(DiagnosticSeverity.Error, "END: has no open section to close.", keywordRange));

				openSection = null;
				openLine = null;
			}
			else if (GameFlowSections.IsBlockSection(keyword))
			{
				if (openSection is not null && openLine is not null)
					diagnostics.Add(Create(DiagnosticSeverity.Error, $"Section {keyword} starts while section {openSection} (line {openLine.LineNumber}) is not closed with END:.", keywordRange));

				openSection = keyword.ToUpperInvariant();
				openLine = line;

				if (keyword.Equals(GameFlowSections.Level, StringComparison.OrdinalIgnoreCase))
					CheckLevelName(statement.Groups["value"], line, levelNames, keywordRange, diagnostics);
			}
		}

		if (openSection is not null && openLine is not null)
			diagnostics.Add(Create(DiagnosticSeverity.Error, $"Section {openSection} is not closed with END:.", new TextRange(openLine.Offset, openSection.Length)));

		return diagnostics;
	}

	private static bool IsKnownKeyword(string keyword)
	{
		return GameFlowDefinitionCatalog.Sections.Contains(keyword, StringComparer.OrdinalIgnoreCase)
			|| GameFlowDefinitionCatalog.Properties.Contains(keyword, StringComparer.OrdinalIgnoreCase)
			|| GameFlowDefinitionCatalog.SpecialProperties.Contains(keyword, StringComparer.OrdinalIgnoreCase)
			|| GameFlowDefinitionCatalog.Constants.Contains(keyword, StringComparer.OrdinalIgnoreCase);
	}

	private static void CheckLevelName(Group value, ITextLine line, Dictionary<string, int> levelNames, TextRange keywordRange, List<Diagnostic> diagnostics)
	{
		string name = value.Value.Trim();

		if (name.Length == 0)
		{
			diagnostics.Add(Create(DiagnosticSeverity.Error, "A LEVEL section needs a name.", keywordRange));
			return;
		}

		if (levelNames.TryGetValue(name, out int firstLine))
		{
			int nameOffset = line.Offset + value.Index + (value.Value.Length - value.Value.TrimStart().Length);

			diagnostics.Add(Create(DiagnosticSeverity.Warning, $"The level name '{name}' is already used in line {firstLine}.", new TextRange(nameOffset, name.Length)));
			return;
		}

		levelNames[name] = line.LineNumber;
	}

	private static Diagnostic Create(DiagnosticSeverity severity, string message, TextRange range)
		=> new(severity, message, range) { Source = Source };
}
